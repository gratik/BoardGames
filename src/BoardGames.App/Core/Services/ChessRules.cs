using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Chess, including castling and en passant. Per-square state uses <see cref="Board.GetCount"/>:
/// 0 = never moved, 1 = has moved, 2 = a pawn that has just advanced two squares
/// (capturable en passant on the very next move only).
///
/// Promotion: a pawn reaching the last rank may become any of <see cref="PromotionPieces"/>.
/// The choice is encoded in the destination as <c>square + PromotionStride × choice</c>; a plain
/// square promotes to a queen. Draws by stalemate, threefold repetition, the 50-move rule and
/// insufficient material are reported through <see cref="IPositionHistoryRules"/>.
/// </summary>
public sealed class ChessRules : IGameRules, IMoveNotation, IPositionHistoryRules, IAiMoveProvider
{
    private readonly Random _random;

    public ChessRules() : this(new Random()) { }

    /// <param name="random">Breaks ties between Medium's equally good moves (seed it for repeatable games).</param>
    public ChessRules(Random random) => _random = random;

    public GameType Type => GameType.Chess;

    /// <summary>
    /// Medium looks one reply ahead on material: it takes what's free, keeps its pieces out of reach,
    /// and mates in one, choosing at random between moves within a third of a pawn of the best. (The
    /// generic Medium played at random unless it could mate at once, so most games reached the
    /// 50-move draw.) Easy and Hard use the generic strategies.
    /// </summary>
    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (difficulty != Difficulty.Medium) return null;
        var opponent = player == Player.X ? Player.O : Player.X;
        var scored = new List<(int Move, int Score)>();
        foreach (var from in GetAvailableMoves(board, player))
            foreach (var to in GetValidDestinations(board, from, player))
            {
                var after = board.Clone();
                ExecuteMove(after, from, to, player);
                scored.Add(((from + 1) * 10000 + to, WorstReply(after, player, opponent)));
            }
        if (scored.Count == 0) return null;
        int best = scored.Max(s => s.Score);
        var near = scored.Where(s => s.Score >= best - 30).ToList();
        return near[_random.Next(near.Count)].Move;
    }

    /// <summary>The material balance for <paramref name="me"/> after the opponent's best reply.</summary>
    private int WorstReply(Board board, Player me, Player opponent)
    {
        const int Mate = 1_000_000;
        switch (CheckResult(board, opponent))
        {
            case GameResult.Draw: return 0;
            case GameResult.InProgress: break;
            case var won: return won == me.WinFor() ? Mate : -Mate;
        }
        int worst = int.MaxValue;
        foreach (var from in GetAvailableMoves(board, opponent))
            foreach (var to in GetValidDestinations(board, from, opponent))
            {
                var reply = board.Clone();
                ExecuteMove(reply, from, to, opponent);
                int score = CheckResult(reply, me) switch
                {
                    var r when r == opponent.WinFor() => -Mate,
                    GameResult.Draw => 0, // stalemate
                    _ => HeuristicEvaluate(reply, me),
                };
                worst = Math.Min(worst, score);
            }
        return worst;
    }

    /// <summary>Promotion choices, in encoding order (0 = queen, the default).</summary>
    public static readonly PieceType[] PromotionPieces = [PieceType.Queen, PieceType.Rook, PieceType.Bishop, PieceType.Knight];

    /// <summary>Added to a destination square once per step through <see cref="PromotionPieces"/>.</summary>
    public const int PromotionStride = Size * Size;

    /// <summary>The destination for promoting to <paramref name="piece"/> on <paramref name="square"/>.</summary>
    public static int PromotionMove(int square, PieceType piece) =>
        square + PromotionStride * Math.Max(0, Array.IndexOf(PromotionPieces, piece));

    private const int Size = 8;
    private const int Moved = 1;
    private const int JustDoubleStepped = 2;

    public void InitializeBoard(Board board)
    {
        if (board.Size != Size) return;

        board.MakeMove(0, Player.O, PieceType.Rook);
        board.MakeMove(1, Player.O, PieceType.Knight);
        board.MakeMove(2, Player.O, PieceType.Bishop);
        board.MakeMove(3, Player.O, PieceType.Queen);
        board.MakeMove(4, Player.O, PieceType.King);
        board.MakeMove(5, Player.O, PieceType.Bishop);
        board.MakeMove(6, Player.O, PieceType.Knight);
        board.MakeMove(7, Player.O, PieceType.Rook);
        for (int i = 8; i < 16; i++) board.MakeMove(i, Player.O, PieceType.Pawn);

        for (int i = 48; i < 56; i++) board.MakeMove(i, Player.X, PieceType.Pawn);
        board.MakeMove(56, Player.X, PieceType.Rook);
        board.MakeMove(57, Player.X, PieceType.Knight);
        board.MakeMove(58, Player.X, PieceType.Bishop);
        board.MakeMove(59, Player.X, PieceType.Queen);
        board.MakeMove(60, Player.X, PieceType.King);
        board.MakeMove(61, Player.X, PieceType.Bishop);
        board.MakeMove(62, Player.X, PieceType.Knight);
        board.MakeMove(63, Player.X, PieceType.Rook);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        bool xKingAlive = FindKingIndex(board, Player.X) >= 0;
        bool oKingAlive = FindKingIndex(board, Player.O) >= 0;

        if (!xKingAlive) return GameResult.OWins;
        if (!oKingAlive) return GameResult.XWins;

        if (playerToMove == Player.None) return GameResult.InProgress;

        if (!HasAnyLegalMove(board, playerToMove))
        {
            int kingIndex = FindKingIndex(board, playerToMove);
            if (kingIndex >= 0 && IsSquareAttacked(board, kingIndex, Opponent(playerToMove)))
                return playerToMove == Player.X ? GameResult.OWins : GameResult.XWins;

            return GameResult.Draw;
        }

        return GameResult.InProgress;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        var sources = new List<int>();
        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == player && GetValidDestinations(board, i, player).Count > 0)
                sources.Add(i);
        }

        return sources;
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (from < 0 || board[from] != player) return Array.Empty<int>();

        var pseudoLegal = GetPseudoLegalDestinations(board, from, player);
        var legal = new List<int>(pseudoLegal.Count);

        foreach (var to in pseudoLegal)
        {
            if (IsLegalMove(board, from, to, player))
                legal.Add(to);
        }

        // Under-promotions are extra destinations beyond the board (see PromotionStride).
        if (board.GetPiece(from) == PieceType.Pawn)
        {
            int lastRow = player == Player.X ? 0 : Size - 1;
            foreach (var to in legal.Where(t => t / Size == lastRow).ToList())
                for (int choice = 1; choice < PromotionPieces.Length; choice++)
                    legal.Add(to + PromotionStride * choice);
        }

        return legal;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (from == -1) throw new ArgumentException("Chess requires a source cell.");

        ApplyMove(board, from, to % PromotionStride, player, PromotionPieces[Math.Min(to / PromotionStride, PromotionPieces.Length - 1)]);
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int score = 0;
        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == Player.None) continue;

            int value = board.GetPiece(i) switch
            {
                PieceType.Pawn => 100,
                PieceType.Knight => 320,
                PieceType.Bishop => 330,
                PieceType.Rook => 500,
                PieceType.Queen => 900,
                PieceType.King => 20_000,
                _ => 0
            };

            if (board[i] == maximizer) score += value;
            else score -= value;
        }

        return score;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    private static bool HasAnyLegalMove(Board board, Player player)
    {
        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] != player) continue;
            foreach (var to in GetPseudoLegalDestinations(board, i, player))
            {
                if (IsLegalMove(board, i, to, player))
                    return true;
            }
        }

        return false;
    }

    private static bool IsLegalMove(Board board, int from, int to, Player player)
    {
        var clone = board.Clone();
        ApplyMove(clone, from, to, player);

        int kingIndex = FindKingIndex(clone, player);
        return kingIndex >= 0 && !IsSquareAttacked(clone, kingIndex, Opponent(player));
    }

    private static void ApplyMove(Board board, int from, int to, Player player, PieceType promoteTo = PieceType.Queen)
    {
        // An en passant chance lasts for one reply only.
        for (int i = 0; i < board.CellCount; i++)
            if (board.GetCount(i) == JustDoubleStepped) board.SetCount(i, Moved);

        var piece = board.GetPiece(from);
        int fromRow = from / Size, fromCol = from % Size, toRow = to / Size, toCol = to % Size;
        bool doubleStep = false;

        if (piece == PieceType.Pawn)
        {
            // En passant: diagonal step onto an empty square captures the pawn beside us.
            if (fromCol != toCol && board[to] == Player.None)
                board.UndoMove(fromRow * Size + toCol);

            doubleStep = Math.Abs(toRow - fromRow) == 2;
            if ((player == Player.X && toRow == 0) || (player == Player.O && toRow == Size - 1))
                piece = promoteTo;
        }
        else if (piece == PieceType.King && Math.Abs(toCol - fromCol) == 2)
        {
            // Castling: bring the rook across to the square the king passed over.
            int rookFrom = toCol > fromCol ? fromRow * Size + Size - 1 : fromRow * Size;
            int rookTo = toCol > fromCol ? to - 1 : to + 1;
            board.UndoMove(rookFrom);
            board.MakeMove(rookTo, player, PieceType.Rook);
            board.SetCount(rookTo, Moved);
        }

        board.UndoMove(from);
        board.MakeMove(to, player, piece);
        board.SetCount(to, doubleStep ? JustDoubleStepped : Moved);
    }

    private static IReadOnlyList<int> GetPseudoLegalDestinations(Board board, int from, Player player)
    {
        var dests = new List<int>();
        var piece = board.GetPiece(from);

        switch (piece)
        {
            case PieceType.Pawn:
                AddPawnMoves(board, from, player, dests);
                break;
            case PieceType.Rook:
                AddSlidingMoves(board, from, player, dests, [(0, 1), (0, -1), (1, 0), (-1, 0)]);
                break;
            case PieceType.Knight:
                AddKnightMoves(board, from, player, dests);
                break;
            case PieceType.Bishop:
                AddSlidingMoves(board, from, player, dests, [(1, 1), (1, -1), (-1, 1), (-1, -1)]);
                break;
            case PieceType.Queen:
                AddSlidingMoves(board, from, player, dests,
                    [(0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (1, -1), (-1, 1), (-1, -1)]);
                break;
            case PieceType.King:
                AddKingMoves(board, from, player, dests);
                AddCastling(board, from, player, dests);
                break;
        }

        return dests;
    }

    /// <summary>
    /// Castling: king and rook unmoved, squares between empty, and the king neither in check
    /// nor crossing an attacked square. (Landing in check is rejected by <see cref="IsLegalMove"/>.)
    /// </summary>
    private static void AddCastling(Board board, int from, Player player, List<int> dests)
    {
        int home = player == Player.X ? 60 : 4;
        if (from != home || board.GetCount(home) != 0) return;
        var enemy = Opponent(player);
        if (IsSquareAttacked(board, home, enemy)) return;

        bool RookReady(int sq) => board[sq] == player && board.GetPiece(sq) == PieceType.Rook && board.GetCount(sq) == 0;
        bool Empty(params int[] sqs) => sqs.All(s => board[s] == Player.None);
        bool Safe(params int[] sqs) => sqs.All(s => !IsSquareAttacked(board, s, enemy));

        if (RookReady(home + 3) && Empty(home + 1, home + 2) && Safe(home + 1, home + 2))
            dests.Add(home + 2);
        if (RookReady(home - 4) && Empty(home - 1, home - 2, home - 3) && Safe(home - 1, home - 2))
            dests.Add(home - 2);
    }

    private static void AddPawnMoves(Board board, int from, Player player, List<int> dests)
    {
        int r = from / Size;
        int c = from % Size;
        int dir = player == Player.X ? -1 : 1;
        int startRow = player == Player.X ? 6 : 1;
        int nr = r + dir;

        if (IsInside(nr, c) && board[nr * Size + c] == Player.None)
        {
            dests.Add(nr * Size + c);
            if (r == startRow)
            {
                int nnr = r + dir * 2;
                if (IsInside(nnr, c) && board[nnr * Size + c] == Player.None)
                    dests.Add(nnr * Size + c);
            }
        }

        foreach (int dc in new[] { -1, 1 })
        {
            int nc = c + dc;
            if (!IsInside(nr, nc)) continue;

            var target = board[nr * Size + nc];
            if (target != Player.None && target != player)
                dests.Add(nr * Size + nc);

            // En passant: capture a pawn that has just stepped two squares past this one.
            int beside = r * Size + nc;
            if (target == Player.None
                && board[beside] == Opponent(player)
                && board.GetPiece(beside) == PieceType.Pawn
                && board.GetCount(beside) == JustDoubleStepped)
                dests.Add(nr * Size + nc);
        }
    }

    private static void AddSlidingMoves(Board board, int from, Player player, List<int> dests, (int dr, int dc)[] directions)
    {
        int r = from / Size;
        int c = from % Size;

        foreach (var (dr, dc) in directions)
        {
            for (int i = 1; i < Size; i++)
            {
                int nr = r + dr * i;
                int nc = c + dc * i;
                if (!IsInside(nr, nc)) break;

                var target = board[nr * Size + nc];
                if (target == Player.None)
                {
                    dests.Add(nr * Size + nc);
                }
                else
                {
                    if (target != player) dests.Add(nr * Size + nc);
                    break;
                }
            }
        }
    }

    private static void AddKnightMoves(Board board, int from, Player player, List<int> dests)
    {
        int r = from / Size;
        int c = from % Size;
        int[] drs = [-2, -2, -1, -1, 1, 1, 2, 2];
        int[] dcs = [-1, 1, -2, 2, -2, 2, -1, 1];

        for (int i = 0; i < 8; i++)
        {
            int nr = r + drs[i];
            int nc = c + dcs[i];
            if (!IsInside(nr, nc)) continue;

            var target = board[nr * Size + nc];
            if (target != player) dests.Add(nr * Size + nc);
        }
    }

    private static void AddKingMoves(Board board, int from, Player player, List<int> dests)
    {
        int r = from / Size;
        int c = from % Size;

        for (int dr = -1; dr <= 1; dr++)
        {
            for (int dc = -1; dc <= 1; dc++)
            {
                if (dr == 0 && dc == 0) continue;

                int nr = r + dr;
                int nc = c + dc;
                if (!IsInside(nr, nc)) continue;

                var target = board[nr * Size + nc];
                if (target == player) continue;

                int destination = nr * Size + nc;
                if (WouldKingsBeAdjacent(board, destination, player)) continue;

                dests.Add(destination);
            }
        }
    }

    private static bool WouldKingsBeAdjacent(Board board, int destination, Player player)
    {
        int opponentKing = FindKingIndex(board, Opponent(player));
        if (opponentKing < 0) return false;

        int destRow = destination / Size;
        int destCol = destination % Size;
        int kingRow = opponentKing / Size;
        int kingCol = opponentKing % Size;

        return Math.Abs(destRow - kingRow) <= 1 && Math.Abs(destCol - kingCol) <= 1;
    }

    /// <summary>Whether <paramref name="player"/>'s king is attacked (for the check sound).</summary>
    public static bool IsInCheck(Board board, Player player)
    {
        if (board.Size != Size) return false;
        int king = FindKingIndex(board, player);
        return king >= 0 && IsSquareAttacked(board, king, Opponent(player));
    }

    private static bool IsSquareAttacked(Board board, int square, Player byPlayer)
    {
        int r = square / Size;
        int c = square % Size;
        // An attacking pawn sits one row behind the square: X pawns advance up the board (towards
        // row 0), so an X pawn attacking (r, c) stands on row r + 1; an O pawn on row r − 1.
        int pawnDir = byPlayer == Player.X ? 1 : -1;

        foreach (int dc in new[] { -1, 1 })
        {
            int pr = r + pawnDir;
            int pc = c + dc;
            if (!IsInside(pr, pc)) continue;
            if (board[pr * Size + pc] == byPlayer && board.GetPiece(pr * Size + pc) == PieceType.Pawn)
                return true;
        }

        int[] knightDrs = [-2, -2, -1, -1, 1, 1, 2, 2];
        int[] knightDcs = [-1, 1, -2, 2, -2, 2, -1, 1];
        for (int i = 0; i < 8; i++)
        {
            int nr = r + knightDrs[i];
            int nc = c + knightDcs[i];
            if (!IsInside(nr, nc)) continue;
            if (board[nr * Size + nc] == byPlayer && board.GetPiece(nr * Size + nc) == PieceType.Knight)
                return true;
        }

        foreach (var (dr, dc) in new[] { (0, 1), (0, -1), (1, 0), (-1, 0) })
        {
            if (SlidingAttackerPresent(board, r, c, dr, dc, byPlayer, PieceType.Rook, PieceType.Queen))
                return true;
        }

        foreach (var (dr, dc) in new[] { (1, 1), (1, -1), (-1, 1), (-1, -1) })
        {
            if (SlidingAttackerPresent(board, r, c, dr, dc, byPlayer, PieceType.Bishop, PieceType.Queen))
                return true;
        }

        for (int dr = -1; dr <= 1; dr++)
        {
            for (int dc = -1; dc <= 1; dc++)
            {
                if (dr == 0 && dc == 0) continue;
                int nr = r + dr;
                int nc = c + dc;
                if (!IsInside(nr, nc)) continue;
                if (board[nr * Size + nc] == byPlayer && board.GetPiece(nr * Size + nc) == PieceType.King)
                    return true;
            }
        }

        return false;
    }

    private static bool SlidingAttackerPresent(
        Board board, int r, int c, int dr, int dc, Player byPlayer, PieceType primary, PieceType secondary)
    {
        for (int i = 1; i < Size; i++)
        {
            int nr = r + dr * i;
            int nc = c + dc * i;
            if (!IsInside(nr, nc)) break;

            var occupant = board[nr * Size + nc];
            if (occupant == Player.None) continue;

            if (occupant == byPlayer)
            {
                var piece = board.GetPiece(nr * Size + nc);
                if (piece == primary || piece == secondary) return true;
            }

            break;
        }

        return false;
    }

    private static int FindKingIndex(Board board, Player player)
    {
        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == player && board.GetPiece(i) == PieceType.King)
                return i;
        }

        return -1;
    }

    private static Player Opponent(Player player) => player == Player.X ? Player.O : Player.X;
    private static bool IsInside(int r, int c) => r >= 0 && r < Size && c >= 0 && c < Size;

    // ── Notation ────────────────────────────────────────────────────

    /// <summary>Standard algebraic notation: "e4", "Nf3", "exd5", "Raxd1", "O-O", "e8=Q", "Qh5+", "Qf7#".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (from < 0) return null;
        to %= PromotionStride;
        var piece = before.GetPiece(from);
        int fromCol = from % Size, toCol = to % Size;
        string Sq(int i) => MoveNotation.Square(before, i);
        string text;

        if (piece == PieceType.King && Math.Abs(toCol - fromCol) == 2)
        {
            text = toCol > fromCol ? "O-O" : "O-O-O";
        }
        else
        {
            bool capture = before[to] == Opponent(mover);
            if (piece == PieceType.Pawn)
            {
                bool enPassant = fromCol != toCol && before[to] == Player.None;
                text = fromCol != toCol ? $"{Sq(from)[0]}x{Sq(to)}" : Sq(to);
                if (after.GetPiece(to) != PieceType.Pawn) text += "=" + Letter(after.GetPiece(to));
                if (enPassant) text += " e.p.";
            }
            else
            {
                // Disambiguate when another piece of the same kind could also reach the square.
                var rivals = Enumerable.Range(0, before.CellCount)
                    .Where(i => i != from && before[i] == mover && before.GetPiece(i) == piece
                                && GetValidDestinations(before, i, mover).Contains(to))
                    .ToList();
                string from_ = "";
                if (rivals.Count > 0)
                {
                    if (rivals.All(i => i % Size != fromCol)) from_ = Sq(from)[..1];
                    else if (rivals.All(i => i / Size != from / Size)) from_ = Sq(from)[1..];
                    else from_ = Sq(from);
                }
                text = $"{Letter(piece)}{from_}{(capture ? "x" : "")}{Sq(to)}";
            }
        }

        var them = Opponent(mover);
        int king = FindKingIndex(after, them);
        if (king >= 0 && IsSquareAttacked(after, king, mover))
            text += HasAnyLegalMove(after, them) ? "+" : "#";
        return text;
    }

    // ── Results that need the game so far ───────────────────────────

    /// <summary>Half-moves without a capture or pawn move before the game is drawn (the 50-move rule).</summary>
    public const int FiftyMoveLimit = 100;

    public (GameResult Result, string Reason)? CheckHistory(IReadOnlyList<Board> positions, Player toMove)
    {
        if (positions.Count == 0) return null;
        var board = positions[^1];
        if (board.Size != Size || FindKingIndex(board, Player.X) < 0 || FindKingIndex(board, Player.O) < 0) return null;

        if (!HasAnyLegalMove(board, toMove))
        {
            return IsSquareAttacked(board, FindKingIndex(board, toMove), Opponent(toMove))
                ? (toMove == Player.X ? GameResult.OWins : GameResult.XWins, "Checkmate")
                : (GameResult.Draw, "Stalemate");
        }
        if (IsInsufficientMaterial(board)) return (GameResult.Draw, "Insufficient material");

        // Moves since the last capture or pawn move: nothing before that can repeat.
        int quiet = 0;
        for (int i = positions.Count - 1; i > 0 && !IsIrreversible(positions[i - 1], positions[i]); i--) quiet++;
        if (quiet >= FiftyMoveLimit) return (GameResult.Draw, "50-move rule");

        // Same side to move every second position; only positions since the last irreversible move count.
        var key = PositionKey(board, toMove);
        int seen = 1;
        for (int i = positions.Count - 3; i >= positions.Count - 1 - quiet; i -= 2)
            if (PositionKey(positions[i], toMove) == key && ++seen == 3) return (GameResult.Draw, "Threefold repetition");

        return null;
    }

    private static bool IsIrreversible(Board before, Board after)
    {
        int Pieces(Board b) => b.Cells.Count(c => c != Player.None);
        if (Pieces(after) < Pieces(before)) return true; // a capture
        for (int i = 0; i < before.CellCount; i++)
            if ((before.GetPiece(i) == PieceType.Pawn) != (after.GetPiece(i) == PieceType.Pawn)) return true; // a pawn moved or promoted
        return false;
    }

    /// <summary>Neither side can ever mate: bare kings, a lone minor piece, or bishops all on one colour.</summary>
    public static bool IsInsufficientMaterial(Board board)
    {
        var others = Enumerable.Range(0, board.CellCount)
            .Where(i => board[i] != Player.None && board.GetPiece(i) != PieceType.King)
            .ToList();
        if (others.Count == 0) return true;
        if (others.Count == 1) return board.GetPiece(others[0]) is PieceType.Bishop or PieceType.Knight;
        return others.All(i => board.GetPiece(i) == PieceType.Bishop)
            && others.Select(i => (i / Size + i % Size) % 2).Distinct().Count() == 1;
    }

    /// <summary>Pieces plus castling rights and en passant chances: what makes two positions "the same".</summary>
    private static string PositionKey(Board board, Player toMove)
    {
        var key = new char[board.CellCount];
        for (int i = 0; i < board.CellCount; i++)
        {
            var piece = board.GetPiece(i);
            char c = board[i] == Player.None ? '.' : Letter(piece) is { Length: 1 } l ? l[0] : 'P';
            if (board[i] == Player.O) c = char.ToLowerInvariant(c);
            // Record rights even when the path is blocked, but ignore moved flags once the right is lost.
            int home = board[i] == Player.X ? 60 : 4;
            bool castle = piece == PieceType.Rook && (i == home - 4 || i == home + 3) && board.GetCount(i) == 0
                && board[home] == board[i] && board.GetPiece(home) == PieceType.King && board.GetCount(home) == 0;
            bool ep = piece == PieceType.Pawn && board[i] == Opponent(toMove) && board.GetCount(i) == JustDoubleStepped
                && CanTakeEnPassant(board, i, toMove);
            if (castle || ep) c = (char)(c + 128);
            key[i] = c;
        }
        return new string(key);
    }

    private static bool CanTakeEnPassant(Board board, int pawn, Player side)
    {
        int target = pawn + (side == Player.X ? -Size : Size);
        if ((uint)target >= board.CellCount || board[target] != Player.None) return false;
        foreach (int from in new[] { pawn - 1, pawn + 1 })
            if (from >= 0 && from < board.CellCount && from / Size == pawn / Size && board[from] == side
                && board.GetPiece(from) == PieceType.Pawn && IsLegalMove(board, from, target, side)) return true;
        return false;
    }

    private static string Letter(PieceType piece) => piece switch
    {
        PieceType.King => "K",
        PieceType.Queen => "Q",
        PieceType.Rook => "R",
        PieceType.Bishop => "B",
        PieceType.Knight => "N",
        _ => "",
    };
}
