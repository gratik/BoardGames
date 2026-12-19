using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Outbreak: the clone-and-jump game that began as Dave Crummack and Craig Galley's <em>Infection</em> (1988) and
/// reached arcades as <em>Ataxx</em> (1990), under a name of its own. Two colonies on a 7×7 dish: Green (X) starts
/// in the top-left and bottom-right corners and moves first, Purple (O) in the other two.
/// <list type="bullet">
/// <item><b>Grow:</b> move to an empty square next to one of your pieces (any of the eight ways) and a new piece
/// appears there; the old one stays.</item>
/// <item><b>Jump:</b> or move a piece two squares away (straight, diagonal or a knight's step further, anywhere on the
/// ring two out); it leaves its square empty.</item>
/// <item><b>Infect:</b> either way, every enemy piece next to the square you land on turns to your colour.</item>
/// <item>If you can't move, you pass. The game ends when the dish is full, when one colour is wiped out, or when
/// neither side can move; most pieces wins. So that games end, it also ends (the app's rule) after
/// <see cref="QuietLimit"/> moves in a row without anyone growing.</item>
/// </list>
/// Cells are an 8×8 grid: row 0 keeps <see cref="QuietCell"/>; the dish is rows 1–7 (rank 7 at the top), columns 0–6.
/// </summary>
public sealed class OutbreakRules : IGameRules, IAiMoveProvider, IMoveNotation, IPhaseDescriber
{
    public GameType Type => GameType.Outbreak;

    public const int Size = 8, Columns = 7, N = 7;
    public const int QuietCell = 0, QuietLimit = 50;

    private readonly Random _random;

    public OutbreakRules() : this(new Random()) { }

    public OutbreakRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    // ── The dish ────────────────────────────────────────────────────

    /// <summary>The cell for a square: file 0–6 (a–g), rank 1–7.</summary>
    public static int Cell(int file, int rank) => (N - rank + 1) * Size + file;

    public static int FileOf(int cell) => cell % Size;
    public static int RankOf(int cell) => N + 1 - cell / Size;

    public static bool IsSquare(int cell) => cell >= Size && cell < Size * Size && FileOf(cell) < Columns;

    /// <summary>The cell named, e.g. "c3".</summary>
    public static int Parse(string square) => Cell(char.ToLowerInvariant(square[0]) - 'a', square[1] - '0');

    public static string SquareName(int cell) => $"{(char)('a' + FileOf(cell))}{RankOf(cell)}";

    public static readonly IReadOnlyList<int> AllSquares = Enumerable.Range(0, Size * Size).Where(IsSquare).ToArray();

    /// <summary>How far apart two squares are, counting diagonal steps as one (1 grows, 2 jumps).</summary>
    public static int Distance(int a, int b) => Math.Max(Math.Abs(FileOf(a) - FileOf(b)), Math.Abs(RankOf(a) - RankOf(b)));

    private static readonly int[][] Ring1 = Rings(1), Ring2 = Rings(2);

    /// <summary>For each cell, the squares exactly <paramref name="d"/> away.</summary>
    private static int[][] Rings(int d)
    {
        var rings = new int[Size * Size][];
        for (int c = 0; c < rings.Length; c++)
            rings[c] = IsSquare(c) ? AllSquares.Where(s => Distance(c, s) == d).ToArray() : [];
        return rings;
    }

    private static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;

