using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Lines of Action, Claude Soucie's game from Sid Sackson's <em>A Gamut of Games</em> (1969): 12 pieces
/// each on an 8×8 board, racing to join all their pieces into one group.
/// <list type="bullet">
/// <item>Black (X) starts on the top and bottom rows, White (O) on the left and right columns, corners
/// empty. Black moves first.</item>
/// <item>A piece moves in a straight line (along a row, column or diagonal) exactly as many squares as
/// there are pieces, of either colour, on that whole line.</item>
/// <item>It may jump its own pieces but not the enemy's, and may land on an enemy piece, taking it, but
/// not on its own.</item>
/// <item>A side whose pieces all touch (across sides or corners) in one group wins; if a move joins
/// both sides' pieces, the mover wins. A side with no move passes. 100 moves in a row without a
/// capture is a draw.</item>
/// </list>
///
/// Board cells: a 9×9 grid, the board in its bottom-left 8×8 (<see cref="BoardShape"/> keeps 8 columns),
/// so the squares read a1–h8. The top row keeps <see cref="TurnCell"/> (1 while White is to move),
/// <see cref="LastMoverCell"/> (1 or 2: who moved last) and <see cref="QuietCell"/>.
/// </summary>
public sealed class LinesOfActionRules : IGameRules, IAiMoveProvider, IPhaseDescriber
{
    public GameType Type => GameType.LinesOfAction;

    public const int Size = 9, Columns = 8, N = 8;
    public const int TurnCell = 0, LastMoverCell = 1, QuietCell = 2;
    public const int DrawAfter = 100;
    public const Player Black = Player.X, White = Player.O;

    private static readonly (int dr, int dc)[] Directions = [(-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (-1, 1), (1, -1), (1, 1)];
    private static readonly int[] AllSquares = Enumerable.Range(0, N * N).Select(k => Cell(k / N, k % N)).ToArray();

    private readonly Random _random;

    public LinesOfActionRules() : this(new Random()) { }

    public LinesOfActionRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    private static int Cell(int row, int col) => (row + 1) * Size + col;
    private static int Row(int cell) => cell / Size - 1;
    private static int Col(int cell) => cell % Size;

    public static bool IsSquare(int cell) => cell >= Size && cell < Size * Size && Col(cell) < N;

    private static int Step(int cell, (int dr, int dc) d, int k = 1)
    {
        int r = Row(cell) + d.dr * k, c = Col(cell) + d.dc * k;
        return r >= 0 && r < N && c >= 0 && c < N ? Cell(r, c) : -1;
    }

    // ── State ───────────────────────────────────────────────────────

    public static Player ToMove(Board board) => board.GetCount(TurnCell) == 1 ? White : Black;

    private static Player LastMover(Board board) => board.GetCount(LastMoverCell) switch { 1 => Black, 2 => White, _ => Player.None };

    private static Player Other(Player p) => p == Black ? White : Black;

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        for (int k = 1; k < N - 1; k++)
        {
            board.MakeMove(Cell(0, k), Black, PieceType.Pawn);
            board.MakeMove(Cell(N - 1, k), Black, PieceType.Pawn);
            board.MakeMove(Cell(k, 0), White, PieceType.Pawn);
            board.MakeMove(Cell(k, N - 1), White, PieceType.Pawn);
        }
    }

    // ── Moves ───────────────────────────────────────────────────────

    /// <summary>How many pieces stand on the whole line through <paramref name="cell"/> in direction <paramref name="d"/> (both ways).</summary>
    private static int LineCount(Board board, int cell, (int dr, int dc) d)
    {
        int n = 1;
        foreach (var dir in new[] { d, (-d.dr, -d.dc) })
            for (int p = Step(cell, dir); p >= 0; p = Step(p, dir))
                if (board[p] != Player.None) n++;
        return n;
    }

    private static IEnumerable<int> Destinations(Board board, int from, Player player)
    {
        foreach (var d in Directions)
        {
            int n = LineCount(board, from, d), to = Step(from, d, n);
            if (to < 0 || board[to] == player) continue;
            bool blocked = false;
            for (int k = 1; k < n && !blocked; k++) blocked = board[Step(from, d, k)] == Other(player);
            if (!blocked) yield return to;
        }
    }

