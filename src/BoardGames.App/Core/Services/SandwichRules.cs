using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// The shared engine of the "sandwich" games, where pieces move like rooks and capture by trapping
/// enemy pieces between two of their own: Hasami Shogi (9×9) and Mak-yek (8×8). Each game says how
/// big its board is, where the pieces start, and which capture rules it plays:
/// <list type="bullet">
/// <item><see cref="LinesCapture"/>: a whole unbroken line of enemies between the piece moved and
/// another of yours is taken (Hasami Shogi), or only a single piece (Mak-yek).</item>
/// <item><see cref="CornerCaptures"/>: a piece in a corner is taken by holding the two squares beside it.</item>
/// <item><see cref="Intervention"/>: moving in between two enemy pieces takes them both (Mak-yek).
/// Without it, moving in between is safe.</item>
/// </list>
/// A side with <see cref="LosingCount"/> pieces or fewer loses. After <see cref="QuietLimit"/> moves
/// in a row without a capture, or if neither side can move, whoever has more pieces wins.
///
/// Board cells: an (N+1)×(N+1) grid whose bottom N rows and left N columns hold the board, so squares
/// read a1… as on the other grids. The top row keeps <see cref="TurnCell"/> (1 while O is to move)
/// and <see cref="QuietCell"/>.
/// </summary>
public abstract class SandwichRules : IGameRules, IAiMoveProvider, IPhaseDescriber
{
    public abstract GameType Type { get; }

    /// <summary>Squares a side.</summary>
    protected abstract int N { get; }

    /// <summary>The board rows (0 = top) each side's pieces start on.</summary>
    protected abstract IEnumerable<int> StartRows(Player side);

    protected virtual bool LinesCapture => true;
    protected virtual bool CornerCaptures => false;
    protected virtual bool Intervention => false;
    protected virtual int LosingCount => 1;

    /// <summary>
    /// Points the computer gives a piece for each row it has come towards the enemy. 0 by default; a game
    /// whose sides start far apart and never meet without it (Mak-yek) sets a little.
    /// </summary>
    protected virtual int AdvanceWeight => 0;

    /// <summary>How many captures in a row the search follows past its depth, so it sees a trade through.</summary>
    protected virtual int CaptureFollowUp => 0;

    /// <summary>The line under the board while the game is on.</summary>
    protected abstract string Prompt { get; }

    public const int TurnCell = 0, QuietCell = 1;
    public const int QuietLimit = 60;
    protected const Player First = Player.X, Second = Player.O;

    private static readonly (int dr, int dc)[] Directions = [(-1, 0), (1, 0), (0, -1), (0, 1)];

    private readonly Random _random;
    private int[]? _squares;
    private int[]? _corners;

    protected SandwichRules(Random random) => _random = random;

    private int Size => N + 1;
    private int[] Squares => _squares ??= Enumerable.Range(0, N * N).Select(k => Cell(k / N, k % N)).ToArray();
    private int[] Corners => _corners ??= [Cell(0, 0), Cell(0, N - 1), Cell(N - 1, 0), Cell(N - 1, N - 1)];

    private bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    /// <summary>The cell for board row <paramref name="row"/> (0 = top) and column <paramref name="col"/>.</summary>
    protected int Cell(int row, int col) => (row + 1) * Size + col;
    private int Row(int cell) => cell / Size - 1;
    private int Col(int cell) => cell % Size;

    private int Step(int cell, int dr, int dc)
    {
        int r = Row(cell) + dr, c = Col(cell) + dc;
        return r >= 0 && r < N && c >= 0 && c < N ? Cell(r, c) : -1;
    }

    // ── State ───────────────────────────────────────────────────────

    public static Player ToMove(Board board) => board.GetCount(TurnCell) == 1 ? Second : First;

    private static Player Other(Player p) => p == First ? Second : First;

