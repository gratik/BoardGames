using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Fox and Geese, the old northern European hunt game, on the 33-point cross-shaped board. One side
/// is a fox, the other a flock of 13 geese (variant 1: 17). The geese (X) move first.
/// <list type="bullet">
/// <item>Pieces move one step along a line to the next empty point. Lines run along the rows and
/// columns, and diagonally through every point whose row + column is even.</item>
/// <item>Geese may not move backwards (down the board), and never capture.</item>
/// <item>The fox captures by jumping a goose to the empty point straight beyond it, along a line, and
/// must carry on jumping with the same move while it can (like draughts). Capturing is optional at
/// the start of a turn.</item>
/// <item>The geese win by leaving the fox no move. The fox wins when fewer than 4 geese are left
/// (too few to trap it anywhere), or when the geese can't move.</item>
/// <item>50 moves in a row with no capture and no goose moving up the board is a draw.</item>
/// </list>
///
/// Board cells: a 7×7 grid whose four 2×2 corners are not points. Two of those corners keep turn
/// state (<see cref="TurnCell"/>, a third, is 1 while the fox is to move): <see cref="ChainCell"/>'s count is the fox's point + 1 while it is part-way through a
/// chain of jumps, and <see cref="QuietCell"/>'s count is the quiet moves so far.
/// </summary>
public sealed class FoxAndGeeseRules : IGameRules, IAiMoveProvider, IPhaseDescriber
{
    public GameType Type => GameType.FoxAndGeese;

    public const int Size = 7;
    public const int ChainCell = 0, QuietCell = 1, TurnCell = 5;
    public const int DrawAfter = 50, TrapMinimum = 4;
    public const int SeventeenGeese = 1;
    public static readonly IReadOnlyList<string> Variants = ["13 geese", "17 geese"];

    public const Player Geese = Player.X, Fox = Player.O;

    private readonly Random _random;

    public FoxAndGeeseRules() : this(new Random()) { }

    public FoxAndGeeseRules(Random random) => _random = random;

    // ── Geometry ────────────────────────────────────────────────────

    public static bool IsPoint(int cell)
    {
        if (cell is < 0 or >= Size * Size) return false;
        int r = cell / Size, c = cell % Size;
        return (r is >= 2 and <= 4) || (c is >= 2 and <= 4);
    }

    private static bool IsPoint(int r, int c) => r is >= 0 and < Size && c is >= 0 and < Size && IsPoint(r * Size + c);

    public static bool HasDiagonals(int cell) => (cell / Size + cell % Size) % 2 == 0;

    public static readonly IReadOnlyList<int> Points = Enumerable.Range(0, Size * Size).Where(i => IsPoint(i)).ToList();

    private static readonly (int dr, int dc)[] Orthogonal = [(-1, 0), (1, 0), (0, -1), (0, 1)];
    private static readonly (int dr, int dc)[] Diagonal = [(-1, -1), (-1, 1), (1, -1), (1, 1)];

    /// <summary>The directions a line leaves <paramref name="cell"/> in.</summary>
    public static IEnumerable<(int dr, int dc)> Directions(int cell) => HasDiagonals(cell) ? Orthogonal.Concat(Diagonal) : Orthogonal;

    /// <summary>The point one step from <paramref name="cell"/> along a line, or -1.</summary>
    private static int Step(int cell, (int dr, int dc) d)
    {
        int r = cell / Size + d.dr, c = cell % Size + d.dc;
        return IsPoint(r, c) ? r * Size + c : -1;
    }

    /// <summary>Every line on the board, once each, as pairs of points (for drawing it).</summary>
    public static IEnumerable<(int A, int B)> Lines() =>
        Points.SelectMany(p => Directions(p).Select(d => (p, Step(p, d)))).Where(l => l.Item2 > l.p);

    // ── State ───────────────────────────────────────────────────────

