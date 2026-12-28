using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Dameo (Christian Freeling, 2000): draughts on all 64 squares, where a whole line of men can step forward
/// together. Men move forward, straight or slantwise, and capture forward, sideways and back; kings move like
/// chess queens. Captures go along ranks and files only, must be made, and must take as many as possible.
/// <para>
/// The grid is 9 × 9 with the board in the first eight rows and columns. During a chain of captures
/// <see cref="ChainCell"/> holds the capturing piece's cell + 1, and the pieces already jumped have a count of
/// 1: they stay on the board, and in the way, until the chain ends.
/// </para>
/// </summary>
public sealed class DameoRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IPositionHistoryRules, ICellLook
{
    public GameType Type => GameType.Dameo;

    public const int Size = 9, Side = 8, ChainCell = 80;
    /// <summary>Turns in a row with only kings moving and nothing taken before the game is drawn.</summary>
    public const int QuietLimit = 50;

    private readonly Random _random;
    public DameoRules() : this(new Random()) { }
    public DameoRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    public static bool IsSquare(int cell) => cell >= 0 && cell / Size < Side && cell % Size < Side;
    public static int Cell(int row, int col) => row * Size + col;
    public static string SquareName(int cell) => $"{(char)('a' + cell % Size)}{Side - cell / Size}";
    private static Player Other(Player p) => p == Player.X ? Player.O : Player.X;

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        for (int r = 0; r < 3; r++)
            for (int c = r; c < Side - r; c++)
            {
                board.MakeMove(Cell(r, c), Player.O, PieceType.Pawn);
                board.MakeMove(Cell(Side - 1 - r, c), Player.X, PieceType.Pawn);
            }
    }

    // ── A position, compact: 1 and 2 are X's man and king, -1 and -2 O's ──

    private const int Off = 9;
    /// <summary>Right, left, down, up, then the diagonals.</summary>
    private static readonly int[] Ways = [1, -1, Size, -Size, Size + 1, Size - 1, 1 - Size, -Size - 1];
    private static readonly int[] Squares = [.. Enumerable.Range(0, Size * Side).Where(IsSquare)];

    /// <summary>
    /// A whole turn: where from, where to, what was taken. <paramref name="First"/> is the first landing of a chain.
    /// </summary>
    private readonly record struct Turn(int From, int To, int First, int[] Taken);

    private sealed class Pos
    {
        /// <summary>The board with a margin of two rows above and below, so looking off it is safe.</summary>
        private readonly int[] _at = new int[Size * (Side + 4)];
        public ref int this[int cell] => ref _at[cell + 2 * Size];

        public Pos()
        {
            Array.Fill(_at, Off);
            foreach (int s in Squares) this[s] = 0;
        }

        public Pos(Board board) : this()
        {
            foreach (int s in Squares)
                this[s] = (board[s] == Player.X ? 1 : board[s] == Player.O ? -1 : 0) * (board.GetPiece(s) == PieceType.King ? 2 : 1);
        }

        private readonly List<int> _taken = [];
        private int _most, _start, _first;

        /// <summary>The captures open to one piece that take the most, at least <paramref name="most"/>; adds them to the list, clearing it for a longer one.</summary>
        public void Captures(int from, ref int most, List<Turn> into)
        {
            int piece = this[from], sign = Math.Sign(piece);
            _most = most; _start = from; _first = -1;
            this[from] = 0;
            Jump(from, piece, sign, into);
            this[from] = piece;
            most = _most;
        }

        private void Jump(int at, int piece, int sign, List<Turn> into)
        {
            bool any = false;
            for (int w = 0; w < 4; w++)
            {
                int d = Ways[w], v = at + d;
                if (piece is 2 or -2) while (this[v] == 0) v += d;
                int prey = this[v];
                if (prey == 0 || prey == Off || Math.Sign(prey) == sign || _taken.Contains(v)) continue;
                for (int to = v + d; this[to] == 0; to += d)
                {
                    any = true;
                    bool opening = _taken.Count == 0;
                    if (opening) _first = to;
                    _taken.Add(v);
                    Jump(to, piece, sign, into);
                    _taken.RemoveAt(_taken.Count - 1);
                    if (piece is 1 or -1) break;
                }
            }
            if (any || _taken.Count == 0 || _taken.Count < _most) return;
            if (_taken.Count > _most) { into.Clear(); _most = _taken.Count; }
            into.Add(new Turn(_start, at, _first, [.. _taken]));
        }

        public List<Turn> Turns(int sign)
        {
            var list = new List<Turn>(48);
            int most = 0;
            foreach (int s in Squares) if (this[s] * sign > 0) Captures(s, ref most, list);
            if (most > 0) return list;
            foreach (int s in Squares)
            {
                int piece = this[s] * sign;
                if (piece == 2)
                {
                    foreach (int d in Ways) for (int to = s + d; this[to] == 0; to += d) list.Add(new Turn(s, to, to, []));
                }
                else if (piece == 1)
                {
                    int ahead = sign > 0 ? -Size : Size;
                    for (int lean = -1; lean <= 1; lean++)
                    {
                        // Past every man of its own in the line: the rear one coming round to the front is the whole line stepping.
                        int to = s + ahead + lean;
                        while (this[to] == sign) to += ahead + lean;
                        if (this[to] == 0) list.Add(new Turn(s, to, to, []));
                    }
                }
            }
            return list;
        }

        /// <summary>Makes a turn; returns the piece that moved as it was, for <see cref="Undo"/>.</summary>
        public (int Piece, int[] Were) Make(Turn t)
        {
            int piece = this[t.From];
            var were = t.Taken.Length == 0 ? [] : new int[t.Taken.Length];
            for (int i = 0; i < were.Length; i++) { were[i] = this[t.Taken[i]]; this[t.Taken[i]] = 0; }
            this[t.From] = 0;
            this[t.To] = piece == 1 && t.To < Size ? 2 : piece == -1 && t.To >= Size * (Side - 1) ? -2 : piece;
            return (piece, were);
        }

        public void Undo(Turn t, (int Piece, int[] Were) was)
        {
            this[t.To] = 0;
            this[t.From] = was.Piece;
            for (int i = 0; i < was.Were.Length; i++) this[t.Taken[i]] = was.Were[i];
        }

        /// <summary>How well X stands: men worth more the further they have come, kings about three and a half men.</summary>
        public int Standing()
        {
            int score = 0;
            foreach (int s in Squares)
            {
                int row = s / Size, middle = Math.Min(s % Size, 7 - s % Size);
                score += this[s] switch
                {
                    1 => 100 + Forward[7 - row] + middle,
                    -1 => -100 - Forward[row] - middle,
                    2 => 360, -2 => -360, _ => 0,
                };
            }
            return score;
        }
    }

    private static readonly int[] Forward = [6, 2, 2, 5, 10, 20, 40, 0];

    // ── The rules ───────────────────────────────────────────────────

    /// <summary>The capture steps open now: from a square to a landing, on a way to taking the most.</summary>
    private static List<(int From, int To)> Options(Board board, Player player)
    {
        int sign = player == Player.X ? 1 : -1, chain = board.GetCount(ChainCell) - 1;
        var pos = new Pos(board);
        if (chain < 0) return [.. pos.Turns(sign).Select(t => (t.From, t.First)).Distinct()];
        if (board[chain] != player) return [];
        // Pieces already jumped stay in the way, and can't be jumped again.
        foreach (int s in Squares) if (board.GetCount(s) > 0) pos[s] = Off;
        int most = 0;
        var list = new List<Turn>();
        pos.Captures(chain, ref most, list);
        return [.. list.Select(t => (t.From, t.First)).Distinct()];
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        bool x = Squares.Any(s => board[s] == Player.X), o = Squares.Any(s => board[s] == Player.O);
        if (!x || !o) return x ? GameResult.XWins : o ? GameResult.OWins : GameResult.InProgress;
        if (playerToMove is not (Player.X or Player.O) || board.GetCount(ChainCell) > 0) return GameResult.InProgress;
        return Options(board, playerToMove).Count == 0 ? Other(playerToMove).WinFor() : GameResult.InProgress;
    }

    public (GameResult Result, string Reason)? CheckHistory(IReadOnlyList<Board> positions, Player toMove)
    {
        if (positions.Count == 0 || !IsValidBoard(positions[^1])) return null;
        var result = CheckResult(positions[^1], toMove);
        if (result != GameResult.InProgress) return (result, Squares.Any(s => positions[^1][s] == toMove) ? "No move left" : "Every piece taken");
        if (Repeats.ThreeTimes(positions)) return (GameResult.Draw, "The same position three times");
        int Men(Board b) => Squares.Sum(s => b.GetPiece(s) == PieceType.Pawn ? (b[s] == Player.X ? 8 - s / Size : 1 + s / Size) : 0);
        int Pieces(Board b) => Squares.Count(s => b[s] != Player.None);
        if (positions.Count <= QuietLimit) return null;
        var (now, then) = (positions[^1], positions[^(QuietLimit + 1)]);
        return Men(now) == Men(then) && Pieces(now) == Pieces(then) ? (GameResult.Draw, $"{QuietLimit} moves with only kings and nothing taken") : null;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        !IsValidBoard(board) || player is not (Player.X or Player.O) ? [] : [.. Options(board, player).Select(m => m.From).Distinct().Order()];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        !IsValidBoard(board) || !IsSquare(from) || board[from] != player ? [] : [.. Options(board, player).Where(m => m.From == from).Select(m => m.To).Distinct()];

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That piece can't move there.");
        var piece = board.GetPiece(from);
        int prey = -1, d = Step(from, to);
        for (int s = from + d; s != to && prey < 0; s += d) if (board[s] == Other(player) && board.GetCount(s) == 0) prey = s;
        board.UndoMove(from);
        board.MakeMove(to, player, piece);
        if (prey >= 0)
        {
            board.SetCount(prey, 1);
            board.SetCount(ChainCell, to + 1);
            if (Options(board, player).Count > 0) return; // the chain goes on
            foreach (int s in Squares) if (board.GetCount(s) > 0) board.UndoMove(s);
            board.SetCount(ChainCell, 0);
        }
        if (piece == PieceType.Pawn && to / Size == (player == Player.X ? 0 : Side - 1)) board.MakeMove(to, player, PieceType.King);
    }

    /// <summary>One square's step on the way from one to the other (a rank, a file or a diagonal).</summary>
    private static int Step(int from, int to) => Math.Sign(to / Size - from / Size) * Size + Math.Sign(to % Size - from % Size);

    public int[]? GetWinningLine(Board board) => null;

    public int GetPointers(int index) => 0;

    // ── The computer ────────────────────────────────────────────────

    private const int Win = 100_000;

    public int HeuristicEvaluate(Board board, Player maximizer) =>
        !IsValidBoard(board) ? 0 : (maximizer == Player.O ? -1 : 1) * new Pos(board).Standing();

    private sealed class Search(Pos p, long budgetMs)
    {
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private int _nodes;
        public bool Stopped;

        public int Value(int sign, int depth, int alpha, int beta)
        {
            if (Stopped || ((++_nodes & 255) == 0 && (Stopped = _clock.ElapsedMilliseconds > budgetMs))) return 0;
            var turns = p.Turns(sign);
            if (turns.Count == 0) return -Win - depth;
            // Quiet positions only: captures are followed to their end.
            if (depth <= 0 && turns[0].Taken.Length == 0) return sign * p.Standing();
            int best = int.MinValue + 1;
            foreach (var t in turns)
            {
                var was = p.Make(t);
                int v = -Value(-sign, depth - 1, -beta, -Math.Max(alpha, best));
                p.Undo(t, was);
                if (Stopped) return 0;
                if (v > best) best = v;
                if (best >= beta) break;
            }
            return best;
        }
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board) || player is not (Player.X or Player.O)) return null;
        var options = Options(board, player);
        if (options.Count == 0) return null;
        int Encode(int from, int to) => (from + 1) * 10000 + to;
        if (options.Count == 1) return Encode(options[0].From, options[0].To);
        int sign = player == Player.X ? 1 : -1;
        var p = new Pos(board);
        if (board.GetCount(ChainCell) > 0) return Encode(options[0].From, options[0].To); // every way on takes as many
        var order = p.Turns(sign).OrderBy(_ => _random.Next()).ToList();
        if (difficulty == Difficulty.Easy && _random.NextDouble() < 0.3) return Encode(order[0].From, order[0].First);
        var (maxDepth, ms) = difficulty switch { Difficulty.Easy => (1, 200), Difficulty.Medium => (3, 400), _ => (20, 800) };
        var search = new Search(p, ms);
        var best = order[0];
        for (int depth = 1; depth <= maxDepth; depth++)
        {
            int alpha = int.MinValue + 1;
            var bestNow = best;
            var scored = new List<(Turn T, int Score)>();
            foreach (var t in order)
            {
                int luck = _random.Next(4);
                var was = p.Make(t);
                int v = luck - search.Value(-sign, depth - 1, int.MinValue + 1, alpha == int.MinValue + 1 ? int.MaxValue : luck - alpha);
                p.Undo(t, was);
                if (search.Stopped) break;
                scored.Add((t, v));
                if (v > alpha) { alpha = v; bestNow = t; }
            }
            if (scored.Count > 0) best = bestNow;
            if (search.Stopped || Math.Abs(alpha) >= Win) break;
            order = [best, .. scored.OrderByDescending(s => s.Score).Select(s => s.T).Where(t => t != best)];
        }
        return Encode(best.From, best.First);
    }

    // ── Words ───────────────────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || toMove is not (Player.X or Player.O)) return null;
        if (board.GetCount(ChainCell) > 0) return "Keep jumping with the same piece.";
        int most = 0;
        var pos = new Pos(board);
        foreach (int s in Squares) if (board[s] == toMove) pos.Captures(s, ref most, []);
        return most switch
        {
            0 => "Step a man forward, or click the back man of a line to move the whole line up.",
            1 => "You must take a piece.",
            _ => $"You must take the most you can: {Counted.Of(most, "piece")}.",
        };
    }

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        int d = Step(from, to), line = 0;
        bool took = false;
        for (int s = from; s != to; s += d) { if (before[s] == mover) line++; else if (before[s] != Player.None) took = true; }
        string name = $"{SquareName(from)}{(took ? "×" : "–")}{SquareName(to)}";
        if (!took && line > 1) name += $" (a line of {line})";
        return after.GetPiece(to) == PieceType.King && before.GetPiece(from) == PieceType.Pawn ? $"{name}, a king" : name;
    }

    // ── How the cells look ──────────────────────────────────────────

    int ICellLook.Columns(int size) => Side;
    int ICellLook.Rows(int size) => Side;
    bool ICellLook.MarksEveryChoice => false;
    string? ICellLook.SideWord(Player side) => side switch { Player.X => "Blue", Player.O => "Red", _ => null };
    (string, bool) ICellLook.TurnIcon(Player side) => ("⛂", true);

    string ICellLook.Label(int cell, int size, Player owner, PieceType piece, int count, bool visible) => !IsSquare(cell) ? "Off the board"
        : owner == Player.None ? $"{SquareName(cell)}, empty"
        : $"{SquareName(cell)}, {(owner == Player.X ? "Blue" : "Red")} {(piece == PieceType.King ? "king" : "man")}{(count > 0 ? ", jumped" : "")}";

    (string, string) ICellLook.Face(int cell, int size, Player owner, PieceType piece, int count, bool visible) => owner == Player.None ? ("", "")
        : (piece == PieceType.King ? "⛃" : "⛂", count > 0 ? "look-off" : owner == Player.X ? "look-x" : "look-o");
}
