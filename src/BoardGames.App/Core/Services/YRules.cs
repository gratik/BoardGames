using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Y, the connection game first described by John Milnor in the early 1950s, and found again by Craige Schensted and
/// Charles Titus in 1953. Black (X) and White (O) take turns putting a stone on an empty point of a triangle of hexagons,
/// <see cref="Side"/> to a side. The first to join all three sides with one connected group wins; a corner point
/// counts for both its sides. A full board always has exactly one winner, so there are no draws.
/// <para>The computer plays by random play-outs: it fills the board at random many times and favours the points the
/// winner tended to hold. (Counting stones still needed, as Hex's computer does, can't see the centre's strength here:
/// on a triangle the distances from any point to the three sides always add up to the same total.)</para>
/// <para>The pie rule evens out the first move: after Black's first stone, White may take it over instead of playing
/// (<see cref="SwapMove"/>); Black then moves again.</para>
/// Points are a <see cref="Side"/>×<see cref="Side"/> grid: row r (0 at the apex) holds columns 0..r. Each point
/// touches the ones beside it in its row, two in the row above and two in the row below.
/// </summary>
public sealed class YRules : IGameRules, IAiMoveProvider, IMoveNotation, IPhaseDescriber, IGameActions
{
    public GameType Type => GameType.Y;

    public const int Side = 13;

    /// <summary>White's answer to Black's first stone: take it over (the pie rule).</summary>
    public const int SwapMove = 9_999;

    private static readonly (int Dr, int Dc)[] Directions = [(-1, -1), (-1, 0), (0, -1), (0, 1), (1, 0), (1, 1)];

    private readonly Random _random;

    public YRules() : this(new Random()) { }

    public YRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Side && board.Depth == 1;

    private static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;

    // ── The triangle ────────────────────────────────────────────────

    public static bool IsPoint(int cell) => cell >= 0 && cell < Side * Side && cell % Side <= cell / Side;

    public static readonly IReadOnlyList<int> Points = Enumerable.Range(0, Side * Side).Where(IsPoint).ToArray();

    public static IEnumerable<int> Neighbours(int cell)
    {
        int r = cell / Side, c = cell % Side;
        foreach (var (dr, dc) in Directions)
        {
            int nr = r + dr, nc = c + dc;
            if (nr >= 0 && nr < Side && nc >= 0 && nc <= nr) yield return nr * Side + nc;
        }
    }

    /// <summary>The sides a point lies on, as bits: 1 left, 2 right, 4 bottom.</summary>
    public static int Sides(int cell)
    {
        int r = cell / Side, c = cell % Side, bits = 0;
        if (c == 0) bits |= 1;
        if (c == r) bits |= 2;
        if (r == Side - 1) bits |= 4;
        return bits;
    }

    /// <summary>A point's name: its diagonal a–m from the left side, then its row 1–13 counting up from the bottom.</summary>
    public static string PointName(int cell) => $"{(char)('a' + cell % Side)}{Side - cell / Side}";

    public static int Parse(string name) => (Side - int.Parse(name[1..])) * Side + (char.ToLowerInvariant(name[0]) - 'a');

    private static int Stones(Board board) => Points.Count(p => board[p] != Player.None);

    private static bool CanSwap(Board board, Player player) =>
        player == Player.O && Stones(board) == 1 && Points.Any(p => board[p] == Player.X);

    // ── Moves ───────────────────────────────────────────────────────

