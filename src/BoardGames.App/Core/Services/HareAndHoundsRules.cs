using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Hare and Hounds, the French military game (as Édouard Lucas and <em>Winning Ways</em> give it):
/// three hounds hunt one hare on an 11-point board, a 3×3 grid with a point at each end.
/// <list type="bullet">
/// <item>The hounds (X) start on the left end and the two left corners, the hare (O) on the right
/// end. The hounds move first.</item>
/// <item>Each turn one piece moves one step along a line to an empty point. There are no captures.</item>
/// <item>The hare moves any way; a hound may never move back towards the left.</item>
/// <item>The hounds win by leaving the hare no move. The hare wins by getting past them (to a point
/// left of every hound), or if the hounds make 10 moves in a row straight up or down (stalling),
/// or if the hounds can't move.</item>
/// </list>
///
/// Board cells: a 5×5 grid, the board in its bottom three rows (columns a–e, ranks 1–3: the ends are
/// a2 and e2). Row 0 keeps <see cref="TurnCell"/> (1 while the hare is to move) and
/// <see cref="StallCell"/> (the hounds' moves straight up or down in a row).
///
/// The game can't repeat (the hounds only go forward, or sideways a limited number of times), so the
/// computer solves it exactly: Hard plays perfectly, Medium and Easy make a random move some of the time.
/// </summary>
public sealed class HareAndHoundsRules : IGameRules, IAiMoveProvider, IPhaseDescriber
{
    public GameType Type => GameType.HareAndHounds;

    public const int Size = 5, FirstRow = 2;
    public const int TurnCell = 0, StallCell = 1;
    public const int StallLimit = 10;
    public const Player Hounds = Player.X, Hare = Player.O;

    private static int At(int row, int col) => (FirstRow + row) * Size + col;

    public static readonly int LeftEnd = At(1, 0), RightEnd = At(1, 4);
    public static readonly IReadOnlyList<int> HoundStarts = [LeftEnd, At(0, 1), At(2, 1)];

    /// <summary>The board's lines: three rows, three columns and the diagonals through the centre and to the ends.</summary>
    public static readonly HuntBoard Layout = HuntBoard.FromLines(
    [
        [At(0, 1), At(0, 2), At(0, 3)],
        [At(1, 0), At(1, 1), At(1, 2), At(1, 3), At(1, 4)],
        [At(2, 1), At(2, 2), At(2, 3)],
        .. Enumerable.Range(1, 3).Select(c => new[] { At(0, c), At(1, c), At(2, c) }),
        [At(1, 0), At(0, 1)], [At(1, 0), At(2, 1)],
        [At(0, 1), At(1, 2), At(2, 3)], [At(2, 1), At(1, 2), At(0, 3)],
        [At(0, 3), At(1, 4)], [At(2, 3), At(1, 4)],
    ]);

    public static bool IsPoint(int cell) => Layout.IsPoint(cell);

    private readonly Random _random;

    public HareAndHoundsRules() : this(new Random()) { }

    public HareAndHoundsRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    // ── State ───────────────────────────────────────────────────────

    public static Player ToMove(Board board) => board.GetCount(TurnCell) == 1 ? Hare : Hounds;
    public static int Stalls(Board board) => board.GetCount(StallCell);
    private static int Column(int cell) => cell % Size;

