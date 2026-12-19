using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Focus, Sid Sackson's 1963 stacking game, for two. The board is 8×8 with three squares cut from each
/// corner (52 squares); the middle 6×6 starts full, the two colours laid in alternating pairs, 18 each.
/// <list type="bullet">
/// <item>A stack belongs to whoever's piece is on top. Move the top <i>n</i> pieces of one of your stacks
/// exactly <i>n</i> squares in a straight line, up, down, left or right, jumping anything in between:
/// one piece one square, two pieces two, and so on, up to the whole stack. Landing on a stack puts yours on top.</item>
/// <item>A stack is never taller than five. Pieces over five come off the bottom: your own go to your
/// reserve, your opponent's are captured.</item>
/// <item>Instead of moving, you may put one reserve piece on any square, empty or not.</item>
/// <item>You lose when you can't move: you control no stack and have no reserve. After
/// <see cref="DrawAfter"/> moves with no piece leaving the board the game is drawn (the app's rule).</item>
/// </list>
/// Each stack lives in its square's count (<see cref="Code"/>: a leading 1 bit, then a bit a piece from
/// the bottom, 1 for X), and the square's owner is the top piece's colour. The cut-off corners keep the
/// rest: <see cref="ReserveCell"/> and <see cref="CapturedCell"/> for each side (counts), and
/// <see cref="QuietCell"/> the moves since a piece last left the board.
/// </summary>
public sealed class FocusRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.Focus;

    public const int Size = 8, MaxHeight = 5, DrawAfter = 80, QuietCell = 0;

    private readonly Random _random;

    public FocusRules() : this(new Random()) { }
    public FocusRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    /// <summary>The 52 squares played on: the 8×8 less three in each corner.</summary>
    public static bool IsSquare(int cell)
    {
        if (cell < 0 || cell >= Size * Size) return false;
        int r = cell / Size, c = cell % Size;
        bool edgeR = r is 0 or 7, edgeC = c is 0 or 7;
        return !(edgeR && c is 0 or 1 or 6 or 7) && !(edgeC && r is 1 or 6);
    }

    public static readonly int[] Squares = Enumerable.Range(0, Size * Size).Where(IsSquare).ToArray();

    /// <summary>X's reserve sits in the bottom-left corner, O's top-right; each side's captures beside it.</summary>
    public static int ReserveCell(Player p) => p == Player.X ? 56 : 7;
    public static int CapturedCell(Player p) => p == Player.X ? 57 : 6;

    private static Player Other(Player p) => p == Player.X ? Player.O : Player.X;

    // ── Stacks as codes ─────────────────────────────────────────────

    public static int Height(int code) => code <= 0 ? 0 : 31 - System.Numerics.BitOperations.LeadingZeroCount((uint)code);
    public static int Code(int height, int bits) => (1 << height) | (bits & ((1 << height) - 1));
    public static int Bits(int code) => code & ((1 << Height(code)) - 1);
    public static Player Top(int code) => Height(code) == 0 ? Player.None : ((code >> (Height(code) - 1)) & 1) == 1 ? Player.X : Player.O;

    /// <summary>A stack's pieces from the bottom, as X and O.</summary>
    public static Player[] Pieces(int code)
    {
        int h = Height(code);
        var list = new Player[h];
        for (int k = 0; k < h; k++) list[k] = ((code >> k) & 1) == 1 ? Player.X : Player.O;
        return list;
    }

    /// <summary>The position, compact, for the rules and the search.</summary>
    private sealed class Pos
    {
        public readonly int[] S = new int[Size * Size];
        public int RX, RO, CX, CO, Quiet;

        public Pos Copy()
        {
            var p = new Pos { RX = RX, RO = RO, CX = CX, CO = CO, Quiet = Quiet };
            Array.Copy(S, p.S, S.Length);
            return p;
        }

        public int Reserve(Player pl) => pl == Player.X ? RX : RO;
        public int Captured(Player pl) => pl == Player.X ? CX : CO;
    }

    private static Pos Read(Board board)
    {
        var p = new Pos
        {
            RX = board.GetCount(ReserveCell(Player.X)), RO = board.GetCount(ReserveCell(Player.O)),
            CX = board.GetCount(CapturedCell(Player.X)), CO = board.GetCount(CapturedCell(Player.O)),
            Quiet = board.GetCount(QuietCell),
        };
        foreach (int s in Squares) p.S[s] = board[s] == Player.None ? 0 : board.GetCount(s);
        return p;
    }

    private static void Write(Board board, Pos p)
    {
        foreach (int s in Squares)
        {
            if (p.S[s] == (board[s] == Player.None ? 0 : board.GetCount(s))) continue;
            board.UndoMove(s);
            if (p.S[s] == 0) continue;
            board.MakeMove(s, Top(p.S[s]), PieceType.Pawn);
            board.SetCount(s, p.S[s]);
        }
        void Pile(int cell, Player shown, int n)
        {
            board.UndoMove(cell);
            if (n <= 0) return;
            board.MakeMove(cell, shown, PieceType.Pawn);
            board.SetCount(cell, n);
        }
        Pile(ReserveCell(Player.X), Player.X, p.RX);
        Pile(ReserveCell(Player.O), Player.O, p.RO);
        Pile(CapturedCell(Player.X), Player.O, p.CX);
        Pile(CapturedCell(Player.O), Player.X, p.CO);
        board.SetCount(QuietCell, p.Quiet);
    }

    public static int StackAt(Board board, int cell) => IsSquare(cell) && board[cell] != Player.None ? board.GetCount(cell) : 0;

    // ── Setting up ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        var p = new Pos();
        for (int r = 1; r <= 6; r++)
            for (int c = 1; c <= 6; c++)
            {
                // Pairs alternate along a row, and each row starts with the other colour: X X O O X X / O O X X O O.
                bool x = ((c - 1) / 2 + r) % 2 == 1;
                p.S[r * Size + c] = Code(1, x ? 1 : 0);
            }
        Write(board, p);
    }

    // ── Moves ───────────────────────────────────────────────────────

    private static readonly (int dr, int dc)[] Dirs = [(-1, 0), (1, 0), (0, -1), (0, 1)];

    private static void Destinations(Pos p, int from, List<int> into)
    {
        int h = Height(p.S[from]), r = from / Size, c = from % Size;
        foreach (var (dr, dc) in Dirs)
            for (int d = 1; d <= h; d++)
            {
                int rr = r + dr * d, cc = c + dc * d;
                if (rr < 0 || rr >= Size || cc < 0 || cc >= Size) break;
                if (IsSquare(rr * Size + cc)) into.Add(rr * Size + cc);
            }
    }

    private static List<(int From, int To)> Moves(Pos p, Player pl)
    {
        var moves = new List<(int, int)>();
        var dests = new List<int>();
        foreach (int s in Squares)
        {
            if (Top(p.S[s]) != pl) continue;
            dests.Clear();
            Destinations(p, s, dests);
            foreach (int t in dests) moves.Add((s, t));
        }
        if (p.Reserve(pl) > 0)
            foreach (int s in Squares) moves.Add((ReserveCell(pl), s));
        return moves;
    }

    private static bool CanMove(Pos p, Player pl) => p.Reserve(pl) > 0 || Squares.Any(s => Top(p.S[s]) == pl);

    /// <summary>The position after a move (from a stack, or from the reserve), without checking it.</summary>
    private static Pos Apply(Pos before, int from, int to, Player pl)
    {
        var p = before.Copy();
        int moving, n;
        if (from == ReserveCell(pl))
        {
            if (pl == Player.X) p.RX--; else p.RO--;
            moving = pl == Player.X ? 1 : 0; n = 1;
        }
        else
        {
            int code = p.S[from], h = Height(code);
            n = Math.Abs(to / Size - from / Size) + Math.Abs(to % Size - from % Size);
            int bits = Bits(code);
            moving = bits >> (h - n);
            p.S[from] = h - n == 0 ? 0 : Code(h - n, bits);
        }
        int dest = p.S[to], dh = Height(dest);
        int all = Bits(dest) | (moving << dh), height = dh + n;
        bool removed = false;
        while (height > MaxHeight)
        {
            bool x = (all & 1) == 1;
            if ((x ? Player.X : Player.O) == pl) { if (pl == Player.X) p.RX++; else p.RO++; }
            else { if (pl == Player.X) p.CX++; else p.CO++; }
            all >>= 1; height--; removed = true;
        }
        p.S[to] = Code(height, all);
        p.Quiet = removed ? 0 : p.Quiet + 1;
        return p;
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        var p = Read(board);
        // Nobody regains a stack once they've none and no reserve, so whoever is in that state has lost.
        if (!CanMove(p, Player.X)) return Player.O.WinFor();
        if (!CanMove(p, Player.O)) return Player.X.WinFor();
        return p.Quiet >= DrawAfter ? GameResult.Draw : GameResult.InProgress;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || player is not (Player.X or Player.O) || CheckResult(board) != GameResult.InProgress) return [];
        var p = Read(board);
        var froms = Squares.Where(s => Top(p.S[s]) == player).ToList();
        if (p.Reserve(player) > 0) froms.Add(ReserveCell(player));
        return froms;
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!GetAvailableMoves(board, player).Contains(from)) return [];
        var p = Read(board);
        if (from == ReserveCell(player)) return Squares;
        var list = new List<int>();
        Destinations(p, from, list);
        return list;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("Move the top pieces of one of your stacks as many squares as pieces you take.");
        Write(board, Apply(Read(board), from, to, player));
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── The computer ────────────────────────────────────────────────

    public int HeuristicEvaluate(Board board, Player maximizer) => IsValidBoard(board) ? Evaluate(Read(board), maximizer) : 0;

    /// <summary>
    /// Pieces out of play count most (captures, and reserve, which is a free move anywhere); then the
    /// stacks you hold, the taller the better, and your pieces buried in them, which a later move can free.
    /// </summary>
    private static int Evaluate(Pos p, Player me)
    {
        var them = Other(me);
        if (!CanMove(p, me)) return -100_000;
        if (!CanMove(p, them)) return 100_000;
        int score = 30 * (p.Captured(me) - p.Captured(them)) + 22 * (p.Reserve(me) - p.Reserve(them));
        foreach (int s in Squares)
        {
            int code = p.S[s];
            if (code == 0) continue;
            int h = Height(code), mine = 0;
            for (int k = 0; k < h; k++) if ((((code >> k) & 1) == 1 ? Player.X : Player.O) == me) mine++;
            int held = 6 + 4 * h;
            score += Top(code) == me ? held + 2 * mine : -held - 2 * (h - mine);
        }
        return score;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (GetAvailableMoves(board, player).Count == 0) return null;
        var root = Read(board);
        var moves = Moves(root, player);
        if (difficulty == Difficulty.Easy && _random.NextDouble() < 0.4)
        {
            var (f, t) = moves[_random.Next(moves.Count)];
            return (f + 1) * 10000 + t;
        }
        int depth = difficulty switch { Difficulty.Hard => 3, Difficulty.Medium => 2, _ => 1 };
        // Shuffle first so equal moves vary; then search the promising ones first.
        var ordered = moves.OrderBy(_ => _random.Next()).Select(m => (m, after: Apply(root, m.From, m.To, player)))
            .OrderByDescending(x => Evaluate(x.after, player)).ToList();
        (int From, int To) best = ordered[0].m;
        int alpha = -1_000_000;
        foreach (var (m, after) in ordered)
        {
            int score = -Search(after, Other(player), depth - 1, -1_000_000, -alpha);
            if (score > alpha) { alpha = score; best = m; }
        }
        return (best.From + 1) * 10000 + best.To;
    }

    private static int Search(Pos p, Player toMove, int depth, int alpha, int beta)
    {
        if (!CanMove(p, toMove)) return -100_000 - depth;
        if (!CanMove(p, Other(toMove))) return 100_000 + depth;
        if (p.Quiet >= DrawAfter) return 0;
        if (depth <= 0) return Evaluate(p, toMove);
        var moves = Moves(p, toMove);
        var children = moves.Select(m => Apply(p, m.From, m.To, toMove)).ToList();
        if (depth > 1) children = children.OrderByDescending(c => Evaluate(c, toMove)).ToList();
        int best = -1_000_000;
        foreach (var child in children)
        {
            int score = -Search(child, Other(toMove), depth - 1, -beta, -alpha);
            if (score > best) best = score;
            if (best > alpha) alpha = best;
            if (alpha >= beta) break;
        }
        return best;
    }

    // ── Prompts and notation ────────────────────────────────────────

    public static string SquareName(int cell) => $"{(char)('a' + cell % Size)}{Size - cell / Size}";

    public string? DescribePhase(Board board, Player toMove)
    {
        if (GetAvailableMoves(board, toMove).Count == 0) return null;
        int reserve = board.GetCount(ReserveCell(toMove));
        string spare = reserve == 0 ? "" : $" or click your reserve ({reserve}) to drop a piece anywhere";
        return $"Move the top pieces of a stack you lead, one square for each piece you take{spare}. Over five high, the bottom pieces come off.";
    }

    /// <summary>"c3 to c5 (2 pieces), capturing 1" or "Reserve piece onto d4".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        var b = Read(before); var a = Read(after);
        int caught = a.Captured(mover) - b.Captured(mover), kept = a.Reserve(mover) - b.Reserve(mover);
        string text;
        if (from == ReserveCell(mover)) { text = $"Reserve piece onto {SquareName(to)}"; kept += 1; }
        else
        {
            int n = Math.Abs(to / Size - from / Size) + Math.Abs(to % Size - from % Size);
            text = $"{SquareName(from)} to {SquareName(to)}" + (n > 1 ? $" ({n} pieces)" : "");
        }
        if (caught > 0) text += $", capturing {caught}";
        if (kept > 0) text += $", {kept} to reserve";
        return text;
    }
}
