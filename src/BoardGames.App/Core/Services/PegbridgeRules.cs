using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Pegbridge: this app's game of pegs and links, in the family of Alex Randolph's TwixT (1962). Red (X, moves first)
/// joins the top and bottom rows; Black (O) joins the left and right columns, on a <see cref="Size"/>×<see cref="Size"/>
/// pegboard without its four corner holes.
/// <list type="bullet">
/// <item>On your turn put a peg in an empty hole. You may not use the two rows (for Black, columns) along your
/// opponent's edges.</item>
/// <item>The new peg links itself to each of your pegs a knight's move away (two holes one way, one the other),
/// unless that link would cross a link already on the board, yours or your opponent's. Links are never removed.</item>
/// <item>Win with an unbroken chain of links from one of your edges to the other. If neither player can still
/// make one, or there are no holes left, the game is drawn.</item>
/// </list>
/// The pie rule evens out the first move: after Red's first peg, Black may take it over instead
/// (<see cref="SwapMove"/>): it becomes Black's, mirrored across the diagonal so that it faces Black's edges.
/// <para>Each peg's links are kept as a bit mask in its cell's count (bit d for the link in direction d), since which
/// links exist depends on the order the pegs went in.</para>
/// </summary>
public sealed class PegbridgeRules : IGameRules, IAiMoveProvider, IMoveNotation, IPhaseDescriber, IGameActions
{
    public GameType Type => GameType.Pegbridge;

    public const int Size = 24, Last = Size - 1;

    /// <summary>Black's answer to Red's first peg: take it over, mirrored (the pie rule).</summary>
    public const int SwapMove = 9_999;

    /// <summary>Knight's moves: 0–3 go down the board, 4–7 are the same links seen from the other end.</summary>
    private static readonly (int Dr, int Dc)[] Directions = [(1, 2), (2, 1), (2, -1), (1, -2), (-1, -2), (-2, -1), (-2, 1), (-1, 2)];

    private readonly Random _random;

    public PegbridgeRules() : this(new Random()) { }

    public PegbridgeRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    private static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;

    // ── The pegboard ────────────────────────────────────────────────

    public static bool IsHole(int cell)
    {
        if (cell < 0 || cell >= Size * Size) return false;
        int r = cell / Size, c = cell % Size;
        return !((r == 0 || r == Last) && (c == 0 || c == Last));
    }

    public static readonly IReadOnlyList<int> Holes = Enumerable.Range(0, Size * Size).Where(IsHole).ToArray();

    /// <summary>Whether <paramref name="p"/> may put a peg here: Red keeps off the side columns, Black off the end rows.</summary>
    public static bool MayUse(int cell, Player p)
    {
        if (!IsHole(cell)) return false;
        int r = cell / Size, c = cell % Size;
        return p == Player.X ? c != 0 && c != Last : r != 0 && r != Last;
    }

    private static bool OnStart(int cell, Player p) => p == Player.X ? cell / Size == 0 : cell % Size == 0;
    private static bool OnEnd(int cell, Player p) => p == Player.X ? cell / Size == Last : cell % Size == Last;

    /// <summary>The hole a knight's move away in direction <paramref name="d"/>, or −1.</summary>
    public static int Step(int cell, int d)
    {
        int r = cell / Size + Directions[d].Dr, c = cell % Size + Directions[d].Dc;
        if (r < 0 || r >= Size || c < 0 || c >= Size) return -1;
        int n = r * Size + c;
        return IsHole(n) ? n : -1;
    }

    private static int Opposite(int d) => (d + 4) % 8;

    /// <summary>A hole's name: its column a–x and its row, 1 at the bottom to 24 at the top.</summary>
    public static string HoleName(int cell) => $"{(char)('a' + cell % Size)}{Size - cell / Size}";

    public static int Parse(string name) => (Size - int.Parse(name[1..])) * Size + (char.ToLowerInvariant(name[0]) - 'a');

    public static int Links(Board board, int cell) => board.GetCount(cell);

    public static bool Linked(Board board, int cell, int d) => (Links(board, cell) & (1 << d)) != 0;

