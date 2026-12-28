using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Mahjong solitaire, the tile-matching patience for one player, on the classic Turtle layout:
/// <list type="bullet">
/// <item>All 144 mahjong tiles (see <see cref="MahjongTile"/>) are laid face up in five layers: 87 on the
/// bottom, then 36, 16, 4 and one on top.</item>
/// <item>A tile is free when no tile lies on it, even partly, and it can slide out to the left or the right:
/// nothing touches it on at least one of those sides.</item>
/// <item>Two free tiles that match are taken off together. Tiles of a kind match; any flower matches any
/// flower and any season any season.</item>
/// <item>Win by clearing every tile. Lost when no two free tiles match.</item>
/// </list>
/// Every deal can be won: it is built backwards, by taking pairs of places off the empty layout as a player
/// could, and giving each pair matching tiles. O never has a move, so every turn comes back to X.
/// <para>
/// Board cells: a 24×24 grid of which 16 columns and 15 rows show. The bottom layer takes rows 0–7, one cell
/// per tile (half-tile places in <see cref="Slot"/> give each its true position); the upper layers sit in
/// blocks below it (rows 9–14). Column 23 keeps the deal number. A tile's count is the tile + 1.
/// </para>
/// </summary>
public sealed class MahjongSolitaireRules : IGameRules, IAiMoveProvider, IMoveNotation, IGameActions, IPhaseDescriber
{
    public GameType Type => GameType.MahjongSolitaire;

    public const int Size = 24, Rows = 15, Columns = 16, Tiles = MahjongTile.Count, Layers = 5;
    public const int DealFrom = KlondikeRules.DealFrom, MaxDeal = KlondikeRules.MaxDeal;

    private static readonly int DealCell = Cell(0, Size - 1);

    private readonly Random _random;

    public MahjongSolitaireRules() : this(new Random()) { }

    public MahjongSolitaireRules(Random random) => _random = random;

    // ── The layout ──────────────────────────────────────────────────

    /// <summary>A place in the layout: its cell, and where it lies in half-tile units (x across, y down the table) and layer z.</summary>
    public readonly record struct Slot(int Cell, int X, int Y, int Z);

    private static int Cell(int row, int col) => row * Size + col;

    /// <summary>The Turtle's 144 places, bottom layer first, each layer row by row.</summary>
    public static readonly Slot[] Slots = BuildTurtle();

    private static Slot[] BuildTurtle()
    {
        var slots = new List<Slot>();
        // The bottom layer: eight rows of 12, 8, 10, 12, 12, 10, 8 and 12 tiles, centred, with one tile at the
        // left end and two at the right end lying half-way between the middle rows.
        int[][] spans = [[2, 24], [6, 20], [4, 22], [2, 24], [2, 24], [4, 22], [6, 20], [2, 24]];
        for (int r = 0; r < 8; r++)
            for (int x = spans[r][0]; x <= spans[r][1]; x += 2)
                slots.Add(new Slot(Cell(r, x / 2), x, 2 * r, 0));
        slots.Add(new Slot(Cell(3, 0), 0, 7, 0));
        slots.Add(new Slot(Cell(3, 13), 26, 7, 0));
        slots.Add(new Slot(Cell(3, 14), 28, 7, 0));
        // Then squares of 6×6, 4×4 and 2×2, each centred on the one below, and one tile on top.
        (int Side, int X0, int Y0, int Col0)[] squares = [(6, 8, 2, 0), (4, 10, 4, 7), (2, 12, 6, 12)];
        for (int z = 1; z <= 3; z++)
        {
            var (side, x0, y0, col0) = squares[z - 1];
            for (int r = 0; r < side; r++)
                for (int c = 0; c < side; c++)
                    slots.Add(new Slot(Cell(9 + r, col0 + c), x0 + 2 * c, y0 + 2 * r, z));
        }
        slots.Add(new Slot(Cell(9, 15), 13, 7, 4));
        return slots.ToArray();
    }

