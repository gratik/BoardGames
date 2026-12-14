using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Game of the Amazons, Walter Zamkauskas's game from 1988: four queens each on a 10×10 board.
/// <list type="bullet">
/// <item>White (X) starts with queens on a4, d1, g1 and j4; Black (O) on a7, d10, g10 and j7. White moves first.</item>
/// <item>A turn has two parts. First move one of your queens like a chess queen: any distance in a straight
/// line, across or diagonally, over empty squares only. Then that queen fires an arrow the same way from
/// where it landed. The arrow stays where it lands and blocks the square for the rest of the game.</item>
/// <item>Nothing is ever captured. A player who can't move a queen at the start of their turn loses: the last
/// player able to move wins. (Once a queen has moved it can always fire back the way it came.)</item>
/// </list>
///
/// The engine plays each part as its own move: the queen's move, then the arrow from the queen's square.
/// Between the two the same player is still to move, with only that queen.
///
/// Board cells: an 11×11 grid, the board in its bottom-left 10×10 (<see cref="BoardShape"/> keeps 10 columns),
/// so the squares read a1–j10. The top row keeps <see cref="TurnCell"/> (1 while Black is to move) and
/// <see cref="ArrowCell"/> (the queen that must fire, + 1, or 0).
/// </summary>
public sealed class AmazonsRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.Amazons;

    public const int Size = 11, Columns = 10, N = 10;
    public const int TurnCell = 0, ArrowCell = 1;
    public const Player White = Player.X, Black = Player.O;

    private static readonly (int dr, int dc)[] Directions = [(-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (-1, 1), (1, -1), (1, 1)];
    private static readonly int[] AllSquares = Enumerable.Range(0, N * N).Select(k => Cell(k / N, k % N)).ToArray();

    private readonly Random _random;
    private readonly object _planLock = new();
    private (Board AfterQueen, int Arrow)? _plan;

    public AmazonsRules() : this(new Random()) { }

    public AmazonsRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    /// <summary>The grid cell of the square in <paramref name="row"/> (0 at the top, rank 10) and <paramref name="col"/>.</summary>
    public static int Cell(int row, int col) => (row + 1) * Size + col;
    private static int Row(int cell) => cell / Size - 1;
    private static int Col(int cell) => cell % Size;

    public static bool IsSquare(int cell) => cell >= Size && cell < Size * Size && Col(cell) < N;

    private static int Step(int cell, (int dr, int dc) d)
    {
        int r = Row(cell) + d.dr, c = Col(cell) + d.dc;
        return r >= 0 && r < N && c >= 0 && c < N ? Cell(r, c) : -1;
    }

    // ── State ───────────────────────────────────────────────────────

    public static Player ToMove(Board board) => board.GetCount(TurnCell) == 1 ? Black : White;

    /// <summary>The queen that has moved and must fire its arrow, or -1 at the start of a turn.</summary>
    public static int Firing(Board board) => board.GetCount(ArrowCell) - 1;

    private static Player Other(Player p) => p == White ? Black : White;

    private static bool IsQueen(Board board, int cell, Player player) => board[cell] == player && board.GetPiece(cell) == PieceType.Queen;

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (var (r, c) in new[] { (6, 0), (9, 3), (9, 6), (6, 9) }) board.MakeMove(Cell(r, c), White, PieceType.Queen);
        foreach (var (r, c) in new[] { (3, 0), (0, 3), (0, 6), (3, 9) }) board.MakeMove(Cell(r, c), Black, PieceType.Queen);
    }

    // ── Moves ───────────────────────────────────────────────────────

    /// <summary>The empty squares a queen (or an arrow) on <paramref name="from"/> reaches in a straight line.</summary>
    private static IEnumerable<int> Slides(Board board, int from)
    {
        foreach (var d in Directions)
            for (int p = Step(from, d); p >= 0 && board[p] == Player.None; p = Step(p, d))
                yield return p;
    }

    private static bool CanSlide(Board board, int from)
    {
        foreach (var d in Directions)
        {
            int p = Step(from, d);
            if (p >= 0 && board[p] == Player.None) return true;
        }
        return false;
    }

    private static IEnumerable<int> Queens(Board board, Player player) => AllSquares.Where(p => IsQueen(board, p, player));

    private static bool CanMove(Board board, Player player) => Queens(board, player).Any(q => CanSlide(board, q));

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || ToMove(board) != player || Over(board)) return [];
        int firing = Firing(board);
        return firing >= 0 ? [firing] : Queens(board, player).Where(q => CanSlide(board, q)).ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board) || ToMove(board) != player || Over(board) || !IsSquare(from) || !IsQueen(board, from, player)) return [];
        int firing = Firing(board);
        return firing >= 0 && from != firing ? [] : Slides(board, from).ToList();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        Apply(board, from, to, player);
    }

    private static void Apply(Board board, int from, int to, Player player)
    {
        if (Firing(board) >= 0)
        {
            board.MakeMove(to, player, PieceType.Arrow);
            board.SetCount(ArrowCell, 0);
            board.SetCount(TurnCell, Other(player) == Black ? 1 : 0);
        }
        else
        {
            board.UndoMove(from);
            board.MakeMove(to, player, PieceType.Queen);
            board.SetCount(ArrowCell, to + 1);
        }
    }

    // ── Result ──────────────────────────────────────────────────────

    private static bool Over(Board board) => Result(board) != GameResult.InProgress;

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) => IsValidBoard(board) ? Result(board) : GameResult.InProgress;

    /// <summary>At the start of a turn, a side that can't move a queen has lost.</summary>
    private static GameResult Result(Board board)
    {
        if (Firing(board) >= 0) return GameResult.InProgress;
        var toMove = ToMove(board);
        if (CanMove(board, toMove)) return GameResult.InProgress;
        return toMove == White ? GameResult.OWins : GameResult.XWins;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Notation ────────────────────────────────────────────────────

    public string? Describe(Board before, Board after, int from, int to, Player mover) =>
        Firing(before) >= 0 ? $"arrow {MoveNotation.Square(after, to)}" : null;

    // ── Computer player ─────────────────────────────────────────────

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int s = Score(board);
        return maximizer == White ? s : -s;
    }

    private const int Unreached = 99;

    /// <summary>For every square, how many queen moves the nearest of <paramref name="player"/>'s queens needs to reach it.</summary>
    private static int[] QueenDistances(Board board, Player player)
    {
        var dist = new int[board.CellCount];
        Array.Fill(dist, Unreached);
        var frontier = new List<int>();
        foreach (int q in AllSquares) if (IsQueen(board, q, player)) { dist[q] = 0; frontier.Add(q); }
        for (int d = 1; frontier.Count > 0; d++)
        {
            var next = new List<int>();
            foreach (int from in frontier)
                foreach (var dir in Directions)
                    for (int p = Step(from, dir); p >= 0 && board[p] == Player.None; p = Step(p, dir))
                        if (dist[p] == Unreached) { dist[p] = d; next.Add(p); }
            frontier = next;
        }
        return dist;
    }

    /// <summary>
    /// From White's side: territory (empty squares one side's queens reach in fewer queen moves than the
    /// other's), then mobility, with a penalty for queens shut in. With the board split into separate areas,
    /// territory is close to how many moves each side has left, which is what decides the game.
    /// </summary>
    private static int Score(Board board)
    {
        var result = Result(board);
        if (result == GameResult.XWins) return 100_000;
        if (result == GameResult.OWins) return -100_000;
        var white = QueenDistances(board, White);
        var black = QueenDistances(board, Black);
        int territory = 0;
        foreach (int p in AllSquares)
        {
            if (board[p] != Player.None) continue;
            if (white[p] < black[p]) territory++;
            else if (black[p] < white[p]) territory--;
        }
        return territory * 10 + Mobility(board, White) - Mobility(board, Black);
    }

    /// <summary>Squares the side's queens can move to, with a heavy penalty for a queen that can't move at all.</summary>
    private static int Mobility(Board board, Player player)
    {
        int total = 0;
        foreach (int q in Queens(board, player))
        {
            int n = Slides(board, q).Count();
            total += n == 0 ? -40 : Math.Min(n, 20);
        }
        return total;
    }

    private readonly record struct Turn(int Queen, int To, int Arrow);

    /// <summary>Every whole turn for <paramref name="player"/>, each scored (from their side) once played.</summary>
    private static List<(Turn Turn, int Value)> ScoredTurns(Board board, Player player)
    {
        var turns = new List<(Turn, int)>();
        var work = board.Clone();
        foreach (int q in Queens(board, player).ToList())
            foreach (int to in Slides(board, q).ToList())
            {
                work.UndoMove(q);
                work.MakeMove(to, player, PieceType.Queen);
                foreach (int arrow in Slides(work, to).ToList())
                {
                    work.MakeMove(arrow, player, PieceType.Arrow);
                    work.SetCount(TurnCell, Other(player) == Black ? 1 : 0);
                    int s = Score(work);
                    turns.Add((new Turn(q, to, arrow), player == White ? s : -s));
                    work.UndoMove(arrow);
                    work.SetCount(TurnCell, player == Black ? 1 : 0);
                }
                work.UndoMove(to);
                work.MakeMove(q, player, PieceType.Queen);
            }
        return turns;
    }

    private static Board Played(Board board, Player player, Turn turn)
    {
        var copy = board.Clone();
        Apply(copy, turn.Queen, turn.To, player);
        Apply(copy, turn.To, turn.Arrow, player);
        return copy;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board) || ToMove(board) != player || Over(board)) return null;
        int firing = Firing(board);
        if (firing >= 0) return Encode(firing, ChooseArrow(board, player, firing, difficulty));

        var turn = ChooseTurn(board, player, difficulty);
        var afterQueen = board.Clone();
        Apply(afterQueen, turn.Queen, turn.To, player);
        lock (_planLock) _plan = (afterQueen, turn.Arrow);
        return Encode(turn.Queen, turn.To);
    }

    private static int Encode(int from, int to) => (from + 1) * 10000 + to;

    private Turn ChooseTurn(Board board, Player player, Difficulty difficulty)
    {
        var turns = ScoredTurns(board, player);
        if (difficulty == Difficulty.Easy)
        {
            // Easy plays a fair move, not the best: noise on every score, and now and then any move at all.
            if (_random.Next(4) == 0) return turns[_random.Next(turns.Count)].Turn;
            return turns.MaxBy(t => t.Value + _random.Next(60)).Turn;
        }
        if (difficulty == Difficulty.Medium) return Best(turns.Select(t => (t.Turn, t.Value)).ToList());

        // Hard looks at the other side's best answer to its most promising turns.
        var shortlist = turns.OrderByDescending(t => t.Value).Take(HardShortlist).ToList();
        var answered = new List<(Turn, int)>();
        foreach (var (t, v) in shortlist)
        {
            if (v >= 100_000) return t;
            var after = Played(board, player, t);
            var replies = ScoredTurns(after, Other(player));
            answered.Add((t, replies.Count == 0 ? 100_000 : -replies.Max(r => r.Value)));
        }
        return Best(answered);
    }

    /// <summary>How many of its best-looking turns Hard checks the other side's answers to.</summary>
    public const int HardShortlist = 14;

    private Turn Best(List<(Turn Turn, int Value)> turns)
    {
        int best = turns.Max(t => t.Value);
        var top = turns.Where(t => t.Value == best).ToList();
        return top[_random.Next(top.Count)].Turn;
    }

    /// <summary>The arrow planned with the queen's move, or (for a position it didn't plan) the best arrow from <paramref name="queen"/>.</summary>
    private int ChooseArrow(Board board, Player player, int queen, Difficulty difficulty)
    {
        lock (_planLock)
        {
            if (_plan is { } plan && SamePosition(plan.AfterQueen, board) && board[plan.Arrow] == Player.None) return plan.Arrow;
        }
        var arrows = Slides(board, queen).ToList();
        if (difficulty == Difficulty.Easy && _random.Next(4) == 0) return arrows[_random.Next(arrows.Count)];
        return arrows.MaxBy(a =>
        {
            var copy = board.Clone();
            Apply(copy, queen, a, player);
            int s = Score(copy);
            return (player == White ? s : -s) + (difficulty == Difficulty.Easy ? _random.Next(60) : 0);
        });
    }

    private static bool SamePosition(Board a, Board b)
    {
        if (a.CellCount != b.CellCount) return false;
        for (int i = 0; i < a.CellCount; i++)
            if (a[i] != b[i] || a.GetPiece(i) != b.GetPiece(i) || a.GetCount(i) != b.GetCount(i)) return false;
        return true;
    }

    // ── Prompts ─────────────────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || Over(board) || ToMove(board) != toMove) return null;
        return Firing(board) >= 0
            ? "Now fire an arrow from the queen you moved: any distance in a straight line, like a queen. It blocks that square for good."
            : "Move a queen like a chess queen, then fire an arrow from where it lands. The last player able to move wins.";
    }
}
