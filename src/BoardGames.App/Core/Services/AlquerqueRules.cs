using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Alquerque (from the Arabic <em>al-qirkat</em>), the ancestor of draughts, as Alfonso X's <em>Libro de los
/// juegos</em> (1283) gives it and R. C. Bell's rules play it: 12 pieces each on the 5×5 alquerque board
/// (<see cref="AlquerqueGrid"/>).
/// <list type="bullet">
/// <item>Each side fills its two nearest rows and the two points on its right of the middle row,
/// leaving only the centre empty. X starts at the bottom and moves first.</item>
/// <item>A piece steps along a line to the next empty point: forward, diagonally forward or sideways,
/// never back.</item>
/// <item>A piece may instead jump an enemy piece next to it along a line (in any direction, back
/// included) to the empty point straight beyond, taking it, and must keep jumping with the same piece
/// while it can. Capturing is compulsory: a side that can capture must.</item>
/// <item>A side with no pieces, or no move on its turn, loses. 50 moves in a row without a capture
/// is a draw.</item>
/// </list>
///
/// Board cells: a 6×6 grid, the board in its bottom-left 5×5 (points a1–e5, like Bagh Chal). The
/// top row keeps <see cref="ChainCell"/> (the jumping piece's point + 1 part-way through a chain),
/// <see cref="QuietCell"/> (moves without a capture) and <see cref="TurnCell"/> (1 while O is to move).
/// </summary>
public sealed class AlquerqueRules : IGameRules, IAiMoveProvider, IPhaseDescriber
{
    public GameType Type => GameType.Alquerque;

    public const int BoardDimension = 6, Columns = 5, Points = 5;
    public const int ChainCell = 0, QuietCell = 1, TurnCell = 2;
    public const int PiecesEach = 12, DrawAfter = 50;

    public static readonly AlquerqueGrid Grid = new(Points, BoardDimension, firstRow: 1);
    private static readonly int[] AllPoints = Grid.Points.ToArray();

    private readonly Random _random;

    public AlquerqueRules() : this(new Random()) { }

    public AlquerqueRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == BoardDimension && board.Depth == 1;

    private static int Row(int cell) => cell / BoardDimension;
    private static int At(int row, int col) => (row + 1) * BoardDimension + col;

    // ── State ───────────────────────────────────────────────────────

    public static Player ToMove(Board board) => board.GetCount(TurnCell) == 1 ? Player.O : Player.X;

    /// <summary>The point of the piece part-way through a chain of jumps, or -1.</summary>
    public static int Chaining(Board board) => board.GetCount(ChainCell) - 1;

    public static int Quiet(Board board) => board.GetCount(QuietCell);

    private static Player Other(Player p) => p == Player.X ? Player.O : Player.X;

