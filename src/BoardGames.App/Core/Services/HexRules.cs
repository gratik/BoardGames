using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Hex on an N×N rhombus (11×11 by default). X connects the top and bottom edges,
/// O connects the left and right edges. Cell (r, c) touches six neighbours:
/// (r−1, c), (r−1, c+1), (r, c−1), (r, c+1), (r+1, c−1), (r+1, c). Draws are impossible.
/// </summary>
public sealed class HexRules : IGameRules, IAiMoveProvider
{
    public GameType Type => GameType.Hex;

    public const int DefaultSize = 11;
    private static readonly (int dr, int dc)[] Directions = [(-1, 0), (-1, 1), (0, -1), (0, 1), (1, -1), (1, 0)];

    private readonly Random _random;

    public HexRules() : this(new Random()) { }

    public HexRules(Random random) => _random = random;

    private static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;

    public static IEnumerable<int> Neighbours(int size, int cell)
    {
        int r = cell / size, c = cell % size;
        foreach (var (dr, dc) in Directions)
        {
            int nr = r + dr, nc = c + dc;
            if (nr >= 0 && nr < size && nc >= 0 && nc < size) yield return nr * size + nc;
        }
    }

    private static bool OnStartEdge(int size, int cell, Player p) => p == Player.X ? cell / size == 0 : cell % size == 0;
    private static bool OnEndEdge(int size, int cell, Player p) => p == Player.X ? cell / size == size - 1 : cell % size == size - 1;

    public void InitializeBoard(Board board) { }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (WinningChain(board, Player.X) is not null) return GameResult.XWins;
        if (WinningChain(board, Player.O) is not null) return GameResult.OWins;
        return GameResult.InProgress;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        player != Player.None && board.Cells.Any(c => c == Player.None) && CheckResult(board) == GameResult.InProgress ? [-1] : [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        from == -1 && player != Player.None ? board.GetAvailableMoves() : [];

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (from != -1 || board[to] != Player.None) throw new ArgumentException("Hex stones go on empty cells.");
        board.MakeMove(to, player, PieceType.Mark);
    }

    /// <summary>The shortest path of stones joining a player's two edges, or null if not yet joined.</summary>
    public static List<int>? WinningChain(Board board, Player p)
    {
        int size = board.Size;
        var prev = new Dictionary<int, int>();
        var queue = new Queue<int>();
        for (int i = 0; i < size; i++)
        {
            int start = p == Player.X ? i : i * size;
            if (board[start] == p) { prev[start] = -1; queue.Enqueue(start); }
        }
        while (queue.Count > 0)
        {
            int cell = queue.Dequeue();
            if (OnEndEdge(size, cell, p))
            {
                var path = new List<int>();
                for (int c = cell; c != -1; c = prev[c]) path.Add(c);
                return path;
            }
            foreach (var n in Neighbours(size, cell))
            {
                if (board[n] != p || prev.ContainsKey(n)) continue;
                prev[n] = cell;
                queue.Enqueue(n);
            }
        }
        return null;
    }

    public int[]? GetWinningLine(Board board) =>
        (WinningChain(board, Player.X) ?? WinningChain(board, Player.O))?.ToArray();

    public int GetPointers(int index) => 0;

    // ── Computer play ───────────────────────────────────────────────

    /// <summary>
    /// Stones still needed to join a player's edges: a 0-1 shortest path where own stones cost 0,
    /// empty cells cost 1 and opponent stones are walls. 0 = already connected.
    /// </summary>
    public static int Distance(Board board, Player p)
    {
        int size = board.Size, n = size * size;
        var dist = new int[n];
        Array.Fill(dist, int.MaxValue);
        var deque = new LinkedList<int>();
        var them = Opponent(p);
        for (int i = 0; i < size; i++)
        {
            int start = p == Player.X ? i : i * size;
            if (board[start] == them) continue;
            dist[start] = board[start] == p ? 0 : 1;
            if (dist[start] == 0) deque.AddFirst(start); else deque.AddLast(start);
        }
        int best = int.MaxValue;
        while (deque.Count > 0)
        {
            int cell = deque.First!.Value;
            deque.RemoveFirst();
            if (OnEndEdge(size, cell, p)) best = Math.Min(best, dist[cell]);
            foreach (var nb in Neighbours(size, cell))
            {
                if (board[nb] == them) continue;
                int w = board[nb] == p ? 0 : 1;
                if (dist[cell] + w >= dist[nb]) continue;
                dist[nb] = dist[cell] + w;
                if (w == 0) deque.AddFirst(nb); else deque.AddLast(nb);
            }
        }
        return best;
    }

    private static int Evaluate(Board board, Player me)
    {
        int mine = Distance(board, me), theirs = Distance(board, Opponent(me));
        if (mine == 0) return 10_000;
        if (theirs == 0) return -10_000;
        if (theirs == int.MaxValue) return 9_000;   // they can no longer connect: we will
        if (mine == int.MaxValue) return -9_000;
        return 10 * (theirs - mine);
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var empties = board.GetAvailableMoves();
        if (empties.Count == 0) return null;
        int size = board.Size, centre = (size / 2) * size + size / 2;
        if (empties.Count == board.CellCount) return difficulty == Difficulty.Easy ? empties[_random.Next(empties.Count)] : centre;

        if (difficulty == Difficulty.Easy)
        {
            var near = empties.Where(e => Neighbours(size, e).Any(nb => board[nb] != Player.None)).ToList();
            var pool = near.Count > 0 ? near : empties.ToList();
            return pool[_random.Next(pool.Count)];
        }

        // Score every empty cell one move deep; keep the best few as candidates.
        var scored = empties
            .Select(e => (Cell: e, Score: ScoreAfter(board, e, player) + _random.Next(3)))
            .OrderByDescending(s => s.Score)
            .ToList();
        if (scored[0].Score >= 10_000 || difficulty == Difficulty.Medium) return scored[0].Cell;

        // Hard: look at the opponent's best replies to the top candidates.
        var candidates = scored.Take(10).Select(s => s.Cell).ToList();
        var replies = empties.Select(e => (Cell: e, Score: ScoreAfter(board, e, Opponent(player))))
            .OrderByDescending(s => s.Score).Take(10).Select(s => s.Cell).ToList();

        int bestCell = candidates[0], bestScore = int.MinValue;
        foreach (var c in candidates)
        {
            var afterMine = board.Clone();
            afterMine.MakeMove(c, player, PieceType.Mark);
            if (Evaluate(afterMine, player) >= 10_000) return c;
            int worst = int.MaxValue;
            foreach (var reply in replies.Append(BestReply(afterMine, player)).Distinct())
            {
                if (afterMine[reply] != Player.None) continue;
                var afterReply = afterMine.Clone();
                afterReply.MakeMove(reply, Opponent(player), PieceType.Mark);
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
        next.MakeMove(cell, p, PieceType.Mark);
        return Evaluate(next, p);
    }

    private static int BestReply(Board board, Player me)
    {
        var them = Opponent(me);
        return board.GetAvailableMoves().OrderByDescending(e => ScoreAfter(board, e, them)).First();
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => Evaluate(board, maximizer);
}
