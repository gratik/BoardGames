using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Surakarta, from Java in Indonesia: 12 pieces each on a 6×6 grid of points, with two circuits of lines
/// joined by loops round the corners.
/// <list type="bullet">
/// <item>White (X) starts on the two rows nearest it (a1–f2), Black (O) on the far two (a5–f6). White moves first.</item>
/// <item>A piece steps one point in any of the 8 directions to an empty point. Steps never capture.</item>
/// <item>To capture, a piece rides a circuit: it travels along a line of the circuit it stands on, round
/// at least one corner loop, over empty points only (its own starting point counts as empty), and lands
/// on the first piece in its way, which must be an enemy.</item>
/// <item>Taking all the enemy's pieces wins. After <see cref="QuietLimit"/> moves in a row without a
/// capture the game stops: whoever has more pieces wins, equal is a draw. A side that can't move passes.</item>
/// </list>
///
/// The inner circuit runs along the lines one in from the edges (rows and columns b/2 and e/5), the outer
/// along the middle lines (c/3 and d/4); the corner points (a1, f1, a6, f6) are on neither.
///
/// Board cells: a 7×7 grid, the board in its bottom-left 6×6 (<see cref="BoardShape"/> keeps 6 columns),
/// so the points read a1–f6. The top row keeps <see cref="TurnCell"/> (1 while Black is to move) and
/// <see cref="QuietCell"/>.
/// </summary>
public sealed class SurakartaRules : IGameRules, IAiMoveProvider, IPhaseDescriber
{
    public GameType Type => GameType.Surakarta;

    public const int Size = 7, Columns = 6, N = 6;
    public const int TurnCell = 0, QuietCell = 1;
    public const int QuietLimit = 50;
    public const Player White = Player.X, Black = Player.O;

    private static readonly (int dr, int dc)[] Directions = [(-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (-1, 1), (1, -1), (1, 1)];
    private static readonly int[] AllPoints = Enumerable.Range(0, N * N).Select(k => Cell(k / N, k % N)).ToArray();

    /// <summary>
    /// The two circuits, as the 24 points met going round each once (crossing points appear twice). A corner
    /// loop lies between entries 5 and 6, 11 and 12, 17 and 18, and 23 and 0.
    /// </summary>
    public static readonly int[][] Circuits = [Circuit(1), Circuit(2)];

    private readonly Random _random;

    public SurakartaRules() : this(new Random()) { }

    public SurakartaRules(Random random) => _random = random;

    /// <summary>
    /// The circuit <paramref name="k"/> lines in from the edges: along row k left to right, round the
    /// top-right loop, down column N-1-k, round the bottom-right loop, along row N-1-k right to left,
    /// round the bottom-left loop, up column k, and round the top-left loop back to the start.
    /// </summary>
    private static int[] Circuit(int k)
    {
        var points = new List<int>(4 * N);
        for (int c = 0; c < N; c++) points.Add(Cell(k, c));
        for (int r = 0; r < N; r++) points.Add(Cell(r, N - 1 - k));
        for (int c = N - 1; c >= 0; c--) points.Add(Cell(N - 1 - k, c));
        for (int r = N - 1; r >= 0; r--) points.Add(Cell(r, k));
        return points.ToArray();
    }

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    /// <summary>The grid cell of the point in <paramref name="row"/> (0 at the top, Black's back row) and <paramref name="col"/>.</summary>
    public static int Cell(int row, int col) => (row + 1) * Size + col;
    private static int Row(int cell) => cell / Size - 1;
    private static int Col(int cell) => cell % Size;

    public static bool IsPoint(int cell) => cell >= Size && cell < Size * Size && Col(cell) < N;

    private static int Step(int cell, (int dr, int dc) d)
    {
        int r = Row(cell) + d.dr, c = Col(cell) + d.dc;
        return r >= 0 && r < N && c >= 0 && c < N ? Cell(r, c) : -1;
    }

    // ── State ───────────────────────────────────────────────────────

    public static Player ToMove(Board board) => board.GetCount(TurnCell) == 1 ? Black : White;

    private static Player Other(Player p) => p == White ? Black : White;

    public static int Pieces(Board board, Player player) => AllPoints.Count(p => board[p] == player);

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        for (int c = 0; c < N; c++)
        {
            board.MakeMove(Cell(0, c), Black, PieceType.Pawn);
            board.MakeMove(Cell(1, c), Black, PieceType.Pawn);
            board.MakeMove(Cell(N - 2, c), White, PieceType.Pawn);
            board.MakeMove(Cell(N - 1, c), White, PieceType.Pawn);
        }
    }

