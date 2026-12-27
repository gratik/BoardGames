using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Kharbga, the war game of Tunisia's and Libya's sands (in Libya, Siza), after kharbga.com and Al Jazeera's report from Tunisia:
/// <list type="bullet">
/// <item>49 holes in seven rows and 24 stones a side. The attacker (X) begins, and the two put down two stones at a
/// time until only the middle hole is empty.</item>
/// <item>The attacker moves first. A stone steps one hole across or up and down. Enemy stones caught between the one
/// that moved and another of its side are taken, up to three at once. A stone that steps in between two enemies is
/// safe.</item>
/// <item>The same stone goes on as long as it can take.</item>
/// <item>A side that can't move waits until it can. But if the attacker's first turn shuts the defender in, the
/// defender has won.</item>
/// <item>A side with one stone left has lost. After <see cref="QuietLimit"/> turns without a capture the side with
/// more stones wins, as it does when players stop.</item>
/// </list>
/// The second rule set is the children's board of five rows with 12 stones each. Left out: the defender's right to
/// exchange one stone for two.
/// <para>
/// Board cells: the holes fill all but the top row and the last column of the grid. The top row keeps
/// <see cref="QuietCell"/>, <see cref="ChainCell"/>, the hands, <see cref="AgainCell"/> and <see cref="OpeningCell"/>.
/// </para>
/// </summary>
public sealed class KharbgaRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, ICellLook
{
    public GameType Type => GameType.Kharbga;

    public const int Size = 8, QuietLimit = 60;
    public static readonly IReadOnlyList<string> Variants = ["Seven rows (24 stones each)", "Five rows (12 stones each)"];
    public static int SizeFor(int variant) => variant == 1 ? 6 : Size;
    public static int StonesFor(int variant) => variant == 1 ? 12 : 24;

    /// <summary>Turns without a capture; the cell + 1 of the stone that must go on taking; the stones still to put down.</summary>
    public const int QuietCell = 0, ChainCell = 1, HandX = 3, HandO = 4;
    /// <summary>Owned by the side that goes on: with its second stone, or with the stone that took.</summary>
    public const int AgainCell = 2;
    /// <summary>1 after the attacker's first turn, 2 from the next one on.</summary>
    public const int OpeningCell = 5;

    private readonly Random _random;

    public KharbgaRules() : this(new Random()) { }

    public KharbgaRules(Random random) => _random = random;

    public static bool IsHole(int cell, int size = Size) => cell >= size && cell < size * size && cell % size < size - 1;
    /// <summary>The cell of a hole, by its row and column from the top left.</summary>
    public static int Cell(int row, int col, int size = Size) => (row + 1) * size + col;
    private static int CellOf(int size, int hole) => Cell(hole / (size - 1), hole % (size - 1), size);
    private static int HoleOf(int size, int cell) => (cell / size - 1) * (size - 1) + cell % size;
    private static int HandOf(Player p) => p == Player.X ? HandX : HandO;
    private static bool IsValidBoard(Board board) => board.Size == SizeFor(board.Variant) && board.Depth == 1;

