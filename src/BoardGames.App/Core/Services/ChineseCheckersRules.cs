using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Chinese Checkers on the 121-hole star, for 2, 3, 4 or 6 players (<see cref="Board.Players"/>).
///
/// Holes use axial coordinates (q, r) with cube y = −q − r; a hole is on the star when every cube
/// coordinate is within ±8 and at most one of them is outside ±4. It is stored on a 17×17 grid at
/// index (r + 8) × 17 + (q + 8). The star's six points are numbered 0–5 going round it, starting
/// with the near point (r &gt; 4); each player starts in one and races to the point opposite.
/// X always has the near point. With two players O has the far point; with three, players sit on
/// every other point (so their goals are empty); with four, two opposite pairs; with six, all.
///
/// A move is either one step to an adjacent empty hole, or a chain of hops, each over a single
/// adjacent marble (of any colour) into the empty hole beyond. You win by filling your goal point:
/// every goal hole occupied, at least one by you, and any others by the player who started there
/// (so a stubborn player who never leaves home can't block you forever, but marbles merely passing
/// through don't count for you).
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

    /// <summary>
    /// How far along its own axis a hole is, for each point: 8 at that point's tip, −8 at the tip
    /// opposite. Points go round the star: near (r &gt; 4), then y &lt; −4, q &gt; 4, far (r &lt; −4),
    /// y &gt; 4 and q &lt; −4.
    /// </summary>
    private static int Along(int point, int cell)
    {
        var (q, r) = Axial(cell);
        return point switch { 0 => r, 1 => q + r, 2 => q, 3 => -r, 4 => -q - r, _ => -q };
    }

    /// <summary>The ten holes of each of the six points, in order round the star.</summary>
    public static readonly int[][] Points = Enumerable.Range(0, 6)
        .Select(p => Holes.Where(i => Along(p, i) > 4).ToArray()).ToArray();

    /// <summary>X's starting point (near side) is O's goal and vice versa in a two-player game.</summary>
    public static readonly int[] NearPoint = Points[0];
    public static readonly int[] FarPoint = Points[3];

    /// <summary>The player counts the star supports.</summary>
    public static readonly int[] PlayerCounts = [2, 3, 4, 6];

    /// <summary>Which point each player (X, O, P3…) starts in, for each player count.</summary>
    private static int[] Seats(int players) => players switch
    {
        3 => [0, 2, 4],
        4 => [0, 1, 3, 4],
        6 => [0, 1, 2, 3, 4, 5],
        _ => [0, 3],
    };

    /// <summary>The point <paramref name="p"/> starts in (−1 if they aren't playing).</summary>
    public static int SeatOf(Player p, int players = 2)
    {
        var seats = Seats(players);
        int k = (int)p - 1;
        return k >= 0 && k < seats.Length ? seats[k] : -1;
    }

    public static int[] StartOf(Player p, int players = 2) => SeatOf(p, players) is var s and >= 0 ? Points[s] : [];
    public static int[] GoalOf(Player p, int players = 2) => SeatOf(p, players) is var s and >= 0 ? Points[(s + 3) % 6] : [];

    private readonly Random _random;

    public ChineseCheckersRules() : this(new Random()) { }

    public ChineseCheckersRules(Random random) => _random = random;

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
        foreach (var p in PlayerTurns.InPlay(board.Players))
            foreach (var i in StartOf(p, board.Players)) board.MakeMove(i, p, PieceType.Pawn);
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

    /// <summary>Who started in point <paramref name="point"/>, or None if nobody sits there.</summary>
    private static Player SeatedAt(int point, int players)
    {
        var seats = Seats(players);
        int k = Array.IndexOf(seats, point);
        return k < 0 ? Player.None : (Player)(k + 1);
    }

    private static bool HasWon(Board board, Player p)
    {
        int seat = SeatOf(p, board.Players);
        if (seat < 0) return false;
        var goal = Points[(seat + 3) % 6];
        var blocker = SeatedAt((seat + 3) % 6, board.Players);
        bool mine = false;
        foreach (var i in goal)
        {
            if (board[i] == p) mine = true;
            else if (board[i] == Player.None || board[i] != blocker) return false;
        }
        return mine;
    }

    private static int HexDistance(int a, int b)
    {
        var (aq, ar) = Axial(a);
        var (bq, br) = Axial(b);
        int dq = aq - bq, dr = ar - br;
        return (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(dq + dr)) / 2;
    }

    /// <summary>
    /// Steps <paramref name="p"/>'s marbles still need, at the least, to fill the goal: a step takes a marble one row
    /// on at most, whichever marble ends in which hole, and one out in a side point has to come back as well.
    /// </summary>
    public static int StepsToGoal(Board board, Player p)
    {
        int point = (SeatOf(p, board.Players) + 3) % 6, steps = 0;
        foreach (var i in Holes)
            if (board[i] == p) steps += Way[point][i];
        return steps + GoalRows;
    }

    /// <summary>
    /// Whether, between two players, <paramref name="p"/> might win within two of their turns. False only when it's
    /// impossible: their two moves and the reply between them fill three goal holes at most, and shutting in ten
    /// marbles takes eleven others.
    /// </summary>
    public static bool MayWinSoon(Board board, Player p) =>
        GoalOf(p).Count(i => board[i] == Player.None) <= 3 || Holes.Count(i => board[i] != Player.None) < 20;

    /// <summary>The rows of a full goal point, counted from the tip: three marbles one row down, and so on.</summary>
    private static readonly int GoalRows = -Points[0].Sum(h => 8 - Along(0, h));

    /// <summary>For each goal point and hole: rows to the tip, plus the steps sideways it takes to get into the point.</summary>
    private static readonly int[][] Way = [.. Enumerable.Range(0, 6).Select(point => Enumerable.Range(0, GridSize * GridSize)
        .Select(i => HoleSet.Contains(i)
            ? 8 - Along(point, i) + Points[point].Min(h => HexDistance(i, h) - Math.Abs(Along(point, h) - Along(point, i)))
            : 0).ToArray())];

    /// <summary>The first player to fill their goal point, or None.</summary>
    private static Player Winner(Board board) =>
        PlayerTurns.InPlay(board.Players).FirstOrDefault(p => HasWon(board, p));

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        if (Winner(board) is var winner and not Player.None) return winner.WinFor();
        // Two players: a side left with no move loses. With more, they just miss the turn.
        if (board.Players == 2 && playerToMove != Player.None && GetAvailableMoves(board, playerToMove).Count == 0)
            return playerToMove.Next().WinFor();
        if (board.GetCount(MoveCounterCell) >= DrawAfterMoves * board.Players / 2) return GameResult.Draw;
        return GameResult.InProgress;
    }

    public int[]? GetWinningLine(Board board) =>
        Winner(board) is var winner and not Player.None ? GoalOf(winner, board.Players) : null;

    public int GetPointers(int index) => 0;

    // ── Computer play ───────────────────────────────────────────────

    /// <summary>How far a marble still has to travel (rows to the goal tip), measured along the board's axis.</summary>
    private static int Remaining(int cell, Player p, int players) => Along(SeatOf(p, players), cell) + 8;

    private static int Evaluate(Board board, Player me)
    {
        int players = board.Players;
        int Score(Player p)
        {
            int total = 0, worst = 0, home = 0, reach = 0, inTheWay = 0;
            var start = StartOf(p, players);
            var goal = GoalOf(p, players);
            // Goal holes still to fill, and other players' goals (parking there blocks them).
            var open = goal.Where(h => board[h] != p).ToArray();
            foreach (var i in Holes)
            {
                if (board[i] != p) continue;
                int d = Remaining(i, p, players);
                total += d;
                worst = Math.Max(worst, d);
                if (start.Contains(i)) home++;
                if (goal.Contains(i)) continue;
                if (open.Length > 0) reach += open.Min(h => HexDistance(i, h));
                if (InSomeoneElsesGoal(i, p, players)) inTheWay++;
            }
            // Distance dominates; stragglers, marbles still at home, marbles not yet heading for a
            // free goal hole, and marbles parked in another player's goal cost extra.
            return -(total * 10 + worst * 6 + home * 8 + reach * 4 + inTheWay * 12);
        }
        var winner = Winner(board);
        if (winner == me) return 100_000;
        if (winner != Player.None) return -100_000;
        // Against several players, what matters is staying ahead of the closest rival.
        return Score(me) - PlayerTurns.InPlay(players).Where(p => p != me).Max(Score);
    }

    private static bool InSomeoneElsesGoal(int cell, Player p, int players)
    {
        foreach (var other in PlayerTurns.InPlay(players))
            if (other != p && GoalOf(other, players).Contains(cell)) return true;
        return false;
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
            var forward = scored.Where(s => Remaining(s.Move.To, player, board.Players) < Remaining(s.Move.From, player, board.Players)).ToList();
            var pool = forward.Count > 0 ? forward : scored;
            return Encode(pool[_random.Next(Math.Min(pool.Count, 8))].Move);
        }
        if (difficulty == Difficulty.Medium || scored[0].Score >= 100_000) return Encode(scored[0].Move);

        // Hard: prefer the move whose best reply by the next player still leaves us furthest ahead.
        var them = player.Next(board.Players);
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
