using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Zamma (srand, dhamet), the great draughts-like game of Mauritania and the western Sahara: forty pieces each
/// on 9×9 points joined in the alquerque pattern (<see cref="AlquerqueGrid"/>), only the centre empty.
/// <list type="bullet">
/// <item>A man steps one point straight or diagonally forward along a line. It takes by jumping an enemy next
/// to it, in any direction along a line, and goes on jumping while it can.</item>
/// <item>Taking is compulsory, and so is the way that takes the most pieces.</item>
/// <item>A man that ends its move on the far row becomes a mullah, which moves any distance along a line and
/// takes from any distance, landing anywhere beyond. A man passing through the far row while taking stays a man.</item>
/// <item>As in Mauritania, a taken piece is lifted at once, so a mullah may cross the point it stood on. In the
/// second rule set the taken pieces are lifted at the end of the turn, and can't be jumped again.</item>
/// <item>A side with no pieces, or no move, loses. <see cref="QuietLimit"/> mullah moves in a row without a
/// capture is a draw.</item>
/// </list>
/// The third rule set is the small game on 5×5 points, with twelve each. Board cells: a grid one wider than the
/// points (10×10 or 6×6), the points in the rows below the first. The top row keeps <see cref="ChainCell"/>
/// (the taking piece's cell + 1 part-way through a turn) and <see cref="QuietCell"/>.
/// </summary>
public sealed class ZammaRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, ICellLook
{
    public GameType Type => GameType.Zamma;

    public const int Size = 10, N = 9, ChainCell = 0, QuietCell = 1, PiecesEach = 40, QuietLimit = 50;
    public static readonly IReadOnlyList<string> Variants = ["Nine by nine, as in Mauritania", "Nine by nine, taken pieces lifted at the end", "Five by five (12 pieces each)"];
    /// <summary>The count that marks a piece taken but not yet lifted.</summary>
    public const int TakenMark = 1;
    public static int SizeOf(int variant) => variant == 2 ? 6 : Size;

    /// <summary>For each point, the points along each line leading from it.</summary>
    private static readonly int[][][] LargeRays = BuildRays(N), SmallRays = BuildRays(5);

    private readonly Random _random;

    public ZammaRules() : this(new Random()) { }

    public ZammaRules(Random random) => _random = random;

    /// <summary>The cell of a point by row (0 at the top) and column.</summary>
    public static int Cell(int row, int col) => (row + 1) * Size + col;
    /// <summary>The cell of a point on a grid <paramref name="size"/> wide.</summary>
    private static int CellOf(int point, int size) => (point / (size - 1) + 1) * size + point % (size - 1);
    private static int PointOf(int cell, int size) => (cell / size - 1) * (size - 1) + cell % size;
    public static bool IsPoint(int cell, int size = Size) => cell >= size && cell < size * size && cell % size < size - 1;
    private static bool IsValidBoard(Board board) => board.Size is Size or 6 && board.Depth == 1;
    private static int PointsOn(Board board) => (board.Size - 1) * (board.Size - 1);

