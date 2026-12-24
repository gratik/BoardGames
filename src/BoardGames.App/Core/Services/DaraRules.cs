using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Dara, a game of lines from Nigeria, Niger and Burkina Faso, played in five rows of six holes in the sand.
/// <list type="bullet">
/// <item>Each side drops its <see cref="Pieces"/> pieces in turn on empty holes. As in Niger, a drop may not
/// make three in a row; in the second rule set, as in Nigeria, it may, but takes nothing. Four is never allowed.</item>
/// <item>Then the pieces move, one hole at a time across or up and down. A move that makes exactly three in a
/// row, across or up and down, takes an enemy piece that isn't itself in a three (any, if all are). One piece
/// is taken even if two threes are made. A line of four or more may never be made.</item>
/// <item>A side with fewer than three pieces, or with no move, loses. <see cref="QuietLimit"/> moves without
/// a capture is a draw.</item>
/// </list>
/// Board cells: a 6×6 grid, the board in its lower five rows. The top row keeps <see cref="QuietCell"/>,
/// <see cref="TakeCell"/> (owned by the side that must take a piece) and the hands.
/// </summary>
public sealed class DaraRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, ICellLook
{
    public GameType Type => GameType.Dara;

    public const int Size = 6, Rows = 5, Cols = 6, Pieces = 12, QuietLimit = 100;
    public static readonly IReadOnlyList<string> Variants = ["As in Niger (no threes while dropping)", "As in Nigeria (threes allowed while dropping)"];
    public const int QuietCell = 1, TakeCell = 2, HandX = 3, HandO = 4;
    private const int Points = Rows * Cols;

    private readonly Random _random;

    public DaraRules() : this(new Random()) { }

    public DaraRules(Random random) => _random = random;