    private static readonly int[] SlotOfCell = BuildSlotOfCell();
    private static readonly int[][] Above = Neighbours((a, b) => b.Z == a.Z + 1 && Math.Abs(b.X - a.X) < 2 && Math.Abs(b.Y - a.Y) < 2);
    private static readonly int[][] LeftOf = Neighbours((a, b) => b.Z == a.Z && b.X == a.X - 2 && Math.Abs(b.Y - a.Y) < 2);
    private static readonly int[][] RightOf = Neighbours((a, b) => b.Z == a.Z && b.X == a.X + 2 && Math.Abs(b.Y - a.Y) < 2);
    /// <summary>The places each place lies on (the inverse of <see cref="Above"/>).</summary>
    private static readonly int[][] Below = Neighbours((a, b) => a.Z == b.Z + 1 && Math.Abs(b.X - a.X) < 2 && Math.Abs(b.Y - a.Y) < 2);

    /// <summary>For each place, every place that lies on it, directly or on something that does: all must go before it can.</summary>
    private static readonly bool[][] Over = BuildOver();

    private static bool[][] BuildOver()
    {
        var over = new bool[Tiles][];
        // Top layer down, so the places above are done first.
        foreach (int k in Enumerable.Range(0, Tiles).OrderByDescending(k => Slots[k].Z))
        {
            over[k] = new bool[Tiles];
            foreach (int j in Above[k])
            {
                over[k][j] = true;
                for (int i = 0; i < Tiles; i++) if (over[j][i]) over[k][i] = true;
            }
        }
        return over;
    }

    /// <summary>The other places in the same row of the same layer.</summary>
    private static readonly int[][] RowMates = Neighbours((a, b) => b.Z == a.Z && b.Y == a.Y && b.X != a.X);

    private static int[] BuildSlotOfCell()
    {
        var map = Enumerable.Repeat(-1, Size * Size).ToArray();
        for (int k = 0; k < Slots.Length; k++) map[Slots[k].Cell] = k;
        return map;
    }

    private static int[][] Neighbours(Func<Slot, Slot, bool> touches) =>
        Slots.Select(a => Enumerable.Range(0, Slots.Length).Where(j => touches(a, Slots[j])).ToArray()).ToArray();

    /// <summary>The layout place at a cell, or −1.</summary>
    public static int SlotAt(int cell) => cell >= 0 && cell < SlotOfCell.Length ? SlotOfCell[cell] : -1;

    public static bool IsSlot(int cell) => SlotAt(cell) >= 0;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    /// <summary>Whether the place <paramref name="k"/>'s tile is free, given which places hold tiles.</summary>
    private static bool FreeSlot(int k, Func<int, bool> present)
    {
        if (!present(k)) return false;
        foreach (int j in Above[k]) if (present(j)) return false;
        return LeftOf[k].All(j => !present(j)) || RightOf[k].All(j => !present(j));
    }

    /// <summary>Which tiles match: a kind with itself, flowers with flowers and seasons with seasons.</summary>
    public static int MatchKey(int tile) => tile < MahjongTile.FirstFlower ? tile : tile < MahjongTile.FirstSeason ? MahjongTile.FirstFlower : MahjongTile.FirstSeason;

    public static bool Matches(int a, int b) => a >= 0 && b >= 0 && MatchKey(a) == MatchKey(b);

    // ── The deal ────────────────────────────────────────────────────

    public static bool IsDealt(Board board) => board.GetCount(DealCell) > 0;
    public static int DealNumber(Board board) => board.GetCount(DealCell);
    public static bool IsDeal(int from) => from > DealFrom && from <= DealFrom + MaxDeal;

    public void InitializeBoard(Board board) { }

