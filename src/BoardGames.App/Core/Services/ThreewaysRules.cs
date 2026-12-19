using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Threeways: this app's game of rings, bridges and forks, in the family of Christian Freeling's Havannah (1979).
/// Amber (X, moves first) and Jade (O) take turns putting a stone on an empty point of a hexagon of hexagons,
/// <see cref="Base"/> to a side. Stones never move. The first to make one of three shapes with a connected group wins:
/// <list type="bullet">
/// <item><b>Ring:</b> a loop around at least one point, whatever is on it.</item>
/// <item><b>Bridge:</b> a group joining any two of the six corners.</item>
/// <item><b>Fork:</b> a group joining any three of the six sides (a corner isn't part of a side).</item>
/// </list>
/// The pie rule evens out the first move: after Amber's first stone, Jade may take it over instead
/// (<see cref="SwapMove"/>). A full board with no shape is a draw, which almost never happens.
/// <para>Points are a <see cref="Size"/>×<see cref="Size"/> grid of axial hex coordinates (column − 7, row − 7):
/// the points whose three coordinates are all within 7 of the middle.</para>
/// </summary>
public sealed class ThreewaysRules : IGameRules, IAiMoveProvider, IMoveNotation, IPhaseDescriber, IGameActions
{
    public GameType Type => GameType.Threeways;

    public const int Base = 8, Size = 2 * Base - 1, Mid = Base - 1;

    /// <summary>Jade's answer to Amber's first stone: take it over (the pie rule).</summary>
    public const int SwapMove = 9_999;

    /// <summary>The six directions, as (column, row) steps, in turn round the hexagon.</summary>
    private static readonly (int Dc, int Dg)[] Directions = [(1, 0), (1, -1), (0, -1), (-1, 0), (-1, 1), (0, 1)];

    private readonly Random _random;

    public ThreewaysRules() : this(new Random()) { }

    public ThreewaysRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    private static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;

    // ── The hexagon ─────────────────────────────────────────────────

    private static (int Q, int R) Axial(int cell) => (cell % Size - Mid, cell / Size - Mid);

    public static bool IsPoint(int cell)
    {
        if (cell < 0 || cell >= Size * Size) return false;
        var (q, r) = Axial(cell);
        return Math.Abs(q) <= Mid && Math.Abs(r) <= Mid && Math.Abs(q + r) <= Mid;
    }

    public static readonly IReadOnlyList<int> Points = Enumerable.Range(0, Size * Size).Where(IsPoint).ToArray();

    public static IEnumerable<int> Neighbours(int cell)
    {
        int g = cell / Size, c = cell % Size;
        foreach (var (dc, dg) in Directions)
        {
            int ng = g + dg, nc = c + dc;
            if (ng < 0 || ng >= Size || nc < 0 || nc >= Size) continue;
            int n = ng * Size + nc;
            if (IsPoint(n)) yield return n;
        }
    }

    private static readonly int[][] NeighbourTable = Enumerable.Range(0, Size * Size)
        .Select(c => IsPoint(c) ? Neighbours(c).ToArray() : []).ToArray();

    /// <summary>Which corner a point is (bit 0–5), or 0.</summary>
    public static int Corner(int cell)
    {
        var (q, r) = Axial(cell);
        int s = -q - r;
        (int, int, int)[] corners = [(Mid, -Mid, 0), (Mid, 0, -Mid), (0, Mid, -Mid), (-Mid, Mid, 0), (-Mid, 0, Mid), (0, -Mid, Mid)];
        for (int k = 0; k < 6; k++) if (corners[k] == (q, r, s)) return 1 << k;
        return 0;
    }

    /// <summary>Which side a point lies on (bit 0–5), or 0; corners are on no side.</summary>
    public static int Edge(int cell)
    {
        if (Corner(cell) != 0) return 0;
        var (q, r) = Axial(cell);
        int s = -q - r;
        if (q == Mid) return 1;
        if (s == -Mid) return 2;
        if (r == Mid) return 4;
        if (q == -Mid) return 8;
        if (s == Mid) return 16;
        if (r == -Mid) return 32;
        return 0;
    }

    private static int Bits(int mask) => System.Numerics.BitOperations.PopCount((uint)mask);

    /// <summary>A point's name: its row a (bottom) to o (top), and its place in the row from the left.</summary>
    public static string PointName(int cell)
    {
        int g = cell / Size, c = cell % Size;
        int first = Math.Max(0, Mid - g); // the leftmost column in this row
        return $"{(char)('a' + (Size - 1 - g))}{c - first + 1}";
    }

    public static int Parse(string name)
    {
        int g = Size - 1 - (char.ToLowerInvariant(name[0]) - 'a');
        int first = Math.Max(0, Mid - g);
        return g * Size + first + int.Parse(name[1..]) - 1;
    }

    private static int Stones(Board board) => Points.Count(p => board[p] != Player.None);

