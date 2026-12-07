using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Two-player Chinese Checkers on the 121-hole star.
///
/// Holes use axial coordinates (q, r) with cube y = −q − r; a hole is on the star when every cube
/// coordinate is within ±8 and at most one of them is outside ±4. It is stored on a 17×17 grid at
/// index (r + 8) × 17 + (q + 8). X starts in the near point (r &gt; 4) and races to the far point
/// (r &lt; −4); O does the opposite.
///
/// A move is either one step to an adjacent empty hole, or a chain of hops, each over a single
/// adjacent marble (of either colour) into the empty hole beyond. You win by filling your goal point:
/// every goal hole occupied, at least one by you (so a stubborn opponent can't block you forever).
/// </summary>
public sealed class ChineseCheckersRules : IGameRules, IAiMoveProvider
{
    public GameType Type => GameType.ChineseCheckers;

    public const int GridSize = 17;
    private const int Offset = 8;
    private const int MoveCounterCell = 0;       // off the star
    private const int DrawAfterMoves = 400;

    private static readonly (int dq, int dr)[] Directions = [(1, 0), (-1, 0), (0, 1), (0, -1), (1, -1), (-1, 1)];

    public static int Index(int q, int r) => (r + Offset) * GridSize + (q + Offset);
    public static (int Q, int R) Axial(int index) => (index % GridSize - Offset, index / GridSize - Offset);

    public static bool OnStar(int q, int r)
    {
        int y = -q - r;
        if (Math.Abs(q) > 8 || Math.Abs(r) > 8 || Math.Abs(y) > 8) return false;
        int outside = (Math.Abs(q) > 4 ? 1 : 0) + (Math.Abs(r) > 4 ? 1 : 0) + (Math.Abs(y) > 4 ? 1 : 0);
        return outside <= 1;
    }

    public static readonly int[] Holes = Enumerable.Range(0, GridSize * GridSize)
        .Where(i => { var (q, r) = Axial(i); return OnStar(q, r); }).ToArray();

    private static readonly HashSet<int> HoleSet = [.. Holes];

    /// <summary>X's starting point (near side) is O's goal and vice versa.</summary>
    public static readonly int[] NearPoint = Holes.Where(i => Axial(i).R > 4).ToArray();
    public static readonly int[] FarPoint = Holes.Where(i => Axial(i).R < -4).ToArray();

    public static int[] StartOf(Player p) => p == Player.X ? NearPoint : FarPoint;
    public static int[] GoalOf(Player p) => p == Player.X ? FarPoint : NearPoint;

    private readonly Random _random;

    public ChineseCheckersRules() : this(new Random()) { }

    public ChineseCheckersRules(Random random) => _random = random;

    private static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;
    private static bool IsValidBoard(Board board) => board.Size == GridSize && board.Depth == 1;