    // ── Moves ───────────────────────────────────────────────────────

    /// <summary>
    /// Every way a piece on <paramref name="from"/> can capture: for each place it stands on a circuit and
    /// each way round, the enemy piece it reaches and the points it passes on the way (ending with the
    /// enemy's), or nothing if its own piece is in the way or it meets the enemy before a loop.
    /// </summary>
    public static IEnumerable<(int Target, int Circuit, int Start, int Dir, List<int> Route)> CaptureRoutes(Board board, int from, Player player)
    {
        var enemy = Other(player);
        for (int ci = 0; ci < Circuits.Length; ci++)
        {
            var circuit = Circuits[ci];
            int len = circuit.Length;
            for (int i = 0; i < len; i++)
            {
                if (circuit[i] != from) continue;
                foreach (int dir in (int[])[1, -1])
                {
                    int loops = 0, j = i;
                    var route = new List<int>();
                    for (int s = 0; s < len; s++)
                    {
                        // Leaving the last point of a side forwards, or the first backwards, goes round a loop.
                        if (dir == 1 ? j % N == N - 1 : j % N == 0) loops++;
                        j = (j + dir + len) % len;
                        int p = circuit[j];
                        route.Add(p);
                        if (p == from || board[p] == Player.None) continue;
                        if (board[p] == enemy && loops > 0) yield return (p, ci, i, dir, route);
                        break;
                    }
                }
            }
        }
    }

    private static IEnumerable<int> Captures(Board board, int from, Player player) =>
        CaptureRoutes(board, from, player).Select(r => r.Target).Distinct();

    private static IEnumerable<int> Steps(Board board, int from)
    {
        foreach (var d in Directions)
        {
            int to = Step(from, d);
            if (to >= 0 && board[to] == Player.None) yield return to;
        }
    }

    private static IEnumerable<int> Destinations(Board board, int from, Player player) => Captures(board, from, player).Concat(Steps(board, from));