    /// <summary>A side's stones, on the board and in hand.</summary>
    public static int Total(Board board, Player p) =>
        board.GetCount(HandOf(p)) + Enumerable.Range(board.Size, board.Size * (board.Size - 1)).Count(c => board[c] == p);

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        SetHand(board, Player.X, StonesFor(board.Variant));
        SetHand(board, Player.O, StonesFor(board.Variant));
    }

    private static void SetHand(Board board, Player p, int n)
    {
        board.UndoMove(HandOf(p));
        if (n == 0) return;
        board.MakeMove(HandOf(p), p, PieceType.Pawn);
        board.SetCount(HandOf(p), n);
    }

    // ── A plain position, shared by the rules and the computer ──────

    /// <summary>A stone put down (<c>From</c> −1) or a step.</summary>
    private readonly record struct Move(int From, int To);

    private sealed class Position(int width) : ITurnPosition<Position, Move>
    {
        public readonly int Width = width, Middle = width * width / 2;
        public sbyte[] At = new sbyte[width * width]; // 1 X, -1 O
        public int XHand, OHand, Quiet, Chain = -1, Opening;
        /// <summary>Whether the side to move is in the middle of its turn.</summary>
        public bool Again;
        public bool XMoves;

        public bool FirstToMove => XMoves;
        public int Side => XMoves ? 1 : -1;
        public int Hand(int side) => side > 0 ? XHand : OHand;
        public bool Placing => XHand + OHand > 0;

        public Position Copy()
        {
            var p = (Position)MemberwiseClone();
            p.At = (sbyte[])At.Clone();
            p._moves = null;
            p._result = null;
            return p;
        }

        /// <summary>The hole <paramref name="steps"/> on from another in one of the four directions, or −1 off the board.</summary>
        public int On(int cell, int direction, int steps = 1)
        {
            int row = cell / Width, col = cell % Width;
            switch (direction) { case 0: row -= steps; break; case 1: col += steps; break; case 2: row += steps; break; default: col -= steps; break; }
            return row < 0 || col < 0 || row >= Width || col >= Width ? -1 : row * Width + col;
        }

        /// <summary>How many stones a side would take by stepping to a hole.</summary>
        public int Takes(int from, int to, int side)
        {
            int n = 0;
            for (int d = 0; d < 4; d++)
                if (On(to, d, 2) is var far && far >= 0 && far != from && At[far] == side && At[On(to, d)] == -side) n++;
            return n;
        }

        public bool CanStep(int side)
        {
            for (int c = 0; c < At.Length; c++)
                if (At[c] == 0) for (int d = 0; d < 4; d++) if (On(c, d) is var n && n >= 0 && At[n] == side) return true;
            return false;
        }

        /// <summary>The steps of a side, those that take the most first; only the taking ones while a stone goes on.</summary>
        public List<Move> Steps(int side)
        {
            var list = new List<(Move Move, int Takes)>(16);
            for (int to = 0; to < At.Length; to++)
            {
                if (At[to] != 0) continue;
                for (int d = 0; d < 4; d++)
                {
                    int from = On(to, d);
                    if (from < 0 || At[from] != side || Chain >= 0 && from != Chain) continue;
                    int takes = Takes(from, to, side);
                    if (Chain < 0 || takes > 0) list.Add((new Move(from, to), takes));
                }
            }
            list.Sort((a, b) => b.Takes.CompareTo(a.Takes));
            return list.ConvertAll(m => m.Move);
        }

        public List<int> Open()
        {
            var open = new List<int>(At.Length);
            for (int c = 0; c < At.Length; c++) if (At[c] == 0 && c != Middle) open.Add(c);
            return open;
        }

        private IReadOnlyList<Move>? _moves;
        public IReadOnlyList<Move> Moves() => _moves ??= Placing ? Open().ConvertAll(c => new Move(-1, c)) : Steps(Side);

        public Position Play(Move m)
        {
            var next = Copy();
            next.Do(m);
            return next;
        }

        /// <summary>Makes a move here and passes the turn on.</summary>
        public void Do(Move m)
        {
            _moves = null;
            _result = null;
            int side = Side;
            At[m.To] = (sbyte)side;
            if (m.From < 0)
            {
                if (XMoves) XHand--; else OHand--;
                Again = !Again;
                if (Again) return;
                XMoves = !XMoves;
                if (!Placing) XMoves = CanStep(1); // the attacker opens, if one of its stones is by the middle
                return;
            }
            At[m.From] = 0;
            bool took = false;
            for (int d = 0; d < 4; d++)
                if (On(m.To, d, 2) is var far && far >= 0 && At[far] == side && On(m.To, d) is var near && At[near] == -side) { At[near] = 0; took = true; }
            if (took)
            {
                Quiet = 0;
                for (int d = 0; d < 4; d++)
                    if (On(m.To, d) is var to && to >= 0 && At[to] == 0 && Takes(m.To, to, side) > 0) { Chain = m.To; Again = true; return; }
            }
            else if (Chain < 0) Quiet++;
            Chain = -1;
            Again = false;
            Opening = Opening == 0 && side > 0 ? 1 : 2;
            if (CanStep(-side) || Opening == 1) XMoves = !XMoves;
        }

        public int Count(int side)
        {
            int n = Hand(side);
            foreach (var c in At) if (c == side) n++;
            return n;
        }

        public GameResult Result()
        {
            if (Placing) return GameResult.InProgress;
            int x = Count(1), o = Count(-1);
            if (o < 2) return GameResult.XWins;
            if (x < 2) return GameResult.OWins;
            if (Again) return GameResult.InProgress;
            if (Opening == 1 && !CanStep(-1)) return GameResult.OWins;
            if (Quiet < QuietLimit) return GameResult.InProgress;
            return x > o ? GameResult.XWins : x < o ? GameResult.OWins : GameResult.Draw;
        }

        private GameResult? _result;
        public bool IsOver => (_result ??= Result()) != GameResult.InProgress;

        /// <summary>Stones first, then stones that could be taken next, and room to move.</summary>
        public int Score()
        {
            switch (_result ??= Result())
            {
                case GameResult.Draw: return 0;
                case GameResult.XWins: return TurnSearch.Won;
                case GameResult.OWins: return -TurnSearch.Won;
            }
            int score = 100 * (Count(1) - Count(-1));
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
            {
                int most = 0, room = 0;
                for (int to = 0; to < At.Length; to++)
                {
                    if (At[to] != 0) continue;
                    for (int d = 0; d < 4; d++)
                        if (On(to, d) is var from && from >= 0 && At[from] == side) { room++; most = Math.Max(most, Takes(from, to, side)); }
                }
                score += side * (Math.Min(room, 12) * 2 + most * (side == Side ? 70 : 25));
            }
            return score;
        }

        /// <summary>
        /// How good a hole is for a stone while the board fills. Corners can't be taken and edges only along the
        /// edge. Round the middle, the attacker needs a stone to open with, and its first step takes a stone beside
        /// the middle that has one of its own behind it.
        /// </summary>
        public double Worth(int cell)
        {
            int side = Side, row = cell / Width, col = cell % Width, edge = Width - 1;
            double worth = (row == 0 || row == edge ? 1 : 0) + (col == 0 || col == edge ? 1 : 0);
            for (int d = 0; d < 4; d++)
            {
                int near = On(Middle, d), far = On(Middle, d, 2);
                if (cell == near) worth += side > 0 ? Beside(1) == 0 ? 12 : 1 : At[far] > 0 ? -2 : At[far] < 0 ? 4 : 1.5;
                if (cell == far) worth += At[near] == -1 ? 6 : 2;
            }
            // Stones next to their own are harder to surround.
            for (int d = 0; d < 4; d++) if (On(cell, d) is var n && n >= 0 && At[n] == side) worth += 0.3;
            return worth;
        }

        private int Beside(int side)
        {
            int n = 0;
            for (int d = 0; d < 4; d++) if (At[On(Middle, d)] == side) n++;
            return n;
        }
    }

    private static Position Read(Board board, Player toMove)
    {
        var p = new Position(board.Size - 1)
        {
            XHand = board.GetCount(HandX), OHand = board.GetCount(HandO), Quiet = board.GetCount(QuietCell),
            Chain = board.GetCount(ChainCell) is var c and > 0 ? HoleOf(board.Size, c - 1) : -1, Opening = board.GetCount(OpeningCell),
        };
        for (int h = 0; h < p.At.Length; h++) p.At[h] = (sbyte)(board[CellOf(board.Size, h)] switch { Player.X => 1, Player.O => -1, _ => 0 });
        var again = board[AgainCell];
        p.Again = again != Player.None;
        p.XMoves = (p.Again ? again : toMove) == Player.X;
        return p;
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) =>
        IsValidBoard(board) ? Read(board, playerToMove == Player.None ? Player.X : playerToMove).Result() : GameResult.InProgress;

    /// <summary>The position if this side may act in it, or null.</summary>
    private static Position? Acting(Board board, Player player)
    {
        if (!IsValidBoard(board) || player == Player.None || board[AgainCell] is var again && again != Player.None && again != player) return null;
        var p = Read(board, player);
        if (p.Result() != GameResult.InProgress || p.Placing && p.Hand(p.Side) == 0) return null;
        // The attacker opens, unless it has no stone by the middle.
        return !p.Placing && p.Opening == 0 && player == Player.O && p.CanStep(1) ? null : p;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        Acting(board, player) is { } p ? [.. p.Moves().Select(m => m.From < 0 ? -1 : CellOf(board.Size, m.From)).Distinct()] : [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        Acting(board, player) is { } p ? [.. p.Moves().Where(m => (m.From < 0 ? -1 : CellOf(board.Size, m.From)) == from).Select(m => CellOf(board.Size, m.To))] : [];

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new ArgumentOutOfRangeException(nameof(to), "Not a legal Kharbga move.");
        var after = Read(board, player);
        after.Do(new Move(from < 0 ? -1 : HoleOf(board.Size, from), HoleOf(board.Size, to)));
        for (int h = 0; h < after.At.Length; h++) if (after.At[h] == 0) board.UndoMove(CellOf(board.Size, h));
        board.MakeMove(to, player, PieceType.Pawn);
        if (from < 0) SetHand(board, player, board.GetCount(HandOf(player)) - 1);
        board.SetCount(QuietCell, after.Quiet);
        board.SetCount(ChainCell, after.Chain < 0 ? 0 : CellOf(board.Size, after.Chain) + 1);
        board.SetCount(OpeningCell, after.Opening);
        board.UndoMove(AgainCell);
        if (after.Again) board.MakeMove(AgainCell, player, PieceType.Hit);
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer player ─────────────────────────────────────────────

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (Acting(board, player) is not { } p || p.Moves() is not { Count: > 0 } moves) return null;
        var pick = p.Placing ? new Move(-1, PutDown(p, difficulty))
            : difficulty == Difficulty.Easy && _random.Next(3) == 0 ? moves[_random.Next(moves.Count)]
            : TurnSearch.Best<Position, Move>(p, difficulty switch { Difficulty.Easy => 1, Difficulty.Medium => 3, _ => 14 }, 600, _random);
        return ((pick.From < 0 ? -1 : CellOf(board.Size, pick.From)) + 1) * 10000 + CellOf(board.Size, pick.To);
    }

    /// <summary>
    /// Easy puts stones anywhere and Medium goes by <see cref="Position.Worth"/>. Hard fills the rest of the board at
    /// random and plays on for a while, many times over, for each of the likeliest holes.
    /// </summary>
    private int PutDown(Position p, Difficulty difficulty)
    {
        var open = p.Open();
        if (open.Count == 1 || difficulty == Difficulty.Easy) return open[_random.Next(open.Count)];
        var likely = open.Select(c => (Cell: c, Worth: p.Worth(c) + _random.NextDouble())).OrderByDescending(c => c.Worth).ToList();
        if (difficulty == Difficulty.Medium) return likely[0].Cell;
        var tries = likely.Take(8).Select(c => c.Cell).ToArray();
        var score = new double[tries.Length];
        var clock = Stopwatch.StartNew();
        for (int n = 0; n < 60 && clock.ElapsedMilliseconds < 350; n++)
        {
            int seed = _random.Next();
            for (int k = 0; k < tries.Length; k++) score[k] += PlayOut(p, tries[k], new Random(seed)) * p.Side;
        }
        return tries[Array.IndexOf(score, score.Max())];
    }

    private static int PlayOut(Position start, int cell, Random luck)
    {
        var p = start.Copy();
        p.Do(new Move(-1, cell));
        var open = p.Open();
        for (int k = open.Count - 1; k >= 0; k--)
        {
            int j = luck.Next(k + 1);
            (open[k], open[j]) = (open[j], open[k]);
            p.Do(new Move(-1, open[k]));
        }
        for (int step = 0; step < 24 && p.Result() == GameResult.InProgress; step++)
        {
            var moves = p.Steps(p.Side);
            // The first takes the most; with nothing to take, any step.
            p.Do(p.Takes(moves[0].From, moves[0].To, p.Side) > 0 ? moves[0] : moves[luck.Next(moves.Count)]);
        }
        return p.Count(1) - p.Count(-1);
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => IsValidBoard(board) ? Read(board, maximizer).Score() * (maximizer == Player.X ? 1 : -1) : 0;

    // ── Words and looks ─────────────────────────────────────────────

    private static string Name(int cell, int size) => $"{(char)('a' + cell % size)}{size - cell / size}";

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (from < 0) return $"@{Name(to, before.Size)}";
        var other = mover == Player.X ? Player.O : Player.X;
        int took = Total(before, other) - Total(after, other);
        return $"{Name(from, before.Size)}–{Name(to, before.Size)}{(took > 0 ? $", takes {took}" : "")}";
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || toMove == Player.None || CheckResult(board, toMove) != GameResult.InProgress) return null;
        int hand = board.GetCount(HandOf(toMove));
        if (hand > 0) return $"Put down {(board[AgainCell] == toMove ? "your second stone" : "two stones")} ({hand} left). The middle hole stays empty.";
        if (board.GetCount(ChainCell) > 0) return "Take again with the same stone.";
        if (board.GetCount(OpeningCell) == 0 && toMove == Player.X) return "Open by stepping into the middle hole.";
        int left = QuietLimit - board.GetCount(QuietCell);
        return left <= 20 ? $"Step to an empty hole. {left} turns left without a capture before the side with more stones wins." : "Step to an empty hole beside a stone. Catch enemy stones between two of yours to take them.";
    }

    int ICellLook.Columns(int size) => size - 1;
    string? ICellLook.SideWord(Player side) => side switch { Player.X => "Pebbles", Player.O => "Shells", _ => null };
    (string Glyph, bool Tinted) ICellLook.TurnIcon(Player side) => (side == Player.X ? "●" : "◗", true);

    string ICellLook.Label(int cell, int size, Player owner, PieceType piece, int count, bool visible) => cell switch
    {
        QuietCell => count == 1 ? "1 turn without a capture" : $"{count} turns without a capture",
        AgainCell when owner != Player.None => $"{(owner == Player.X ? "Pebbles" : "Shells")} go on",
        HandX => $"Pebbles in hand: {count}",
        HandO => $"Shells in hand: {count}",
        _ when !IsHole(cell, size) => "Not a hole",
        _ => $"{Name(cell, size)}{(HoleOf(size, cell) == (size - 1) * (size - 1) / 2 ? ", the middle" : "")}, {owner switch { Player.X => "pebble", Player.O => "shell", _ => "empty" }}",
    };

    (string Text, string Class) ICellLook.Face(int cell, int size, Player owner, PieceType piece, int count, bool visible) =>
        cell is HandX or HandO ? (count > 0 ? $"{(cell == HandX ? "●" : "◗")}{count}" : "", cell == HandX ? "look-x" : "look-o")
        : !IsHole(cell, size) ? ("", "look-off")
        : owner == Player.None ? ("·", "look-off") : owner == Player.X ? ("●", "look-x") : ("◗", "look-o");
}
