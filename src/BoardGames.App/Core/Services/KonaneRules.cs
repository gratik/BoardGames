using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Kōnane, Hawaiian checkers: black lava against white coral on a board that starts full.
/// <list type="bullet">
/// <item>The stones fill the board in a checkerboard. Black (X) begins by lifting one of its own
/// stones from the centre or a corner; White then lifts one of its own next to the hole.</item>
/// <item>From then on every move is a capture: a stone jumps an enemy stone next to it (along a row
/// or column, never diagonally) into the empty point beyond, and may carry on jumping in the same
/// direction, taking a stone each time, stopping wherever its player likes.</item>
/// <item>The first player who can't move loses: the last to move wins.</item>
/// </list>
///
/// Board cells: an (N+1)×(N+1) grid for an N×N board (6, 8 or 10), the board in its bottom-left N×N
/// (<see cref="BoardShape"/> keeps N columns in play), so the points read a1 upwards. The top row keeps
/// <see cref="TurnCell"/> (1 while White is to move). A lift is a move from -1; a jump of any length is
/// one move from its start to where it stops.
/// </summary>
public sealed class KonaneRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.Konane;

    public const int TurnCell = 0;
    public const Player Black = Player.X, White = Player.O;

    /// <summary>The board sizes, as the rules choice gives them (the grid is one bigger, for the counting row).</summary>
    public static readonly IReadOnlyList<(string Name, int Points)> Sizes = [("8×8", 8), ("6×6", 6), ("10×10", 10)];

    public static int GridSize(int points) => points + 1;

    private readonly Random _random;

    public KonaneRules() : this(new Random()) { }

    public KonaneRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Depth == 1 && Sizes.Any(s => GridSize(s.Points) == board.Size);

    /// <summary>The board's width in points.</summary>
    public static int Points(Board board) => board.Size - 1;

    // ── Geometry ────────────────────────────────────────────────────

    /// <summary>Whether a cell of a grid <paramref name="size"/> wide is on the board (rows 1 to N, columns 0 to N−1).</summary>
    public static bool IsPoint(int cell, int size) => cell / size >= 1 && cell % size < size - 1 && cell < size * size;

    private static int Cell(int size, int row, int col) => (row + 1) * size + col;

    private static IEnumerable<int> AllPoints(int size)
    {
        for (int r = 0; r < size - 1; r++)
            for (int c = 0; c < size - 1; c++) yield return Cell(size, r, c);
    }

    /// <summary>Black's stones start where row + column (counted on the board) is even; so do the top-left and bottom-right corners.</summary>
    private static Player StartingOwner(int size, int cell) => ((cell / size - 1) + cell % size) % 2 == 0 ? Black : White;

    private static readonly (int Dr, int Dc)[] Directions = [(-1, 0), (1, 0), (0, -1), (0, 1)];

    private static int Step(int size, int cell, int dr, int dc)
    {
        int r = cell / size - 1 + dr, c = cell % size + dc, n = size - 1;
        return r >= 0 && r < n && c >= 0 && c < n ? Cell(size, r, c) : -1;
    }

    // ── State ───────────────────────────────────────────────────────

    public static Player ToMove(Board board) => board.GetCount(TurnCell) == 1 ? White : Black;

    private static Player Other(Player p) => p == Black ? White : Black;

    private static int Holes(Board board) => AllPoints(board.Size).Count(p => board[p] == Player.None);

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (int p in AllPoints(board.Size)) board.MakeMove(p, StartingOwner(board.Size, p), PieceType.Pawn);
    }

    // ── Moves ───────────────────────────────────────────────────────

    /// <summary>Black's opening lift: one of its own stones from the centre 2×2 or a corner.</summary>
    private static IEnumerable<int> OpeningLifts(Board board)
    {
        int n = Points(board), size = board.Size, lo = n / 2 - 1, hi = n / 2;
        int[] candidates = [Cell(size, 0, 0), Cell(size, 0, n - 1), Cell(size, n - 1, 0), Cell(size, n - 1, n - 1),
            Cell(size, lo, lo), Cell(size, lo, hi), Cell(size, hi, lo), Cell(size, hi, hi)];
        return candidates.Where(p => board[p] == Black);
    }

    /// <summary>White's answering lift: one of its own stones next to the hole.</summary>
    private static IEnumerable<int> AnsweringLifts(Board board)
    {
        int hole = AllPoints(board.Size).First(p => board[p] == Player.None);
        return Directions.Select(d => Step(board.Size, hole, d.Dr, d.Dc)).Where(p => p >= 0 && board[p] == White);
    }

    /// <summary>Where a stone on <paramref name="from"/> can stop: two, four, six… points along a line, over an enemy stone each time.</summary>
    private static IEnumerable<int> Jumps(Board board, int from, Player player)
    {
        foreach (var (dr, dc) in Directions)
        {
            int at = from;
            while (true)
            {
                int over = Step(board.Size, at, dr, dc);
                if (over < 0 || board[over] != Other(player)) break;
                int land = Step(board.Size, over, dr, dc);
                if (land < 0 || board[land] != Player.None) break;
                yield return land;
                at = land;
            }
        }
    }

    private static bool Lifting(Board board) => Holes(board) < 2;

    private static IReadOnlyList<int> MovesOf(Board board, Player player)
    {
        if (Lifting(board)) return [-1];
        return AllPoints(board.Size).Where(p => board[p] == player && Jumps(board, p, player).Any()).ToList();
    }

    private static IEnumerable<int> DestinationsOf(Board board, int from, Player player)
    {
        if (from == -1)
            return !Lifting(board) ? [] : Holes(board) == 0 ? OpeningLifts(board) : AnsweringLifts(board);
        if (Lifting(board) || !IsPoint(from, board.Size) || board[from] != player) return [];
        return Jumps(board, from, player);
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        !IsValidBoard(board) || ToMove(board) != player || Over(board) ? [] : MovesOf(board, player);

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        !IsValidBoard(board) || ToMove(board) != player || Over(board) ? [] : DestinationsOf(board, from, player).ToList();

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        Apply(board, from, to, player);
    }

    private static void Apply(Board board, int from, int to, Player player)
    {
        if (from == -1) board.UndoMove(to);
        else
        {
            int size = board.Size;
            int dr = Math.Sign(to / size - from / size), dc = Math.Sign(to % size - from % size);
            for (int at = from; at != to; at = Step(size, Step(size, at, dr, dc), dr, dc))
                board.UndoMove(Step(size, at, dr, dc));
            board.UndoMove(from);
            board.MakeMove(to, player, PieceType.Pawn);
        }
        board.SetCount(TurnCell, player == Black ? 1 : 0);
    }

    // ── Result ──────────────────────────────────────────────────────

    private static bool Over(Board board) => Result(board) != GameResult.InProgress;

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) => IsValidBoard(board) ? Result(board) : GameResult.InProgress;

    private static GameResult Result(Board board)
    {
        var mover = ToMove(board);
        return MovesOf(board, mover).Count == 0 ? (mover == Black ? GameResult.OWins : GameResult.XWins) : GameResult.InProgress;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer player ─────────────────────────────────────────────

    /// <summary>How many jumps (counting each stopping point) a side has.</summary>
    private static int Mobility(Board board, Player player) =>
        AllPoints(board.Size).Where(p => board[p] == player).Sum(p => Jumps(board, p, player).Count());

    public int HeuristicEvaluate(Board board, Player maximizer) => Score(board, maximizer);

    /// <summary>Mobility is everything: the last to move wins, so count moves, mine against theirs.</summary>
    private static int Score(Board board, Player me)
    {
        var result = Result(board);
        if (result == GameResult.XWins) return me == Black ? 100_000 : -100_000;
        if (result == GameResult.OWins) return me == White ? 100_000 : -100_000;
        return Mobility(board, me) * 10 - Mobility(board, Other(me)) * 12;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var moves = AllMoves(board, player);
        if (moves.Count == 0) return null;
        if (difficulty == Difficulty.Easy && _random.Next(3) == 0) return Encode(moves[_random.Next(moves.Count)]);
        int baseDepth = difficulty switch { Difficulty.Easy => 1, Difficulty.Medium => 2, _ => 4 };
        // Late in the game there are few moves, so look further ahead.
        int depth = baseDepth + (moves.Count <= 4 ? 2 : 0);
        int best = int.MinValue;
        var bestMoves = new List<(int, int)>();
        foreach (var m in moves)
        {
            var copy = board.Clone();
            Apply(copy, m.From, m.To, player);
            int v = Search(copy, depth - 1, int.MinValue + 1, int.MaxValue - 1, player);
            if (v > best) { best = v; bestMoves.Clear(); }
            if (v == best) bestMoves.Add(m);
        }
        return Encode(bestMoves[_random.Next(bestMoves.Count)]);
    }

    private static int Encode((int From, int To) m) => (m.From + 1) * 10000 + m.To;

    private static List<(int From, int To)> AllMoves(Board board, Player p) =>
        Over(board) || ToMove(board) != p ? [] : MovesOf(board, p).SelectMany(f => DestinationsOf(board, f, p).Select(t => (f, t))).ToList();

    private static int Search(Board board, int depth, int alpha, int beta, Player me)
    {
        if (depth <= 0 || Over(board))
        {
            int s = Score(board, me);
            if (s is 100_000 or -100_000) s += Math.Sign(s) * depth; // win sooner, lose later
            return s;
        }
        var toMove = ToMove(board);
        bool maximise = toMove == me;
        int best = maximise ? int.MinValue + 1 : int.MaxValue - 1;
        foreach (var m in AllMoves(board, toMove))
        {
            var copy = board.Clone();
            Apply(copy, m.From, m.To, toMove);
            int v = Search(copy, depth - 1, alpha, beta, me);
            if (maximise) { best = Math.Max(best, v); alpha = Math.Max(alpha, v); }
            else { best = Math.Min(best, v); beta = Math.Min(beta, v); }
            if (alpha >= beta) break;
        }
        return best;
    }

    // ── Prompts and notation ────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || Over(board) || ToMove(board) != toMove) return null;
        int holes = Holes(board);
        if (holes == 0) return "Black: lift one of your stones from the centre or a corner to begin.";
        if (holes == 1) return "White: lift one of your stones next to the hole.";
        return "Jump an enemy stone along a row or column into the hole beyond. You may keep going in the same direction. If you can't jump, you lose.";
    }

    /// <summary>Lifts read "d5 lifted"; jumps use the default, e.g. "d3×d7".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover) =>
        from == -1 ? $"{MoveNotation.Square(after, to)} lifted" : null;
}
