using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Under the Log, a tile game with no board in the family of Hive (John Yianni, 2001), under its own name.
/// Two sides place and move small creatures, which must always stay in one touching group. The side whose
/// snail is hemmed in on all six sides loses.
/// <para>
/// The grid is 15 × 15. Its first 13 rows and columns are a field of hexes, odd rows half a hex to the right;
/// a hex's count is the pile of tiles on it, four bits each from the bottom (kind + 1, + 8 for O's; the
/// pillbug, which is always at the bottom, is 8 with <see cref="RedPillbug"/> added for O's), and its
/// owner is the top tile's. The group is moved back to the middle whenever it reaches the edge of the field.
/// Rows 13 and 14 are the tiles each side has left, a column a kind; <see cref="LastCell"/> keeps the last
/// tile moved in games with the pillbug (count = its hex + 1, owner = who moved it).
/// </para>
/// </summary>
public sealed class UnderTheLogRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IPositionHistoryRules, ICellLook
{
    public GameType Type => GameType.UnderTheLog;

    public const int Size = 15, Field = 13, HandRow = 13, Middle = 6 * Size + 6;
    public static readonly IReadOnlyList<string> Variants = ["Eleven tiles each", "Thirteen tiles each (with a ladybird and a gnat)", "Fourteen tiles each (with a pillbug as well)"];

    public const int Snail = 0, Beetle = 1, Cricket = 2, Spider = 3, Ant = 4, Ladybird = 5, Gnat = 6, Pillbug = 7, Kinds = 8;
    public const int LastCell = HandRow * Size + 10, RedPillbug = 1 << 28;
    private static readonly string[] Names = ["snail", "beetle", "cricket", "spider", "ant", "ladybird", "gnat", "pillbug"];
    private static readonly string[] Glyphs = ["🐌", "🪲", "🦗", "🕷", "🐜", "🐞", "🦟", "🪳"];
    private static readonly int[] Has = [1, 2, 3, 2, 3, 1, 1, 1];

    private readonly Random _random;
    public UnderTheLogRules() : this(new Random()) { }
    public UnderTheLogRules(Random random) => _random = random;

    // ── The field ───────────────────────────────────────────────────

    /// <summary>For each cell, its six neighbours in order round it (-1 off the field).</summary>
    private static readonly int[][] Round = [.. Enumerable.Range(0, Size * Size).Select(NeighboursOf)];

    private static int[] NeighboursOf(int cell)
    {
        if (!IsHex(cell)) return [];
        int r = cell / Size, c = cell % Size, odd = r & 1;
        int At(int row, int col) => row is >= 0 and < Field && col is >= 0 and < Field ? row * Size + col : -1;
        return [At(r, c + 1), At(r + 1, c + odd), At(r + 1, c + odd - 1), At(r, c - 1), At(r - 1, c + odd - 1), At(r - 1, c + odd)];
    }

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    public static bool IsHex(int cell) => cell >= 0 && cell / Size < Field && cell % Size < Field;
    public static IReadOnlyList<int> Neighbours(int cell) => Round[cell];
    public static int HandCell(Player p, int kind) => (HandRow + SideOf(p)) * Size + kind;
    private static bool IsHand(int cell) => cell >= HandRow * Size && cell % Size < Kinds;
    private static int SideOf(Player p) => p == Player.O ? 1 : 0;
    private static Player PlayerOf(int side) => side == 1 ? Player.O : Player.X;
    private static Player Other(Player p) => p == Player.X ? Player.O : Player.X;
    public static string HexName(int cell) => $"{(char)('a' + cell % Size)}{Field - cell / Size}";
    /// <summary>One tile as it is kept in a pile (not the pillbug: see <see cref="Pack"/>).</summary>
    public static int Tile(Player p, int kind) => kind + 1 + 8 * SideOf(p);
    public static string KindName(int kind) => Names[kind];

    /// <summary>The tiles in a pile from the bottom, as kept on the board.</summary>
    public static List<(Player Side, int Kind)> Layers(int pile)
    {
        var tiles = new List<(Player, int)>();
        bool red = (pile & RedPillbug) != 0;
        for (int p = pile & (RedPillbug - 1); p != 0; p >>= 4)
            tiles.Add((p & 15) == 8 ? (red ? Player.O : Player.X, Pillbug) : (PlayerOf((p & 15) >> 3), (p & 7) - 1));
        return tiles;
    }

