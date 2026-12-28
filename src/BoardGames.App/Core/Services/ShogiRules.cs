using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Shogi (Japanese chess) on a 9×9 board. X is Black (sente) at the bottom and moves first; O is
/// White (gote). Captured pieces change sides and go to the captor's hand, from where they can be
/// dropped back onto any empty square as a move. Pieces promote on reaching, moving within or
/// leaving the far three ranks; promotion is optional unless the piece could never move again.
///
/// Board cells: an 11×11 grid. The board is rows 1–9, columns 1–9 (a count of 1 on a square marks
/// a promoted piece). Each side's hand is one cell per kind of piece, holding a piece of that kind
/// with the number held as its count: Black's along row 10, White's along row 0. Cell 0 keeps a
/// promotion that waits for the player's choice (the square's cell + 1), when a move may promote but
/// needn't; the mover then picks "Promote" or "Don't promote" (actions <see cref="PromoteFrom"/> and
/// <see cref="DeclineFrom"/>).
///
/// Endings: checkmate, or no legal move, loses; dropping a pawn to give checkmate isn't allowed.
/// The same position four times with the same side to move is a draw (sennichite), unless one side
/// was checking all the way through, and loses. 400 moves without an end is a draw. A king that has
/// entered the far three ranks can win by the 27-point declaration (nyūgyoku sengen): on your turn, not in
/// check, with ten other pieces of yours there too, and enough points among those and the pieces in hand
/// (rook and bishop 5, the rest 1): 28 for Black, 27 for White. Cell <see cref="DeclaredCell"/> keeps who declared.
/// </summary>
public sealed class ShogiRules : IGameRules, IAiMoveProvider, IMoveNotation, IPositionHistoryRules, IPhaseDescriber, IGameActions
{
    public GameType Type => GameType.Shogi;

    public const int Size = 11;
    public const int PendingCell = 0, DeclaredCell = 1;
    public const int PromoteFrom = 200_000, DeclineFrom = 200_001, DeclareFrom = 200_002;
    public const int BlackNeeds = 28, WhiteNeeds = 27, PiecesNeeded = 10;
    public const int MoveLimit = 400;

    // Engine codes: kinds 1–8, promoted kinds +8; positive for Black (X), negative for White (O).
    public const int P = 1, L = 2, N = 3, S = 4, G = 5, B = 6, R = 7, K = 8, Promoted = 8, Horse = B + Promoted, Dragon = R + Promoted;
    private const int HandBase = 81, StateLength = 81 + 16;

    /// <summary>Kinds in hand, in their order on Black's stand from left to right (mirrored for White).</summary>
    public static readonly int[] HandKinds = [R, B, G, S, N, L, P];

    private static readonly PieceType[] KindPiece =
        [PieceType.None, PieceType.Pawn, PieceType.Lance, PieceType.Knight, PieceType.Silver, PieceType.Gold, PieceType.Bishop, PieceType.Rook, PieceType.King];

    private readonly Random _random;

    public ShogiRules() : this(new Random()) { }
    public ShogiRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    // ── Cells ───────────────────────────────────────────────────────

    public static int GridOf(int sq) => (sq / 9 + 1) * Size + sq % 9 + 1;

    public static int SquareOf(int cell)
    {
        int r = cell / Size - 1, c = cell % Size - 1;
        return cell >= 0 && r is >= 0 and < 9 && c is >= 0 and < 9 ? r * 9 + c : -1;
    }

    /// <summary>The hand cell where <paramref name="player"/> keeps pieces of <paramref name="kind"/>.</summary>
    public static int HandCell(Player player, int kind)
    {
        int k = Array.IndexOf(HandKinds, kind);
        return player == Player.X ? 10 * Size + 2 + k : 8 - k;
    }

    /// <summary>Whose hand and which kind <paramref name="cell"/> holds, or null for any other cell.</summary>
    public static (Player Owner, int Kind)? HandOf(int cell)
    {
        if (cell >= 10 * Size + 2 && cell <= 10 * Size + 8) return (Player.X, HandKinds[cell - 10 * Size - 2]);
        if (cell >= 2 && cell <= 8) return (Player.O, HandKinds[8 - cell]);
        return null;
    }

