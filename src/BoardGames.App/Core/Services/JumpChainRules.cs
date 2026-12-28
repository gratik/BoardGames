using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// The shared engine of the alquerque-style games played on a graph of points (<see cref="IPointGraph"/>):
/// Alquerque and Kolowis Awithlaknannai.
/// <list type="bullet">
/// <item>A piece steps along a line to the next empty point (<see cref="CanStep"/> says which ways).</item>
/// <item>A piece may instead jump an enemy piece next to it along a line to the empty point straight
/// beyond, taking it, and must keep jumping with the same piece while it can. Capturing is compulsory.</item>
/// <item>A side with no pieces, or no move on its turn, loses. <see cref="DrawAfter"/> moves in a row
/// without a capture is a draw, or, where <see cref="MorePiecesWinAtLimit"/>, a win for the side with more pieces.</item>
/// </list>
/// The board's first cells keep <see cref="ChainCell"/> (the jumping piece's point + 1 part-way through
/// a chain), <see cref="QuietCell"/> (moves without a capture) and <see cref="TurnCell"/> (1 while O is
/// to move); the graph's points must not use them.
/// </summary>
public abstract class JumpChainRules : IGameRules, IAiMoveProvider, IPhaseDescriber
{
    public abstract GameType Type { get; }

    public const int ChainCell = 0, QuietCell = 1, TurnCell = 2;

    protected abstract IPointGraph Graph { get; }

    /// <summary>The board's size (cells a side).</summary>
    protected abstract int BoardSize { get; }

    protected abstract int DrawAfterMoves { get; }

    /// <summary>At the quiet-move limit, the side with more pieces wins instead of the game being drawn; level is still a draw.</summary>
    protected virtual bool MorePiecesWinAtLimit => false;

    /// <summary>Puts the pieces out at the start.</summary>
    protected abstract void SetUp(Board board);

    /// <summary>Whether a step (not a jump) from <paramref name="from"/> to <paramref name="to"/> is allowed.</summary>
    protected virtual bool CanStep(int from, int to, Player player) => true;

    /// <summary>A small bonus for where a piece stands, from its owner's side.</summary>
    protected virtual int Placement(int point, Player owner) => 0;

    /// <summary>The line under the board when there is nothing to capture.</summary>
    protected abstract string StepPrompt { get; }

    private readonly Random _random;
    private int[]? _points;

    protected JumpChainRules(Random random) => _random = random;

    private int[] AllPoints => _points ??= Graph.Points.ToArray();

    private bool IsValidBoard(Board board) => board.Size == BoardSize && board.Depth == 1;

    // ── State ───────────────────────────────────────────────────────

    public static Player ToMove(Board board) => board.GetCount(TurnCell) == 1 ? Player.O : Player.X;

    /// <summary>The point of the piece part-way through a chain of jumps, or -1.</summary>
    public static int Chaining(Board board) => board.GetCount(ChainCell) - 1;

    public static int Quiet(Board board) => board.GetCount(QuietCell);

    protected static Player Other(Player p) => p == Player.X ? Player.O : Player.X;

    public void InitializeBoard(Board board)
    {
        if (IsValidBoard(board)) SetUp(board);
    }

    // ── Moves ───────────────────────────────────────────────────────

    private IEnumerable<int> Jumps(Board board, int from, Player player) =>
        Graph.Jumps(from).Where(j => board[j.Over] == Other(player) && board[j.To] == Player.None).Select(j => j.To);

    private IEnumerable<int> Steps(Board board, int from, Player player) =>
        Graph.Neighbours(from).Where(n => board[n] == Player.None && CanStep(from, n, player));

    private bool CanCapture(Board board, Player player) => AllPoints.Any(p => board[p] == player && Jumps(board, p, player).Any());

    private IEnumerable<int> DestinationsOf(Board board, int from, Player player)
    {
        if (!Graph.IsPoint(from) || board[from] != player) return [];
        int chain = Chaining(board);
        if (chain >= 0) return from == chain ? Jumps(board, from, player) : [];
        return CanCapture(board, player) ? Jumps(board, from, player) : Steps(board, from, player);
    }

