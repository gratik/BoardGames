using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Dots and Boxes with 5×5 boxes, on an 11×11 grid of cells:
/// <list type="bullet">
///   <item>(even, even) — dots (cell 0 doubles as the "extra turn" marker)</item>
///   <item>(even, odd) — horizontal lines; (odd, even) — vertical lines</item>
///   <item>(odd, odd) — boxes, owned by whoever drew their fourth side</item>
/// </list>
/// Completing one or two boxes with a line earns another turn. Most boxes wins.
/// </summary>
public sealed class DotsAndBoxesRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.DotsAndBoxes;

    public const int Boxes = 5;
    public const int BoardDimension = Boxes * 2 + 1; // 11
    private const int ExtraTurnCell = 0;

    private readonly Random _random;

    public DotsAndBoxesRules() : this(new Random()) { }

    public DotsAndBoxesRules(Random random) => _random = random;

    private static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;
    private static bool IsValidBoard(Board board) => board.Size == BoardDimension && board.Depth == 1;

    public static bool IsLine(int cell) => ((cell / BoardDimension) + (cell % BoardDimension)) % 2 == 1;
    public static bool IsBox(int cell) => (cell / BoardDimension) % 2 == 1 && (cell % BoardDimension) % 2 == 1;

    public static IEnumerable<int> AllLines() => Enumerable.Range(0, BoardDimension * BoardDimension).Where(IsLine);
    public static IEnumerable<int> AllBoxes() => Enumerable.Range(0, BoardDimension * BoardDimension).Where(IsBox);

    /// <summary>The four line cells around a box.</summary>
    public static int[] SidesOf(int box) => [box - BoardDimension, box + BoardDimension, box - 1, box + 1];

    /// <summary>The one or two boxes a line borders.</summary>
    public static IEnumerable<int> BoxesBeside(int line)
    {
        int r = line / BoardDimension, c = line % BoardDimension;
        if (r % 2 == 0) // horizontal line: boxes above and below
        {
            if (r > 0) yield return line - BoardDimension;
            if (r < BoardDimension - 1) yield return line + BoardDimension;
        }
        else // vertical line: boxes left and right
        {
            if (c > 0) yield return line - 1;
            if (c < BoardDimension - 1) yield return line + 1;
        }
    }

    private static int SidesDrawn(Board board, int box) => SidesOf(box).Count(s => board[s] != Player.None);
    public static int Score(Board board, Player p) => AllBoxes().Count(b => board[b] == p);

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board) { }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || AllBoxes().Any(b => board[b] == Player.None)) return GameResult.InProgress;
        int x = Score(board, Player.X), o = Score(board, Player.O);
        return x > o ? GameResult.XWins : o > x ? GameResult.OWins : GameResult.Draw;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        GetValidDestinations(board, -1, player).Count > 0 ? [-1] : [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (from != -1 || !IsValidBoard(board) || player == Player.None) return [];
        var extra = board[ExtraTurnCell];
        if (extra != Player.None && extra != player) return [];
        return AllLines().Where(l => board[l] == Player.None).ToList();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (from != -1 || !IsLine(to) || board[to] != Player.None)
            throw new ArgumentException("Draw a line between two neighbouring dots.");
        board.UndoMove(ExtraTurnCell);
        board.MakeMove(to, player, PieceType.Mark);

        bool claimed = false;
        foreach (var box in BoxesBeside(to))
        {
            if (board[box] == Player.None && SidesDrawn(board, box) == 4)
            {
                board.MakeMove(box, player, PieceType.Pawn);
                claimed = true;
            }
        }
        if (claimed && CheckResult(board) == GameResult.InProgress)
            board.MakeMove(ExtraTurnCell, player, PieceType.Hit);
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer play ───────────────────────────────────────────────

    /// <summary>Boxes this line would complete right now.</summary>
    private static int Completes(Board board, int line) =>
        BoxesBeside(line).Count(b => board[b] == Player.None && SidesDrawn(board, b) == 3);

    /// <summary>Lines that don't hand the opponent a box (no box gets its third side).</summary>
    private static bool IsSafe(Board board, int line) =>
        BoxesBeside(line).All(b => board[b] != Player.None || SidesDrawn(board, b) < 2);

    /// <summary>How many boxes the opponent could take in a row after we draw <paramref name="line"/>.</summary>
    private static int GiveAway(Board board, int line, Player me)
    {
        var sim = board.Clone();
        sim.MakeMove(line, me, PieceType.Mark);
        int taken = 0;
        while (true)
        {
            int grab = AllLines().FirstOrDefault(l => sim[l] == Player.None && Completes(sim, l) > 0, -1);
            if (grab < 0) return taken;
            taken += Completes(sim, grab);
            sim.MakeMove(grab, Opponent(me), PieceType.Mark);
            foreach (var b in BoxesBeside(grab))
                if (sim[b] == Player.None && SidesDrawn(sim, b) == 4) sim.MakeMove(b, Opponent(me), PieceType.Pawn);
        }
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var lines = GetValidDestinations(board, -1, player);
        if (lines.Count == 0) return null;
        int Pick(IReadOnlyList<int> pool) => pool[_random.Next(pool.Count)];

        var grabs = lines.Where(l => Completes(board, l) > 0).ToList();
        if (difficulty == Difficulty.Easy)
            return grabs.Count > 0 && _random.Next(2) == 0 ? Pick(grabs) : Pick(lines);

        if (grabs.Count > 0) return grabs.OrderByDescending(l => Completes(board, l)).First();

        var safe = lines.Where(l => IsSafe(board, l)).ToList();
        if (safe.Count > 0) return Pick(safe);
        if (difficulty == Difficulty.Medium) return Pick(lines);

        // Hard: every line gives something away now, so give away as little as possible.
        int least = int.MaxValue;
        var best = new List<int>();
        foreach (var l in lines)
        {
            int g = GiveAway(board, l, player);
            if (g < least) { least = g; best.Clear(); }
            if (g == least) best.Add(l);
        }
        return Pick(best);
    }

    public int HeuristicEvaluate(Board board, Player maximizer) =>
        Score(board, maximizer) - Score(board, Opponent(maximizer));

    public string? DescribePhase(Board board, Player toMove) =>
        IsValidBoard(board) && board[ExtraTurnCell] == toMove && toMove != Player.None
            ? "You completed a box, so draw another line!"
            : null;

    // ── Notation ────────────────────────────────────────────────────

    /// <summary>A line between two dots (dots a1–f6, rows from the bottom), plus any boxes it closed: "a1–b1 (+1 box)".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (from != -1 || !IsLine(to)) return null;
        int r = to / BoardDimension, c = to % BoardDimension;
        string Dot(int row, int col) => $"{(char)('a' + col / 2)}{Boxes + 1 - row / 2}";
        var line = r % 2 == 0 ? $"{Dot(r, c - 1)}–{Dot(r, c + 1)}" : $"{Dot(r + 1, c)}–{Dot(r - 1, c)}";
        int boxes = BoxesBeside(to).Count(b => before[b] == Player.None && after[b] != Player.None);
        return boxes > 0 ? $"{line} (+{boxes} box{(boxes > 1 ? "es" : "")})" : line;
    }
}