    public static int FoxAt(Board board) => Points.FirstOrDefault(p => board[p] == Fox, -1);
    public static int GeeseLeft(Board board) => Points.Count(p => board[p] == Geese);
    public static int Chaining(Board board) => board.GetCount(ChainCell) - 1;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (int p in Points)
        {
            int r = p / Size, c = p % Size;
            bool goose = r >= 4 || (board.Variant == SeventeenGeese && r == 3 && (c < 2 || c > 4));
            if (goose) board.MakeMove(p, Geese, PieceType.Pawn);
        }
        board.MakeMove(3 * Size + 3, Fox, PieceType.King);
    }

    // ── Moves ───────────────────────────────────────────────────────

    /// <summary>The fox's jumps from <paramref name="from"/>: (goose jumped, landing point).</summary>
    public static IEnumerable<(int Over, int To)> Jumps(Board board, int from)
    {
        foreach (var d in Directions(from))
        {
            int over = Step(from, d);
            if (over < 0 || board[over] != Geese) continue;
            int to = Step(over, d); // the line carries on through the goose only if it is drawn there too
            if (to >= 0 && board[to] == Player.None) yield return (over, to);
        }
    }

    private static IEnumerable<int> Steps(Board board, int from, Player p) =>
        Directions(from).Where(d => p == Fox || d.dr <= 0).Select(d => Step(from, d)).Where(t => t >= 0 && board[t] == Player.None);

    private static IReadOnlyList<int> Destinations(Board board, int from, Player p)
    {
        if (board[from] != p) return [];
        int chain = Chaining(board);
        if (chain >= 0) return p == Fox && from == chain ? Jumps(board, from).Select(j => j.To).ToList() : [];
        return p == Fox ? Steps(board, from, p).Concat(Jumps(board, from).Select(j => j.To)).ToList() : Steps(board, from, p).ToList();
    }

    private static bool Over(Board board) => Result(board) != GameResult.InProgress;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || player is not (Geese or Fox) || Over(board)) return [];
        return MovesOf(board, player);
    }

    private static IReadOnlyList<int> MovesOf(Board board, Player player)
    {
        int chain = Chaining(board);
        if (chain >= 0) return player == Fox ? [chain] : [];
        return Points.Where(p => board[p] == player && Destinations(board, p, player).Count > 0).ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        !IsValidBoard(board) || !IsPoint(from) || Over(board) ? [] : Destinations(board, from, player);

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
        int dr = to / Size - from / Size, dc = to % Size - from % Size;
        bool jump = Math.Abs(dr) == 2 || Math.Abs(dc) == 2;
        if (jump) board.UndoMove((from + to) / 2);

        bool advance = player == Geese && dr < 0;
        board.SetCount(QuietCell, jump || advance ? 0 : board.GetCount(QuietCell) + 1);
        bool chain = jump && Jumps(board, to).Any();
        board.SetCount(ChainCell, chain ? to + 1 : 0);
        board.SetCount(TurnCell, chain || player == Geese ? 1 : 0);
    }

    public static Player ToMove(Board board) => board.GetCount(TurnCell) == 1 ? Fox : Geese;

    // ── Result ──────────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) => IsValidBoard(board) ? Result(board) : GameResult.InProgress;

    private static GameResult Result(Board board)
    {
        if (GeeseLeft(board) < TrapMinimum) return GameResult.OWins;
        if (Chaining(board) >= 0) return GameResult.InProgress;
        int fox = FoxAt(board);
        if (fox < 0) return GameResult.InProgress;
        if (ToMove(board) == Fox && Destinations(board, fox, Fox).Count == 0) return GameResult.XWins;
        if (ToMove(board) == Geese && MovesOf(board, Geese).Count == 0) return GameResult.OWins;
        if (board.GetCount(QuietCell) >= DrawAfter) return GameResult.Draw;
        return GameResult.InProgress;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer player ─────────────────────────────────────────────

    /// <summary>From the geese's side: geese kept, and the fox hemmed in by a wall with no gaps it can jump.</summary>
    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int score = Score(board);
        return maximizer == Geese ? score : -score;
    }

    private static int Score(Board board)
    {
        var result = Result(board);
        if (result == GameResult.Draw) return 0;
        if (result == GameResult.XWins) return 100_000;
        if (result == GameResult.OWins) return -100_000;
        int fox = FoxAt(board);
        int freedom = Destinations(board, fox, Fox).Count;
        int threats = Jumps(board, fox).Count();
        int roam = Roam(board, fox, out int exposed);
        // Weights found by playing the computer against itself: the area the fox can roam and the
        // geese it could attack from there matter far more than how far up the board the flock is.
        return GeeseLeft(board) * 120 - freedom * 10 - threats * 45 - roam * 20 - exposed * 40;
    }

    /// <summary>How many empty points the fox could walk to, given time: the geese close the net by shrinking this.</summary>
    /// <param name="exposed">Geese the fox could jump from somewhere it can reach: gaps in the wall.</param>
    private static int Roam(Board board, int fox, out int exposed)
    {
        exposed = 0;
        Span<bool> seen = stackalloc bool[Size * Size];
        Span<int> queue = stackalloc int[Size * Size];
        int head = 0, tail = 0, count = 0;
        queue[tail++] = fox; seen[fox] = true;
        while (head < tail)
        {
            int at = queue[head++];
            foreach (var d in Directions(at))
            {
                int next = Step(at, d);
                if (next >= 0 && board[next] == Geese)
                {
                    int land = Step(next, d);
                    if (land >= 0 && board[land] == Player.None) exposed++;
                }
                if (next < 0 || seen[next] || board[next] != Player.None) continue;
                seen[next] = true; count++;
                queue[tail++] = next;
            }
        }
        return count;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var moves = AllMoves(board, player);
        if (moves.Count == 0) return null;
        if (difficulty == Difficulty.Easy && _random.Next(3) == 0) return Encode(moves[_random.Next(moves.Count)]);
        int depth = difficulty switch { Difficulty.Easy => 1, Difficulty.Medium => 3, _ => 5 };

        int best = int.MinValue;
        var bestMoves = new List<(int, int)>();
        foreach (var m in Order(board, moves))
        {
            var copy = board.Clone();
            Apply(copy, m.From, m.To, player);
            int v = Search(copy, Mover(copy, player), depth - 1, int.MinValue + 1, int.MaxValue - 1, player);
            if (v > best) { best = v; bestMoves.Clear(); }
            if (v == best) bestMoves.Add(m);
        }
        return Encode(bestMoves[_random.Next(bestMoves.Count)]);
    }

    private static int Encode((int From, int To) m) => (m.From + 1) * 10000 + m.To;

    private static Player Mover(Board board, Player justMoved) =>
        Chaining(board) >= 0 ? Fox : justMoved == Geese ? Fox : Geese;

    private static List<(int From, int To)> AllMoves(Board board, Player p) =>
        Over(board) ? [] : MovesOf(board, p).SelectMany(f => Destinations(board, f, p).Select(t => (f, t))).ToList();

    /// <summary>Jumps first, so alpha-beta cuts sooner.</summary>
    private static IEnumerable<(int From, int To)> Order(Board board, List<(int From, int To)> moves) =>
        moves.OrderByDescending(m => Math.Abs(m.To / Size - m.From / Size) == 2 || Math.Abs(m.To % Size - m.From % Size) == 2);

    private static int Search(Board board, Player toMove, int depth, int alpha, int beta, Player me)
    {
        var result = Result(board);
        if (result != GameResult.InProgress || depth <= 0)
        {
            int s = Score(board);
            if (s is 100_000 or -100_000) s += Math.Sign(s) * depth; // win sooner, lose later
            return me == Geese ? s : -s;
        }
        var moves = AllMoves(board, toMove);
        bool maximise = toMove == me;
        int best = maximise ? int.MinValue + 1 : int.MaxValue - 1;
        foreach (var m in Order(board, moves))
        {
            var copy = board.Clone();
            Apply(copy, m.From, m.To, toMove);
            var next = Mover(copy, toMove);
            int v = Search(copy, next, next == toMove ? depth : depth - 1, alpha, beta, me); // a chained jump is part of the same move
            if (maximise) { best = Math.Max(best, v); alpha = Math.Max(alpha, v); }
            else { best = Math.Min(best, v); beta = Math.Min(beta, v); }
            if (alpha >= beta) break;
        }
        return best;
    }

    // ── Prompts ─────────────────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || Over(board)) return null;
        if (Chaining(board) >= 0) return "Keep jumping: the fox must take every goose it can in one move.";
        int left = GeeseLeft(board);
        return toMove == Geese
            ? $"Geese: move one goose a step forwards or sideways. Trap the fox so it can't move. {left} geese left."
            : $"Fox: step to any neighbouring point, or jump a goose to take it. Take {left - TrapMinimum + 1} more to win.";
    }
}