    public void InitializeBoard(Board board) { }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        IsValidBoard(board) && player != Player.None && CheckResult(board) == GameResult.InProgress && Points.Any(p => board[p] == Player.None)
            ? [-1] : [];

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
            int first = Points.First(p => board[p] == Player.X);
            board.MakeMove(first, Player.O, PieceType.Mark);
            return;
        }
        if (!IsPoint(to) || board[to] != Player.None) return;
        board.MakeMove(to, player, PieceType.Mark);
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player) =>
        IsValidBoard(board) && CanSwap(board, player) ? [new GameAction("Take Black's stone (pie rule)", -1, SwapMove)] : [];

    // ── Winning ─────────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        if (WinningGroup(board, Player.X) is not null) return GameResult.XWins;
        if (WinningGroup(board, Player.O) is not null) return GameResult.OWins;
        return GameResult.InProgress;
    }

    /// <summary>A group of <paramref name="p"/>'s stones touching all three sides, or null.</summary>
    public static List<int>? WinningGroup(Board board, Player p)
    {
        var seen = new HashSet<int>();
        foreach (int start in Points)
        {
            if (board[start] != p || !seen.Add(start)) continue;
            var group = new List<int> { start };
            int sides = 0;
            for (int k = 0; k < group.Count; k++)
            {
                sides |= Sides(group[k]);
                foreach (int n in Neighbours(group[k]))
                    if (board[n] == p && seen.Add(n)) group.Add(n);
            }
            if (sides == 7) return group;
        }
        return null;
    }

    public int[]? GetWinningLine(Board board) =>
        IsValidBoard(board) ? (WinningGroup(board, Player.X) ?? WinningGroup(board, Player.O))?.ToArray() : null;

    public int GetPointers(int index) => 0;

    // ── Computer play ───────────────────────────────────────────────

    /// <summary>
    /// Stones still needed to join all three sides: for each point, the cheapest path to each side (own stones free,
    /// empty points cost one, enemy stones walls), added up with the point itself counted once. 0 = joined.
    /// </summary>
    public static int Distance(Board board, Player p)
    {
        var them = Opponent(p);
        var toSide = new int[3][];
        for (int s = 0; s < 3; s++) toSide[s] = SideDistances(board, p, 1 << s);
        int best = int.MaxValue;
        foreach (int cell in Points)
        {
            if (board[cell] == them) continue;
            long sum = (long)toSide[0][cell] + toSide[1][cell] + toSide[2][cell];
            if (sum >= int.MaxValue) continue;
            int total = (int)sum - (board[cell] == Player.None ? 2 : 0);
            best = Math.Min(best, total);
        }
        return best;
    }

    private static int[] SideDistances(Board board, Player p, int side)
    {
        var them = Opponent(p);
        var dist = new int[Side * Side];
        Array.Fill(dist, int.MaxValue);
        var deque = new LinkedList<int>();
        foreach (int cell in Points)
        {
            if ((Sides(cell) & side) == 0 || board[cell] == them) continue;
            dist[cell] = board[cell] == p ? 0 : 1;
            if (dist[cell] == 0) deque.AddFirst(cell); else deque.AddLast(cell);
        }
        while (deque.Count > 0)
        {
            int cell = deque.First!.Value;
            deque.RemoveFirst();
            foreach (int n in Neighbours(cell))
            {
                if (board[n] == them) continue;
                int w = board[n] == p ? 0 : 1;
                if (dist[cell] + w >= dist[n]) continue;
                dist[n] = dist[cell] + w;
                if (w == 0) deque.AddFirst(n); else deque.AddLast(n);
            }
        }
        return dist;
    }

    private static int Evaluate(Board board, Player me)
    {
        int mine = Distance(board, me), theirs = Distance(board, Opponent(me));
        if (mine == 0) return 10_000;
        if (theirs == 0) return -10_000;
        if (theirs == int.MaxValue) return 9_000;
        if (mine == int.MaxValue) return -9_000;
        return 10 * (theirs - mine);
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => IsValidBoard(board) ? Evaluate(board, maximizer) : 0;

    /// <summary>How far a point is from the nearest side: 0 on a side.</summary>
    private static int FromEdge(int cell)
    {
        int r = cell / Side, c = cell % Side;
        return Math.Min(c, Math.Min(r - c, Side - 1 - r));
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (GetAvailableMoves(board, player).Count == 0) return null;
        var empties = Points.Where(p => board[p] == Player.None).ToList();
        var them = Opponent(player);

        // The pie rule: take Black's first stone if it's worth having, which a stone off the edge is.
        if (CanSwap(board, player))
        {
            int first = Points.First(p => board[p] == Player.X);
            if (difficulty != Difficulty.Easy && FromEdge(first) >= 3) return SwapMove;
        }
        // Black's first stone: knowing it may be taken, a modest one two steps in from a side.
        if (empties.Count == Points.Count)
        {
            var modest = Points.Where(p => FromEdge(p) == 2).ToList();
            return difficulty == Difficulty.Easy ? empties[_random.Next(empties.Count)] : modest[_random.Next(modest.Count)];
        }

        // Win now, or stop the opponent winning next move.
        foreach (int e in empties) if (WinsWith(board, e, player)) return e;
        if (difficulty != Difficulty.Easy)
            foreach (int e in empties) if (WinsWith(board, e, them)) return e;

        // Then random play-outs: fill the rest of the board at random many times, and see which empty points the
        // winner tended to hold ("all moves as first"). Y can't be drawn, so every fill has a winner.
        int fills = difficulty switch { Difficulty.Hard => 12_000, Difficulty.Medium => 2_500, _ => 300 };
        var rates = PlayOuts(board, player, empties, fills);
        var ranked = empties.OrderByDescending(e => rates[e] + _random.NextDouble() * 1e-6).ToList();
        if (difficulty != Difficulty.Hard || ranked.Count < 3) return ranked[0];

        // Hard: play the best few for real and fill out from there, which judges each one on its own.
        int best = ranked[0];
        double bestRate = -1;
        foreach (int candidate in ranked.Take(8))
        {
            var after = board.Clone();
            after.MakeMove(candidate, player, PieceType.Mark);
            var rest = empties.Where(e => e != candidate).ToList();
            var replyRates = PlayOuts(after, them, rest, 2_500);
            double rate = 1 - rest.Max(e => replyRates[e]); // judged by the opponent's best answer
            if (rate > bestRate) { bestRate = rate; best = candidate; }
        }
        return best;
    }

    private static bool WinsWith(Board board, int cell, Player p)
    {
        var next = board.Clone();
        next.MakeMove(cell, p, PieceType.Mark);
        return WinningGroup(next, p) is not null;
    }

    private static readonly int[][] NeighbourTable = Enumerable.Range(0, Side * Side)
        .Select(c => IsPoint(c) ? Neighbours(c).ToArray() : []).ToArray();

    /// <summary>For each empty point, how often <paramref name="me"/> won the random fills in which they held it.</summary>
    private double[] PlayOuts(Board board, Player me, List<int> empties, int fills)
    {
        var owner = new Player[Side * Side];
        foreach (int p in Points) owner[p] = board[p];
        var them = Opponent(me);
        var won = new int[Side * Side];
        var held = new int[Side * Side];
        var order = empties.ToArray();
        int mine = (order.Length + 1) / 2; // I move next, so I get the odd one
        var fill = (Player[])owner.Clone();
        var stack = new int[Side * Side];
        var seen = new bool[Side * Side];
        for (int f = 0; f < fills; f++)
        {
            for (int k = order.Length - 1; k > 0; k--) { int j = _random.Next(k + 1); (order[k], order[j]) = (order[j], order[k]); }
            for (int k = 0; k < order.Length; k++) fill[order[k]] = k < mine ? me : them;
            bool iWon = Joins(fill, me, stack, seen);
            for (int k = 0; k < mine; k++) { held[order[k]]++; if (iWon) won[order[k]]++; }
        }
        var rates = new double[Side * Side];
        foreach (int e in empties) rates[e] = held[e] == 0 ? 0 : (double)won[e] / held[e];
        return rates;
    }

    /// <summary>Whether <paramref name="p"/> has a group touching all three sides on a full fill.</summary>
    private static bool Joins(Player[] fill, Player p, int[] stack, bool[] seen)
    {
        Array.Clear(seen);
        // Any winning group must touch the bottom, so start only from there.
        for (int c = 0; c < Side; c++)
        {
            int start = (Side - 1) * Side + c;
            if (fill[start] != p || seen[start]) continue;
            int top = 0, sides = 0;
            stack[top++] = start; seen[start] = true;
            while (top > 0)
            {
                int cell = stack[--top];
                sides |= Sides(cell);
                foreach (int n in NeighbourTable[cell])
                    if (!seen[n] && fill[n] == p) { seen[n] = true; stack[top++] = n; }
            }
            if (sides == 7) return true;
        }
        return false;
    }

    // ── Notation and prompts ────────────────────────────────────────

    public string? Describe(Board before, Board after, int from, int to, Player mover) =>
        !IsValidBoard(before) ? null : to == SwapMove ? "Swap (pie rule)" : IsPoint(to) ? PointName(to) : null;

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || CheckResult(board) != GameResult.InProgress) return null;
        return CanSwap(board, toMove)
            ? "Play a stone, or take Black's first stone as your own (the pie rule)."
            : "Place a stone. Join all three sides with one group to win.";
    }
}