    private static IReadOnlyList<int> MovesOf(Board board, Player player) =>
        AllSquares.Where(p => board[p] == player && Destinations(board, p, player).Any()).ToList();

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        !IsValidBoard(board) || ToMove(board) != player || Over(board) ? [] : MovesOf(board, player);

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        !IsValidBoard(board) || ToMove(board) != player || Over(board) || !IsSquare(from) || board[from] != player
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
        board.SetCount(LastMoverCell, player == Black ? 1 : 2);
        // A side with no move passes: the mover goes again.
        var next = MovesOf(board, Other(player)).Count > 0 ? Other(player) : player;
        board.SetCount(TurnCell, next == White ? 1 : 0);
    }

    // ── Result ──────────────────────────────────────────────────────

    /// <summary>The player's pieces in groups of squares touching across sides or corners.</summary>
    public static int Groups(Board board, Player player)
    {
        var seen = new HashSet<int>();
        int groups = 0;
        foreach (int start in AllSquares)
        {
            if (board[start] != player || !seen.Add(start)) continue;
            groups++;
            var stack = new Stack<int>([start]);
            while (stack.Count > 0)
            {
                int p = stack.Pop();
                foreach (var d in Directions)
                {
                    int n = Step(p, d);
                    if (n >= 0 && board[n] == player && seen.Add(n)) stack.Push(n);
                }
            }
        }
        return groups;
    }

    private static bool Over(Board board) => Result(board) != GameResult.InProgress;

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) => IsValidBoard(board) ? Result(board) : GameResult.InProgress;

    private static GameResult Result(Board board)
    {
        bool black = Groups(board, Black) == 1, white = Groups(board, White) == 1;
        if (black && white) return LastMover(board) == White ? GameResult.OWins : GameResult.XWins;
        if (black) return GameResult.XWins;
        if (white) return GameResult.OWins;
        if (board.GetCount(QuietCell) >= DrawAfter) return GameResult.Draw;
        if (MovesOf(board, Black).Count == 0 && MovesOf(board, White).Count == 0) return GameResult.Draw;
        return GameResult.InProgress;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer player ─────────────────────────────────────────────

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int s = Score(board);
        return maximizer == Black ? s : -s;
    }

    /// <summary>How close a side is to joining up: few groups, pieces gathered round their centre and away from the edges.</summary>
    private static int Gathering(Board board, Player player)
    {
        var pieces = AllSquares.Where(p => board[p] == player).ToList();
        if (pieces.Count == 0) return 0;
        double cr = pieces.Average(Row), cc = pieces.Average(Col);
        int spread = pieces.Sum(p => (int)Math.Round(Math.Max(Math.Abs(Row(p) - cr), Math.Abs(Col(p) - cc)) * 10));
        int edges = pieces.Count(p => Row(p) is 0 or N - 1 || Col(p) is 0 or N - 1);
        // Spread is averaged per piece (in tenths of a square), so a side isn't rewarded just for having fewer pieces.
        return -(Groups(board, player) - 1) * 40 - spread * 3 / pieces.Count - edges * 6;
    }

    /// <summary>From Black's side.</summary>
    private static int Score(Board board)
    {
        var result = Result(board);
        if (result == GameResult.Draw) return 0;
        if (result == GameResult.XWins) return 100_000;
        if (result == GameResult.OWins) return -100_000;
        return Gathering(board, Black) - Gathering(board, White);
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var moves = AllMoves(board, player);
        if (moves.Count == 0) return null;
        if (difficulty == Difficulty.Easy && _random.Next(3) == 0) return Encode(moves[_random.Next(moves.Count)]);
        int depth = difficulty switch { Difficulty.Easy => 1, Difficulty.Medium => 2, _ => 3 };
        int best = int.MinValue;
        var bestMoves = new List<(int, int)>();
        foreach (var m in Ordered(board, moves, player))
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
        Over(board) || ToMove(board) != p ? [] : MovesOf(board, p).SelectMany(f => Destinations(board, f, p).Select(t => (f, t))).ToList();

    /// <summary>Moves towards the side's own centre first, so alpha-beta cuts sooner.</summary>
    private static IEnumerable<(int From, int To)> Ordered(Board board, List<(int From, int To)> moves, Player p)
    {
        var pieces = AllSquares.Where(c => board[c] == p).ToList();
        double cr = pieces.Average(Row), cc = pieces.Average(Col);
        double Dist(int c) => Math.Max(Math.Abs(Row(c) - cr), Math.Abs(Col(c) - cc));
        return moves.OrderByDescending(m => Dist(m.From) - Dist(m.To) + (board[m.To] != Player.None ? 0.5 : 0));
    }

    private static int Search(Board board, int depth, int alpha, int beta, Player me)
    {
        if (depth <= 0 || Over(board))
        {
            int s = Score(board);
            if (s is 100_000 or -100_000) s += Math.Sign(s) * depth; // win sooner, lose later
            return me == Black ? s : -s;
        }
        var toMove = ToMove(board);
        bool maximise = toMove == me;
        int best = maximise ? int.MinValue + 1 : int.MaxValue - 1;
        foreach (var m in Ordered(board, AllMoves(board, toMove), toMove))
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
        int groups = Groups(board, toMove);
        return $"Move a piece as many squares as there are pieces on its line; jump your own, not the enemy's. Join all your pieces into one group ({groups} groups now).";
    }
}
