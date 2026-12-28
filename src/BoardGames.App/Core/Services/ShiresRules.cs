using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Shires, a tile-laying game for 2 to 4 (in the family of Carcassonne, with its own tiles). Players take turns
/// drawing a square land tile and adding it to a shared map: every edge must match the tile beside it (field
/// to field, road to road, town to town). Then they may put one of their seven wardens on a road, a town or an
/// abbey on that tile, as long as no one already holds the road or town it is part of. When a feature is
/// finished, whoever has the most wardens on it scores (all who tie), and the wardens come home:
/// <list type="bullet">
/// <item>A road, closed at both ends: 1 point a tile.</item>
/// <item>A town, walled all round: 2 points a tile.</item>
/// <item>An abbey with all eight tiles around it: 9 points.</item>
/// </list>
/// With farmers (variants 2 and 3), a warden may also go on a field no one holds, and stays there to the end,
/// when the most farmers in a field score 3 for each finished town beside it. Fields are cut apart by roads and
/// towns (<see cref="Fields"/>).
/// When the tiles run out, unfinished roads and towns score 1 a tile and abbeys 1 plus 1 for each neighbour.
/// The most points wins.
/// <para>
/// The board is 24 × 24. The map is the top-left 13 × 13: a tile's count is 1 + type × 4 + turn (quarter turns
/// clockwise), + 1000 × (segment + 1) when a warden stands on it, and its owner is the warden's player. Row 17
/// keeps the turn (<see cref="TurnCell"/>: owner = to act, count = the step), the next tile in the stack, the
/// turn of the tile in hand, the tile just placed and the tile in hand (<see cref="HandCell"/>). Row 18 the
/// points, row 19 the wardens left. Rows 20–23 are the shuffled stack, never sent to the browser.
/// The shuffle is <c>from = <see cref="DealFrom"/> + a seed</c>.
/// </para>
/// </summary>
public sealed class ShiresRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.Shires;

    public const int Size = 24, Area = 13, StateRow = 17, PointsRow = 18, WardensRow = 19, StackRow = 20;
    public const int TurnCell = StateRow * Size, DealCell = TurnCell + 1, NextCell = TurnCell + 2, TurnOfCell = TurnCell + 3,
        PlacedCell = TurnCell + 4, HandCell = TurnCell + 5, FinalCell = TurnCell + 6;
    public const int DealFrom = 100_000, Seeds = 100_000, PlaceFrom = 90_000, RotateFrom = 90_010, WardenFrom = 90_020, NoWardenFrom = 90_019;
    public const int Wardens = 7, Centre = 6 * Size + 6;
    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly IReadOnlyList<string> Variants = ["Full game (70 tiles)", "Short game (40 tiles)", "Full game with farmers", "Short game with farmers"];
    public const int FarmPoints = 3;
    public static bool HasFarmers(Board board) => board.Variant >= 2;

    public enum Step { Deal = 0, Place = 1, Warden = 2 }

    // ── The tiles ───────────────────────────────────────────────────

    /// <summary>A part of a tile: a road, a town or an abbey, and the edges it touches (bit 0 north, 1 east, 2 south, 3 west).</summary>
    public readonly record struct Segment(char Kind, int Edges);

    /// <summary>A kind of tile: its edges north, east, south, west (F field, R road, T town), its parts and how many are in the stack.</summary>
    public sealed record Tile(string Name, string Edges, Segment[] Segments, int Count);

    private static Segment R(params int[] e) => new('R', e.Sum(x => 1 << x));
    private static Segment T(params int[] e) => new('T', e.Sum(x => 1 << x));
    private static readonly Segment Abbey = new('A', 0);

    public static readonly Tile[] Tiles =
    [
        new("an abbey", "FFFF", [Abbey], 4),
        new("an abbey with a road", "FFRF", [Abbey, R(2)], 2),
        new("a straight road", "RFRF", [R(0, 2)], 9),
        new("a bend in the road", "FFRR", [R(2, 3)], 10),
        new("a T-junction", "FRRR", [R(1), R(2), R(3)], 4),
        new("a crossroads", "RRRR", [R(0), R(1), R(2), R(3)], 1),
        new("a town edge", "TFFF", [T(0)], 5),
        new("a town edge with a road", "TRFR", [T(0), R(1, 3)], 3),
        new("a town edge with a bend left", "TFRR", [T(0), R(2, 3)], 3),
        new("a town edge with a bend right", "TRRF", [T(0), R(1, 2)], 3),
        new("a town edge with a junction", "TRRR", [T(0), R(1), R(2), R(3)], 3),
        new("two town edges, opposite", "TFTF", [T(0), T(2)], 3),
        new("two town edges, side by side", "TTFF", [T(0), T(1)], 2),
        new("a town corner", "TTFF", [T(0, 1)], 5),
        new("a town corner with a road", "TTRR", [T(0, 1), R(2, 3)], 4),
        new("a town across the tile", "FTFT", [T(1, 3)], 3),
        new("a town on three sides", "TTFT", [T(0, 1, 3)], 3),
        new("a town on three sides with a road", "TTRT", [T(0, 1, 3), R(2)], 2),
        new("a walled town", "TTTT", [T(0, 1, 2, 3)], 1),
    ];

    /// <summary>
    /// A field on a tile: the half edges it reaches (two an edge, clockwise from the north edge's western half) and
    /// the tile's towns beside it, as a mask of segments.
    /// </summary>
    public readonly record struct Field(int Halves, int Towns);

    /// <summary>Each kind of tile's fields. As a warden's place they are numbered on from its segments.</summary>
    public static readonly Field[][] Fields = [.. Tiles.Select(FieldsOf)];

    /// <summary>
    /// Works out a tile's fields: two stretches of its edge belong to the same field unless a road or town runs
    /// between them. Roads that meet at a junction part the fields together, as does a road that ends at a town;
    /// one that ends at an abbey parts nothing.
    /// </summary>
    private static Field[] FieldsOf(Tile tile)
    {
        var segs = tile.Segments;
        var walls = new List<List<int>>(); // the segments that make each wall between fields
        var ends = Enumerable.Range(0, segs.Length).Where(s => segs[s].Kind == 'R' && System.Numerics.BitOperations.PopCount((uint)segs[s].Edges) == 1).ToList();
        walls.AddRange(Enumerable.Range(0, segs.Length).Where(s => segs[s].Kind != 'A' && !ends.Contains(s)).Select(s => new List<int> { s }));
        if (ends.Count > 1) walls.Add(ends);
        else if (ends.Count == 1 && segs.All(s => s.Kind != 'A')) walls[0].Add(ends[0]);

        // Round the edge in steps: each edge has its first half, its middle (where a road leaves) and its second half.
        var reach = walls.Select(w => w.SelectMany(s => Enumerable.Range(0, 4).Where(e => (segs[s].Edges >> e & 1) == 1)
            .SelectMany(e => segs[s].Kind == 'T' ? new[] { 3 * e, 3 * e + 1, 3 * e + 2 } : [3 * e + 1])).ToList()).ToList();
        bool Parted(int a, int b, int except = -1)
        {
            var (lo, hi) = (Math.Min(a, b), Math.Max(a, b));
            return Enumerable.Range(0, walls.Count).Any(w => w != except && reach[w].Any(p => p > lo && p < hi) && reach[w].Any(p => p < lo || p > hi));
        }
        static int At(int half) => half / 2 * 3 + half % 2 * 2;

        var left = Enumerable.Range(0, 8).Where(h => tile.Edges[h / 2] != 'T').ToList();
        var fields = new List<Field>();
        while (left.Count > 0)
        {
            int first = left[0];
            var mine = left.Where(h => !Parted(At(first), At(h))).ToList();
            left.RemoveAll(mine.Contains);
            int towns = 0;
            for (int w = 0; w < walls.Count; w++)
                foreach (int s in walls[w].Where(s => segs[s].Kind == 'T'))
                    if (Enumerable.Range(0, 4).Where(e => (segs[s].Edges >> e & 1) == 1).Any(e => !Parted(At(first), 3 * e + 1, except: w))) towns |= 1 << s;
            fields.Add(new Field(mine.Sum(h => 1 << h), towns));
        }
        return [.. fields];
    }

    /// <summary>A field's half edges after the tile is turned.</summary>
    public static int TurnedHalves(int halves, int turn) => ((halves << 2 * turn) | (halves >> (8 - 2 * turn))) & 255;

    /// <summary>How many places on a tile a warden might stand: its segments, then its fields if there are farmers.</summary>
    private static int PlacesOn(Board board, int type) => Tiles[type].Segments.Length + (HasFarmers(board) ? Fields[type].Length : 0);

    /// <summary>The first tile, face up in the middle: a town edge with a road.</summary>
    public const int StartTile = 7;

    public static int StackSize(int variant) => variant % 2 == 1 ? 40 : Tiles.Sum(t => t.Count);

    /// <summary>What a tile shows on edge <paramref name="edge"/> (0 north … 3 west) after <paramref name="turn"/> quarter turns clockwise.</summary>
    public static char EdgeOf(int type, int turn, int edge) => Tiles[type].Edges[(edge - turn + 4) % 4];

    /// <summary>A segment's edges after the tile is turned.</summary>
    public static int Turned(int edges, int turn) => ((edges << turn) | (edges >> (4 - turn))) & 15;

    private static readonly int[] DRow = [-1, 0, 1, 0], DCol = [0, 1, 0, -1];

    public static int? Neighbour(int cell, int edge)
    {
        int r = cell / Size + DRow[edge], c = cell % Size + DCol[edge];
        return r < 0 || c < 0 || r >= Area || c >= Area ? null : r * Size + c;
    }

    public static bool InArea(int cell) => cell >= 0 && cell / Size < Area && cell % Size < Area;
    public static bool IsSecret(int index) => index / Size >= StackRow;

    // ── Reading the board ───────────────────────────────────────────

    private readonly Random _random;

    public ShiresRules() : this(new Random()) { }
    public ShiresRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    private static int PlayersIn(Board board) => Math.Clamp(board.Players, 2, 4);

    public static Player ToAct(Board board) => board[TurnCell];
    public static Step StepOf(Board board) => (Step)board.GetCount(TurnCell);
    public static bool HasTile(Board board, int cell) => InArea(cell) && board.GetCount(cell) > 0;
    public static int TypeAt(Board board, int cell) => (board.GetCount(cell) % 1000 - 1) / 4;
    public static int TurnAt(Board board, int cell) => (board.GetCount(cell) % 1000 - 1) % 4;
    /// <summary>The segment a warden stands on at a cell, or −1.</summary>
    public static int WardenSegment(Board board, int cell) => board.GetCount(cell) / 1000 - 1;
    public static int PointsCell(Player p) => PointsRow * Size + (int)p - 1;
    public static int WardensCell(Player p) => WardensRow * Size + (int)p - 1;
    public static int PointsOf(Board board, Player p) => board.GetCount(PointsCell(p));
    public static int WardensLeft(Board board, Player p) => board.GetCount(WardensCell(p));
    /// <summary>The tile in hand, or −1.</summary>
    public static int InHand(Board board) => board.GetCount(HandCell) - 1;
    public static int Turn(Board board) => board.GetCount(TurnOfCell);
    public static int Placed(Board board) => board.GetCount(PlacedCell) - 1;
    public static int TilesLeft(Board board) => StackSize(board.Variant) - board.GetCount(NextCell);

    public static IEnumerable<int> MapCells()
    {
        for (int r = 0; r < Area; r++)
            for (int c = 0; c < Area; c++) yield return r * Size + c;
    }

    /// <summary>Whether a tile fits at a cell with a turn: the cell is empty, touches the map, and every edge matches.</summary>
    public static bool Fits(Board board, int cell, int type, int turn)
    {
        if (!InArea(cell) || HasTile(board, cell)) return false;
        bool touches = false;
        for (int e = 0; e < 4; e++)
        {
            if (Neighbour(cell, e) is not int n || !HasTile(board, n)) continue;
            touches = true;
            if (EdgeOf(TypeAt(board, n), TurnAt(board, n), (e + 2) % 4) != EdgeOf(type, turn, e)) return false;
        }
        return touches;
    }

    public static List<int> Spots(Board board, int type, int turn) => MapCells().Where(c => Fits(board, c, type, turn)).ToList();

    private static bool CanPlaceAnywhere(Board board, int type) => Enumerable.Range(0, 4).Any(t => Spots(board, type, t).Count > 0);

    // ── Features ────────────────────────────────────────────────────

    /// <summary>A road, town or abbey on the map: its tiles, whether it is finished, and the wardens on it.</summary>
    public sealed class Feature
    {
        public char Kind;
        public HashSet<int> Cells = [];
        public List<(int Cell, int Segment)> Parts = [];
        public int OpenEdges;
        public Dictionary<Player, int> Wardens = [];
        public bool Complete => Kind != 'F' && OpenEdges == 0; // a field is never finished: its farmers stay to the end
        /// <summary>For a field, the towns beside it.</summary>
        public HashSet<Feature> Towns = [];
        /// <summary>For an abbey, the tiles around it (and itself); for a road or town, its tiles.</summary>
        public int Size;
    }

    /// <summary>Every feature on the map, and for each tile segment which feature it belongs to.</summary>
    public static (List<Feature> Features, Dictionary<(int, int), Feature> Of) Features(Board board)
    {
        var parent = new Dictionary<(int, int), (int, int)>();
        (int, int) Find((int, int) x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
        var cells = MapCells().Where(c => HasTile(board, c)).ToList();
        foreach (int c in cells)
            for (int s = 0; s < PlacesOn(board, TypeAt(board, c)); s++) parent[(c, s)] = (c, s);
        int SegmentAt(int cell, int edge)
        {
            var tile = Tiles[TypeAt(board, cell)];
            for (int s = 0; s < tile.Segments.Length; s++)
                if ((Turned(tile.Segments[s].Edges, TurnAt(board, cell)) >> edge & 1) == 1) return s;
            return -1;
        }
        int FieldAt(int cell, int half)
        {
            int type = TypeAt(board, cell);
            return Tiles[type].Segments.Length + Array.FindIndex(Fields[type], f => (TurnedHalves(f.Halves, TurnAt(board, cell)) >> half & 1) == 1);
        }
        foreach (int c in cells)
        {
            var tile = Tiles[TypeAt(board, c)];
            for (int f = 0; HasFarmers(board) && f < Fields[TypeAt(board, c)].Length; f++)
            {
                int halves = TurnedHalves(Fields[TypeAt(board, c)][f].Halves, TurnAt(board, c));
                for (int h = 0; h < 8; h++)
                {
                    if ((halves >> h & 1) == 0 || Neighbour(c, h / 2) is not int n || !HasTile(board, n)) continue;
                    // The first half of one tile's edge, going clockwise, lies along the second half of its neighbour's.
                    var (a, b) = (Find((c, tile.Segments.Length + f)), Find((n, FieldAt(n, (h / 2 + 2) % 4 * 2 + 1 - h % 2))));
                    if (a != b) parent[a] = b;
                }
            }
            for (int s = 0; s < tile.Segments.Length; s++)
            {
                int edges = Turned(tile.Segments[s].Edges, TurnAt(board, c));
                for (int e = 0; e < 4; e++)
                {
                    if ((edges >> e & 1) == 0 || Neighbour(c, e) is not int n || !HasTile(board, n)) continue;
                    int other = SegmentAt(n, (e + 2) % 4);
                    if (other < 0) continue;
                    var (a, b) = (Find((c, s)), Find((n, other)));
                    if (a != b) parent[a] = b;
                }
            }
        }
        var byRoot = new Dictionary<(int, int), Feature>();
        var of = new Dictionary<(int, int), Feature>();
        foreach (var key in parent.Keys.ToList())
        {
            var (c, s) = key;
            var segments = Tiles[TypeAt(board, c)].Segments;
            var seg = s < segments.Length ? segments[s] : new Segment('F', 0);
            var root = Find(key);
            if (!byRoot.TryGetValue(root, out var f)) byRoot[root] = f = new Feature { Kind = seg.Kind };
            of[key] = f;
            f.Cells.Add(c);
            f.Parts.Add((c, s));
            if (seg.Kind == 'A')
            {
                int around = 0;
                for (int dr = -1; dr <= 1; dr++)
                    for (int dc = -1; dc <= 1; dc++)
                    {
                        if ((dr | dc) == 0) continue;
                        int r = c / Size + dr, cc = c % Size + dc;
                        if (r >= 0 && cc >= 0 && r < Area && cc < Area && HasTile(board, r * Size + cc)) around++;
                    }
                f.OpenEdges = 8 - around;
                f.Size = 1 + around;
            }
            else if (seg.Kind != 'F')
            {
                int edges = Turned(seg.Edges, TurnAt(board, c));
                for (int e = 0; e < 4; e++)
                    if ((edges >> e & 1) == 1 && (Neighbour(c, e) is not int n || !HasTile(board, n))) f.OpenEdges++;
            }
            if (WardenSegment(board, c) == s)
            {
                var owner = board[c];
                f.Wardens[owner] = f.Wardens.GetValueOrDefault(owner) + 1;
            }
        }
        foreach (var f in byRoot.Values.Where(f => f.Kind != 'A')) f.Size = f.Cells.Count;
        foreach (var f in byRoot.Values.Where(f => f.Kind == 'F'))
            foreach (var (c, place) in f.Parts)
            {
                int type = TypeAt(board, c), towns = Fields[type][place - Tiles[type].Segments.Length].Towns;
                for (int s = 0; s < Tiles[type].Segments.Length; s++)
                    if ((towns >> s & 1) == 1) f.Towns.Add(of[(c, s)]);
            }
        return (byRoot.Values.ToList(), of);
    }

    /// <summary>What a feature is worth: finished, roads 1 a tile, towns 2, abbeys 9; at the end, unfinished, 1 a tile (abbeys 1 + neighbours). A field, 3 for each finished town beside it.</summary>
    public static int Value(Feature f, bool final) => f.Kind switch
    {
        'A' => f.Size,
        'F' => FarmPoints * f.Towns.Count(t => t.Complete),
        'T' => final && !f.Complete ? f.Size : 2 * f.Size,
        _ => f.Size,
    };

    public static IEnumerable<Player> Majority(Feature f)
    {
        if (f.Wardens.Count == 0) return [];
        int most = f.Wardens.Values.Max();
        return f.Wardens.Where(kv => kv.Value == most).Select(kv => kv.Key);
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (var p in PlayerTurns.InPlay(PlayersIn(board)))
        {
            board.MakeMove(PointsCell(p), p, PieceType.King); board.SetCount(PointsCell(p), 0);
            board.MakeMove(WardensCell(p), p, PieceType.Pawn); board.SetCount(WardensCell(p), Wardens);
        }
        board.MakeMove(Centre, Player.None, PieceType.Pawn);
        board.SetCount(Centre, 1 + StartTile * 4);
        board.MakeMove(TurnCell, Player.X, PieceType.Pawn);
    }

    private static bool Over(Board board) => board.GetCount(FinalCell) > 0;

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || !Over(board)) return GameResult.InProgress;
        var players = PlayerTurns.InPlay(PlayersIn(board));
        int best = players.Max(p => PointsOf(board, p));
        var top = players.Where(p => PointsOf(board, p) == best).ToList();
        return top.Count == 1 ? top[0].WinFor() : GameResult.Draw;
    }

    private static bool CanAct(Board board, Player p) => IsValidBoard(board) && p != Player.None && ToAct(board) == p && !Over(board);

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => CanAct(board, player) ? [-1] : [];

    public static bool IsDeal(int from) => from >= DealFrom && from < DealFrom + Seeds;
    public static bool IsPlace(int from) => from >= PlaceFrom && from < PlaceFrom + 4;
    public static bool IsWarden(int from) => from >= WardenFrom && from < WardenFrom + 9;

    /// <summary>The segments of the placed tile a warden could stand on: its own abbey, or a road, town or (with farmers) field no one holds.</summary>
    public static List<int> WardenSpots(Board board, Player player)
    {
        int cell = Placed(board);
        if (cell < 0 || WardensLeft(board, player) == 0) return [];
        var (_, of) = Features(board);
        return Enumerable.Range(0, PlacesOn(board, TypeAt(board, cell))).Where(s => of[(cell, s)].Wardens.Count == 0).ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!CanAct(board, player)) return [];
        switch (StepOf(board))
        {
            case Step.Deal:
                return from == -1 || IsDeal(from) ? [DealCell] : [];
            case Step.Place:
                if (from == RotateFrom) return [HandCell];
                if (from == -1) return Spots(board, InHand(board), Turn(board));
                if (IsPlace(from)) return Spots(board, InHand(board), from - PlaceFrom);
                return [];
            default:
                if (from == NoWardenFrom) return [Placed(board)];
                if (IsWarden(from)) return WardenSpots(board, player).Contains(from - WardenFrom) ? [Placed(board)] : [];
                return [];
        }
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to))
            throw new InvalidOperationException("That tile can't go there.");
        if (IsDeal(from)) { Shuffle(board, from - DealFrom); Draw(board); return; }
        if (from == RotateFrom)
        {
            int type = InHand(board), turn = Turn(board);
            for (int k = 1; k <= 4; k++)
                if (Spots(board, type, (turn + k) % 4).Count > 0) { board.SetCount(TurnOfCell, (turn + k) % 4); break; }
            return;
        }
        if (StepOf(board) == Step.Place)
        {
            int turn = IsPlace(from) ? from - PlaceFrom : Turn(board);
            board.MakeMove(to, Player.None, PieceType.Pawn);
            board.SetCount(to, 1 + InHand(board) * 4 + turn);
            board.SetCount(PlacedCell, to + 1);
            board.UndoMove(HandCell);
            board.SetCount(TurnCell, (int)Step.Warden);
            return;
        }
        // The warden step ends the turn.
        if (IsWarden(from))
        {
            board.MakeMove(to, player, PieceType.Pawn);
            board.SetCount(to, board.GetCount(to) % 1000 + 1000 * (from - WardenFrom + 1));
            board.SetCount(WardensCell(player), WardensLeft(board, player) - 1);
        }
        ScoreFinished(board);
        board.MakeMove(TurnCell, player.Next(PlayersIn(board)), PieceType.Pawn);
        Draw(board);
    }

    /// <summary>Scores every finished feature with wardens on it and sends the wardens home.</summary>
    private static void ScoreFinished(Board board)
    {
        var (features, _) = Features(board);
        foreach (var f in features.Where(f => f.Complete && f.Wardens.Count > 0)) Settle(board, f, final: false);
    }

    private static void Settle(Board board, Feature f, bool final)
    {
        int points = Value(f, final);
        foreach (var p in Majority(f)) board.SetCount(PointsCell(p), PointsOf(board, p) + points);
        foreach (var (cell, s) in f.Parts)
        {
            if (WardenSegment(board, cell) != s) continue;
            var owner = board[cell];
            board.SetCount(WardensCell(owner), WardensLeft(board, owner) + 1);
            int count = board.GetCount(cell) % 1000;
            board.MakeMove(cell, Player.None, PieceType.Pawn);
            board.SetCount(cell, count);
        }
    }

    private static void Shuffle(Board board, int seed)
    {
        var stack = new List<int>();
        for (int t = 0; t < Tiles.Length; t++) stack.AddRange(Enumerable.Repeat(t, Tiles[t].Count));
        var rng = new Random(seed);
        for (int i = stack.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (stack[i], stack[j]) = (stack[j], stack[i]);
        }
        for (int i = 0; i < stack.Count; i++) board.SetCount(StackRow * Size + i, stack[i] + 1);
        board.SetCount(NextCell, 0);
    }

    /// <summary>Turns up the next tile that fits somewhere (any that fit nowhere are set aside), or ends the game.</summary>
    private static void Draw(Board board)
    {
        board.SetCount(PlacedCell, 0);
        while (board.GetCount(NextCell) < StackSize(board.Variant))
        {
            int type = board.GetCount(StackRow * Size + board.GetCount(NextCell)) - 1;
            board.SetCount(NextCell, board.GetCount(NextCell) + 1);
            if (!CanPlaceAnywhere(board, type)) continue;
            board.MakeMove(HandCell, Player.None, PieceType.Pawn);
            board.SetCount(HandCell, type + 1);
            int turn = Enumerable.Range(0, 4).First(t => Spots(board, type, t).Count > 0);
            board.SetCount(TurnOfCell, turn);
            board.SetCount(TurnCell, (int)Step.Place);
            return;
        }
        // Out of tiles: everything unfinished scores.
        var (features, _) = Features(board);
        foreach (var f in features.Where(f => f.Wardens.Count > 0)) Settle(board, f, final: true);
        board.UndoMove(HandCell);
        board.SetCount(FinalCell, 1);
        board.MakeMove(TurnCell, Player.None, PieceType.None);
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int mine = PointsOf(board, maximizer);
        int best = PlayerTurns.InPlay(PlayersIn(board)).Where(p => p != maximizer).Select(p => PointsOf(board, p)).DefaultIfEmpty(0).Max();
        return mine - best;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Actions ─────────────────────────────────────────────────────

    private static readonly string[] EdgeNames = ["north", "east", "south", "west"];

    /// <summary>"the town", "the road north–south", "the abbey": a segment of a placed tile, in words.</summary>
    public static string SegmentName(int type, int turn, int segment)
    {
        if (segment >= Tiles[type].Segments.Length) return FieldName(TurnedHalves(Fields[type][segment - Tiles[type].Segments.Length].Halves, turn));
        var seg = Tiles[type].Segments[segment];
        if (seg.Kind == 'A') return "the abbey";
        int edges = Turned(seg.Edges, turn);
        var names = Enumerable.Range(0, 4).Where(e => (edges >> e & 1) == 1).Select(e => EdgeNames[e]).ToList();
        string kind = seg.Kind == 'T' ? "town" : "road";
        return names.Count is 1 or 2 ? $"the {kind} {string.Join("–", names)}" : $"the {kind}";
    }

    /// <summary>"the field north", "the field north-east": by its whole edges, or else the corners it fills.</summary>
    private static string FieldName(int halves)
    {
        bool Has(int h) => (halves >> h % 8 & 1) == 1;
        if (halves == 255) return "the field";
        var sides = Enumerable.Range(0, 4).Where(e => Has(2 * e) && Has(2 * e + 1)).Select(e => EdgeNames[e]).ToList();
        if (sides.Count is 1 or 2) return $"the field {string.Join("–", sides)}";
        if (sides.Count == 3) return $"the big field {sides[1]}";
        string[] corners = ["north-east", "south-east", "south-west", "north-west"];
        var filled = Enumerable.Range(0, 4).Where(e => Has(2 * e + 1) && Has(2 * e + 2)).Select(e => corners[e]).ToList();
        if (filled.Count > 0) return $"the field {string.Join(" and ", filled)}";
        return $"the field {string.Join("–", Enumerable.Range(0, 4).Where(e => Has(2 * e) || Has(2 * e + 1)).Select(e => EdgeNames[e]))}";
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!CanAct(board, player)) return [];
        switch (StepOf(board))
        {
            case Step.Deal:
                return [new GameAction("🗺️ Shuffle the tiles", DealFrom + _random.Next(Seeds), DealCell, Primary: true, Cell: DealCell)];
            case Step.Place:
                return Enumerable.Range(1, 3).Any(k => Spots(board, InHand(board), (Turn(board) + k) % 4).Count > 0)
                    ? [new GameAction("⟳ Turn the tile", RotateFrom, HandCell, Cell: HandCell)]
                    : [];
            default:
                int cell = Placed(board), type = TypeAt(board, cell), turn = TurnAt(board, cell);
                var of = HasFarmers(board) ? Features(board).Of : [];
                var actions = WardenSpots(board, player)
                    .Select(s => new GameAction(s < Tiles[type].Segments.Length
                        ? $"Warden on {SegmentName(type, turn, s)}"
                        : $"Farmer in {SegmentName(type, turn, s)} ({Value(of[(cell, s)], final: true)} so far)", WardenFrom + s, cell))
                    .ToList();
                actions.Add(new GameAction(actions.Count == 0 ? "Done" : "No warden", NoWardenFrom, cell, Primary: true));
                return actions;
        }
    }

    // ── Computer play ───────────────────────────────────────────────

    public static int Encode(int from, int to) => (from + 1) * 10000 + to;

    /// <summary>
    /// Tries every place and turn for the tile, and every warden it could then put down, and keeps the one
    /// that leaves the best position: points scored, plus what its unfinished roads, towns and abbeys look
    /// set to bring in. Medium counts unfinished features at half their worth and thinks only of itself; Hard
    /// weighs how close each is to being finished, keeps wardens in hand, and counts what its moves give or
    /// deny the leading rival. Easy places at random and puts a warden down half the time.
    /// </summary>
    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!CanAct(board, player)) return null;
        switch (StepOf(board))
        {
            case Step.Deal:
                return Encode(DealFrom + _random.Next(Seeds), DealCell);
            case Step.Place:
            {
                int type = InHand(board);
                var options = Enumerable.Range(0, 4).SelectMany(t => Spots(board, type, t).Select(c => (Turn: t, Cell: c))).ToList();
                if (difficulty == Difficulty.Easy)
                {
                    var pick = options[_random.Next(options.Count)];
                    return Encode(PlaceFrom + pick.Turn, pick.Cell);
                }
                double best = double.MinValue;
                var choice = options[0];
                foreach (var (turn, cell) in options)
                {
                    var trial = board.Clone();
                    trial.MakeMove(cell, Player.None, PieceType.Pawn);
                    trial.SetCount(cell, 1 + type * 4 + turn);
                    trial.SetCount(PlacedCell, cell + 1);
                    double value = BestWarden(trial, player, difficulty).Value + _random.NextDouble() * 0.01;
                    if (value > best) { best = value; choice = (turn, cell); }
                }
                return Encode(PlaceFrom + choice.Turn, choice.Cell);
            }
            default:
            {
                int cell = Placed(board);
                if (difficulty == Difficulty.Easy)
                {
                    var spots = WardenSpots(board, player);
                    return spots.Count > 0 && _random.Next(2) == 0 ? Encode(WardenFrom + spots[_random.Next(spots.Count)], cell) : Encode(NoWardenFrom, cell);
                }
                int? seg = BestWarden(board, player, difficulty).Segment;
                return seg is int s ? Encode(WardenFrom + s, cell) : Encode(NoWardenFrom, cell);
            }
        }
    }

    /// <summary>The best warden to put on the placed tile (null for none) and the value of the position it leaves.</summary>
    private static (int? Segment, double Value) BestWarden(Board board, Player player, Difficulty difficulty)
    {
        int cell = Placed(board);
        double none = Evaluate(board, player, difficulty);
        (int? Segment, double Value) best = (null, none);
        foreach (int s in WardenSpots(board, player))
        {
            var trial = board.Clone();
            trial.MakeMove(cell, player, PieceType.Pawn);
            trial.SetCount(cell, trial.GetCount(cell) % 1000 + 1000 * (s + 1));
            trial.SetCount(WardensCell(player), WardensLeft(trial, player) - 1);
            double value = Evaluate(trial, player, difficulty);
            if (value > best.Value + 0.05) best = (s, value);
        }
        return best;
    }

    /// <summary>The position for <paramref name="player"/>: its points and prospects, less the best of the others'.</summary>
    private static double Evaluate(Board board, Player player, Difficulty difficulty)
    {
        var (features, _) = Features(board);
        var players = PlayerTurns.InPlay(PlayersIn(board));
        var worth = players.ToDictionary(p => p, p => (double)PointsOf(board, p));
        bool hard = difficulty == Difficulty.Hard;
        foreach (var f in features.Where(f => f.Wardens.Count > 0))
        {
            double value;
            if (f.Complete) value = Value(f, final: false);
            else if (f.Kind == 'F')
            {
                // Finished towns count now; ones still open may, and Hard sees more may yet grow beside it.
                value = Value(f, final: true) + f.Towns.Where(t => !t.Complete).Sum(t => hard ? FarmPoints * Math.Clamp(1.0 - t.OpenEdges * 0.3, 0.05, 1.0) : 1.0);
                if (hard) value += Math.Min(3, f.Size * 0.15) * TilesLeft(board) / StackSize(board.Variant);
            }
            else if (!hard) value = 0.5 * Value(f, final: false);
            else
            {
                // How likely it is to be finished: the fewer open edges, the likelier.
                double chance = Math.Clamp(1.0 - f.OpenEdges * (f.Kind == 'A' ? 0.1 : 0.3), 0.05, 1.0);
                value = chance * Value(f, final: false) + (1 - chance) * Value(f, final: true);
            }
            foreach (var p in Majority(f)) worth[p] += value;
        }
        // Wardens left are worth something: without them there's nothing to score with.
        foreach (var p in players) worth[p] += (hard ? 1.6 : 1.0) * Math.Min(WardensLeft(board, p), 4);
        if (!hard) return worth[player]; // Medium plays for itself
        return worth[player] - players.Where(p => p != player).Select(p => worth[p]).DefaultIfEmpty(0).Max();
    }

    // ── Prompts and notation ────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove) => DescribePhase(board, toMove, p => p.ToString());

    public string? DescribePhase(Board board, Player toMove, Func<Player, string> name)
    {
        if (!CanAct(board, toMove)) return null;
        string left = $"{Counted.Of(TilesLeft(board), "tile")} left; you have {Counted.Of(WardensLeft(board, toMove), "warden")}.";
        return StepOf(board) switch
        {
            Step.Deal => "Shuffle the tiles. The first tile is already in the middle.",
            Step.Place => $"Place {Tiles[InHand(board)].Name}: every edge must match its neighbour. Turn it to see other places. {left}",
            _ => WardenSpots(board, toMove).Count > 0
                ? $"Put a warden on the tile you placed, or don't. Finished roads score 1 a tile, towns 2 a tile, abbeys 9.{(HasFarmers(board) ? " A farmer stays in its field to the end, for 3 a finished town beside it." : "")} {left}"
                : $"No warden can go on that tile. {left}",
        };
    }

    public string? DescribeResult(Board board, Func<Player, string> name) =>
        "Points: " + string.Join(", ", PlayerTurns.InPlay(PlayersIn(board)).OrderByDescending(p => PointsOf(board, p)).Select(p => $"{name(p)} {PointsOf(board, p)}"));

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (IsDeal(from)) return "Shuffled the tiles";
        if (from == RotateFrom) return "Turned the tile";
        int gained = PointsOf(after, mover) - PointsOf(before, mover);
        string scored = gained > 0 ? $"; scored {gained}" : "";
        if (StepOf(before) == Step.Place) return $"Placed {Tiles[InHand(before)].Name}";
        if (IsWarden(from)) return $"Put a {(from - WardenFrom < Tiles[TypeAt(before, to)].Segments.Length ? "warden on" : "farmer in")} {SegmentName(TypeAt(before, to), TurnAt(before, to), from - WardenFrom)}{scored}";
        if (from == NoWardenFrom) return gained > 0 ? $"No warden; scored {gained}" : "No warden";
        return null;
    }
}