    // ── Which links cross ───────────────────────────────────────────
    // A link is named by its top end and a direction 0–3. For each, the links that would cross it, worked out once.

    private static readonly (int Cell, int Dir)[][] Crossings = BuildCrossings();

    private static (int, int)[][] BuildCrossings()
    {
        var table = new (int, int)[Size * Size * 4][];
        for (int a = 0; a < Size * Size; a++)
            for (int k = 0; k < 4; k++)
            {
                int b = IsHole(a) ? Step(a, k) : -1;
                if (b < 0) { table[a * 4 + k] = []; continue; }
                var list = new List<(int, int)>();
                int ar = a / Size, ac = a % Size;
                for (int r = ar - 2; r <= ar + 2; r++)
                    for (int c = ac - 3; c <= ac + 3; c++)
                    {
                        if (r < 0 || r >= Size || c < 0 || c >= Size) continue;
                        int p = r * Size + c;
                        if (!IsHole(p)) continue;
                        for (int j = 0; j < 4; j++)
                        {
                            int q = Step(p, j);
                            if (q < 0 || (p == a && j == k)) continue;
                            if (Cross(a, b, p, q)) list.Add((p, j));
                        }
                    }
                table[a * 4 + k] = list.ToArray();
            }
        return table;
    }

    private static bool Cross(int a, int b, int p, int q)
    {
        if (a == p || a == q || b == p || b == q) return false; // links that share a peg never cross
        static long Orient(int u, int v, int w)
        {
            long ur = u / Size, uc = u % Size, vr = v / Size, vc = v % Size, wr = w / Size, wc = w % Size;
            return Math.Sign((vr - ur) * (wc - uc) - (vc - uc) * (wr - ur));
        }
        return Orient(a, b, p) * Orient(a, b, q) < 0 && Orient(p, q, a) * Orient(p, q, b) < 0;
    }

    /// <summary>The link from <paramref name="cell"/> in direction <paramref name="d"/>, named by its top end.</summary>
    private static int LinkId(int cell, int d) => d < 4 ? cell * 4 + d : Step(cell, d) * 4 + (d - 4);

    /// <summary>Whether a link from <paramref name="cell"/> in direction <paramref name="d"/> would cross one on the board.</summary>
    public static bool Blocked(Board board, int cell, int d)
    {
        foreach (var (p, j) in Crossings[LinkId(cell, d)])
            if ((board.GetCount(p) & (1 << j)) != 0) return true;
        return false;
    }

    // ── Moves ───────────────────────────────────────────────────────

    private static int Pegs(Board board) => Holes.Count(h => board[h] != Player.None);

    private static bool CanSwap(Board board, Player player) =>
        player == Player.O && Pegs(board) == 1 && Holes.Any(h => board[h] == Player.X);