    private static int Step(int index, (int dq, int dr) d, int times = 1)
    {
        var (q, r) = Axial(index);
        int nq = q + d.dq * times, nr = r + d.dr * times;
        return OnStar(nq, nr) ? Index(nq, nr) : -1;
    }

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (var i in NearPoint) board.MakeMove(i, Player.X, PieceType.Pawn);
        foreach (var i in FarPoint) board.MakeMove(i, Player.O, PieceType.Pawn);
    }

    // ── Moves ───────────────────────────────────────────────────────

    /// <summary>Every hole reachable from <paramref name="from"/> by one step or a chain of hops.</summary>
    public static HashSet<int> Reachable(Board board, int from)
    {
        var result = new HashSet<int>();
        foreach (var d in Directions)
        {
            int n = Step(from, d);
            if (n >= 0 && board[n] == Player.None) result.Add(n);
        }
        // Hop chains (breadth-first, never revisiting a landing hole). The moving marble has left
        // its starting hole, so that hole counts as empty: it can't be hopped over.
        bool Occupied(int cell) => cell != from && board[cell] != Player.None;
        var queue = new Queue<int>([from]);
        var visited = new HashSet<int> { from };
        while (queue.Count > 0)
        {
            int at = queue.Dequeue();
            foreach (var d in Directions)
            {
                int over = Step(at, d), land = Step(at, d, 2);
                if (over < 0 || land < 0 || !Occupied(over) || Occupied(land)) continue;
                if (!visited.Add(land)) continue;
                result.Add(land);
                queue.Enqueue(land);
            }
        }
        return result;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || player == Player.None) return [];
        return Holes.Where(i => board[i] == player && Reachable(board, i).Count > 0).ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board) || from < 0 || !HoleSet.Contains(from) || board[from] != player) return [];
        return Reachable(board, from).ToList();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to))
            throw new ArgumentOutOfRangeException(nameof(to), "Not a legal Chinese Checkers move.");
        int moves = board.GetCount(MoveCounterCell);
        board.UndoMove(from);
        board.MakeMove(to, player, PieceType.Pawn);
        board.SetCount(MoveCounterCell, moves + 1);
    }

    // ── Results ─────────────────────────────────────────────────────

    private static bool HasWon(Board board, Player p)
    {
        var goal = GoalOf(p);
        return goal.All(i => board[i] != Player.None) && goal.Any(i => board[i] == p);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        if (HasWon(board, Player.X)) return GameResult.XWins;
        if (HasWon(board, Player.O)) return GameResult.OWins;
        if (playerToMove != Player.None && GetAvailableMoves(board, playerToMove).Count == 0)
            return playerToMove == Player.X ? GameResult.OWins : GameResult.XWins;
        if (board.GetCount(MoveCounterCell) >= DrawAfterMoves) return GameResult.Draw;
        return GameResult.InProgress;
    }

    public int[]? GetWinningLine(Board board)
    {
        if (HasWon(board, Player.X)) return GoalOf(Player.X);
        if (HasWon(board, Player.O)) return GoalOf(Player.O);
        return null;
    }

    public int GetPointers(int index) => 0;

    // ── Computer play ───────────────────────────────────────────────

    /// <summary>How far a marble still has to travel (rows to the goal tip), measured along the board's axis.</summary>
    private static int Remaining(int cell, Player p)
    {
        var (_, r) = Axial(cell);
        return p == Player.X ? r + 8 : 8 - r;
    }

    private static int Evaluate(Board board, Player me)
    {
        int Score(Player p)
        {
            int total = 0, worst = 0, home = 0;
            foreach (var i in Holes)
            {
                if (board[i] != p) continue;
                int d = Remaining(i, p);
                total += d;
                worst = Math.Max(worst, d);
                if (StartOf(p).Contains(i)) home++;
            }
            // Distance dominates; stragglers and marbles still at home cost extra.
            return -(total * 10 + worst * 6 + home * 8);
        }
        if (HasWon(board, me)) return 100_000;
        if (HasWon(board, Opponent(me))) return -100_000;
        return Score(me) - Score(Opponent(me));
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => Evaluate(board, maximizer);

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var moves = new List<(int From, int To)>();
        foreach (var from in GetAvailableMoves(board, player))
            foreach (var to in Reachable(board, from))
                moves.Add((from, to));
        if (moves.Count == 0) return null;
        int Encode((int From, int To) m) => (m.From + 1) * 10000 + m.To;

        var scored = moves.Select(m =>
        {
            var next = board.Clone();
            ExecuteMove(next, m.From, m.To, player);
            return (Move: m, Board: next, Score: Evaluate(next, player) + _random.Next(5));
        }).OrderByDescending(s => s.Score).ToList();

        if (difficulty == Difficulty.Easy)
        {
            // Any move that makes progress, chosen loosely.
            var forward = scored.Where(s => Remaining(s.Move.To, player) < Remaining(s.Move.From, player)).ToList();
            var pool = forward.Count > 0 ? forward : scored;
            return Encode(pool[_random.Next(Math.Min(pool.Count, 8))].Move);
        }
        if (difficulty == Difficulty.Medium || scored[0].Score >= 100_000) return Encode(scored[0].Move);

        // Hard: prefer the move whose best opponent reply still leaves us furthest ahead.
        var them = Opponent(player);
        (int, int) best = scored[0].Move;
        int bestValue = int.MinValue;
        foreach (var (move, after, _) in scored.Take(12))
        {
            int worst = int.MaxValue;
            foreach (var from in GetAvailableMoves(after, them))
            {
                foreach (var to in Reachable(after, from))
                {
                    var next = after.Clone();
                    ExecuteMove(next, from, to, them);
                    worst = Math.Min(worst, Evaluate(next, player));
                }
                if (worst <= bestValue) break;
            }
            if (worst > bestValue) { bestValue = worst; best = move; }
        }
        return Encode(best);
    }
}