    // ── Rules ───────────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        board.MakeMove(Cell(0, 7), Player.X, PieceType.Mark);
        board.MakeMove(Cell(6, 1), Player.X, PieceType.Mark);
        board.MakeMove(Cell(6, 7), Player.O, PieceType.Mark);
        board.MakeMove(Cell(0, 1), Player.O, PieceType.Mark);
        board.SetCount(QuietCell, 0);
    }

    public static int Count(Board board, Player p) => AllSquares.Count(s => board[s] == p);

    public static bool CanMove(Board board, Player p) =>
        AllSquares.Any(s => board[s] == p && (Ring1[s].Any(t => board[t] == Player.None) || Ring2[s].Any(t => board[t] == Player.None)));

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        int x = Count(board, Player.X), o = Count(board, Player.O);
        if (x == 0) return o == 0 ? GameResult.Draw : GameResult.OWins;
        if (o == 0) return GameResult.XWins;
        bool over = x + o == AllSquares.Count
            || board.GetCount(QuietCell) >= QuietLimit
            || (!CanMove(board, Player.X) && !CanMove(board, Player.O));
        if (!over) return GameResult.InProgress;
        return x > o ? GameResult.XWins : o > x ? GameResult.OWins : GameResult.Draw;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        !IsValidBoard(board) || CheckResult(board, player) != GameResult.InProgress
            ? []
            : AllSquares.Where(s => board[s] == player && GetValidDestinations(board, s, player).Count > 0).ToArray();

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board) || !IsSquare(from) || board[from] != player) return [];
        return Ring1[from].Concat(Ring2[from]).Where(t => board[t] == Player.None).Order().ToArray();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) return;
        bool grow = Distance(from, to) == 1;
        if (!grow) board.MakeMove(from, Player.None, PieceType.None);
        board.MakeMove(to, player, PieceType.Mark);
        foreach (int n in Ring1[to])
            if (board[n] == Opponent(player)) board.MakeMove(n, player, PieceType.Mark);
        board.SetCount(QuietCell, grow ? 0 : board.GetCount(QuietCell) + 1);
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    /// <summary>Pieces ahead, from <paramref name="maximizer"/>'s side.</summary>
    public int HeuristicEvaluate(Board board, Player maximizer) => Count(board, maximizer) - Count(board, Opponent(maximizer));

    // ── Computer play ───────────────────────────────────────────────
    // The search runs on a plain array (0 empty, 1 X, 2 O; the 49 squares in order) for speed.

    private static readonly int[] Index = MakeIndex();
    private static readonly int[][] Near1 = AllSquares.Select(s => Ring1[s].Select(t => Index[t]).ToArray()).ToArray();
    private static readonly int[][] Near2 = AllSquares.Select(s => Ring2[s].Select(t => Index[t]).ToArray()).ToArray();

    private static int[] MakeIndex()
    {
        var index = Enumerable.Repeat(-1, Size * Size).ToArray();
        for (int k = 0; k < AllSquares.Count; k++) index[AllSquares[k]] = k;
        return index;
    }

    /// <summary>A move in the search: from (−1 for a grow, which needs no source), to, and the material it gains.</summary>
    private readonly record struct Plan(int From, int To, int Gain);

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board) || CheckResult(board, player) != GameResult.InProgress) return null;
        var dish = AllSquares.Select(s => (sbyte)(board[s] == Player.X ? 1 : board[s] == Player.O ? 2 : 0)).ToArray();
        sbyte me = (sbyte)(player == Player.X ? 1 : 2);
        var plans = Plans(dish, me);
        if (plans.Count == 0) return null;

        if (difficulty == Difficulty.Easy && _random.NextDouble() < 0.4) return Encode(dish, me, plans[_random.Next(plans.Count)]);
        int depth = difficulty switch { Difficulty.Hard => 4, Difficulty.Medium => 2, _ => 1 };

        var order = plans.OrderBy(_ => _random.Next()).OrderByDescending(p => p.Gain).ToList();
        Plan best = order[0];
        int bestScore = int.MinValue, alpha = int.MinValue + 1;
        foreach (var plan in order)
        {
            var next = Play(dish, me, plan);
            int score = -Search(next, (sbyte)(3 - me), depth - 1, int.MinValue + 1, -alpha, false);
            if (score > bestScore) { bestScore = score; best = plan; }
            alpha = Math.Max(alpha, score);
        }
        return Encode(dish, me, best);
    }

    /// <summary>A grow can come from any neighbour of the target: play it from the first one.</summary>
    private static int Encode(sbyte[] dish, sbyte me, Plan plan)
    {
        int from = plan.From >= 0 ? plan.From : Near1[plan.To].First(k => dish[k] == me);
        return (AllSquares[from] + 1) * 10000 + AllSquares[plan.To];
    }

    private static List<Plan> Plans(sbyte[] dish, sbyte me)
    {
        var plans = new List<Plan>();
        sbyte foe = (sbyte)(3 - me);
        for (int t = 0; t < dish.Length; t++)
        {
            if (dish[t] != 0) continue;
            int infected = 0;
            bool grow = false;
            foreach (int n in Near1[t]) { if (dish[n] == foe) infected++; else if (dish[n] == me) grow = true; }
            if (grow) plans.Add(new Plan(-1, t, 1 + 2 * infected));
            foreach (int f in Near2[t])
                if (dish[f] == me) plans.Add(new Plan(f, t, 2 * infected));
        }
        return plans;
    }

    private static sbyte[] Play(sbyte[] dish, sbyte me, Plan plan)
    {
        var next = (sbyte[])dish.Clone();
        if (plan.From >= 0) next[plan.From] = 0;
        next[plan.To] = me;
        foreach (int n in Near1[plan.To]) if (next[n] == 3 - me) next[n] = me;
        return next;
    }

    private static int Search(sbyte[] dish, sbyte toMove, int depth, int alpha, int beta, bool passed)
    {
        int mine = 0, theirs = 0, empty = 0;
        foreach (var c in dish) { if (c == toMove) mine++; else if (c == 0) empty++; else theirs++; }
        if (mine == 0) return -1000 - depth;
        if (theirs == 0) return 1000 + depth;
        if (empty == 0) return mine > theirs ? 1000 + depth : mine < theirs ? -1000 - depth : 0;
        if (depth <= 0) return mine - theirs;

        var plans = Plans(dish, toMove);
        if (plans.Count == 0)
        {
            // A pass; if the other side can't move either, the game is over.
            if (passed) return mine > theirs ? 1000 + depth : mine < theirs ? -1000 - depth : 0;
            return -Search(dish, (sbyte)(3 - toMove), depth - 1, -beta, -alpha, true);
        }
        if (depth > 1) plans.Sort((a, b) => b.Gain.CompareTo(a.Gain));
        int best = int.MinValue + 1;
        foreach (var plan in plans)
        {
            int score = -Search(Play(dish, toMove, plan), (sbyte)(3 - toMove), depth - 1, -beta, -alpha, false);
            if (score > best) best = score;
            if (best > alpha) alpha = best;
            if (alpha >= beta) break;
        }
        return best;
    }

    // ── Notation and prompts ────────────────────────────────────────

    /// <summary>The usual notation: a grow is the square grown into ("c3"), a jump both squares ("a1-c3").</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover) =>
        !IsSquare(from) || !IsSquare(to) ? null : Distance(from, to) == 1 ? SquareName(to) : $"{SquareName(from)}-{SquareName(to)}";

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || CheckResult(board, toMove) != GameResult.InProgress) return null;
        return "Grow into a square next to a piece, or jump a piece two squares. Enemies next to where you land turn your colour.";
    }
}