    public static bool IsSquare(int cell) => SquareOf(cell) >= 0;

    /// <summary>A square as players name it: file 9–1 from Black's left, rank a–i from White's side ("7f").</summary>
    public static string SquareName(int cell)
    {
        int sq = SquareOf(cell);
        return sq < 0 ? "" : $"{9 - sq % 9}{(char)('a' + sq / 9)}";
    }

    public static PieceType PieceOf(int kind) => KindPiece[kind > Promoted ? kind - Promoted : kind];

    private static int KindOf(PieceType piece) => Array.IndexOf(KindPiece, piece) is var k and > 0 ? k : 0;

    private static int SideOf(Player p) => p == Player.X ? 1 : -1;
    private static Player PlayerOf(int side) => side > 0 ? Player.X : Player.O;

    // ── Board ↔ engine state ────────────────────────────────────────

    /// <summary>The position as 81 squares and then each side's hand (Black's kinds 1–7, then White's).</summary>
    internal static int[] Snapshot(Board board)
    {
        var s = new int[StateLength];
        for (int sq = 0; sq < 81; sq++)
        {
            int cell = GridOf(sq);
            var owner = board[cell];
            if (owner == Player.None) continue;
            int kind = KindOf(board.GetPiece(cell));
            if (kind == 0) continue;
            if (board.GetCount(cell) == 1 && Promotable(kind)) kind += Promoted;
            s[sq] = owner == Player.X ? kind : -kind;
        }
        foreach (var p in new[] { Player.X, Player.O })
            foreach (int kind in HandKinds)
            {
                int cell = HandCell(p, kind);
                if (board[cell] == p) s[HandBase + (p == Player.X ? 0 : 8) + kind] = board.GetCount(cell);
            }
        return s;
    }

    /// <summary>Writes <paramref name="s"/> back onto <paramref name="board"/> (pieces, promotions and hands).</summary>
    private static void Load(Board board, int[] s)
    {
        for (int sq = 0; sq < 81; sq++)
        {
            int cell = GridOf(sq), code = s[sq];
            if (board[cell] != Player.None) board.UndoMove(cell);
            board.SetCount(cell, 0);
            if (code == 0) continue;
            int kind = Math.Abs(code);
            board.MakeMove(cell, code > 0 ? Player.X : Player.O, PieceOf(kind));
            if (kind > Promoted) board.SetCount(cell, 1);
        }
        foreach (var p in new[] { Player.X, Player.O })
            foreach (int kind in HandKinds)
            {
                int cell = HandCell(p, kind), n = s[HandBase + (p == Player.X ? 0 : 8) + kind];
                if (board[cell] != Player.None) board.UndoMove(cell);
                board.SetCount(cell, n);
                if (n > 0) board.MakeMove(cell, p, PieceOf(kind));
            }
    }