    /// <summary>A pile of tiles, from the bottom, as it is kept on the board.</summary>
    public static int Pack(IReadOnlyList<(Player Side, int Kind)> tiles)
    {
        int pile = 0;
        for (int i = 0; i < tiles.Count; i++)
        {
            var (side, kind) = tiles[i];
            pile |= (kind == Pillbug ? 8 : Tile(side, kind)) << (4 * i);
            if (kind == Pillbug && side == Player.O) pile |= RedPillbug;
        }
        return pile;
    }

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (var p in new[] { Player.X, Player.O })
            for (int k = 0; k < board.Variant switch { 0 => Ladybird, 1 => Pillbug, _ => Kinds }; k++) SetHand(board, HandCell(p, k), p, Has[k]);
    }

    private static void SetHand(Board board, int cell, Player p, int left)
    {
        board.MakeMove(cell, left > 0 ? p : Player.None, left > 0 ? PieceType.Pawn : PieceType.None);
        board.SetCount(cell, left);
    }

    /// <summary>Sets the pile of tiles on a hex.</summary>
    public static void SetPile(Board board, int cell, int pile)
    {
        board.MakeMove(cell, pile == 0 ? Player.None : Layers(pile)[^1].Side, pile == 0 ? PieceType.None : PieceType.Pawn);
        board.SetCount(cell, pile);
    }

    // ── A position, compact, for the rules and the computer alike ───

    private sealed class Pos
    {
        /// <summary>Each pile, five bits a tile from the bottom: kind + 1, + 16 for the second side.</summary>
        public readonly long[] Pile = new long[Size * Size];
        public readonly int[] Height = new int[Size * Size];
        public readonly int[][] Hand = [new int[Kinds], new int[Kinds]];
        public readonly int[] SnailAt = [-1, -1];
        public readonly int[] Placed = [0, 0];
        public int OnField;
        /// <summary>With the pillbug: the hex of the last tile moved, which rests for a turn, and the side that moved it.</summary>
        public int Last = -1, LastBy;
        public readonly bool Rolls;
        /// <summary>The hexes that can't be left without splitting the group (worked out by <see cref="FindPins"/>).</summary>
        public readonly bool[] Pinned = new bool[Size * Size];
        private readonly int[] _order = new int[Size * Size], _low = new int[Size * Size];
        private int _clock;

        public Pos(Board board)
        {
            for (int c = 0; c < Size * Field; c++)
            {
                if (!IsHex(c) || board.GetCount(c) == 0) continue;
                foreach (var (who, kind) in Layers(board.GetCount(c)))
                {
                    int t = kind + 1 + 16 * SideOf(who);
                    Placed[t >> 4]++;
                    OnField++;
                    Put(c, t);
                }
            }
            Rolls = board.Variant >= 2;
            (Last, LastBy) = (board.GetCount(LastCell) - 1, SideOf(board[LastCell]));
            for (int s = 0; s < 2; s++) for (int k = 0; k < Kinds; k++) Hand[s][k] = board.GetCount(HandCell(PlayerOf(s), k));
        }

        public int Take(int cell)
        {
            int shift = 5 * (--Height[cell]), t = (int)(Pile[cell] >> shift);
            Pile[cell] &= (1L << shift) - 1;
            return t;
        }

        public void Put(int cell, int tile)
        {
            Pile[cell] |= (long)tile << (5 * Height[cell]++);
            if ((tile & 15) == Snail + 1) SnailAt[tile >> 4] = cell;
        }

        public int Top(int cell) => (int)(Pile[cell] >> (5 * (Height[cell] - 1)));

        /// <summary>Whether the tile on top here was moved by the other side a moment ago, and so may not be moved.</summary>
        private bool Rests(int cell, int side) => cell == Last && LastBy != side;

        public void FindPins()
        {
            Array.Clear(_order); Array.Clear(Pinned); _clock = 0;
            int first = SnailAt[0] >= 0 ? SnailAt[0] : SnailAt[1];
            for (int c = 0; first < 0 && c < Size * Field; c++) if (Pile[c] != 0) first = c;
            if (first >= 0) Walk(first, -1);
        }

        private void Walk(int at, int from)
        {
            _order[at] = _low[at] = ++_clock;
            int branches = 0;
            foreach (int n in Round[at])
            {
                if (n < 0 || n == from || Pile[n] == 0) continue;
                if (_order[n] > 0) { _low[at] = Math.Min(_low[at], _order[n]); continue; }
                branches++;
                Walk(n, at);
                _low[at] = Math.Min(_low[at], _low[n]);
                if (from >= 0 && _low[n] >= _order[at]) Pinned[at] = true;
            }
            if (from < 0 && branches > 1) Pinned[at] = true;
        }

        public int Hemmed(int side)
        {
            if (SnailAt[side] < 0) return 0;
            int n = 0;
            foreach (int c in Round[SnailAt[side]]) if (c >= 0 && Pile[c] != 0) n++;
            return n;
        }

        /// <summary>Where a new tile may go: touching the group, but only tiles of its own side.</summary>
        public List<int> Openings(int side)
        {
            if (OnField == 0) return [Middle];
            var list = new List<int>();
            for (int c = 0; c < Size * Field; c++)
            {
                if (Pile[c] != 0 || Round[c].Length == 0) continue;
                bool mine = false, theirs = false;
                foreach (int n in Round[c])
                {
                    if (n < 0 || Pile[n] == 0) continue;
                    if (Top(n) >> 4 == side) mine = true; else theirs = true;
                }
                if (Placed[side] == 0 ? theirs : mine && !theirs) list.Add(c);
            }
            return list;
        }

        public bool MayPlace(int side, int kind) => Hand[side][kind] > 0
            && (kind != Snail || Placed[side] > 0) && (kind == Snail || SnailAt[side] >= 0 || Placed[side] < 3);

        /// <summary>Whether a tile could step this way: no gap too tight for it, and never leaving the group's side.</summary>
        private bool Step(int from, int d, int to)
        {
            var round = Round[from];
            int a = round[(d + 5) % 6], b = round[(d + 1) % 6];
            int ha = a < 0 ? 0 : Height[a], hb = b < 0 ? 0 : Height[b], h = Math.Max(Height[from], Height[to]);
            return Math.Min(ha, hb) <= h && (h > 0 || ha + hb > 0);
        }

        /// <summary>Where the top tile of a hex can move, given <see cref="FindPins"/> has run.</summary>
        public void Moves(int cell, HashSet<int> into)
        {
            if (Height[cell] == 0 || (Height[cell] == 1 && Pinned[cell])) return;
            int tile = Top(cell), kind = (tile & 15) - 1;
            if (SnailAt[tile >> 4] < 0 || Rests(cell, tile >> 4)) return; // nothing moves until its snail is out
            Take(cell);
            if (kind != Gnat) As(Height[cell] > 0 ? Beetle : kind, cell, into);
            else if (Height[cell] > 0) As(Beetle, cell, into);
            else
            {
                int done = 1 << Gnat;
                foreach (int n in Round[cell])
                {
                    if (n < 0 || Pile[n] == 0) continue;
                    int k = (Top(n) & 15) - 1;
                    if ((done & 1 << k) != 0) continue;
                    done |= 1 << k;
                    As(k, cell, into);
                }
            }
            into.Remove(cell);
            Pile[cell] |= (long)tile << (5 * Height[cell]++);
        }

        /// <summary>
        /// The tiles, of either side, that <paramref name="side"/>'s pillbug (or its gnat, touching a pillbug) can
        /// roll over its back: up from one side of it and down on an empty hex at another.
        /// </summary>
        public void RollMoves(int side, Action<int, int> add)
        {
            if (!Rolls || SnailAt[side] < 0) return;
            for (int q = 0; q < Size * Field; q++)
            {
                if (Height[q] != 1 || Top(q) >> 4 != side || Rests(q, side) || !CanRoll(q)) continue;
                for (int d = 0; d < 6; d++)
                {
                    int n = Round[q][d];
                    if (n < 0 || Height[n] != 1 || Pinned[n] || Rests(n, side)) continue;
                    int tile = Take(n);
                    if (Step(n, (d + 3) % 6, q))
                        for (int e = 0; e < 6; e++)
                            if (Round[q][e] is var to and >= 0 && to != n && Pile[to] == 0 && Step(q, e, to)) add(n, to);
                    Put(n, tile);
                }
            }
        }

        private bool CanRoll(int cell)
        {
            int kind = (Top(cell) & 15) - 1;
            if (kind != Gnat) return kind == Pillbug;
            foreach (int n in Round[cell]) if (n >= 0 && Pile[n] != 0 && (Top(n) & 15) - 1 == Pillbug) return true;
            return false;
        }

        private void As(int kind, int cell, HashSet<int> into)
        {
            var round = Round[cell];
            switch (kind)
            {
                case Snail:
                case Pillbug:
                case Beetle:
                    for (int d = 0; d < 6; d++)
                        if (round[d] is var n and >= 0 && (kind == Beetle || Pile[n] == 0) && Step(cell, d, n)) into.Add(n);
                    return;
                case Cricket:
                    for (int d = 0; d < 6; d++)
                    {
                        int n = round[d];
                        if (n < 0 || Pile[n] == 0) continue;
                        while (n >= 0 && Pile[n] != 0) n = Round[n][d];
                        if (n >= 0) into.Add(n);
                    }
                    return;
                case Spider:
                    Creep(cell, -1, -1, 3, into);
                    return;
                case Ant:
                    var queue = new Queue<int>([cell]);
                    var been = new HashSet<int> { cell };
                    while (queue.TryDequeue(out int at))
                        for (int d = 0; d < 6; d++)
                            if (Round[at][d] is var n and >= 0 && Pile[n] == 0 && Step(at, d, n) && been.Add(n)) { queue.Enqueue(n); into.Add(n); }
                    return;
                case Ladybird:
                    for (int d = 0; d < 6; d++)
                    {
                        int n = round[d];
                        if (n < 0 || Pile[n] == 0 || !Step(cell, d, n)) continue;
                        for (int e = 0; e < 6; e++)
                        {
                            int m = Round[n][e];
                            if (m < 0 || m == cell || Pile[m] == 0 || !Step(n, e, m)) continue;
                            for (int g = 0; g < 6; g++)
                                if (Round[m][g] is var o and >= 0 && Pile[o] == 0 && Step(m, g, o)) into.Add(o);
                        }
                    }
                    return;
            }
        }

        /// <summary>A spider's three steps, never back over one it has just made.</summary>
        private void Creep(int at, int was, int before, int left, HashSet<int> into)
        {
            if (left == 0) { into.Add(at); return; }
            for (int d = 0; d < 6; d++)
                if (Round[at][d] is var n and >= 0 && Pile[n] == 0 && n != was && n != before && Step(at, d, n)) Creep(n, at, was, left - 1, into);
        }
    }

    // ── The rules ───────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        var p = new Pos(board);
        bool x = p.Hemmed(0) == 6, o = p.Hemmed(1) == 6;
        return x && o ? GameResult.Draw : x ? GameResult.OWins : o ? GameResult.XWins : GameResult.InProgress;
    }

    /// <summary>How many of the six sides of a player's snail are taken.</summary>
    public static int SidesTaken(Board board, Player player) => IsValidBoard(board) ? new Pos(board).Hemmed(SideOf(player)) : 0;

    public (GameResult Result, string Reason)? CheckHistory(IReadOnlyList<Board> positions, Player toMove) =>
        positions.Count > 0 && IsValidBoard(positions[^1]) && Repeats.ThreeTimes(positions) ? (GameResult.Draw, "The same position three times") : null;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || player is not (Player.X or Player.O)) return [];
        var p = new Pos(board);
        int side = SideOf(player);
        var list = new List<int>();
        if (p.Openings(side).Count > 0) list.AddRange(Enumerable.Range(0, Kinds).Where(k => p.MayPlace(side, k)).Select(k => HandCell(player, k)));
        p.FindPins();
        var to = new HashSet<int>();
        for (int c = 0; c < Size * Field; c++)
        {
            if (!IsHex(c) || board[c] != player) continue;
            to.Clear();
            p.Moves(c, to);
            if (to.Count > 0) list.Add(c);
        }
        p.RollMoves(side, (from, _) => { if (!list.Contains(from)) list.Add(from); });
        return list;
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board) || from < 0 || from >= board.CellCount || player is not (Player.X or Player.O) || board[from] == Player.None) return [];
        var p = new Pos(board);
        if (IsHand(from)) return board[from] != player ? [] : p.MayPlace(SideOf(player), from % Size) ? p.Openings(SideOf(player)) : [];
        p.FindPins();
        var to = new HashSet<int>();
        if (board[from] == player) p.Moves(from, to);
        p.RollMoves(SideOf(player), (tile, hex) => { if (tile == from) to.Add(hex); });
        return [.. to.Order()];
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That tile can't go there.");
        (Player, int) tile;
        if (IsHand(from))
        {
            tile = (player, from % Size);
            SetHand(board, from, player, board.GetCount(from) - 1);
        }
        else
        {
            var pile = Layers(board.GetCount(from));
            tile = pile[^1];
            SetPile(board, from, Pack(pile[..^1]));
        }
        SetPile(board, to, Pack([.. Layers(board.GetCount(to)), tile]));
        if (board.Variant >= 2)
        {
            bool placed = IsHand(from); // a tile just placed may be rolled at once
            board.MakeMove(LastCell, placed ? Player.None : player, PieceType.None);
            board.SetCount(LastCell, placed ? 0 : to + 1);
        }
        Recentre(board);
    }

    /// <summary>Moves the whole group back to the middle once it reaches the edge of the field.</summary>
    private static void Recentre(Board board)
    {
        var tiles = Enumerable.Range(0, Size * Field).Where(c => IsHex(c) && board.GetCount(c) > 0).Select(c => (R: c / Size, C: c % Size, Pile: board.GetCount(c))).ToList();
        int top = tiles.Min(t => t.R), bottom = tiles.Max(t => t.R), left = tiles.Min(t => t.C), right = tiles.Max(t => t.C);
        if (top > 0 && left > 0 && bottom < Field - 1 && right < Field - 1) return;
        int Shift(int low, int high) => (Field - 1 - low - high) / 2;
        int down = Shift(top, bottom) / 2 * 2, across = Shift(left, right); // whole pairs of rows: odd rows lean to the right
        if (down == 0 && across == 0) return;
        foreach (var t in tiles) SetPile(board, t.R * Size + t.C, 0);
        foreach (var t in tiles) SetPile(board, (t.R + down) * Size + t.C + across, t.Pile);
        if (board.GetCount(LastCell) > 0) board.SetCount(LastCell, board.GetCount(LastCell) + down * Size + across);
    }

    public int[]? GetWinningLine(Board board)
    {
        var result = CheckResult(board);
        if (result is not (GameResult.XWins or GameResult.OWins)) return null;
        return Round[new Pos(board).SnailAt[result == GameResult.XWins ? 1 : 0]];
    }

    public int GetPointers(int index) => 0;

    // ── The computer ────────────────────────────────────────────────

    private const int Win = 100_000;
    private static readonly int[] Danger = [0, 8, 22, 45, 90, 170, Win];
    private static readonly int[] FreeWorth = [6, 16, 10, 8, 20, 14, 14, 16];

    /// <summary>
    /// How well things stand for a side: its snail's danger, tiles free to move, beetles on top. The bold
    /// side minds the other snail's danger more than its own: without that, two computers only shuffle about.
    /// </summary>
    private static int Standing(Pos p, int side, int bold = -1)
    {
        int score = 0;
        for (int s = 0; s < 2; s++)
        {
            int mine = -Danger[p.Hemmed(s)] * (bold == 1 - s ? 3 : 2) / 2;
            if (p.SnailAt[s] is var q and >= 0 && p.Top(q) >> 4 != s) mine -= 60; // sat on by the other side
            score += s == side ? mine : -mine;
        }
        for (int c = 0; c < Size * Field; c++)
        {
            if (p.Height[c] == 0) continue;
            int t = p.Top(c), kind = (t & 15) - 1;
            int worth = p.Height[c] > 1 ? 30 : p.Pinned[c] ? 0 : FreeWorth[kind];
            if (worth > 0 && p.Height[c] == 1 && kind is Snail or Spider or Ant or Pillbug)
            {
                // Shut in on the ground: five or six neighbours leave no way out.
                int n = 0;
                foreach (int x in Round[c]) if (x >= 0 && p.Pile[x] != 0) n++;
                if (n >= 5) worth = 0;
            }
            score += t >> 4 == side ? worth : -worth;
        }
        return score;
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        var p = new Pos(board);
        p.FindPins();
        return Standing(p, SideOf(maximizer));
    }

    private const int FromHand = Size * HandRow;

    private readonly record struct Play(int From, int To);

    /// <summary>
    /// Alpha-beta over whole plays. Every answer to a play is looked at; further on, only the
    /// <c>width</c> most promising, as there are often a hundred.
    /// </summary>
    private sealed class Search(Pos p, int root, long budgetMs, int width)
    {
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        public bool Stopped;

        public List<Play> Plays(int side)
        {
            var list = new List<Play>(80);
            p.FindPins();
            var to = new HashSet<int>();
            for (int c = 0; c < Size * Field; c++)
            {
                if (p.Height[c] == 0 || p.Top(c) >> 4 != side) continue;
                to.Clear();
                p.Moves(c, to);
                foreach (int t in to) list.Add(new Play(c, t));
            }
            int own = list.Count;
            p.RollMoves(side, (from, t) =>
            {
                var roll = new Play(from, t);
                if (p.Top(from) >> 4 != side || list.IndexOf(roll, 0, own) < 0) list.Add(roll); // it may have been able to go there itself
            });
            var open = p.Openings(side);
            for (int k = 0; k < Kinds; k++)
                if (p.MayPlace(side, k)) foreach (int t in open) list.Add(new Play(FromHand + k, t));
            return list;
        }

        private bool Touches(int cell, int other)
        {
            if (other < 0) return false;
            foreach (int n in Round[cell]) if (n == other) return true;
            return false;
        }

        /// <summary>A quick guess at a play, to try the likely ones first.</summary>
        private int Promise(Play m, int side)
        {
            int mine = p.SnailAt[side], theirs = p.SnailAt[1 - side], score = 0;
            if (Touches(m.To, theirs)) score += 50;
            if (m.To == theirs) score += 60;
            if (Touches(m.To, mine)) score -= 25;
            if (m.From >= FromHand) return score + (m.From - FromHand) switch { Ant => 14, Beetle => 10, Snail => 12, _ => 8 };
            if (Touches(m.From, theirs)) score -= 45;
            if (Touches(m.From, mine)) score += 25;
            return score;
        }

        public void Order(List<Play> plays, int side) => plays.Sort((a, b) => Promise(b, side).CompareTo(Promise(a, side)));

        private int Value(int side, int depth, int alpha, int beta, int ply)
        {
            int me = p.Hemmed(side), them = p.Hemmed(1 - side);
            if (me == 6 || them == 6) return me == them ? 0 : me == 6 ? -Win - depth : Win + depth;
            if (depth == 0) { p.FindPins(); return Standing(p, side, root); }
            if (Stopped || (Stopped = _clock.ElapsedMilliseconds > budgetMs)) return 0;
            var plays = Plays(side);
            if (plays.Count == 0) return -Value(1 - side, depth - 1, -beta, -alpha, ply + 1);
            Order(plays, side);
            int best = int.MinValue + 1;
            for (int i = 0; i < plays.Count && (ply == 1 || i < width); i++)
            {
                best = Math.Max(best, -After(plays[i], side, depth, -beta, -Math.Max(alpha, best), ply + 1));
                if (best >= beta || Stopped) break;
            }
            return best;
        }

        /// <summary>The value to the other side of the position after a play.</summary>
        public int After(Play m, int side, int depth, int alpha, int beta, int ply = 1)
        {
            int tile, kind = m.From - FromHand;
            var (mine, theirs, last, by) = (p.SnailAt[side], p.SnailAt[1 - side], p.Last, p.LastBy);
            if (kind >= 0) { tile = kind + 1 + 16 * side; p.Hand[side][kind]--; p.Placed[side]++; p.OnField++; }
            else tile = p.Take(m.From);
            p.Put(m.To, tile);
            if (p.Rolls) (p.Last, p.LastBy) = (kind >= 0 ? -1 : m.To, side);
            int v = Value(1 - side, depth - 1, alpha, beta, ply);
            p.Take(m.To);
            if (kind >= 0) { p.Hand[side][kind]++; p.Placed[side]--; p.OnField--; }
            else p.Put(m.From, tile);
            (p.SnailAt[side], p.SnailAt[1 - side], p.Last, p.LastBy) = (mine, theirs, last, by);
            return v;
        }
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board) || player is not (Player.X or Player.O)) return null;
        var p = new Pos(board);
        int side = SideOf(player);
        var (maxDepth, ms, width) = difficulty switch { Difficulty.Easy => (1, 300, 200), Difficulty.Medium => (2, 400, 40), _ => (5, 900, 26) };
        var search = new Search(p, side, ms, width);
        var plays = search.Plays(side);
        if (plays.Count == 0) return null;
        int Encode(Play m) => ((m.From >= FromHand ? HandCell(player, m.From - FromHand) : m.From) + 1) * 10000 + m.To;
        var order = plays.OrderBy(_ => _random.Next()).ToList();
        if (difficulty == Difficulty.Easy && _random.NextDouble() < 0.35) return Encode(order[0]);
        // Getting the snail out early is safer than being made to on the fourth turn.
        if (p.SnailAt[side] < 0 && p.Placed[side] is 1 or 2 && p.SnailAt[side] < 0 && (p.Placed[side] == 2 || _random.Next(2) == 0))
            order = [.. order.Where(m => m.From == FromHand + Snail)];
        else if (p.Placed[side] == 0) order = [.. order.Where(m => m.From - FromHand is Cricket or Spider or Beetle)];
        search.Order(order, side);
        var best = order[0];
        for (int depth = 1; depth <= maxDepth; depth++)
        {
            int alpha = int.MinValue + 1;
            var bestNow = best;
            var scored = new List<(Play M, int Score)>();
            foreach (var m in order)
            {
                int luck = _random.Next(difficulty == Difficulty.Hard ? 3 : 9); // not the same game every time
                int v = luck - search.After(m, side, depth, int.MinValue + 1, alpha == int.MinValue + 1 ? int.MaxValue : luck - alpha);
                if (search.Stopped) break;
                scored.Add((m, v));
                if (v > alpha) { alpha = v; bestNow = m; }
            }
            // Stopped part way: the last best went first, so a better one found since still counts.
            if (scored.Count > 0) best = bestNow;
            if (search.Stopped || Math.Abs(alpha) >= Win) break;
            order = [best, .. scored.OrderByDescending(s => s.Score).Select(s => s.M).Where(m => m != best)];
        }
        return Encode(best);
    }

    // ── Words ───────────────────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || toMove is not (Player.X or Player.O)) return null;
        var p = new Pos(board);
        int side = SideOf(toMove);
        if (p.Placed[side] == 0) return "Pick any tile but the snail and place it.";
        if (p.SnailAt[side] < 0) return p.Placed[side] == 3 ? "Your fourth tile must be the snail. It has to touch your own tiles only." : "Place a tile where it touches your own tiles only. Nothing can move until your snail is out.";
        string roll = "";
        p.FindPins();
        p.RollMoves(side, (from, _) => { if (board[from] != toMove) roll = " One of your tiles can roll a tile of theirs over its back: click that tile."; });
        return p.Hemmed(side) switch
        {
            5 => "Your snail has one side free! Place a tile, or move one.",
            4 => "Your snail has two sides free. Place a tile, or move one.",
            _ => "Place a tile where it touches your own tiles only, or move one. Hem the other snail in on all six sides.",
        } + roll;
    }

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        string Cap(int kind) => char.ToUpperInvariant(Names[kind][0]) + Names[kind][1..];
        if (IsHand(from)) return $"{Cap(from % Size)} to {HexName(to)}";
        var (owner, moved) = Layers(before.GetCount(from))[^1];
        if (owner != mover) return $"rolls the {(owner == Player.X ? "blue" : "red")} {Names[moved]} over, {HexName(from)}–{HexName(to)}";
        return $"{Cap(moved)} {HexName(from)}–{HexName(to)}{(before.GetCount(to) > 0 ? ", climbing on top" : "")}";
    }

    // ── How the cells look ──────────────────────────────────────────

    bool ICellLook.MarksEveryChoice => true;
    string? ICellLook.SideWord(Player side) => side switch { Player.X => "Blue", Player.O => "Red", _ => null };
    (string, bool) ICellLook.TurnIcon(Player side) => ("⬢", true);

    string ICellLook.Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        string Colour(int side) => side == 1 ? "Red" : "Blue";
        if (IsHand(cell)) return $"{Colour(cell / Size - HandRow)} {Names[cell % Size]}, {(count == 0 ? "none" : $"{count}")} left to place";
        if (!IsHex(cell)) return "Off the field";
        if (count == 0) return $"{HexName(cell)}, empty";
        var pile = Layers(count);
        return $"{HexName(cell)}, {Colour(SideOf(pile[^1].Side))} {Names[pile[^1].Kind]}{(pile.Count > 1 ? $" on top of {pile.Count - 1}" : "")}";
    }

    (string, string) ICellLook.Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (count == 0 || cell == LastCell) return ("", IsHex(cell) ? "" : "look-off");
        string look = owner == Player.X ? "look-x" : "look-o";
        return IsHand(cell) ? ($"{Glyphs[cell % Size]}{count}", look) : (Glyphs[Layers(count)[^1].Kind], look);
    }
}