    /// <summary>
    /// The tile at each place of deal <paramref name="number"/>. Places are taken off the full layout two free
    /// ones at a time, at random, until none are left (starting again if it jams); each pair then gets a matching
    /// pair of tiles, so taking them off in that order always wins.
    /// </summary>
    public static int[] DealTiles(int number)
    {
        var random = new Random(number);
        var order = new List<(int A, int B)>(Tiles / 2);
        var present = new bool[Tiles];
        while (true)
        {
            Array.Fill(present, true);
            order.Clear();
            var free = new List<int>();
            for (int left = Tiles; left > 0; left -= 2)
            {
                free.Clear();
                for (int k = 0; k < Tiles; k++) if (FreeSlot(k, j => present[j])) free.Add(k);
                if (free.Count < 2) break;
                int a = free[random.Next(free.Count)], b;
                do b = free[random.Next(free.Count)]; while (b == a);
                present[a] = present[b] = false;
                order.Add((a, b));
            }
            if (order.Count == Tiles / 2) break;
        }

        var pairs = new List<(int, int)>(Tiles / 2);
        for (int kind = 0; kind < MahjongTile.Kinds; kind++) { pairs.Add((kind, kind)); pairs.Add((kind, kind)); }
        foreach (int first in new[] { MahjongTile.FirstFlower, MahjongTile.FirstSeason })
        {
            var four = Enumerable.Range(first, 4).OrderBy(_ => random.Next()).ToArray();
            pairs.Add((four[0], four[1])); pairs.Add((four[2], four[3]));
        }
        for (int i = pairs.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (pairs[i], pairs[j]) = (pairs[j], pairs[i]);
        }
        var tiles = new int[Tiles];
        for (int i = 0; i < order.Count; i++)
        {
            var (t1, t2) = pairs[i];
            if (random.Next(2) == 1) (t1, t2) = (t2, t1);
            tiles[order[i].A] = t1; tiles[order[i].B] = t2;
        }
        return tiles;
    }

    private static void Deal(Board board, int number)
    {
        var tiles = DealTiles(number);
        for (int k = 0; k < Tiles; k++)
        {
            board.MakeMove(Slots[k].Cell, Player.X, PieceType.Pawn);
            board.SetCount(Slots[k].Cell, tiles[k] + 1);
        }
        board.SetCount(DealCell, number);
    }

    // ── Reading ─────────────────────────────────────────────────────

    /// <summary>The tile at a cell, or −1.</summary>
    public static int TileAt(Board board, int cell)
    {
        if (!IsSlot(cell) || board[cell] == Player.None) return -1;
        int n = board.GetCount(cell);
        return n is >= 1 and <= Tiles ? n - 1 : -1;
    }

    public static int Left(Board board) => Slots.Count(s => board[s.Cell] != Player.None);

    /// <summary>Whether a cell's tile is free: nothing on it, and open on its left or its right.</summary>
    public static bool IsFree(Board board, int cell)
    {
        int k = SlotAt(cell);
        return k >= 0 && IsValidBoard(board) && FreeSlot(k, j => board[Slots[j].Cell] != Player.None);
    }

    /// <summary>Every pair of free matching tiles, as cells, each pair once.</summary>
    public static List<(int From, int To)> Pairs(Board board)
    {
        var free = Slots.Where(s => IsFree(board, s.Cell)).Select(s => s.Cell).ToList();
        var pairs = new List<(int, int)>();
        for (int i = 0; i < free.Count; i++)
            for (int j = i + 1; j < free.Count; j++)
                if (Matches(TileAt(board, free[i]), TileAt(board, free[j]))) pairs.Add((free[i], free[j]));
        return pairs;
    }