    private IReadOnlyList<int> MovesOf(Board board, Player player)
    {
        int chain = Chaining(board);
        if (chain >= 0) return Jumps(board, chain, player).Any() ? [chain] : [];
        bool forced = CanCapture(board, player);
        return AllPoints.Where(p => board[p] == player &&
            (forced ? Jumps(board, p, player) : Steps(board, p, player)).Any()).ToList();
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

    protected void Apply(Board board, int from, int to, Player player)
    {
        int over = Graph.Neighbours(from).Contains(to) ? -1 : Graph.Jumps(from).First(j => j.To == to).Over;
        board.UndoMove(from);
        board.MakeMove(to, player, PieceType.Pawn);
        if (over >= 0) board.UndoMove(over);
        bool chain = over >= 0 && Jumps(board, to, player).Any();
        board.SetCount(ChainCell, chain ? to + 1 : 0);
        board.SetCount(QuietCell, over >= 0 ? 0 : Quiet(board) + 1);
        bool oNext = chain ? player == Player.O : player == Player.X;
        board.SetCount(TurnCell, oNext ? 1 : 0);
    }

    // ── Result ──────────────────────────────────────────────────────

    private bool Over(Board board) => Result(board) != GameResult.InProgress;

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) => IsValidBoard(board) ? Result(board) : GameResult.InProgress;

    private GameResult Result(Board board)
    {
        var mover = ToMove(board);
        if (MovesOf(board, mover).Count == 0) return mover == Player.X ? GameResult.OWins : GameResult.XWins;
        if (Quiet(board) >= DrawAfterMoves)
        {
            if (!MorePiecesWinAtLimit) return GameResult.Draw;
            int x = AllPoints.Count(p => board[p] == Player.X), o = AllPoints.Count(p => board[p] == Player.O);
            return x > o ? GameResult.XWins : o > x ? GameResult.OWins : GameResult.Draw;
        }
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

    /// <summary>From X's side: pieces kept, pieces that threaten a jump, and where they stand.</summary>
    private int Score(Board board)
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
            if (Graph.Jumps(p).Any(j => board[j.Over] == Other(owner) && board[j.To] == Player.None)) s += sign * 15; // it threatens
            s += sign * Placement(p, owner);
        }
        return s;
    }

    /// <summary>How deep the computer looks at each level.</summary>
    protected virtual int Depth(Difficulty difficulty) => difficulty switch { Difficulty.Easy => 1, Difficulty.Medium => 3, _ => 5 };

    protected virtual (int From, int To)? ForcedWin(Board board, Player player) => null;

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var moves = AllMoves(board, player);
        if (moves.Count == 0) return null;
        if (difficulty == Difficulty.Easy && _random.Next(3) == 0) return Encode(moves[_random.Next(moves.Count)]);
        if (difficulty != Difficulty.Easy && moves.Count > 1 && ForcedWin(board, player) is { } win)
        {
            _random.Next(1); // Keep one tie-break draw per move in seeded matches.
            return Encode(win);
        }
        int depth = Depth(difficulty);
        int best = int.MinValue;
        var bestMoves = new List<(int, int)>();
        foreach (var m in moves)
        {
            var copy = board.Clone();
            Apply(copy, m.From, m.To, player);
            int v = Search(copy, Chaining(copy) >= 0 ? depth : depth - 1, int.MinValue + 1, int.MaxValue - 1, player, QuiescencePlies);
            if (v > best) { best = v; bestMoves.Clear(); }
            if (v == best) bestMoves.Add(m);
        }
        return Encode(bestMoves[_random.Next(bestMoves.Count)]);
    }

    private static int Encode((int From, int To) m) => (m.From + 1) * 10000 + m.To;

    protected List<(int From, int To)> AllMoves(Board board, Player p)
    {
        if (ToMove(board) != p || Quiet(board) >= DrawAfterMoves) return [];
        int chain = Chaining(board);
        if (chain >= 0) return Jumps(board, chain, p).Select(t => (chain, t)).ToList();

        // Decide compulsory capture once for the whole side, including at search nodes.
        var moves = new List<(int, int)>();
        foreach (int f in AllPoints)
            if (board[f] == p)
                foreach (var jump in Graph.Jumps(f))
                    if (board[jump.Over] == Other(p) && board[jump.To] == Player.None)
                        moves.Add((f, jump.To));
        if (moves.Count != 0) return moves;
        foreach (int f in AllPoints)
            if (board[f] == p)
                foreach (int t in Steps(board, f, p)) moves.Add((f, t));
        return moves;
    }

    /// <summary>How many forced captures past the search depth the computer still follows.</summary>
    private const int QuiescencePlies = 6;

    private int Search(Board board, int depth, int alpha, int beta, Player me, int quiescence)
    {
        // At the depth limit, a capture the side to move is forced to make is played out (up to a few),
        // so an even trade isn't scored as a piece lost.
        if (depth <= 0 && !Over(board) && quiescence > 0 && CanCapture(board, ToMove(board)))
        {
            depth = 1;
            quiescence--;
        }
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
            int v = Search(copy, Chaining(copy) >= 0 ? depth : depth - 1, alpha, beta, me, quiescence);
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
        return StepPrompt;
    }
}
