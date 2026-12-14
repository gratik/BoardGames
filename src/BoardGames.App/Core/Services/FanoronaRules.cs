using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Fanorona, Madagascar's national game: 22 pieces each on the alquerque grid stretched to 5 rows of 9
/// (<see cref="AlquerqueGrid"/>). White (X) starts on the bottom two rows and moves first; the middle
/// row alternates, leaving only the centre empty.
/// <list type="bullet">
/// <item>A piece moves one step along a line to an empty point.</item>
/// <item>It captures by <em>approach</em> (stepping up to an enemy piece: that piece and every enemy piece
/// straight behind it, unbroken, are taken) or by <em>withdrawal</em> (stepping straight away from an
/// enemy piece next to it: that piece and the unbroken line behind it are taken). If a step does both,
/// the player picks which line to take.</item>
/// <item>Capturing is compulsory: a side that can capture must, though it picks which capture.</item>
/// <item>After a capture the same piece may capture again, and again, but never in the same direction
/// as its last step, nor onto a point it has already visited this turn. Carrying on is optional
/// ("Stop capturing"). On the very first turn of the game only one capture is allowed.</item>
/// <item>Taking every enemy piece wins; a side with no move loses; 50 moves without a capture draw.</item>
/// </list>
///
/// Board cells: a 9×9 grid, the board in its bottom 5 rows (a1–i5). Row 0 keeps the turn's state:
/// <see cref="ChainCell"/> (the capturing piece's point + 1 while it may carry on),
/// <see cref="DirectionCell"/> (its last step's direction + 1), <see cref="VisitedCell"/> and
/// <see cref="VisitedHighCell"/> (the points it has visited, as bits), <see cref="ChoiceCell"/> (1 while
/// the player must pick approach or withdrawal), <see cref="TurnCell"/> (1 while Black is to move),
/// <see cref="QuietCell"/> and <see cref="OpenedCell"/> (1 once the first turn is over).
/// Picking a line is a move from -1 onto its nearest piece; stopping is <see cref="StopFrom"/>.
/// </summary>
public sealed class FanoronaRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.Fanorona;

    public const int Size = 9, Columns = 9, Rows = 5, FirstRow = 4;
    public const int ChainCell = 0, DirectionCell = 1, VisitedCell = 2, VisitedHighCell = 3, ChoiceCell = 4, TurnCell = 5, QuietCell = 6, OpenedCell = 7;
    public const int PiecesEach = 22, DrawAfter = 50;
    public const int StopFrom = 200_000;
    public const Player White = Player.X, Black = Player.O;

    public static readonly AlquerqueGrid Grid = new(Rows, Size, FirstRow, Columns);
    private static readonly int[] AllPoints = Grid.Points.ToArray();

    private static readonly (int dr, int dc)[] AllDirections = [(-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (-1, 1), (1, -1), (1, 1)];

    private readonly Random _random;

    public FanoronaRules() : this(new Random()) { }

    public FanoronaRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    private static int At(int row, int col) => (FirstRow + row) * Size + col;

    // ── State ───────────────────────────────────────────────────────

    public static Player ToMove(Board board) => board.GetCount(TurnCell) == 1 ? Black : White;

    /// <summary>The point of the piece that may carry on capturing, or -1.</summary>
    public static int Chaining(Board board) => board.GetCount(ChainCell) - 1;

    public static bool Choosing(Board board) => board.GetCount(ChoiceCell) == 1;

    private static (int dr, int dc)? LastDirection(Board board) =>
        board.GetCount(DirectionCell) is var d and > 0 ? AllDirections[d - 1] : null;

    private static int PointIndex(int cell) => (cell / Size - FirstRow) * Columns + cell % Size;

    private static bool Visited(Board board, int cell)
    {
        int k = PointIndex(cell);
        return k < 30 ? (board.GetCount(VisitedCell) >> k & 1) == 1 : (board.GetCount(VisitedHighCell) >> (k - 30) & 1) == 1;
    }

    private static void Visit(Board board, int cell)
    {
        int k = PointIndex(cell);
        if (k < 30) board.SetCount(VisitedCell, board.GetCount(VisitedCell) | 1 << k);
        else board.SetCount(VisitedHighCell, board.GetCount(VisitedHighCell) | 1 << (k - 30));
    }

    private static Player Other(Player p) => p == White ? Black : White;

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        for (int c = 0; c < Columns; c++)
        {
            board.MakeMove(At(0, c), Black, PieceType.Pawn);
            board.MakeMove(At(1, c), Black, PieceType.Pawn);
            board.MakeMove(At(3, c), White, PieceType.Pawn);
            board.MakeMove(At(4, c), White, PieceType.Pawn);
            // The middle row alternates from Black on the left, with the centre left empty.
            if (c != Columns / 2) board.MakeMove(At(2, c), (c < Columns / 2 ? c : c - 1) % 2 == 0 ? Black : White, PieceType.Pawn);
        }
    }

    // ── Moves ───────────────────────────────────────────────────────

    private static (int dr, int dc) Direction(int from, int to) => (to / Size - from / Size, to % Size - from % Size);

    private static (int dr, int dc) Reverse((int dr, int dc) d) => (-d.dr, -d.dc);

    /// <summary>The first enemy piece taken by approach and by withdrawal on the step from → to, or -1 for none.</summary>
    private static (int Approach, int Withdrawal) Targets(Board board, int from, int to, Player player)
    {
        var d = Direction(from, to);
        int a = Grid.Step(to, d), w = Grid.Step(from, Reverse(d));
        return (a >= 0 && board[a] == Other(player) ? a : -1, w >= 0 && board[w] == Other(player) ? w : -1);
    }

    private static bool Captures(Board board, int from, int to, Player player)
    {
        var (a, w) = Targets(board, from, to, player);
        return a >= 0 || w >= 0;
    }

    /// <summary>Steps from <paramref name="from"/> to an empty neighbour, keeping to the chain's rules mid-turn.</summary>
    private static IEnumerable<int> Steps(Board board, int from)
    {
        bool chain = Chaining(board) >= 0;
        var last = LastDirection(board);
        foreach (var d in Grid.Directions(from))
        {
            int to = Grid.Step(from, d);
            if (to < 0 || board[to] != Player.None) continue;
            if (chain && (d == last || Visited(board, to))) continue;
            yield return to;
        }
    }

    private static bool CanCapture(Board board, Player player) =>
        AllPoints.Any(p => board[p] == player && Steps(board, p).Any(t => Captures(board, p, t, player)));

    /// <param name="mustCapture">Whether the player has a capture somewhere (worked out once per position by <see cref="MovesOf"/>).</param>
    private static IEnumerable<int> DestinationsOf(Board board, int from, Player player, bool? mustCapture = null)
    {
        if (from == StopFrom) return Chaining(board) >= 0 && !Choosing(board) ? [0] : [];
        if (Choosing(board))
        {
            if (from != -1) return [];
            int at = Chaining(board), was = Grid.Step(at, Reverse(LastDirection(board)!.Value));
            var (a, w) = Targets(board, was, at, player);
            return new[] { a, w }.Where(t => t >= 0);
        }
        if (!Grid.IsPoint(from) || board[from] != player) return [];
        int chain = Chaining(board);
        if (chain >= 0) return from == chain ? Steps(board, from).Where(t => Captures(board, from, t, player)) : [];
        return mustCapture ?? CanCapture(board, player) ? Steps(board, from).Where(t => Captures(board, from, t, player)) : Steps(board, from);
    }

    private static IReadOnlyList<int> MovesOf(Board board, Player player)
    {
        if (Choosing(board)) return [-1];
        bool mustCapture = Chaining(board) < 0 && CanCapture(board, player);
        return AllPoints.Where(p => board[p] == player && DestinationsOf(board, p, player, mustCapture).Any()).ToList();
    }

    /// <summary>
    /// Whether the player has any move, cheaply: mid-turn there is always one (a chain only carries on
    /// while it can capture), and otherwise any piece next to an empty point can move or capture.
    /// </summary>
    private static bool HasMove(Board board, Player player) =>
        Choosing(board) || Chaining(board) >= 0 || AllPoints.Any(p => board[p] == player && Grid.Neighbours(p).Any(n => board[n] == Player.None));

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
        if (from == StopFrom) { EndTurn(board, player, captured: true); return; }
        if (from == -1)
        {
            // The player picked a line: the approach target lies ahead of the piece, the withdrawal target behind where it came from.
            var d = LastDirection(board)!.Value;
            int at = Chaining(board);
            board.SetCount(ChoiceCell, 0);
            TakeLine(board, to, Grid.Step(at, d) == to ? d : Reverse(d), player);
            CarryOn(board, at, player);
            return;
        }

        var (approach, withdrawal) = Targets(board, from, to, player);
        board.UndoMove(from);
        board.MakeMove(to, player, PieceType.Pawn);
        if (approach < 0 && withdrawal < 0) { EndTurn(board, player, captured: false); return; }

        var dir = Direction(from, to);
        board.SetCount(DirectionCell, Array.IndexOf(AllDirections, dir) + 1);
        if (Chaining(board) < 0) Visit(board, from);
        Visit(board, to);
        board.SetCount(ChainCell, to + 1);
        if (approach >= 0 && withdrawal >= 0) { board.SetCount(ChoiceCell, 1); return; }
        if (approach >= 0) TakeLine(board, approach, dir, player);
        else TakeLine(board, withdrawal, Reverse(dir), player);
        CarryOn(board, to, player);
    }

    /// <summary>Takes the enemy piece on <paramref name="first"/> and every enemy piece straight on behind it, until a gap or a friend.</summary>
    private static void TakeLine(Board board, int first, (int dr, int dc) d, Player player)
    {
        for (int p = first; p >= 0 && board[p] == Other(player); p = Grid.Step(p, d)) board.UndoMove(p);
    }

    /// <summary>After a capture: keep the turn if the piece can capture again (never on the game's first turn), else end it.</summary>
    private static void CarryOn(Board board, int at, Player player)
    {
        board.SetCount(QuietCell, 0);
        bool firstTurn = board.GetCount(OpenedCell) == 0;
        bool more = !firstTurn && AllPoints.Any(p => board[p] == Other(player)) && Steps(board, at).Any(t => Captures(board, at, t, player));
        if (!more) EndTurn(board, player, captured: true);
    }

    private static void EndTurn(Board board, Player player, bool captured)
    {
        foreach (int cell in new[] { ChainCell, DirectionCell, VisitedCell, VisitedHighCell, ChoiceCell }) board.SetCount(cell, 0);
        board.SetCount(QuietCell, captured ? 0 : board.GetCount(QuietCell) + 1);
        board.SetCount(OpenedCell, 1);
        board.SetCount(TurnCell, player == White ? 1 : 0);
    }

    // ── Result ──────────────────────────────────────────────────────

    private static bool Over(Board board) => Result(board) != GameResult.InProgress;

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) => IsValidBoard(board) ? Result(board) : GameResult.InProgress;

    private static GameResult Result(Board board)
    {
        if (!AllPoints.Any(p => board[p] == White)) return GameResult.OWins;
        if (!AllPoints.Any(p => board[p] == Black)) return GameResult.XWins;
        var mover = ToMove(board);
        if (!HasMove(board, mover)) return mover == White ? GameResult.OWins : GameResult.XWins;
        if (board.GetCount(QuietCell) >= DrawAfter) return GameResult.Draw;
        return GameResult.InProgress;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer player ─────────────────────────────────────────────

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int s = Score(board);
        return maximizer == White ? s : -s;
    }

    /// <summary>
    /// From White's side: pieces, a little for points with diagonals (more ways to move and take), and for
    /// the side ahead, closing in on what the other side has left.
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
            if (board[p] == Player.None) continue;
            int v = 100 + (Grid.HasDiagonals(p) ? 4 : 0);
            s += board[p] == White ? v : -v;
        }
        // The side ahead hunts: without this, Medium against Medium shuffled to the 50-move draw in
        // 39 games of 40, six pieces against one. With it, all 40 were won, and Hard still beat Medium.
        int m = Material(board);
        if (m != 0) s -= Math.Sign(m) * Hunt(board, m > 0 ? White : Black) * HuntWeight;
        return s;
    }

    private const int HuntWeight = 12;

    /// <summary>How far the side behind's pieces are from the side ahead's: the sum, over each of them, of the steps to the nearest hunter.</summary>
    private static int Hunt(Board board, Player hunter)
    {
        int total = 0;
        foreach (int p in AllPoints)
        {
            if (board[p] == Player.None || board[p] == hunter) continue;
            int nearest = int.MaxValue;
            foreach (int q in AllPoints)
            {
                if (board[q] != hunter) continue;
                int d = Math.Max(Math.Abs(p / Size - q / Size), Math.Abs(p % Size - q % Size));
                if (d < nearest) nearest = d;
            }
            total += nearest;
        }
        return total;
    }

    /// <summary>White's pieces less Black's.</summary>
    private static int Material(Board board)
    {
        int m = 0;
        foreach (int p in AllPoints) m += board[p] == White ? 1 : board[p] == Black ? -1 : 0;
        return m;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var moves = AllMoves(board, player);
        if (moves.Count == 0) return null;
        if (difficulty == Difficulty.Easy && _random.Next(3) == 0) return Encode(moves[_random.Next(moves.Count)]);
        int depth = difficulty switch { Difficulty.Easy => 1, Difficulty.Medium => 2, _ => 4 };
        int best = int.MinValue;
        var bestMoves = new List<(int, int)>();
        foreach (var m in moves)
        {
            var copy = board.Clone();
            Apply(copy, m.From, m.To, player);
            int v = Search(copy, SameTurn(copy, player) ? depth : depth - 1, int.MinValue + 1, int.MaxValue - 1, player);
            if (v > best) { best = v; bestMoves.Clear(); }
            if (v == best) bestMoves.Add(m);
        }
        return Encode(bestMoves[_random.Next(bestMoves.Count)]);
    }

    private static bool SameTurn(Board board, Player player) => ToMove(board) == player && !Over(board);

    private static int Encode((int From, int To) m) => (m.From + 1) * 10000 + m.To;

    private static List<(int From, int To)> AllMoves(Board board, Player p)
    {
        if (Over(board) || ToMove(board) != p) return [];
        bool mustCapture = Chaining(board) < 0 && !Choosing(board) && CanCapture(board, p);
        var moves = MovesOf(board, p).SelectMany(f => DestinationsOf(board, f, p, mustCapture).Select(t => (f, t))).ToList();
        if (DestinationsOf(board, StopFrom, p).Any()) moves.Add((StopFrom, 0));
        return moves;
    }

    private static int Search(Board board, int depth, int alpha, int beta, Player me)
    {
        if (depth <= 0 || Over(board))
        {
            int s = Score(board);
            if (s is 100_000 or -100_000) s += Math.Sign(s) * depth; // win sooner, lose later
            return me == White ? s : -s;
        }
        var toMove = ToMove(board);
        bool maximise = toMove == me;
        int best = maximise ? int.MinValue + 1 : int.MaxValue - 1;
        // Try the moves that leave the mover most material first, so alpha-beta cuts sooner.
        var children = AllMoves(board, toMove).Select(m =>
        {
            var copy = board.Clone();
            Apply(copy, m.From, m.To, toMove);
            return copy;
        }).OrderByDescending(c => toMove == White ? Material(c) : -Material(c)).ToList();
        foreach (var copy in children)
        {
            // Carrying on a capture, or picking its line, is the same turn, so it doesn't use up depth.
            int v = Search(copy, SameTurn(copy, toMove) ? depth : depth - 1, alpha, beta, me);
            if (maximise) { best = Math.Max(best, v); alpha = Math.Max(alpha, v); }
            else { best = Math.Min(best, v); beta = Math.Min(beta, v); }
            if (alpha >= beta) break;
        }
        return best;
    }

    // ── Prompts, notation and actions ───────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || Over(board) || ToMove(board) != toMove) return null;
        if (Choosing(board)) return "This move takes by approach and by withdrawal: pick the line to take by clicking its nearest piece.";
        if (Chaining(board) >= 0) return "Capture again with the same piece (not the same direction, not onto a point it has visited), or stop.";
        if (CanCapture(board, toMove)) return "You must capture: step up to an enemy piece (approach) or straight away from one (withdrawal).";
        return "No captures: move a piece one step along a line.";
    }

    /// <summary>Stopping reads "stops"; the rest use the default ("d3×e3", "×f3" for a picked line).</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover) => from == StopFrom ? "Stops capturing" : null;

    public IReadOnlyList<GameAction> GetActions(Board board, Player player) =>
        GetValidDestinations(board, StopFrom, player).Count > 0 ? [new GameAction("Stop capturing", StopFrom, 0)] : [];
}