    /// <summary>Counter cells are owned by the hounds while they count something, so the grid reads them; empty, they are blank.</summary>
    private static void SetCounter(Board board, int cell, int value)
    {
        if (value == 0) { board.UndoMove(cell); return; }
        board.MakeMove(cell, Hounds, PieceType.Mark);
        board.SetCount(cell, value);
    }

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (int p in HoundStarts) board.MakeMove(p, Hounds, PieceType.Pawn);
        board.MakeMove(RightEnd, Hare, PieceType.King);
    }

    // ── Moves ───────────────────────────────────────────────────────

    /// <summary>Where a piece on <paramref name="from"/> may step: any empty neighbour for the hare; for a hound, not to the left.</summary>
    private static IEnumerable<int> Steps(Board board, int from, Player player) =>
        Layout.Neighbours(from).Where(n => board[n] == Player.None && (player == Hare || Column(n) >= Column(from)));

    private static IReadOnlyList<int> MovesOf(Board board, Player player) =>
        Layout.Points.Where(p => board[p] == player && Steps(board, p, player).Any()).ToList();

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        !IsValidBoard(board) || ToMove(board) != player || Result(board) != GameResult.InProgress ? [] : MovesOf(board, player);

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        !IsValidBoard(board) || ToMove(board) != player || Result(board) != GameResult.InProgress || !IsPoint(from) || board[from] != player
            ? [] : Steps(board, from, player).ToList();

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        Apply(board, from, to, player);
    }

    private static void Apply(Board board, int from, int to, Player player)
    {
        var piece = board.GetPiece(from);
        board.UndoMove(from);
        board.MakeMove(to, player, piece);
        if (player == Hounds) SetCounter(board, StallCell, Column(to) == Column(from) ? Stalls(board) + 1 : 0);
        board.SetCount(TurnCell, player == Hounds ? 1 : 0);
    }

    // ── Result ──────────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) => IsValidBoard(board) ? Result(board) : GameResult.InProgress;

    private static GameResult Result(Board board)
    {
        int hare = Layout.Points.FirstOrDefault(p => board[p] == Hare, -1);
        if (hare < 0) return GameResult.InProgress;
        if (Layout.Points.Where(p => board[p] == Hounds).All(h => Column(h) > Column(hare))) return GameResult.OWins;
        if (Stalls(board) >= StallLimit) return GameResult.OWins;
        var mover = ToMove(board);
        if (MovesOf(board, mover).Count == 0) return mover == Hare ? GameResult.XWins : GameResult.OWins;
        return GameResult.InProgress;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer player: an exact solution ──────────────────────────

    /// <summary>A position: the hare's point, the hounds' points as bits, whose turn and the stall count.</summary>
    private readonly record struct State(int Hare, int Hounds, bool HareToMove, int Stalls);

    private static readonly Dictionary<State, int> Solved = [];
    private static readonly object SolveLock = new();

    private static State Read(Board board)
    {
        int hounds = 0;
        foreach (int p in Layout.Points) if (board[p] == Hounds) hounds |= 1 << p;
        return new State(Layout.Points.First(p => board[p] == Hare), hounds, ToMove(board) == Hare, Stalls(board));
    }

    private static IEnumerable<(int From, int To, State Next)> Successors(State s)
    {
        bool Empty(int p) => p != s.Hare && (s.Hounds & (1 << p)) == 0;
        if (s.HareToMove)
        {
            foreach (int n in Layout.Neighbours(s.Hare))
                if (Empty(n)) yield return (s.Hare, n, s with { Hare = n, HareToMove = false });
            yield break;
        }
        foreach (int h in Layout.Points)
        {
            if ((s.Hounds & (1 << h)) == 0) continue;
            foreach (int n in Layout.Neighbours(h))
                if (Empty(n) && Column(n) >= Column(h))
                    yield return (h, n, new State(s.Hare, s.Hounds & ~(1 << h) | (1 << n), true, Column(n) == Column(h) ? s.Stalls + 1 : 0));
        }
    }

    /// <summary>
    /// The value to the side to move: positive wins, negative loses; the nearer to ±1000 the sooner.
    /// Over when the hare is past every hound, the hounds have stalled, or the side to move is stuck.
    /// </summary>
    private static int Solve(State s)
    {
        if (Solved.TryGetValue(s, out int known)) return known;
        int value;
        bool escaped = Enumerable.Range(0, Size * Size).Where(p => (s.Hounds & (1 << p)) != 0).All(h => Column(h) > Column(s.Hare));
        if (escaped || s.Stalls >= StallLimit) value = s.HareToMove ? 1000 : -1000;
        else
        {
            int best = int.MinValue;
            foreach (var (_, _, next) in Successors(s)) best = Math.Max(best, -Solve(next));
            value = best == int.MinValue ? -1000 : best - Math.Sign(best);
        }
        Solved[s] = value;
        return value;
    }

    /// <summary>The value of the position to <paramref name="player"/>, played perfectly: above zero they win, below they lose.</summary>
    public static int Value(Board board, Player player)
    {
        lock (SolveLock)
        {
            var s = Read(board);
            int v = Solve(s);
            return (player == Hare) == s.HareToMove ? v : -v;
        }
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => Result(board) == GameResult.InProgress ? Value(board, maximizer) : 0;

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board) || ToMove(board) != player || Result(board) != GameResult.InProgress) return null;
        List<(int From, int To, State Next)> moves;
        lock (SolveLock) moves = Successors(Read(board)).ToList();
        if (moves.Count == 0) return null;
        double randomChance = difficulty switch { Difficulty.Easy => 0.6, Difficulty.Medium => player == Hounds ? 0.09 : 0.25, _ => 0 };
        if (_random.NextDouble() < randomChance) return Encode(moves[_random.Next(moves.Count)]);
        int best = int.MinValue;
        var bestMoves = new List<(int, int, State)>();
        lock (SolveLock)
            foreach (var m in moves)
            {
                int v = -Solve(m.Next);
                if (v > best) { best = v; bestMoves.Clear(); }
                if (v == best) bestMoves.Add(m);
            }
        return Encode(bestMoves[_random.Next(bestMoves.Count)]);
    }

    private static int Encode((int From, int To, State _) m) => (m.From + 1) * 10000 + m.To;

    // ── Prompts ─────────────────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || Result(board) != GameResult.InProgress || ToMove(board) != toMove) return null;
        if (toMove == Hare) return "Hare: step along a line, any way. Get past every hound to win.";
        int stalls = Stalls(board);
        string stall = stalls == 0 ? "" : $" ({stalls} of {StallLimit} straight up or down in a row; at {StallLimit} the hare wins)";
        return $"Hounds: move one hound a step forward or up or down, never back. Trap the hare to win{stall}.";
    }
}