    public void InitializeBoard(Board board) { }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        IsValidBoard(board) && player != Player.None && CheckResult(board) == GameResult.InProgress ? [-1] : [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (from != -1 || GetAvailableMoves(board, player).Count == 0) return [];
        var moves = Holes.Where(h => board[h] == Player.None && MayUse(h, player)).ToList();
        if (CanSwap(board, player)) moves.Add(SwapMove);
        return moves;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!IsValidBoard(board) || from != -1) return;
        if (to == SwapMove)
        {
            if (!CanSwap(board, player)) return;
            int first = Holes.First(h => board[h] == Player.X);
            board.MakeMove(first, Player.None, PieceType.None);
            board.MakeMove(Mirror(first), Player.O, PieceType.Mark);
            return;
        }
        if (!MayUse(to, player) || board[to] != Player.None) return;
        Place(board, to, player);
    }

    /// <summary>The hole across the diagonal, where a swapped peg goes.</summary>
    public static int Mirror(int cell) => (cell % Size) * Size + cell / Size;

    private static void Place(Board board, int cell, Player p)
    {
        board.MakeMove(cell, p, PieceType.Mark);
        for (int d = 0; d < 8; d++)
        {
            int n = Step(cell, d);
            if (n < 0 || board[n] != p || Blocked(board, cell, d)) continue;
            board.SetCount(cell, board.GetCount(cell) | (1 << d));
            board.SetCount(n, board.GetCount(n) | (1 << Opposite(d)));
        }
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player) =>
        IsValidBoard(board) && CanSwap(board, player) ? [new GameAction("Take Red's peg (pie rule)", -1, SwapMove)] : [];

    // ── Winning ─────────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        if (Chain(board, Player.X) is not null) return GameResult.XWins;
        if (Chain(board, Player.O) is not null) return GameResult.OWins;
        if (Pegs(board) >= 2 && Distance(board, Player.X) == int.MaxValue && Distance(board, Player.O) == int.MaxValue) return GameResult.Draw;
        if (!Holes.Any(h => board[h] == Player.None && (MayUse(h, Player.X) || MayUse(h, Player.O)))) return GameResult.Draw;
        return GameResult.InProgress;
    }

    /// <summary>A chain of linked pegs joining <paramref name="p"/>'s edges, start to end, or null.</summary>
    public static List<int>? Chain(Board board, Player p)
    {
        var prev = new Dictionary<int, int>();
        var queue = new Queue<int>();
        foreach (int h in Holes)
            if (board[h] == p && OnStart(h, p)) { prev[h] = -1; queue.Enqueue(h); }
        while (queue.Count > 0)
        {
            int cell = queue.Dequeue();
            if (OnEnd(cell, p))
            {
                var path = new List<int>();
                for (int c = cell; c != -1; c = prev[c]) path.Add(c);
                path.Reverse();
                return path;
            }
            for (int d = 0; d < 8; d++)
            {
                if (!Linked(board, cell, d)) continue;
                int n = Step(cell, d);
                if (prev.TryAdd(n, cell)) queue.Enqueue(n);
            }
        }
        return null;
    }

    public int[]? GetWinningLine(Board board) =>
        IsValidBoard(board) ? (Chain(board, Player.X) ?? Chain(board, Player.O))?.ToArray() : null;

    public int GetPointers(int index) => 0;

    // ── Computer play ───────────────────────────────────────────────

    /// <summary>
    /// Pegs still needed to join <paramref name="p"/>'s edges: a 0-1 shortest path over knight's moves, where a step
    /// to one of their own pegs costs nothing, a step to an empty hole costs one, and no step may cross a link
    /// already on the board, or use an opponent's peg or a hole the player may not use. 0 = joined.
    /// </summary>
    public static int Distance(Board board, Player p)
    {
        var them = Opponent(p);
        var dist = new int[Size * Size];
        Array.Fill(dist, int.MaxValue);
        var deque = new LinkedList<int>();
        foreach (int h in Holes)
        {
            if (!OnStart(h, p) || board[h] == them || !MayUse(h, p)) continue;
            dist[h] = board[h] == p ? 0 : 1;
            if (dist[h] == 0) deque.AddFirst(h); else deque.AddLast(h);
        }
        int best = int.MaxValue;
        while (deque.Count > 0)
        {
            int cell = deque.First!.Value;
            deque.RemoveFirst();
            if (dist[cell] >= best) continue;
            if (OnEnd(cell, p)) { best = dist[cell]; continue; }
            for (int d = 0; d < 8; d++)
            {
                int n = Step(cell, d);
                if (n < 0 || board[n] == them || !MayUse(n, p)) continue;
                bool bothMine = board[cell] == p && board[n] == p;
                if (bothMine ? !Linked(board, cell, d) : Blocked(board, cell, d)) continue;
                int w = board[n] == p ? 0 : 1;
                if (dist[cell] + w >= dist[n]) continue;
                dist[n] = dist[cell] + w;
                if (w == 0) deque.AddFirst(n); else deque.AddLast(n);
            }
        }
        return best;
    }

    private static int Evaluate(Board board, Player me)
    {
        int mine = Distance(board, me), theirs = Distance(board, Opponent(me));
        if (mine == 0) return 10_000;
        if (theirs == 0) return -10_000;
        if (mine == int.MaxValue && theirs == int.MaxValue) return 0;
        if (theirs == int.MaxValue) return 9_000;
        if (mine == int.MaxValue) return -9_000;
        return 10 * (theirs - mine);
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => IsValidBoard(board) ? Evaluate(board, maximizer) : 0;

    /// <summary>How far a hole is from the nearest edge: 0 on the rim.</summary>
    private static int FromRim(int cell) =>
        Math.Min(Math.Min(cell / Size, Last - cell / Size), Math.Min(cell % Size, Last - cell % Size));

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (GetAvailableMoves(board, player).Count == 0) return null;
        var them = Opponent(player);
        var legal = Holes.Where(h => board[h] == Player.None && MayUse(h, player)).ToList();
        if (legal.Count == 0) return null;

        if (CanSwap(board, player))
        {
            int first = Holes.First(h => board[h] == Player.X);
            if (difficulty != Difficulty.Easy && FromRim(first) >= 6) return SwapMove;
        }
        if (Pegs(board) == 0)
        {
            var modest = legal.Where(h => FromRim(h) is >= 3 and <= 5).ToList();
            return difficulty == Difficulty.Easy ? legal[_random.Next(legal.Count)] : modest[_random.Next(modest.Count)];
        }

        // Candidates: holes near the pegs already down.
        var pegs = Holes.Where(h => board[h] != Player.None).ToList();
        var near = legal.Where(h => pegs.Any(p => Math.Max(Math.Abs(p / Size - h / Size), Math.Abs(p % Size - h % Size)) <= 3)).ToList();
        var pool = near.Count > 0 ? near : legal;
        if (difficulty == Difficulty.Easy && _random.NextDouble() < 0.4) return pool[_random.Next(pool.Count)];

        var scored = pool
            .Select(h => (Cell: h, Score: ScoreAfter(board, h, player) * 4 + Math.Min(FromRim(h), 6) + _random.Next(difficulty == Difficulty.Easy ? 40 : 3)))
            .OrderByDescending(s => s.Score)
            .ToList();
        if (scored[0].Score >= 40_000 || difficulty != Difficulty.Hard) return scored[0].Cell;

        // Hard: weigh the best few against the opponent's best replies.
        var candidates = scored.Take(8).Select(s => s.Cell).ToList();
        var replies = Holes.Where(h => board[h] == Player.None && MayUse(h, them) && pegs.Any(p => Math.Max(Math.Abs(p / Size - h / Size), Math.Abs(p % Size - h % Size)) <= 3))
            .Select(h => (Cell: h, Score: ScoreAfter(board, h, them)))
            .OrderByDescending(s => s.Score).Take(8).Select(s => s.Cell).ToList();
        int bestCell = candidates[0], bestScore = int.MinValue;
        foreach (int c in candidates)
        {
            var afterMine = board.Clone();
            Place(afterMine, c, player);
            int now = Evaluate(afterMine, player);
            if (now >= 10_000) return c;
            int worst = now;
            foreach (int reply in replies)
            {
                if (afterMine[reply] != Player.None) continue;
                var afterReply = afterMine.Clone();
                Place(afterReply, reply, them);
                worst = Math.Min(worst, Evaluate(afterReply, player));
                if (worst <= bestScore) break;
            }
            if (worst > bestScore) { bestScore = worst; bestCell = c; }
        }
        return bestCell;
    }

    private static int ScoreAfter(Board board, int cell, Player p)
    {
        var next = board.Clone();
        Place(next, cell, p);
        return Evaluate(next, p);
    }

    // ── Notation and prompts ────────────────────────────────────────

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (to == SwapMove) return "Swap (pie rule)";
        if (!IsHole(to)) return null;
        int links = System.Numerics.BitOperations.PopCount((uint)Links(after, to));
        return links switch { 0 => HoleName(to), 1 => $"{HoleName(to)}, 1 link", _ => $"{HoleName(to)}, {links} links" };
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || CheckResult(board) != GameResult.InProgress) return null;
        string edges = toMove == Player.X ? "top and bottom" : "left and right";
        return CanSwap(board, toMove)
            ? "Place a peg, or take Red's first peg as your own (the pie rule)."
            : $"Place a peg. It links to yours a knight's move away unless a link is in the way. Join your {edges} edges to win.";
    }
}