    private static bool CanMove(Board board, Player player) => AllPoints.Any(p => board[p] == player && Destinations(board, p, player).Any());

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        !IsValidBoard(board) || ToMove(board) != player || Over(board) ? []
            : AllPoints.Where(p => board[p] == player && Destinations(board, p, player).Any()).ToList();

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        !IsValidBoard(board) || ToMove(board) != player || Over(board) || !IsPoint(from) || board[from] != player
            ? [] : Destinations(board, from, player).ToList();

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        Apply(board, from, to, player);
    }

    private static void Apply(Board board, int from, int to, Player player)
    {
        bool capture = board[to] == Other(player);
        board.UndoMove(from);
        if (capture) board.UndoMove(to);
        board.MakeMove(to, player, PieceType.Pawn);
        board.SetCount(QuietCell, capture ? 0 : board.GetCount(QuietCell) + 1);
        // A side with no move passes: the mover goes again.
        var next = CanMove(board, Other(player)) ? Other(player) : player;
        board.SetCount(TurnCell, next == Black ? 1 : 0);
    }

    // ── Result ──────────────────────────────────────────────────────

    private static bool Over(Board board) => Result(board) != GameResult.InProgress;

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) => IsValidBoard(board) ? Result(board) : GameResult.InProgress;

    private static GameResult Result(Board board)
    {
        int white = Pieces(board, White), black = Pieces(board, Black);
        if (black == 0) return GameResult.XWins;
        if (white == 0) return GameResult.OWins;
        bool stuck = !CanMove(board, ToMove(board)) && !CanMove(board, Other(ToMove(board)));
        if (board.GetCount(QuietCell) >= QuietLimit || stuck)
            return white > black ? GameResult.XWins : black > white ? GameResult.OWins : GameResult.Draw;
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

    /// <summary>From White's side: pieces, then pieces under attack (worse for the side not to move, which can't save them all).</summary>
    private static int Score(Board board)
    {
        var result = Result(board);
        if (result == GameResult.Draw) return 0;
        if (result == GameResult.XWins) return 100_000;
        if (result == GameResult.OWins) return -100_000;
        int material = (Pieces(board, White) - Pieces(board, Black)) * 100;
        int whiteAttacks = Attacked(board, White), blackAttacks = Attacked(board, Black);
        // The side to move can take one of the pieces it attacks; the other side can only save some of theirs.
        int threats = ToMove(board) == White ? whiteAttacks * 30 - blackAttacks * 12 : whiteAttacks * 12 - blackAttacks * 30;
        // The circuits are where the fighting is: pieces on them can attack and defend.
        int presence = OnCircuits(board, White) - OnCircuits(board, Black);
        return material + threats + presence * 3;
    }

    /// <summary>How many of the other side's pieces <paramref name="player"/> could take now.</summary>
    private static int Attacked(Board board, Player player) =>
        AllPoints.Where(p => board[p] == player).SelectMany(p => Captures(board, p, player)).Distinct().Count();

    private static readonly HashSet<int> CircuitPoints = Circuits.SelectMany(c => c).ToHashSet();

    private static int OnCircuits(Board board, Player player) => CircuitPoints.Count(p => board[p] == player);

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var moves = AllMoves(board, player);
        if (moves.Count == 0) return null;
        if (difficulty == Difficulty.Easy && _random.Next(3) == 0) return Encode(moves[_random.Next(moves.Count)]);
        int depth = difficulty switch { Difficulty.Easy => 1, Difficulty.Medium => 2, _ => 4 };
        int best = int.MinValue;
        var bestMoves = new List<(int, int)>();
        foreach (var m in Ordered(board, moves))
        {
            var copy = board.Clone();
            Apply(copy, m.From, m.To, player);
            int v = Search(copy, depth - 1, best == int.MinValue ? int.MinValue + 1 : best - 1, int.MaxValue - 1, player);
            if (v > best) { best = v; bestMoves.Clear(); }
            if (v == best) bestMoves.Add(m);
        }
        return Encode(bestMoves[_random.Next(bestMoves.Count)]);
    }

    private static int Encode((int From, int To) m) => (m.From + 1) * 10000 + m.To;

    private static List<(int From, int To)> AllMoves(Board board, Player p) =>
        Over(board) || ToMove(board) != p ? [] : AllPoints.Where(c => board[c] == p).SelectMany(f => Destinations(board, f, p).Select(t => (f, t))).ToList();

    /// <summary>Captures first, so alpha-beta cuts sooner.</summary>
    private static IEnumerable<(int From, int To)> Ordered(Board board, List<(int From, int To)> moves) =>
        moves.OrderByDescending(m => board[m.To] != Player.None ? 1 : 0);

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
        foreach (var m in Ordered(board, AllMoves(board, toMove)))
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

    // ── Prompts ─────────────────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || Over(board) || ToMove(board) != toMove) return null;
        int quiet = board.GetCount(QuietCell);
        string clock = quiet >= QuietLimit - 10 ? $" {Counted.Of(QuietLimit - quiet, "move")} left without a capture before the game is decided on pieces." : "";
        return "Step one point any way, or capture by riding a circuit round at least one corner loop to the first piece in your way." + clock;
    }
}