    private static int[][][] BuildRays(int n)
    {
        var grid = new AlquerqueGrid(n, n);
        return grid.Points.Select(p => grid.Directions(p).Select(d =>
        {
            var ray = new List<int>();
            for (int c = grid.Step(p, d); c >= 0; c = grid.Step(c, d)) ray.Add(c);
            return ray.ToArray();
        }).Where(r => r.Length > 0).ToArray()).ToArray();
    }

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        int points = PointsOn(board);
        for (int p = 0; p < points; p++)
        {
            if (p == points / 2) continue;
            // Four rows each (two on the small board), and the points to a side's right of the middle row (X looks up the board).
            board.MakeMove(CellOf(p, board.Size), p > points / 2 ? Player.X : Player.O, PieceType.Pawn);
        }
    }

    // ── A plain position, shared by the rules and the computer ──────

    /// <summary>A whole turn: where it starts, where it goes first, and the position it leads to.</summary>
    private sealed record Turn(int From, int FirstTo, Position After);

    private sealed class Position(int n, bool liftLater) : ITurnPosition<Position, Turn>
    {
        /// <summary>±1 a man, ±2 a mullah; X positive. A taken piece not yet lifted is the taker's sign × <see cref="Taken"/>: it blocks, and can't be jumped.</summary>
        public readonly sbyte[] At = new sbyte[n * n];
        private const int Taken = 3;
        private int N => n;
        private int Points => n * n;
        private int[][][] Rays => n == 5 ? SmallRays : LargeRays;
        public int Chain = -1, Quiet;
        public bool XMoves;

        public bool FirstToMove => XMoves;
        private int Side => XMoves ? 1 : -1;

        public Position Clone()
        {
            var c = new Position(n, liftLater) { Chain = Chain, Quiet = Quiet, XMoves = XMoves };
            Array.Copy(At, c.At, Points);
            return c;
        }

        /// <summary>The jumps open to the piece on <paramref name="from"/>: whom it takes and where it lands.</summary>
        public List<(int Over, int To)> Jumps(int from)
        {
            var jumps = new List<(int, int)>();
            int piece = At[from], side = Math.Sign(piece);
            bool flies = Math.Abs(piece) == 2;
            foreach (var ray in Rays[from])
            {
                int k = 0;
                while (flies && k < ray.Length && At[ray[k]] == 0) k++;
                if (k >= ray.Length - 1 || Math.Sign(At[ray[k]]) != -side) continue;
                int over = ray[k];
                for (int j = k + 1; j < ray.Length && At[ray[j]] == 0; j++)
                {
                    jumps.Add((over, ray[j]));
                    if (!flies) break;
                }
            }
            return jumps;
        }

        private int _effort;

        /// <summary>The most pieces the piece on <paramref name="from"/> can take from here.</summary>
        public int Most(int from)
        {
            _effort = 20_000; // far more than real games need; keeps a freak position from hanging
            return MostFrom(from);
        }

        private int MostFrom(int from)
        {
            int best = 0;
            foreach (var (over, to) in Jumps(from))
            {
                if (--_effort < 0) return Math.Max(best, 1);
                sbyte piece = At[from], taken = At[over];
                At[from] = 0; At[over] = liftLater ? (sbyte)(Math.Sign(piece) * Taken) : (sbyte)0; At[to] = piece;
                best = Math.Max(best, 1 + MostFrom(to));
                At[to] = 0; At[over] = taken; At[from] = piece;
            }
            return best;
        }

        /// <summary>The pieces that may move now and the points each may go to first.</summary>
        public List<(int From, int Over, int To)> FirstSteps()
        {
            var steps = new List<(int, int, int)>();
            int most = 0;
            foreach (int p in Chain >= 0 ? [Chain] : Enumerable.Range(0, Points))
            {
                if (Math.Sign(At[p]) != Side) continue;
                var jumps = Jumps(p);
                if (jumps.Count == 0) continue;
                foreach (var (over, to) in jumps)
                {
                    int n = 1 + AfterJump(p, over, to).Most(to);
                    if (n < most) continue;
                    if (n > most) { steps.Clear(); most = n; }
                    steps.Add((p, over, to));
                }
            }
            if (most > 0 || Chain >= 0) return steps;
            for (int p = 0; p < Points; p++)
            {
                if (Math.Sign(At[p]) != Side) continue;
                bool man = Math.Abs(At[p]) == 1;
                foreach (var ray in Rays[p])
                    foreach (int to in ray)
                    {
                        if (At[to] != 0 || man && (to / N - p / N) * -Side <= 0) break; // men go forward only
                        steps.Add((p, -1, to));
                        if (man) break;
                    }
            }
            return steps;
        }

        private Position AfterJump(int from, int over, int to)
        {
            var next = Clone();
            next.At[to] = At[from];
            next.At[from] = 0;
            next.At[over] = liftLater && over != from ? (sbyte)(Math.Sign(At[from]) * Taken) : (sbyte)0;
            return next;
        }

        /// <summary>Plays one step or jump; the turn passes unless the piece can go on taking.</summary>
        public Position Step(int from, int over, int to)
        {
            var next = AfterJump(from, over < 0 ? from : over, to);
            bool man = Math.Abs(At[from]) == 1;
            next.Quiet = over < 0 && !man ? Quiet + 1 : 0;
            if (over >= 0 && next.Jumps(to).Count > 0) { next.Chain = to; return next; }
            next.Chain = -1;
            if (liftLater && over >= 0) for (int p = 0; p < next.At.Length; p++) if (Math.Abs(next.At[p]) == Taken) next.At[p] = 0;
            if (man && to / N == (XMoves ? 0 : N - 1)) next.At[to] = (sbyte)(2 * Side);
            next.XMoves = !XMoves;
            return next;
        }

        private IReadOnlyList<Turn>? _turns;

        public IReadOnlyList<Turn> Moves()
        {
            if (_turns is not null) return _turns;
            var turns = new List<Turn>();
            foreach (var (from, over, to) in FirstSteps()) Follow(from, to, Step(from, over, to));
            return _turns = turns;

            void Follow(int from, int firstTo, Position p)
            {
                if (p.Chain < 0) { turns.Add(new Turn(from, firstTo, p)); return; }
                if (turns.Count > 60) return; // the same pieces in another order, by then
                foreach (var (f, o, t) in p.FirstSteps()) Follow(from, firstTo, p.Step(f, o, t));
            }
        }

        public Position Play(Turn move) => move.After;

        /// <summary>Whether the side to move has the better of an ending: few enemies left, and at least twice their strength.</summary>
        public bool Finishing
        {
            get
            {
                int mine = 0, theirs = 0, enemies = 0;
                foreach (int piece in At)
                {
                    int strength = Math.Abs(piece) switch { 1 => 1, 2 => 4, _ => 0 };
                    if (Math.Sign(piece) == Side) mine += strength; else { theirs += strength; enemies += piece == 0 ? 0 : 1; }
                }
                return enemies <= 6 && mine >= theirs * 2;
            }
        }

        private GameResult? _result;

        public GameResult Result() => _result ??= FirstSteps().Count == 0 ? XMoves ? GameResult.OWins : GameResult.XWins
            : Quiet >= QuietLimit ? GameResult.Draw : GameResult.InProgress;

        public bool IsOver => Result() != GameResult.InProgress;

        public int Score()
        {
            switch (Result())
            {
                case GameResult.Draw: return 0;
                case GameResult.XWins: return TurnSearch.Won;
                case GameResult.OWins: return -TurnSearch.Won;
            }
            int score = 0;
            for (int p = 0; p < Points; p++)
            {
                int piece = At[p];
                if (piece == 0) continue;
                int row = p / N, col = p % N, ahead = piece > 0 ? N - 1 - row : row;
                // A home row held keeps mullahs away; pieces on the side lines are harder to take.
                score += Math.Abs(piece) == 2 ? 200 * piece
                    : piece * (100 + 2 * ahead + (ahead == 0 ? 8 : 0) + (col == 0 || col == N - 1 ? 3 : 0));
            }
            // A capture waiting for the side to move is worth most of what it takes.
            foreach (var (from, over, to) in FirstSteps())
            {
                if (over < 0) break;
                return score + Side * 90 * (1 + AfterJump(from, over, to).Most(to));
            }
            return score;
        }
    }

    private static Position Read(Board board, Player toMove)
    {
        var p = new Position(board.Size - 1, board.Variant == 1) { XMoves = toMove == Player.X, Quiet = board.GetCount(QuietCell) };
        int points = PointsOn(board);
        for (int i = 0; i < points; i++)
        {
            int cell = CellOf(i, board.Size), rank = board.GetPiece(cell) == PieceType.King ? 2 : 1;
            if (board.GetCount(cell) == TakenMark) rank = -3; // the other side's now, in the way
            p.At[i] = (sbyte)(board[cell] switch { Player.X => rank, Player.O => -rank, _ => 0 });
        }
        if (board.GetCount(ChainCell) is > 0 and var chain)
        {
            p.Chain = PointOf(chain - 1, board.Size);
            p.XMoves = board[chain - 1] == Player.X;
        }
        return p;
    }

    /// <summary>The position with <paramref name="player"/> to act, or null when it isn't theirs to act.</summary>
    private static Position? For(Board board, Player player)
    {
        if (!IsValidBoard(board) || player == Player.None) return null;
        var p = Read(board, player);
        return p.XMoves == (player == Player.X) && !p.IsOver ? p : null;
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        if (playerToMove != Player.None) return Read(board, playerToMove).Result();
        foreach (var p in new[] { Player.X, Player.O })
            if (Enumerable.Range(0, PointsOn(board)).All(i => board[CellOf(i, board.Size)] != p)) return p == Player.X ? GameResult.OWins : GameResult.XWins;
        return GameResult.InProgress;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        For(board, player)?.FirstSteps().Select(s => CellOf(s.From, board.Size)).Distinct().ToList() ?? [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        !IsPoint(from, board.Size) ? [] : For(board, player)?.FirstSteps().Where(s => CellOf(s.From, board.Size) == from).Select(s => CellOf(s.To, board.Size)).Distinct().ToList() ?? [];

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        var step = IsPoint(from, board.Size) && For(board, player) is { } p
            ? p.FirstSteps().Where(s => CellOf(s.From, board.Size) == from && CellOf(s.To, board.Size) == to).Cast<(int From, int Over, int To)?>().FirstOrDefault() : null;
        if (step is not { } s) throw new ArgumentOutOfRangeException(nameof(to), "Not a legal Zamma move.");
        var after = Read(board, player).Step(s.From, s.Over, s.To);
        board.UndoMove(from);
        if (s.Over >= 0)
        {
            board.SetCount(CellOf(s.Over, board.Size), TakenMark);
            bool lift = board.Variant != 1 || after.Chain < 0;
            for (int i = 0; lift && i < PointsOn(board); i++) if (board.GetCount(CellOf(i, board.Size)) == TakenMark) board.UndoMove(CellOf(i, board.Size));
        }
        board.MakeMove(to, player, Math.Abs(after.At[s.To]) == 2 ? PieceType.King : PieceType.Pawn);
        board.SetCount(ChainCell, after.Chain >= 0 ? to + 1 : 0);
        board.SetCount(QuietCell, after.Quiet);
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer player ─────────────────────────────────────────────

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (For(board, player) is not { } start) return null;
        var turns = start.Moves();
        // A won game still has to be finished: with few pieces left even Medium looks far enough ahead to trap a mullah.
        var (depth, limit) = difficulty switch { Difficulty.Easy => (1, 800), Difficulty.Medium => start.Finishing ? (8, 500) : (2, 800), _ => (10, 800) };
        var pick = difficulty == Difficulty.Easy && _random.Next(3) == 0
            ? turns[_random.Next(turns.Count)]
            : TurnSearch.Best<Position, Turn>(start, depth, limit, _random);
        return (CellOf(pick.From, board.Size) + 1) * 10000 + CellOf(pick.FirstTo, board.Size);
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => Read(board, maximizer).Score() * (maximizer == Player.X ? 1 : -1);

    // ── Words and looks ─────────────────────────────────────────────

    private static string Name(int cell, int size) => $"{(char)('a' + cell % size)}{size - cell / size}";

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        var enemy = mover == Player.X ? Player.O : Player.X;
        int size = before.Size;
        int Left(Board b) => Enumerable.Range(0, PointsOn(b)).Count(i => b[CellOf(i, size)] == enemy && b.GetCount(CellOf(i, size)) != TakenMark);
        bool crowned = before.GetPiece(from) == PieceType.Pawn && after.GetPiece(to) == PieceType.King;
        return $"{Name(from, size)}{(Left(after) < Left(before) ? "×" : "–")}{Name(to, size)}{(crowned ? ", a mullah" : "")}";
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (For(board, toMove) is not { } p) return null;
        var steps = p.FirstSteps();
        if (p.Chain >= 0) return "Keep taking with the same piece.";
        if (steps[0].Over >= 0)
        {
            int most = 1 + p.Step(steps[0].From, steps[0].Over, steps[0].To).Most(steps[0].To);
            return most > 1 ? $"You must take, the way that takes the most: {most} pieces." : "You must take a piece.";
        }
        return p.Quiet >= QuietLimit - 12 ? $"{Counted.Of(QuietLimit - p.Quiet, "mullah move")} left without a capture before it's a draw."
            : "Move a man one point forward along a line, straight or diagonally. Mullahs go any distance.";
    }

    int ICellLook.Columns(int size) => size - 1;
    string? ICellLook.SideWord(Player side) => side switch { Player.X => "Black", Player.O => "White", _ => null };
    (string Glyph, bool Tinted) ICellLook.TurnIcon(Player side) => (side == Player.X ? "⚫" : "⚪", false);

    string ICellLook.Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (!IsPoint(cell, size))
            return cell == ChainCell && count > 0 ? $"The piece on {Name(count - 1, size)} must go on taking"
                : cell == QuietCell && count > 0 ? $"{Counted.Of(count, "mullah move")} without a capture" : "Not a point";
        return $"{Name(cell, size)}, {(count == TakenMark ? "taken: " : "")}{(owner == Player.None ? "empty" : $"{(owner == Player.X ? "black" : "white")} {(piece == PieceType.King ? "mullah" : "man")}")}";
    }

    (string Text, string Class) ICellLook.Face(int cell, int size, Player owner, PieceType piece, int count, bool visible) =>
        !IsPoint(cell, size) ? ("", "look-off") : count == TakenMark ? ("✕", "look-off") : owner == Player.None ? ("·", "look-off")
        : (piece == PieceType.King ? owner == Player.X ? "♛" : "♕" : owner == Player.X ? "●" : "○", "");
}