    // ── Moves ───────────────────────────────────────────────────────

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (player != Player.X || !IsValidBoard(board)) return [];
        if (!IsDealt(board)) return [-1];
        return Pairs(board).SelectMany(p => new[] { p.From, p.To }).Distinct().Order().ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (player != Player.X || !IsValidBoard(board)) return [];
        if (!IsDealt(board)) return from == -1 || IsDeal(from) ? [DealCell] : [];
        if (!IsFree(board, from)) return [];
        int tile = TileAt(board, from);
        return Slots.Where(s => s.Cell != from && IsFree(board, s.Cell) && Matches(tile, TileAt(board, s.Cell))).Select(s => s.Cell).ToList();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!IsValidBoard(board)) throw new ArgumentException("Not a Mahjong solitaire board.", nameof(board));
        if (IsDeal(from))
        {
            if (IsDealt(board)) throw new InvalidOperationException("The tiles are already laid out.");
            Deal(board, from - DealFrom);
            return;
        }
        if (!IsDealt(board)) throw new InvalidOperationException("Lay the tiles out with an encoded deal move first.");
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("Those tiles can't go.");
        foreach (int cell in new[] { from, to })
        {
            board.UndoMove(cell);
            board.SetCount(cell, 0);
        }
    }

    // ── Result ──────────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || !IsDealt(board)) return GameResult.InProgress;
        if (Left(board) == 0) return GameResult.XWins;
        return Pairs(board).Count == 0 ? GameResult.OWins : GameResult.InProgress;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        int score = (Tiles - Left(board)) * 10 + Slots.Count(s => IsFree(board, s.Cell));
        return maximizer == Player.X ? score : -score;
    }

    // ── The computer ────────────────────────────────────────────────

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board) || player != Player.X) return null;
        if (!IsDealt(board)) return Encode(DealFrom + _random.Next(1, MaxDeal + 1), DealCell);
        if (CheckResult(board) != GameResult.InProgress) return null;

        var solver = new Solver(board);
        var print = (DealNumber(board), solver.Fingerprint());
        if (difficulty != Difficulty.Easy && Plans.TryGetValue(print, out var known)) return Encode(Slots[known.A].Cell, Slots[known.B].Cell);
        if (difficulty == Difficulty.Easy)
        {
            // Easy takes any pair it sees, except that it never misses taking the last two of a kind.
            var moves = solver.Moves(out bool forced);
            var (a, b) = forced ? moves[0] : moves[_random.Next(moves.Count)];
            return Encode(Slots[a].Cell, Slots[b].Cell);
        }
        // Medium and Hard search for a way to clear the table, Hard much further; failing that, the most promising pair.
        int budget = difficulty == Difficulty.Hard ? 200_000 : 3_000;
        if (solver.Solve(budget) is { Count: > 0 } plan)
        {
            Remember(print, plan);
            return Encode(Slots[plan[0].A].Cell, Slots[plan[0].B].Cell);
        }
        var (from, to) = solver.Moves(out _)[0];
        return Encode(Slots[from].Cell, Slots[to].Cell);
    }

    /// <summary>
    /// Ways found to clear deals, by the deal and the places still holding tiles: the next pair to take. Once Medium
    /// or Hard finds a way through, it follows it without searching again. Kept small, and shared, as the deal and
    /// the places left say all there is to know.
    /// </summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(int, (ulong, ulong, ulong)), (int A, int B)> Plans = new();

    private static void Remember((int Deal, (ulong, ulong, ulong) Places) start, List<(int A, int B)> plan)
    {
        if (Plans.Count > 20_000) Plans.Clear();
        var present = new bool[Tiles];
        for (int k = 0; k < Tiles; k++) present[k] = k < 64 ? (start.Places.Item1 >> k & 1) == 1 : k < 128 ? (start.Places.Item2 >> (k - 64) & 1) == 1 : (start.Places.Item3 >> (k - 128) & 1) == 1;
        foreach (var (a, b) in plan)
        {
            Plans[(start.Deal, Solver.Fingerprint(present))] = (a, b);
            present[a] = present[b] = false;
        }
    }

    /// <summary>
    /// The tiles left, by place, and a depth-first search for an order that takes them all. Two kinds of move are
    /// always safe and need no choice: the last two of a kind when both are free, and two pairs of a kind when all
    /// four are free. Otherwise it tries each pair, the ones uncovering most first, and remembers positions that
    /// came to nothing.
    /// </summary>
    public sealed class Solver
    {
        private readonly bool[] _present = new bool[Tiles];
        private readonly int[] _key = new int[Tiles];
        private readonly int[] _remaining = new int[MahjongTile.Count];
        private readonly HashSet<(ulong, ulong, ulong)> _dead = [];
        private int _left;
        private Random? _shake; // after the first try, ties and near-ties are broken at random

        public Solver(Board board)
        {
            for (int k = 0; k < Tiles; k++)
            {
                int tile = TileAt(board, Slots[k].Cell);
                if (tile < 0) continue;
                _present[k] = true;
                _key[k] = MatchKey(tile);
                _remaining[_key[k]]++;
                _left++;
            }
        }

        private bool Free(int k) => FreeSlot(k, j => _present[j]);

        /// <summary>How much taking a place off opens up: the tiles it lies on, more for a higher tile, and its row's length.</summary>
        private int Opens(int k)
        {
            int n = Below[k].Count(j => _present[j]) * 4 + Slots[k].Z * 3;
            foreach (int j in RowMates[k]) if (_present[j]) n++;
            return n;
        }

        /// <summary>How many tiles taking places <paramref name="a"/> and <paramref name="b"/> off would set free.</summary>
        private int Frees(int a, int b)
        {
            _present[a] = _present[b] = false;
            int n = 0;
            foreach (int k in Below[a].Concat(Below[b]).Concat(LeftOf[a]).Concat(LeftOf[b]).Concat(RightOf[a]).Concat(RightOf[b]).Distinct())
            {
                if (!_present[k] || !Free(k)) continue;
                _present[a] = _present[b] = true;
                if (!Free(k)) n++;
                _present[a] = _present[b] = false;
            }
            _present[a] = _present[b] = true;
            return n;
        }

        /// <summary>The pairs to try, best first, as places; <paramref name="forced"/> when the first is a safe move to make without choice.</summary>
        public List<(int A, int B)> Moves(out bool forced)
        {
            var byKey = new Dictionary<int, List<int>>();
            for (int k = 0; k < Tiles; k++)
                if (_present[k] && Free(k))
                    (byKey.TryGetValue(_key[k], out var list) ? list : byKey[_key[k]] = []).Add(k);
            var moves = new List<(int A, int B, int Score)>();
            foreach (var (key, free) in byKey)
            {
                if (free.Count < 2) continue;
                if (free.Count == _remaining[key])
                {
                    forced = true;
                    return [(free[0], free[1])];
                }
                for (int i = 0; i < free.Count; i++)
                    for (int j = i + 1; j < free.Count; j++)
                        moves.Add((free[i], free[j], Opens(free[i]) + Opens(free[j]) + 6 * Frees(free[i], free[j]) + (_shake?.Next(12) ?? 0)));
            }
            forced = false;
            return moves.OrderByDescending(m => m.Score).Select(m => (m.A, m.B)).ToList();
        }

        public (ulong, ulong, ulong) Fingerprint() => Fingerprint(_present);

        public static (ulong, ulong, ulong) Fingerprint(bool[] present)
        {
            ulong a = 0, b = 0, c = 0;
            for (int k = 0; k < Tiles; k++)
            {
                if (!present[k]) continue;
                if (k < 64) a |= 1UL << k; else if (k < 128) b |= 1UL << (k - 64); else c |= 1UL << (k - 128);
            }
            return (a, b, c);
        }

        /// <summary>A sequence of pairs (as places) that clears the table, or null if none was found within <paramref name="budget"/> positions.</summary>
        public List<(int A, int B)>? Solve(int budget)
        {
            // A first try in order of promise, then shorter tries with the order shaken up: a search that goes wrong
            // early can spend everything under one bad move, and a fresh start often finds a way round.
            var path = new List<(int, int)>();
            int first = budget / 3;
            if (Search(path, ref first)) return path;
            budget -= budget / 3;
            _shake = new Random(budget);
            while (budget > 0)
            {
                int share = Math.Min(budget, 4_000);
                budget -= share;
                path.Clear();
                if (Search(path, ref share)) return path;
            }
            return null;
        }

        private bool Search(List<(int, int)> path, ref int budget)
        {
            if (_left == 0) return true;
            var print = Fingerprint();
            if (_dead.Contains(print) || Jammed()) return false;
            bool complete = true;
            foreach (var (a, b) in Moves(out _))
            {
                if (--budget < 0) return false;
                Take(a, b, false);
                path.Add((a, b));
                bool won = Search(path, ref budget);
                if (won) { Take(a, b, true); return true; } // put the tiles back: the caller's board is left as found
                path.RemoveAt(path.Count - 1);
                Take(a, b, true);
                if (budget < 0) { complete = false; break; }
            }
            if (complete) _dead.Add(print);
            return false;
        }

        /// <summary>Whether the last two of some kind lie one on the other: the lower can't come free while its only partner is on it.</summary>
        private bool Jammed()
        {
            var byKey = new Dictionary<int, List<int>>();
            for (int k = 0; k < Tiles; k++)
                if (_present[k]) (byKey.TryGetValue(_key[k], out var list) ? list : byKey[_key[k]] = []).Add(k);
            foreach (var t in byKey.Values)
            {
                if (t.Count == 2 && Stacked(t[0], t[1])) return true;
                // Four left: some way of pairing them must keep each pair apart, and not need each pair gone before the other.
                if (t.Count == 4 && !Pairable(t[0], t[1], t[2], t[3]) && !Pairable(t[0], t[2], t[1], t[3]) && !Pairable(t[0], t[3], t[1], t[2])) return true;
            }
            return false;
        }

        private static bool Stacked(int a, int b) => Over[a][b] || Over[b][a];

        private static bool Pairable(int a, int b, int c, int d)
        {
            if (Stacked(a, b) || Stacked(c, d)) return false;
            bool firstOnSecond = Over[c][a] || Over[c][b] || Over[d][a] || Over[d][b];
            bool secondOnFirst = Over[a][c] || Over[a][d] || Over[b][c] || Over[b][d];
            return !(firstOnSecond && secondOnFirst);
        }

        private void Take(int a, int b, bool back)
        {
            _present[a] = _present[b] = back;
            int d = back ? 2 : -2;
            _remaining[_key[a]] += d;
            _left += d;
        }
    }

    private static int Encode(int from, int to) => (from + 1) * 10000 + to;

    // ── Words ───────────────────────────────────────────────────────

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (IsDeal(from)) return $"Deal #{from - DealFrom}";
        if (!IsValidBoard(before)) return null;
        int a = TileAt(before, from), b = TileAt(before, to);
        if (a < 0 || b < 0) return null;
        return a == b ? $"Two {MahjongTile.Name(a)}" : $"{MahjongTile.Name(a)} and {MahjongTile.Name(b)}";
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!IsValidBoard(board) || player != Player.X || IsDealt(board)) return [];
        return [new GameAction("🀄 Lay out the tiles", DealFrom + _random.Next(1, MaxDeal + 1), DealCell, Primary: true, Cell: DealCell)];
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board)) return null;
        if (!IsDealt(board)) return "Shuffle and lay out the tiles to begin.";
        if (CheckResult(board) != GameResult.InProgress) return null;
        int pairs = Pairs(board).Count;
        return $"Deal #{DealNumber(board)} · {Left(board)} tiles left · {pairs} {(pairs == 1 ? "pair" : "pairs")} you can take";
    }

    /// <summary>"Layer 1, row 4, tile 1" for the bottom layer; upper layers count rows and tiles within their own square.</summary>
    public static string PlaceName(int cell)
    {
        int k = SlotAt(cell);
        if (k < 0) return "";
        var s = Slots[k];
        if (s.Z == Layers - 1) return "Top tile";
        if (s.Z == 0)
        {
            if (s.Y % 2 == 1) return s.X == 0 ? "Layer 1, left end" : s.X == 26 ? "Layer 1, right end, inner" : "Layer 1, right end, outer";
            int first = Slots.Where(t => t.Z == 0 && t.Y == s.Y).Min(t => t.X);
            return $"Layer 1, row {s.Y / 2 + 1}, tile {(s.X - first) / 2 + 1}";
        }
        int x0 = Slots.Where(t => t.Z == s.Z).Min(t => t.X), y0 = Slots.Where(t => t.Z == s.Z).Min(t => t.Y);
        return $"Layer {s.Z + 1}, row {(s.Y - y0) / 2 + 1}, tile {(s.X - x0) / 2 + 1}";
    }
}