    /// <summary>Which way is forward: X starts at the bottom and moves up the board (to lower rows), O down.</summary>
    private static int Forward(Player p) => p == Player.X ? -1 : 1;

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        for (int col = 0; col < Points; col++)
        {
            board.MakeMove(At(0, col), Player.O, PieceType.Pawn);
            board.MakeMove(At(1, col), Player.O, PieceType.Pawn);
            board.MakeMove(At(3, col), Player.X, PieceType.Pawn);
            board.MakeMove(At(4, col), Player.X, PieceType.Pawn);
        }
        // The middle row: each side's two points on its right (X faces up the board, O down it).
        board.MakeMove(At(2, 3), Player.X, PieceType.Pawn);
        board.MakeMove(At(2, 4), Player.X, PieceType.Pawn);
        board.MakeMove(At(2, 0), Player.O, PieceType.Pawn);
        board.MakeMove(At(2, 1), Player.O, PieceType.Pawn);
    }

    // ── Moves ───────────────────────────────────────────────────────

    private static IEnumerable<int> Jumps(Board board, int from, Player player) =>
        Grid.Jumps(from).Where(j => board[j.Over] == Other(player) && board[j.To] == Player.None).Select(j => j.To);

    private static IEnumerable<int> Steps(Board board, int from, Player player) =>
        Grid.Neighbours(from).Where(n => board[n] == Player.None && (Row(n) - Row(from)) * Forward(player) >= 0);

    private static bool CanCapture(Board board, Player player) => AllPoints.Any(p => board[p] == player && Jumps(board, p, player).Any());

    private static IEnumerable<int> DestinationsOf(Board board, int from, Player player)
    {
        if (!Grid.IsPoint(from) || board[from] != player) return [];
        int chain = Chaining(board);
        if (chain >= 0) return from == chain ? Jumps(board, from, player) : [];
        return CanCapture(board, player) ? Jumps(board, from, player) : Steps(board, from, player);
    }

    private static IReadOnlyList<int> MovesOf(Board board, Player player) =>
        AllPoints.Where(p => board[p] == player && DestinationsOf(board, p, player).Any()).ToList();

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
        bool capture = !Grid.Neighbours(from).Contains(to);
        board.UndoMove(from);
        board.MakeMove(to, player, PieceType.Pawn);
        if (capture) board.UndoMove(from + (to - from) / 2);
        bool chain = capture && Jumps(board, to, player).Any();
        board.SetCount(ChainCell, chain ? to + 1 : 0);
        board.SetCount(QuietCell, capture ? 0 : Quiet(board) + 1);
        bool oNext = chain ? player == Player.O : player == Player.X;
        board.SetCount(TurnCell, oNext ? 1 : 0);
    }

    // ── Result ──────────────────────────────────────────────────────

    private static bool Over(Board board) => Result(board) != GameResult.InProgress;

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) => IsValidBoard(board) ? Result(board) : GameResult.InProgress;

    private static GameResult Result(Board board)
    {
        var mover = ToMove(board);
        if (MovesOf(board, mover).Count == 0) return mover == Player.X ? GameResult.OWins : GameResult.XWins;
        if (Quiet(board) >= DrawAfter) return GameResult.Draw;
        return GameResult.InProgress;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer player ─────────────────────────────────────────────

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int s = Score(board);
        return maximizer == Player.X ? s : -s;
    }

    /// <summary>
    /// From X's side: pieces kept, then pieces that can't be jumped. Advancing counts for little, since a
    /// piece can't come back and one on the far row can only move sideways.
    /// </summary>
    private static int Score(Board board)
    {
        var result = Result(board);
        if (result == GameResult.Draw) return 0;
        if (result == GameResult.XWins) return 100_000;
        if (result == GameResult.OWins) return -100_000;
        int s = 0;
        foreach (int p in AllPoints)
        {
            var owner = board[p];
            if (owner == Player.None) continue;
            int sign = owner == Player.X ? 1 : -1;
            s += sign * 100;
            if (Grid.Jumps(p).Any(j => board[j.Over] == Other(owner) && board[j.To] == Player.None)) s += sign * 15; // it threatens
            int back = owner == Player.X ? Row(p) - 1 : Points - Row(p);                // rows behind it: 0 on the far row
            s += sign * Math.Min(back, 2) * 3;                                              // keep some room to move
        }
        return s;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var moves = AllMoves(board, player);
        if (moves.Count == 0) return null;
        if (difficulty == Difficulty.Easy && _random.Next(3) == 0) return Encode(moves[_random.Next(moves.Count)]);
        int depth = difficulty switch { Difficulty.Easy => 1, Difficulty.Medium => 3, _ => 5 };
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
            int s = Score(board);
            if (s is 100_000 or -100_000) s += Math.Sign(s) * depth; // win sooner, lose later
            return me == Player.X ? s : -s;
        }
        var toMove = ToMove(board);
        bool maximise = toMove == me;
        int best = maximise ? int.MinValue + 1 : int.MaxValue - 1;
        foreach (var m in AllMoves(board, toMove))
        {
            var copy = board.Clone();
            Apply(copy, m.From, m.To, toMove);
            // A jump that carries on is the same turn, so it doesn't use up depth.
            int v = Search(copy, Chaining(copy) >= 0 ? depth : depth - 1, alpha, beta, me);
            if (maximise) { best = Math.Max(best, v); alpha = Math.Max(alpha, v); }
            else { best = Math.Min(best, v); beta = Math.Min(beta, v); }
            if (alpha >= beta) break;
        }
        return best;
    }

    // ── Prompts ─────────────────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || Over(board) || ToMove(board) != toMove) return null;
        if (Chaining(board) >= 0) return "Keep jumping: the same piece must take again.";
        if (CanCapture(board, toMove)) return "You must capture: jump an enemy piece next to yours, along a line.";
        return "Move a piece one step along a line: forward, diagonally forward or sideways, never back.";
    }
}