    private static bool CanSwap(Board board, Player player) =>
        player == Player.O && Stones(board) == 1 && Points.Any(p => board[p] == Player.X);

    // ── Moves ───────────────────────────────────────────────────────

    public void InitializeBoard(Board board) { }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        IsValidBoard(board) && player != Player.None && CheckResult(board) == GameResult.InProgress ? [-1] : [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (from != -1 || GetAvailableMoves(board, player).Count == 0) return [];
        var moves = Points.Where(p => board[p] == Player.None).ToList();
        if (CanSwap(board, player)) moves.Add(SwapMove);
        return moves;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!IsValidBoard(board) || from != -1) return;
        if (to == SwapMove)
        {
            if (!CanSwap(board, player)) return;
            board.MakeMove(Points.First(p => board[p] == Player.X), Player.O, PieceType.Mark);
            return;
        }
        if (!IsPoint(to) || board[to] != Player.None) return;
        board.MakeMove(to, player, PieceType.Mark);
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player) =>
        IsValidBoard(board) && CanSwap(board, player) ? [new GameAction("Take Amber's stone (pie rule)", -1, SwapMove)] : [];

    // ── Winning ─────────────────────────────────────────────────────

    public enum Shape { None, Ring, Bridge, Fork }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        if (Winning(board, Player.X).Shape != Shape.None) return GameResult.XWins;
        if (Winning(board, Player.O).Shape != Shape.None) return GameResult.OWins;
        return Points.Any(p => board[p] == Player.None) ? GameResult.InProgress : GameResult.Draw;
    }

    /// <summary>The shape <paramref name="p"/> has made, if any, and the stones of the group that made it.</summary>
    public static (Shape Shape, List<int> Group) Winning(Board board, Player p)
    {
        var seen = new HashSet<int>();
        foreach (int start in Points)
        {
            if (board[start] != p || !seen.Add(start)) continue;
            var group = new List<int> { start };
            int corners = 0, edges = 0;
            for (int k = 0; k < group.Count; k++)
            {
                corners |= Corner(group[k]);
                edges |= Edge(group[k]);
                foreach (int n in NeighbourTable[group[k]])
                    if (board[n] == p && seen.Add(n)) group.Add(n);
            }
            if (Bits(corners) >= 2) return (Shape.Bridge, group);
            if (Bits(edges) >= 3) return (Shape.Fork, group);
        }
        return RingGroup(board, p) is { } ring ? (Shape.Ring, ring) : (Shape.None, []);
    }

    /// <summary>
    /// A group of <paramref name="p"/>'s stones that closes a ring, or null. Spread out from every point on the rim
    /// through points that aren't <paramref name="p"/>'s; a point it can't reach is fenced in by a ring.
    /// </summary>
    private static List<int>? RingGroup(Board board, Player p)
    {
        var reached = new bool[Size * Size];
        var queue = new Queue<int>();
        foreach (int cell in Points)
        {
            if (board[cell] == p || NeighbourTable[cell].Length == 6) continue;
            reached[cell] = true;
            queue.Enqueue(cell);
        }
        while (queue.Count > 0)
            foreach (int n in NeighbourTable[queue.Dequeue()])
                if (!reached[n] && board[n] != p) { reached[n] = true; queue.Enqueue(n); }
        int inside = -1;
        foreach (int cell in Points) if (board[cell] != p && !reached[cell]) { inside = cell; break; }
        if (inside < 0) return null;
        // The ring: the group of stones next to the fenced-in point.
        int stone = NeighbourTable[inside].FirstOrDefault(n => board[n] == p, -1);
        if (stone < 0) return null;
        var group = new List<int> { stone };
        var seen = new HashSet<int> { stone };
        for (int k = 0; k < group.Count; k++)
            foreach (int n in NeighbourTable[group[k]])
                if (board[n] == p && seen.Add(n)) group.Add(n);
        return group;
    }

    public int[]? GetWinningLine(Board board)
    {
        if (!IsValidBoard(board)) return null;
        foreach (var p in new[] { Player.X, Player.O })
            if (Winning(board, p) is { Shape: not Shape.None } win) return win.Group.ToArray();
        return null;
    }

    public int GetPointers(int index) => 0;

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        var result = CheckResult(board);
        if (result == GameResult.InProgress || result == GameResult.Draw) return 0;
        return (result == GameResult.XWins) == (maximizer == Player.X) ? 10_000 : -10_000;
    }

    // ── Computer play ───────────────────────────────────────────────
    // Random play-outs: fill the empty points in a random order, stone by stone, and see who makes a bridge or fork
    // first; then favour the points the winner tended to hold ("all moves as first"). Rings are left out of the
    // play-outs (random play hardly ever closes one) but are always checked for a win or a block in one move.

    /// <summary>How far a point is from the rim: 0 on it.</summary>
    private static int FromRim(int cell)
    {
        var (q, r) = Axial(cell);
        return Mid - Math.Max(Math.Abs(q), Math.Max(Math.Abs(r), Math.Abs(q + r)));
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (GetAvailableMoves(board, player).Count == 0) return null;
        var empties = Points.Where(p => board[p] == Player.None).ToList();
        var them = Opponent(player);

        if (CanSwap(board, player))
        {
            int first = Points.First(p => board[p] == Player.X);
            if (difficulty != Difficulty.Easy && FromRim(first) >= 2) return SwapMove;
        }
        if (empties.Count == Points.Count)
        {
            var modest = Points.Where(p => FromRim(p) == 1).ToList();
            return difficulty == Difficulty.Easy ? empties[_random.Next(empties.Count)] : modest[_random.Next(modest.Count)];
        }

        foreach (int e in empties) if (WinsWith(board, e, player)) return e;
        if (difficulty != Difficulty.Easy)
            foreach (int e in empties) if (WinsWith(board, e, them)) return e;

        int fills = difficulty switch { Difficulty.Hard => 6_000, Difficulty.Medium => 1_500, _ => 200 };
        var rates = PlayOuts(board, player, empties, fills);
        var ranked = empties.OrderByDescending(e => rates[e] + _random.NextDouble() * 1e-6).ToList();
        if (difficulty != Difficulty.Hard || ranked.Count < 3) return ranked[0];

        // Hard: play the best few for real, and judge each by the opponent's best answer.
        int best = ranked[0];
        double bestRate = -1;
        foreach (int candidate in ranked.Take(6))
        {
            var after = board.Clone();
            after.MakeMove(candidate, player, PieceType.Mark);
            var rest = empties.Where(e => e != candidate).ToList();
            if (rest.Any(e => WinsWith(after, e, them))) continue; // it leaves a win in one
            var replyRates = PlayOuts(after, them, rest, 1_500);
            double rate = 1 - rest.Max(e => replyRates[e]);
            if (rate > bestRate) { bestRate = rate; best = candidate; }
        }
        return best;
    }

    private static bool WinsWith(Board board, int cell, Player p)
    {
        var next = board.Clone();
        next.MakeMove(cell, p, PieceType.Mark);
        return Winning(next, p).Shape != Shape.None;
    }

    /// <summary>For each empty point, how often <paramref name="me"/> won the random fills in which they held it.</summary>
    private double[] PlayOuts(Board board, Player me, List<int> empties, int fills)
    {
        int n = Size * Size;
        var them = Opponent(me);
        var won = new int[n];
        var held = new int[n];
        var order = empties.ToArray();
        var parent = new int[n];
        var corners = new int[n];
        var edges = new int[n];
        var owner = new Player[n];
        for (int f = 0; f < fills; f++)
        {
            for (int k = order.Length - 1; k > 0; k--) { int j = _random.Next(k + 1); (order[k], order[j]) = (order[j], order[k]); }
            // Start from the position as it stands.
            foreach (int p in Points)
            {
                parent[p] = p; corners[p] = Corner(p); edges[p] = Edge(p); owner[p] = board[p];
            }
            foreach (int p in Points)
                if (owner[p] != Player.None)
                    foreach (int q in NeighbourTable[p]) if (owner[q] == owner[p]) Union(p, q);

            Player winner = Player.None;
            int k2 = 0;
            for (; k2 < order.Length && winner == Player.None; k2++)
            {
                int cell = order[k2];
                var mover = k2 % 2 == 0 ? me : them;
                owner[cell] = mover;
                foreach (int q in NeighbourTable[cell]) if (owner[q] == mover) Union(cell, q);
                int root = Find(cell);
                if (Bits(corners[root]) >= 2 || Bits(edges[root]) >= 3) winner = mover;
            }
            if (winner == Player.None) continue; // a drawn fill tells us nothing
            for (int k = 0; k < k2; k += 2)
            {
                held[order[k]]++;
                if (winner == me) won[order[k]]++;
            }
        }
        var rates = new double[n];
        foreach (int e in empties) rates[e] = held[e] == 0 ? 0 : (double)won[e] / held[e];
        return rates;

        int Find(int x)
        {
            while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; }
            return x;
        }

        void Union(int a, int b)
        {
            int ra = Find(a), rb = Find(b);
            if (ra == rb) return;
            parent[ra] = rb;
            corners[rb] |= corners[ra];
            edges[rb] |= edges[ra];
        }
    }

    // ── Notation and prompts ────────────────────────────────────────

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (to == SwapMove) return "Swap (pie rule)";
        if (!IsPoint(to)) return null;
        var shape = Winning(after, mover).Shape;
        return shape == Shape.None ? PointName(to) : $"{PointName(to)}, {shape.ToString().ToLowerInvariant()}";
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || CheckResult(board) != GameResult.InProgress) return null;
        return CanSwap(board, toMove)
            ? "Play a stone, or take Amber's first stone as your own (the pie rule)."
            : "Place a stone. Win with a ring, a bridge between two corners, or a fork joining three sides.";
    }
}