    public static int Cell(int row, int col) => (row + 1) * Size + col;
    public static bool IsHole(int cell) => cell is >= Size and < Size * Size;
    private static int HandOf(Player p) => p == Player.X ? HandX : HandO;
    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    /// <summary>A side's pieces, on the board and in hand.</summary>
    public static int Total(Board board, Player p) =>
        board.GetCount(HandOf(p)) + Enumerable.Range(Size, Points).Count(c => board[c] == p);

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        SetHand(board, Player.X, Pieces);
        SetHand(board, Player.O, Pieces);
    }

    private static void SetHand(Board board, Player p, int n)
    {
        board.UndoMove(HandOf(p));
        if (n == 0) return;
        board.MakeMove(HandOf(p), p, PieceType.Pawn);
        board.SetCount(HandOf(p), n);
    }

    // ── A plain position, shared by the rules and the computer ──────

    /// <summary>A move: a drop (<c>From</c> -1), a step, or a capture (<c>Take</c> set, <c>From</c> -1).</summary>
    private readonly record struct Move(int From, int To, bool Take = false);

    private sealed class Position : ITurnPosition<Position, Move>
    {
        public readonly sbyte[] At = new sbyte[Points]; // 1 X, -1 O
        public int XHand, OHand, Quiet;
        public bool XMoves, MustTake, DropThrees;

        public bool FirstToMove => XMoves;
        public int Side => XMoves ? 1 : -1;
        public int Hand(int side) => side > 0 ? XHand : OHand;
        public bool Dropping => Hand(Side) > 0;

        /// <summary>How long a line of <paramref name="side"/>'s pieces through <paramref name="cell"/> would be, along the row or the column.</summary>
        public int Run(int cell, int side, bool across, int without = -1)
        {
            int step = across ? 1 : Cols, n = 1;
            foreach (int d in (ReadOnlySpan<int>)[-step, step])
                for (int c = cell + d; c >= 0 && c < Points && (!across || c / Cols == cell / Cols) && c != without && At[c] == side; c += d) n++;
            return n;
        }

        public bool InThree(int cell) => Run(cell, At[cell], true) == 3 || Run(cell, At[cell], false) == 3;

        private int Longest(int cell, int side, int without = -1) => Math.Max(Run(cell, side, true, without), Run(cell, side, false, without));

        public List<int> Steps(int from)
        {
            var to = new List<int>(4);
            foreach (int d in (ReadOnlySpan<int>)[-Cols, -1, 1, Cols])
            {
                int c = from + d;
                if (c < 0 || c >= Points || Math.Abs(d) == 1 && c / Cols != from / Cols || At[c] != 0) continue;
                if (Longest(c, At[from], from) <= 3) to.Add(c);
            }
            return to;
        }

        public List<int> Drops()
        {
            var open = new List<int>(Points);
            for (int c = 0; c < Points; c++) if (At[c] == 0) open.Add(c);
            var fair = open.FindAll(c => Longest(c, Side) < (DropThrees ? 4 : 3));
            return fair.Count > 0 ? fair : open;
        }

        public List<int> Takes()
        {
            var theirs = new List<int>(Pieces);
            for (int c = 0; c < Points; c++) if (At[c] == -Side) theirs.Add(c);
            var loose = theirs.FindAll(c => !InThree(c));
            return loose.Count > 0 ? loose : theirs;
        }

        public bool CanStep()
        {
            for (int c = 0; c < Points; c++) if (At[c] == Side && Steps(c).Count > 0) return true;
            return false;
        }

        private IReadOnlyList<Move>? _moves;

        public IReadOnlyList<Move> Moves()
        {
            if (_moves is not null) return _moves;
            var list = new List<Move>();
            if (MustTake) list.AddRange(Takes().Select(c => new Move(-1, c, true)));
            else if (Dropping) list.AddRange(Drops().Select(c => new Move(-1, c)));
            else
            {
                var quiet = new List<Move>();
                for (int c = 0; c < Points; c++)
                    if (At[c] == Side)
                        foreach (int to in Steps(c)) (Longest(to, Side, c) == 3 ? list : quiet).Add(new Move(c, to));
                list.AddRange(quiet);
            }
            return _moves = list;
        }

        public Position Play(Move m)
        {
            var next = new Position { XHand = XHand, OHand = OHand, Quiet = Quiet, XMoves = XMoves, DropThrees = DropThrees };
            Array.Copy(At, next.At, Points);
            if (m.Take)
            {
                next.At[m.To] = 0;
                next.Quiet = 0;
                next.XMoves = !XMoves;
                return next;
            }
            next.At[m.To] = (sbyte)Side;
            if (m.From < 0)
            {
                if (XMoves) next.XHand--; else next.OHand--;
            }
            else
            {
                next.At[m.From] = 0;
                next.Quiet++;
                next.MustTake = Longest(m.To, Side, m.From) == 3;
            }
            if (!next.MustTake) next.XMoves = !XMoves;
            return next;
        }

        public int Count(int side)
        {
            int n = Hand(side);
            foreach (var c in At) if (c == side) n++;
            return n;
        }

        public GameResult Result()
        {
            if (MustTake) return GameResult.InProgress;
            if (XHand + OHand > 0) return GameResult.InProgress;
            if (Count(1) < 3) return GameResult.OWins;
            if (Count(-1) < 3) return GameResult.XWins;
            if (!CanStep()) return XMoves ? GameResult.OWins : GameResult.XWins;
            return Quiet >= QuietLimit ? GameResult.Draw : GameResult.InProgress;
        }

        private GameResult? _result;
        public bool IsOver => (_result ??= Result()) != GameResult.InProgress;

        /// <summary>Pieces first, then steps that would make a three, room to move, and pairs that could grow.</summary>
        public int Score()
        {
            switch (_result ??= Result())
            {
                case GameResult.Draw: return 0;
                case GameResult.XWins: return TurnSearch.Won;
                case GameResult.OWins: return -TurnSearch.Won;
            }
            int score = 100 * (Count(1) - Count(-1));
            if (MustTake) score += 95 * Side;
            for (int c = 0; c < Points; c++)
            {
                int side = At[c];
                if (side == 0) continue;
                int col = c % Cols, row = c / Cols;
                score += side * (Math.Min(col, Cols - 1 - col) + Math.Min(row, Rows - 1 - row));
                foreach (int d in (ReadOnlySpan<int>)[-Cols, -1, 1, Cols])
                {
                    int to = c + d;
                    if (to < 0 || to >= Points || Math.Abs(d) == 1 && to / Cols != row || At[to] != 0) continue;
                    score += side * 2;
                    int run = Longest(to, side, c);
                    if (run == 3) score += side * (side == Side ? 45 : 22);
                }
            }
            return score;
        }
    }

    private static Position Read(Board board, Player toMove)
    {
        var p = new Position { XHand = board.GetCount(HandX), OHand = board.GetCount(HandO), Quiet = board.GetCount(QuietCell), DropThrees = board.Variant == 1 };
        for (int c = 0; c < Points; c++) p.At[c] = (sbyte)(board[c + Size] switch { Player.X => 1, Player.O => -1, _ => 0 });
        var taker = board[TakeCell];
        p.MustTake = taker != Player.None;
        p.XMoves = (p.MustTake ? taker : toMove) == Player.X;
        return p;
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        if (playerToMove != Player.None) return Read(board, playerToMove).Result();
        var x = Read(board, Player.X).Result(); // not knowing whose move it is, being stuck doesn't count
        return x == Read(board, Player.O).Result() ? x : GameResult.InProgress;
    }

    private static bool Acts(Board board, Player player) =>
        IsValidBoard(board) && player != Player.None && (board[TakeCell] == Player.None || board[TakeCell] == player);

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!Acts(board, player)) return [];
        var p = Read(board, player);
        if (p.Result() != GameResult.InProgress) return [];
        return p.Moves().Select(m => m.From < 0 ? -1 : m.From + Size).Distinct().ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!Acts(board, player)) return [];
        var p = Read(board, player);
        if (p.Result() != GameResult.InProgress) return [];
        return p.Moves().Where(m => (m.From < 0 ? -1 : m.From + Size) == from).Select(m => m.To + Size).ToList();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new ArgumentOutOfRangeException(nameof(to), "Not a legal Dara move.");
        var before = Read(board, player);
        var after = before.Play(new Move(from < 0 ? -1 : from - Size, to - Size, before.MustTake));
        if (before.MustTake) board.UndoMove(to);
        else
        {
            if (from >= 0) board.UndoMove(from); else SetHand(board, player, board.GetCount(HandOf(player)) - 1);
            board.MakeMove(to, player, PieceType.Pawn);
        }
        if (after.MustTake) board.MakeMove(TakeCell, player, PieceType.Hit); else board.UndoMove(TakeCell);
        board.SetCount(QuietCell, after.Quiet);
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer player ─────────────────────────────────────────────

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (GetAvailableMoves(board, player).Count == 0) return null;
        var start = Read(board, player);
        var moves = start.Moves();
        var pick = difficulty == Difficulty.Easy && _random.Next(3) == 0
            ? moves[_random.Next(moves.Count)]
            : TurnSearch.Best<Position, Move>(start, difficulty switch { Difficulty.Easy => 1, Difficulty.Medium => 2, _ => 9 }, 700, _random);
        return ((pick.From < 0 ? -1 : pick.From + Size) + 1) * 10000 + pick.To + Size;
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => Read(board, maximizer).Score() * (maximizer == Player.X ? 1 : -1);

    // ── Words and looks ─────────────────────────────────────────────

    private static string Name(int cell) => $"{(char)('a' + cell % Size)}{Size - cell / Size}";

    public string? Describe(Board before, Board after, int from, int to, Player mover) =>
        before[TakeCell] == mover ? $"takes {Name(to)}" : from < 0 ? $"@{Name(to)}" : $"{Name(from)}–{Name(to)}{(after[TakeCell] == mover ? ", a three" : "")}";

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || toMove == Player.None || CheckResult(board, toMove) != GameResult.InProgress) return null;
        if (board[TakeCell] == toMove) return "Three in a row! Take an enemy piece (one that isn't in a three, unless they all are).";
        int hand = board.GetCount(HandOf(toMove));
        if (hand > 0) return $"Drop a piece on an empty hole ({hand} left). {(board.Variant == 1 ? "Three in a row is allowed, but takes nothing yet." : "No three in a row yet.")}";
        int left = QuietLimit - board.GetCount(QuietCell);
        return left <= 20 ? $"Move a piece one hole. {left} moves left without a capture before it's a draw." : "Move a piece one hole across or up and down. Exactly three in a row takes a piece; four isn't allowed.";
    }

    int ICellLook.Columns(int size) => Cols;
    string? ICellLook.SideWord(Player side) => side switch { Player.X => "Nuts", Player.O => "Sticks", _ => null };
    (string Glyph, bool Tinted) ICellLook.TurnIcon(Player side) => (side == Player.X ? "●" : "❙", true);

    string ICellLook.Label(int cell, int size, Player owner, PieceType piece, int count, bool visible) => cell switch
    {
        QuietCell => count == 1 ? "1 move without a capture" : $"{count} moves without a capture",
        TakeCell when owner != Player.None => $"{(owner == Player.X ? "Nuts" : "Sticks")} must take a piece",
        HandX => $"Nuts in hand: {count}",
        HandO => $"Sticks in hand: {count}",
        _ when !IsHole(cell) => "Not a hole",
        _ => $"{Name(cell)}, {owner switch { Player.X => "nut", Player.O => "stick", _ => "empty" }}",
    };

    (string Text, string Class) ICellLook.Face(int cell, int size, Player owner, PieceType piece, int count, bool visible) =>
        cell is HandX or HandO ? (count > 0 ? $"{(cell == HandX ? "●" : "❙")}{count}" : "", cell == HandX ? "look-x" : "look-o")
        : !IsHole(cell) ? ("", "look-off")
        : owner == Player.None ? ("·", "look-off") : owner == Player.X ? ("●", "look-x") : ("❙", "look-o");
}