    private static int Pending(Board board) => board.GetCount(PendingCell) - 1;

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        var s = new int[StateLength];
        int[] back = [L, N, S, G, K, G, S, N, L];
        for (int c = 0; c < 9; c++)
        {
            s[8 * 9 + c] = back[c];
            s[c] = -back[c];
            s[6 * 9 + c] = P;
            s[2 * 9 + c] = -P;
        }
        s[7 * 9 + 1] = B; s[7 * 9 + 7] = R;   // Black: bishop on 8h, rook on 2h
        s[1 * 9 + 1] = -R; s[1 * 9 + 7] = -B; // White: rook on 8b, bishop on 2b
        Load(board, s);
    }

    // ── Piece movement ──────────────────────────────────────────────

    private static bool Promotable(int kind) => kind is P or L or N or S or B or R;

    private static readonly (int dr, int dc)[] Orth = [(-1, 0), (1, 0), (0, -1), (0, 1)];
    private static readonly (int dr, int dc)[] Diag = [(-1, -1), (-1, 1), (1, -1), (1, 1)];
    private static readonly (int dr, int dc)[] GoldSteps = [(-1, 0), (-1, -1), (-1, 1), (0, -1), (0, 1), (1, 0)];
    private static readonly (int dr, int dc)[] SilverSteps = [(-1, 0), (-1, -1), (-1, 1), (1, -1), (1, 1)];
    private static readonly (int dr, int dc)[] KingSteps = [.. Orth, .. Diag];
    private static readonly (int dr, int dc)[] PawnSteps = [(-1, 0)];
    private static readonly (int dr, int dc)[] None = [];
    private static readonly (int dr, int dc)[] LanceSlide = [(-1, 0)];

    /// <summary>One-square steps, with forward as dr = -1 (flip dr for White).</summary>
    private static (int dr, int dc)[] Steps(int kind) => kind switch
    {
        P => PawnSteps,
        S => SilverSteps,
        G or P + Promoted or L + Promoted or N + Promoted or S + Promoted => GoldSteps,
        K => KingSteps,
        Horse => Orth,
        Dragon => Diag,
        _ => None,
    };

    private static (int dr, int dc)[] Slides(int kind) => kind switch
    {
        L => LanceSlide,
        B or Horse => Diag,
        R or Dragon => Orth,
        _ => None,
    };

    private static bool OnBoard(int r, int c) => r is >= 0 and < 9 && c is >= 0 and < 9;

    private static bool InZone(int side, int r) => side > 0 ? r <= 2 : r >= 6;

    /// <summary>Ranks from the far edge: 0 is the last rank for <paramref name="side"/>.</summary>
    private static int FromFar(int side, int r) => side > 0 ? r : 8 - r;

    private static bool MustPromote(int kind, int side, int r) =>
        (kind is P or L && FromFar(side, r) == 0) || (kind == N && FromFar(side, r) <= 1);

    // A move: from (0–80, or 81 + kind for a drop) | to << 7 | promote << 14.
    private static int Encode(int from, int to, bool promote) => from | to << 7 | (promote ? 1 << 14 : 0);
    private static int FromOf(int m) => m & 127;
    private static int ToOf(int m) => (m >> 7) & 127;
    private static bool PromotesOf(int m) => (m >> 14 & 1) == 1;
    private static bool IsDrop(int m) => FromOf(m) >= 81;

    private static void AddMoves(List<int> moves, int side, int kind, int from, int to)
    {
        if (!Promotable(kind) || !(InZone(side, from / 9) || InZone(side, to / 9)))
        {
            moves.Add(Encode(from, to, false));
            return;
        }
        if (!MustPromote(kind, side, to / 9)) moves.Add(Encode(from, to, false));
        moves.Add(Encode(from, to, true));
    }

    /// <summary>Every move for <paramref name="side"/> ignoring checks; <paramref name="capturesOnly"/> skips quiet moves and drops.</summary>
    private static List<int> Pseudo(int[] s, int side, bool capturesOnly = false)
    {
        var moves = new List<int>(capturesOnly ? 16 : 128);
        for (int sq = 0; sq < 81; sq++)
        {
            int code = s[sq];
            if (code == 0 || Math.Sign(code) != side) continue;
            int kind = Math.Abs(code), r = sq / 9, c = sq % 9;
            foreach (var (dr, dc) in Steps(kind))
            {
                int tr = r + dr * side, tc = c + dc;
                if (!OnBoard(tr, tc)) continue;
                int t = tr * 9 + tc, there = s[t];
                if (there != 0 && Math.Sign(there) == side) continue;
                if (capturesOnly && there == 0) continue;
                AddMoves(moves, side, kind, sq, t);
            }
            foreach (var (dr, dc) in Slides(kind))
            {
                for (int k = 1; ; k++)
                {
                    int tr = r + dr * side * k, tc = c + dc * k;
                    if (!OnBoard(tr, tc)) break;
                    int t = tr * 9 + tc, there = s[t];
                    if (there != 0 && Math.Sign(there) == side) break;
                    if (!capturesOnly || there != 0) AddMoves(moves, side, kind, sq, t);
                    if (there != 0) break;
                }
            }
            if (kind == N)
                foreach (int dc in new[] { -1, 1 })
                {
                    int tr = r - 2 * side, tc = c + dc;
                    if (!OnBoard(tr, tc)) continue;
                    int t = tr * 9 + tc, there = s[t];
                    if (there != 0 && Math.Sign(there) == side) continue;
                    if (capturesOnly && there == 0) continue;
                    AddMoves(moves, side, kind, sq, t);
                }
        }
        if (capturesOnly) return moves;

        int hand = HandBase + (side > 0 ? 0 : 8);
        Span<bool> pawnFile = stackalloc bool[9];
        for (int sq = 0; sq < 81; sq++) if (s[sq] == P * side) pawnFile[sq % 9] = true;
        for (int kind = P; kind <= R; kind++)
        {
            if (s[hand + kind] == 0) continue;
            for (int t = 0; t < 81; t++)
            {
                if (s[t] != 0) continue;
                int far = FromFar(side, t / 9);
                if (kind is P or L && far == 0) continue;
                if (kind == N && far <= 1) continue;
                if (kind == P && pawnFile[t % 9]) continue; // nifu: two unpromoted pawns on a file
                moves.Add(Encode(81 + kind, t, false));
            }
        }
        return moves;
    }

    private static int[] Apply(int[] s, int m, int side)
    {
        var n = (int[])s.Clone();
        int from = FromOf(m), to = ToOf(m);
        int hand = HandBase + (side > 0 ? 0 : 8);
        if (from >= 81)
        {
            int kind = from - 81;
            n[hand + kind]--;
            n[to] = kind * side;
            return n;
        }
        int captured = Math.Abs(n[to]);
        if (captured != 0)
        {
            int k = captured > Promoted ? captured - Promoted : captured;
            if (k != K) n[hand + k]++;
        }
        int moving = Math.Abs(n[from]);
        if (PromotesOf(m)) moving += Promoted;
        n[to] = moving * side;
        n[from] = 0;
        return n;
    }

    private static int KingSquare(int[] s, int side)
    {
        for (int sq = 0; sq < 81; sq++) if (s[sq] == K * side) return sq;
        return -1;
    }

    /// <summary>Does <paramref name="bySide"/> attack square <paramref name="t"/>?</summary>
    private static bool Attacked(int[] s, int t, int bySide)
    {
        int tr = t / 9, tc = t % 9;
        foreach (var (ur, uc) in KingSteps)
        {
            for (int k = 1; ; k++)
            {
                int r = tr + ur * k, c = tc + uc * k;
                if (!OnBoard(r, c)) break;
                int code = s[r * 9 + c];
                if (code == 0) continue;
                if (Math.Sign(code) == bySide)
                {
                    int kind = Math.Abs(code);
                    // The attacker moves by (-ur, -uc); in its own frame that's dr = -ur * bySide.
                    int dr = -ur * bySide, dc = -uc;
                    if (k == 1 && Array.IndexOf(Steps(kind), (dr, dc)) >= 0) return true;
                    if (Array.IndexOf(Slides(kind), (Math.Sign(dr), Math.Sign(dc))) >= 0) return true;
                }
                break;
            }
        }
        foreach (int dc in new[] { -1, 1 })
        {
            int r = tr + 2 * bySide, c = tc + dc;
            if (OnBoard(r, c) && s[r * 9 + c] == N * bySide) return true;
        }
        return false;
    }

    private static bool InCheck(int[] s, int side)
    {
        int k = KingSquare(s, side);
        return k >= 0 && Attacked(s, k, -side);
    }

    /// <summary>The legal moves: the mover's king isn't left attacked, and a pawn drop doesn't give checkmate.</summary>
    private static List<int> Legal(int[] s, int side)
    {
        var legal = new List<int>();
        int king = KingSquare(s, side);
        bool inCheck = king >= 0 && Attacked(s, king, -side);
        foreach (int m in Pseudo(s, side))
        {
            if (NeedsTest(m, king, inCheck) && InCheck(Apply(s, m, side), side)) continue;
            if (IsDrop(m) && FromOf(m) - 81 == P && GivesPawnMate(Apply(s, m, side), ToOf(m), side)) continue;
            legal.Add(m);
        }
        return legal;
    }

    /// <summary>
    /// Could this move leave the mover's own king attacked? Only when already in check, when the king
    /// itself moves, or when the piece leaves a line through its king (it may be pinned). A drop out
    /// of check can't uncover anything.
    /// </summary>
    private static bool NeedsTest(int m, int king, bool inCheck)
    {
        if (inCheck || king < 0) return true;
        if (IsDrop(m)) return false;
        int from = FromOf(m);
        if (from == king) return true;
        int dr = from / 9 - king / 9, dc = from % 9 - king % 9;
        return dr == 0 || dc == 0 || Math.Abs(dr) == Math.Abs(dc);
    }

    private static bool GivesPawnMate(int[] n, int to, int side)
    {
        int ahead = to - 9 * side;
        if (ahead < 0 || ahead >= 81 || n[ahead] != -K * side) return false;
        return !HasLegal(n, -side);
    }

    private static bool HasLegal(int[] s, int side)
    {
        foreach (int m in Pseudo(s, side))
            if (!InCheck(Apply(s, m, side), side)) return true; // a pawn drop never needs the mate test to save a king
        return false;
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || Pending(board) >= 0) return GameResult.InProgress;
        if (Declared(board) != Player.None) return Declared(board).WinFor();
        if (playerToMove is not (Player.X or Player.O)) return GameResult.InProgress;
        var s = Snapshot(board);
        if (KingSquare(s, 1) < 0) return GameResult.OWins;
        if (KingSquare(s, -1) < 0) return GameResult.XWins;
        if (!HasLegal(s, SideOf(playerToMove))) return playerToMove == Player.X ? GameResult.OWins : GameResult.XWins;
        return GameResult.InProgress;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || player is not (Player.X or Player.O) || Pending(board) >= 0 || Declared(board) != Player.None) return [];
        int side = SideOf(player);
        return Legal(Snapshot(board), side).Select(m => CellFrom(m, player)).Distinct().ToList();
    }

    private static int CellFrom(int m, Player player) => IsDrop(m) ? HandCell(player, FromOf(m) - 81) : GridOf(FromOf(m));

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board) || player is not (Player.X or Player.O)) return [];
        if (from is PromoteFrom or DeclineFrom) return PendingMover(board) == player ? [0] : [];
        if (from == DeclareFrom) return CanDeclare(board, player) ? [0] : [];
        if (Pending(board) >= 0 || Declared(board) != Player.None) return [];
        return Legal(Snapshot(board), SideOf(player)).Where(m => CellFrom(m, player) == from).Select(m => GridOf(ToOf(m))).Distinct().ToList();
    }

    private static Player PendingMover(Board board) => Pending(board) is var c && c >= 0 ? board[c] : Player.None;

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (from is PromoteFrom or DeclineFrom)
        {
            if (PendingMover(board) != player) throw new InvalidOperationException("There's no promotion to choose.");
            int cell = Pending(board);
            if (from == PromoteFrom) board.SetCount(cell, 1);
            board.SetCount(PendingCell, 0);
            return;
        }
        if (from == DeclareFrom)
        {
            if (!CanDeclare(board, player)) throw new InvalidOperationException("Not enough to declare.");
            board.SetCount(DeclaredCell, (int)player);
            return;
        }
        var options = Legal(Snapshot(board), SideOf(player)).Where(m => CellFrom(m, player) == from && GridOf(ToOf(m)) == to).ToList();
        if (options.Count == 0) throw new InvalidOperationException("That move isn't allowed.");
        bool choice = options.Count == 2;
        int move = choice ? options.First(m => !PromotesOf(m)) : options[0];
        Load(board, Apply(Snapshot(board), move, SideOf(player)));
        if (choice) board.SetCount(PendingCell, to + 1);
    }

    public int HeuristicEvaluate(Board board, Player maximizer) =>
        IsValidBoard(board) ? Evaluate(Snapshot(board), SideOf(maximizer)) : 0;

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    public bool IsInCheck(Board board, Player player) =>
        IsValidBoard(board) && player is Player.X or Player.O && InCheck(Snapshot(board), SideOf(player));

    // ── The entering king (jishōgi) ─────────────────────────────────

    /// <summary>Who has won by declaring, or None.</summary>
    public static Player Declared(Board board) => (Player)board.GetCount(DeclaredCell);

    /// <summary>
    /// Whether <paramref name="player"/>'s king is in the far three ranks, how many other pieces of theirs are
    /// there, and what those and the pieces in hand are worth.
    /// </summary>
    public static (bool KingIn, int Pieces, int Points) EnteringKing(Board board, Player player)
    {
        var s = Snapshot(board);
        int side = SideOf(player), pieces = 0, points = 0;
        bool kingIn = false;
        for (int sq = 0; sq < 81; sq++)
        {
            int kind = s[sq] * side;
            if (kind <= 0 || !InZone(side, sq / 9)) continue;
            if (kind == K) { kingIn = true; continue; }
            pieces++;
            points += PointsOf(kind);
        }
        int hand = HandBase + (side > 0 ? 0 : 8);
        for (int kind = P; kind <= R; kind++) points += s[hand + kind] * PointsOf(kind);
        return (kingIn, pieces, points);
    }

    private static int PointsOf(int kind) => kind is B or R or Horse or Dragon ? 5 : 1;

    public static int PointsNeeded(Player player) => player == Player.X ? BlackNeeds : WhiteNeeds;

    private static bool CanDeclare(Board board, Player player)
    {
        if (player is not (Player.X or Player.O) || Pending(board) >= 0 || Declared(board) != Player.None) return false;
        var (kingIn, pieces, points) = EnteringKing(board, player);
        return kingIn && pieces >= PiecesNeeded && points >= PointsNeeded(player) && !InCheck(Snapshot(board), SideOf(player));
    }

    // ── Actions, phases and history ─────────────────────────────────

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!IsValidBoard(board)) return [];
        if (PendingMover(board) == player && player != Player.None)
            return [new GameAction("Promote", PromoteFrom, 0), new GameAction("Don't promote", DeclineFrom, 0)];
        return CanDeclare(board, player) ? [new GameAction("Declare a win (entering king)", DeclareFrom, 0, Primary: true)] : [];
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || toMove is not (Player.X or Player.O)) return null;
        if (PendingMover(board) == toMove)
            return $"Your piece on {SquareName(Pending(board))} may promote: press Promote, or Don't promote to keep it as it is.";
        if (IsInCheck(board, toMove)) return "Your king is in check: move it, block, capture the attacker or drop a piece in the way.";
        var (kingIn, pieces, points) = EnteringKing(board, toMove);
        if (kingIn && Declared(board) == Player.None)
            return CanDeclare(board, toMove)
                ? $"Your king has entered, with {Counted.Of(points, "point")}: you can declare a win."
                : $"Your king has entered. To declare a win you need {PiecesNeeded} other pieces in the far three ranks (you have {pieces}) and {Counted.Of(PointsNeeded(toMove), "point")} (you have {points}).";
        return null;
    }

    public (GameResult Result, string Reason)? CheckHistory(IReadOnlyList<Board> positions, Player toMove)
    {
        if (positions.Count == 0 || !IsValidBoard(positions[^1]) || Pending(positions[^1]) >= 0) return null;
        if (Declared(positions[^1]) is var winner and not Player.None) return (winner.WinFor(), "Entering king: won by declaration");
        // Every turn ends with exactly one position without a promotion waiting.
        var turns = positions.Where(b => IsValidBoard(b) && Pending(b) < 0).ToList();
        if (turns.Count > MoveLimit) return (GameResult.Draw, $"{MoveLimit} moves without a result");

        var last = turns[^1];
        int first = -1, seen = 1;
        for (int i = turns.Count - 3; i >= 0; i -= 2)
            if (Same(turns[i], last)) { first = i; if (++seen == 4) break; }
        if (seen < 4) return null;

        // Perpetual check: through the repeated stretch, one side's every move gave check.
        bool moverChecks = true, otherChecks = true;
        var mover = toMove == Player.X ? Player.O : Player.X; // who made the last move
        for (int i = turns.Count - 1, k = 0; i > first; i--, k++)
        {
            var by = k % 2 == 0 ? mover : toMove;
            var victim = by == Player.X ? Player.O : Player.X;
            bool check = IsInCheck(turns[i], victim);
            if (by == mover) moverChecks &= check; else otherChecks &= check;
        }
        if (moverChecks != otherChecks)
        {
            var checker = moverChecks ? mover : toMove;
            return (checker == Player.X ? GameResult.OWins : GameResult.XWins, "Perpetual check loses");
        }
        return (GameResult.Draw, "Fourfold repetition (sennichite)");
    }

    private static bool Same(Board a, Board b)
    {
        for (int i = 0; i < a.CellCount; i++)
            if (a[i] != b[i] || a.GetPiece(i) != b.GetPiece(i) || a.GetCount(i) != b.GetCount(i)) return false;
        return true;
    }

    // ── Notation ────────────────────────────────────────────────────

    private static string Letter(int kind) => kind switch
    {
        P => "P", L => "L", N => "N", S => "S", G => "G", B => "B", R => "R", K => "K",
        _ when kind > Promoted => "+" + Letter(kind - Promoted),
        _ => "",
    };

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from == PromoteFrom) return "Promotes";
        if (from == DeclineFrom) return "Doesn't promote";
        if (from == DeclareFrom) return "Declares a win";
        if (HandOf(from) is { } hand) return $"{Letter(hand.Kind)}*{SquareName(to)}";
        if (!IsSquare(from) || !IsSquare(to)) return null;
        var s = Snapshot(before);
        int kind = Math.Abs(s[SquareOf(from)]);
        bool capture = s[SquareOf(to)] != 0;
        string text = $"{Letter(kind)}{SquareName(from)}{(capture ? "x" : "-")}{SquareName(to)}";
        if (IsValidBoard(after) && Pending(after) < 0 && Promotable(kind) && after.GetCount(to) == 1) text += "+";
        return text;
    }

    // ── Computer player ─────────────────────────────────────────────

    private static readonly int[] Value = [0, 100, 300, 330, 450, 500, 750, 900, 0, 500, 480, 480, 480, 0, 1000, 1150];
    private static readonly int[] HandValue = [0, 115, 340, 370, 500, 560, 830, 1000];
    private const int Mate = 1_000_000;

    /// <summary>Material (pieces in hand a little more, as they can go anywhere) and golds and silvers round the king, for <paramref name="side"/>.</summary>
    private static int Evaluate(int[] s, int side)
    {
        int score = 0;
        int kx = KingSquare(s, 1), ko = KingSquare(s, -1);
        for (int sq = 0; sq < 81; sq++)
        {
            int code = s[sq];
            if (code == 0) continue;
            int kind = Math.Abs(code), owner = Math.Sign(code);
            int v = Value[kind];
            if (kind is G or S)
            {
                int king = owner > 0 ? kx : ko;
                if (king >= 0 && Math.Max(Math.Abs(king / 9 - sq / 9), Math.Abs(king % 9 - sq % 9)) <= 2) v += 25;
            }
            // Pawns and silvers pushed forward press on the enemy.
            if (kind is P or S) v += (8 - FromFar(owner, sq / 9)) * 3;
            score += v * owner;
        }
        for (int kind = P; kind <= R; kind++)
            score += (s[HandBase + kind] - s[HandBase + 8 + kind]) * HandValue[kind];
        return score * side;
    }

    private sealed class Search(int budget)
    {
        public int Nodes;
        public bool Aborted => Nodes > budget;
    }

    private static int Order(int[] s, int m)
    {
        if (IsDrop(m)) return 0;
        int victim = Math.Abs(s[ToOf(m)]);
        return (victim != 0 ? 10_000 + Value[victim] * 10 - Value[Math.Abs(s[FromOf(m)])] : 0) + (PromotesOf(m) ? 5_000 : 0) + 1;
    }

    private static int Negamax(int[] s, int side, int depth, int alpha, int beta, int ply, Search search)
    {
        if (depth <= 0) return Quiesce(s, side, alpha, beta, 4, search);
        search.Nodes++;
        var moves = Legal(s, side);
        if (moves.Count == 0) return -Mate + ply;
        if (search.Aborted) return Evaluate(s, side);
        moves.Sort((a, b) => Order(s, b).CompareTo(Order(s, a)));
        int best = int.MinValue + 1;
        foreach (int m in moves)
        {
            int v = -Negamax(Apply(s, m, side), -side, depth - 1, -beta, -alpha, ply + 1, search);
            if (v > best) best = v;
            if (v > alpha) alpha = v;
            if (alpha >= beta || search.Aborted) break;
        }
        return best;
    }

    private static int Quiesce(int[] s, int side, int alpha, int beta, int left, Search search)
    {
        search.Nodes++;
        int stand = Evaluate(s, side);
        if (stand >= beta || left == 0 || search.Aborted) return stand;
        if (stand > alpha) alpha = stand;
        var captures = Pseudo(s, side, capturesOnly: true);
        captures.Sort((a, b) => Order(s, b).CompareTo(Order(s, a)));
        foreach (int m in captures)
        {
            if (Math.Abs(s[ToOf(m)]) == K) return Mate; // the opponent left their king en prise
            var n = Apply(s, m, side);
            if (InCheck(n, side)) continue;
            int v = -Quiesce(n, -side, -beta, -alpha, left - 1, search);
            if (v >= beta) return v;
            if (v > alpha) alpha = v;
        }
        return alpha;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board) || player is not (Player.X or Player.O)) return null;
        var (depth, budget, slack) = difficulty switch
        {
            Difficulty.Easy => (1, 30_000, 250),
            Difficulty.Medium => (2, 120_000, 40),
            _ => (4, 300_000, 0),
        };
        int side = SideOf(player);

        if (PendingMover(board) == player)
        {
            // Compare the position with and without the promotion, with the opponent to move.
            var s0 = Snapshot(board);
            int sq = SquareOf(Pending(board));
            var promoted = (int[])s0.Clone();
            promoted[sq] += side * Promoted;
            var search = new Search(budget);
            int keep = -Negamax(s0, -side, depth - 1, -Mate - 1, Mate + 1, 1, search);
            int promote = -Negamax(promoted, -side, depth - 1, -Mate - 1, Mate + 1, 1, search);
            return ((promote >= keep ? PromoteFrom : DeclineFrom) + 1) * 10000;
        }

        if (CanDeclare(board, player)) return (DeclareFrom + 1) * 10000;
        if (GetAvailableMoves(board, player).Count == 0) return null;
        var s = Snapshot(board);
        var root = Legal(s, side);
        root.Sort((a, b) => Order(s, b).CompareTo(Order(s, a)));
        var scores = new Dictionary<int, int>();
        for (int d = 1; d <= depth; d++)
        {
            var search = new Search(budget);
            var found = new Dictionary<int, int>();
            int alpha = -Mate - 1;
            foreach (int m in root)
            {
                int v = -Negamax(Apply(s, m, side), -side, d - 1, -Mate - 1, slack > 0 ? Mate + 1 : -alpha + 1, 1, search);
                found[m] = v;
                if (v > alpha) alpha = v;
                if (search.Aborted) break;
            }
            if (search.Aborted && d > 1) break;
            scores = found;
            root.Sort((a, b) => scores.GetValueOrDefault(b, int.MinValue).CompareTo(scores.GetValueOrDefault(a, int.MinValue)));
            if (alpha >= Mate - 100) break; // a forced mate: no need to look deeper
        }
        int best = scores.Values.Max();
        var near = scores.Where(kv => kv.Value >= best - slack).Select(kv => kv.Key).ToList();
        int choice = near[_random.Next(near.Count)];
        return (CellFrom(choice, player) + 1) * 10000 + GridOf(ToOf(choice));
    }
}