    /// <summary>Pieces <paramref name="player"/> has on the board (any size of sandwich board).</summary>
    public static int Pieces(Board board, Player player)
    {
        int size = board.Size, n = 0;
        for (int r = 1; r < size; r++)
            for (int c = 0; c < size - 1; c++)
                if (board[r * size + c] == player) n++;
        return n;
    }

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (var side in new[] { First, Second })
            foreach (var row in StartRows(side))
                for (int c = 0; c < N; c++)
                    board.MakeMove(Cell(row, c), side, PieceType.Pawn);
    }

    private IEnumerable<int> Destinations(Board board, int from)
    {
        foreach (var (dr, dc) in Directions)
            for (int to = Step(from, dr, dc); to >= 0 && board[to] == Player.None; to = Step(to, dr, dc))
                yield return to;
    }

    private bool CanMove(Board board, Player player) => Squares.Any(p => board[p] == player && Destinations(board, p).Any());

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        !IsValidBoard(board) || ToMove(board) != player || Over(board) ? []
            : Squares.Where(p => board[p] == player && Destinations(board, p).Any()).ToList();

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        !IsValidBoard(board) || ToMove(board) != player || Over(board) || !Squares.Contains(from) || board[from] != player
            ? [] : Destinations(board, from).ToList();

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        Apply(board, from, to, player);
    }

    /// <summary>The enemy pieces a piece of <paramref name="player"/> arriving on <paramref name="to"/> would take.</summary>
    public List<int> Captures(Board board, int to, Player player)
    {
        var enemy = Other(player);
        var taken = new List<int>();
        foreach (var (dr, dc) in Directions)
        {
            var line = new List<int>();
            int c = Step(to, dr, dc);
            while (c >= 0 && board[c] == enemy && (LinesCapture || line.Count == 0)) { line.Add(c); c = Step(c, dr, dc); }
            if (line.Count > 0 && c >= 0 && board[c] == player) taken.AddRange(line);
        }
        // Intervention: stepping in between two enemies, across or up and down, takes both.
        if (Intervention)
            foreach (var (dr, dc) in new[] { (0, 1), (1, 0) })
            {
                int a = Step(to, dr, dc), b = Step(to, -dr, -dc);
                if (a >= 0 && b >= 0 && board[a] == enemy && board[b] == enemy)
                    foreach (var c in new[] { a, b }) if (!taken.Contains(c)) taken.Add(c);
            }
        // A corner piece is taken by holding both squares beside it.
        if (CornerCaptures)
            foreach (var corner in Corners)
            {
                if (board[corner] != enemy || taken.Contains(corner)) continue;
                var beside = Directions.Select(d => Step(corner, d.dr, d.dc)).Where(n => n >= 0).ToList();
                if (beside.Contains(to) && beside.All(n => n == to || board[n] == player)) taken.Add(corner);
            }
        return taken;
    }

    private int Apply(Board board, int from, int to, Player player)
    {
        board.UndoMove(from);
        board.MakeMove(to, player, PieceType.Pawn);
        var taken = Captures(board, to, player);
        foreach (var c in taken) board.UndoMove(c);
        board.SetCount(QuietCell, taken.Count > 0 ? 0 : board.GetCount(QuietCell) + 1);
        // A side with no move passes: the mover goes again.
        var next = CanMove(board, Other(player)) ? Other(player) : player;
        board.SetCount(TurnCell, next == Second ? 1 : 0);
        return taken.Count;
    }

    // ── Result ──────────────────────────────────────────────────────

    private bool Over(Board board) => Result(board) != GameResult.InProgress;

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) => IsValidBoard(board) ? Result(board) : GameResult.InProgress;

    private GameResult Result(Board board)
    {
        int first = Pieces(board, First), second = Pieces(board, Second);
        if (second <= LosingCount && first > LosingCount) return GameResult.XWins;
        if (first <= LosingCount && second > LosingCount) return GameResult.OWins;
        if (first <= LosingCount && second <= LosingCount) return GameResult.Draw;
        bool stuck = !CanMove(board, First) && !CanMove(board, Second);
        if (board.GetCount(QuietCell) >= QuietLimit || stuck)
            return first > second ? GameResult.XWins : second > first ? GameResult.OWins : GameResult.Draw;
        return GameResult.InProgress;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer player ─────────────────────────────────────────────

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int s = Score(board);
        return maximizer == First ? s : -s;
    }

    /// <summary>From the first player's side: pieces, then the captures each side has ready.</summary>
    private int Score(Board board)
    {
        var result = Result(board);
        if (result == GameResult.Draw) return 0;
        if (result == GameResult.XWins) return 100_000;
        if (result == GameResult.OWins) return -100_000;
        int material = (Pieces(board, First) - Pieces(board, Second)) * 100;
        int firstThreats = Threats(board, First), secondThreats = Threats(board, Second);
        // The side to move can cash in one threat; the other side's threats can mostly be dodged.
        int threats = ToMove(board) == First ? firstThreats * 40 - secondThreats * 15 : firstThreats * 15 - secondThreats * 40;
        int advance = AdvanceWeight == 0 ? 0 : AdvanceWeight * (Advance(board, First) - Advance(board, Second));
        return material + threats + advance + (Mobility(board, First) - Mobility(board, Second));
    }

    /// <summary>The most pieces <paramref name="player"/> could take with one move now.</summary>
    private int Threats(Board board, Player player)
    {
        int best = 0;
        foreach (var from in Squares.Where(p => board[p] == player))
            foreach (var to in Destinations(board, from).ToList())
            {
                board.UndoMove(from);
                board.MakeMove(to, player, PieceType.Pawn);
                best = Math.Max(best, Captures(board, to, player).Count);
                board.UndoMove(to);
                board.MakeMove(from, player, PieceType.Pawn);
            }
        return best;
    }

    /// <summary>The rows <paramref name="player"/>'s pieces have come, in all, from their own edge of the board.</summary>
    private int Advance(Board board, Player player)
    {
        bool fromBottom = StartRows(player).Average() > StartRows(Other(player)).Average();
        return Squares.Where(p => board[p] == player).Sum(p => fromBottom ? N - 1 - Row(p) : Row(p));
    }

    private int Mobility(Board board, Player player) =>
        Squares.Where(p => board[p] == player).Sum(p => Destinations(board, p).Count()) / 4;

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

    private List<(int From, int To)> AllMoves(Board board, Player p) =>
        Over(board) || ToMove(board) != p ? [] : Squares.Where(c => board[c] == p).SelectMany(f => Destinations(board, f).Select(t => (f, t))).ToList();

    /// <summary>Captures first, so alpha-beta cuts sooner.</summary>
    private List<(int From, int To)> Ordered(Board board, List<(int From, int To)> moves, Player p) =>
        moves.Select(m =>
        {
            board.UndoMove(m.From);
            board.MakeMove(m.To, p, PieceType.Pawn);
            int n = Captures(board, m.To, p).Count;
            board.UndoMove(m.To);
            board.MakeMove(m.From, p, PieceType.Pawn);
            return (m, n);
        }).OrderByDescending(x => x.n).Select(x => x.m).ToList();

    /// <summary>
    /// Past the search depth, the side to move may stop (and take the position as it stands) or make a capture;
    /// captures are followed up to <paramref name="left"/> deep, so a trade is judged when it's over.
    /// </summary>
    private int FollowCaptures(Board board, int left, int alpha, int beta, Player me)
    {
        int stand = Score(board);
        stand = me == First ? stand : -stand;
        if (left <= 0 || Over(board)) return stand;
        var toMove = ToMove(board);
        bool maximise = toMove == me;
        int best = stand;
        if (maximise) alpha = Math.Max(alpha, stand); else beta = Math.Min(beta, stand);
        if (alpha >= beta) return best;
        foreach (var m in AllMoves(board, toMove))
        {
            board.UndoMove(m.From);
            board.MakeMove(m.To, toMove, PieceType.Pawn);
            bool takes = Captures(board, m.To, toMove).Count > 0;
            board.UndoMove(m.To);
            board.MakeMove(m.From, toMove, PieceType.Pawn);
            if (!takes) continue;
            var copy = board.Clone();
            Apply(copy, m.From, m.To, toMove);
            int v = FollowCaptures(copy, left - 1, alpha, beta, me);
            if (maximise) { best = Math.Max(best, v); alpha = Math.Max(alpha, v); }
            else { best = Math.Min(best, v); beta = Math.Min(beta, v); }
            if (alpha >= beta) break;
        }
        return best;
    }

    private int Search(Board board, int depth, int alpha, int beta, Player me)
    {
        if (depth <= 0 && !Over(board) && CaptureFollowUp > 0) return FollowCaptures(board, CaptureFollowUp, alpha, beta, me);
        if (depth <= 0 || Over(board))
        {
            int s = Score(board);
            if (s is 100_000 or -100_000) s += Math.Sign(s) * depth; // win sooner, lose later
            return me == First ? s : -s;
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
        int quiet = board.GetCount(QuietCell);
        string clock = quiet >= QuietLimit - 10 ? $" {Counted.Of(QuietLimit - quiet, "move")} left without a capture before the game is decided on pieces." : "";
        return Prompt + clock;
    }
}
