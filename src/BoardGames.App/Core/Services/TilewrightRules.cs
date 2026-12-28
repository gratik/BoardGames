using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Tilewright: tile drafting for 2 to 4 in the manner of Azul. Take every tile of one colour from a tray or from
/// the middle and put them in one of your five rows; what doesn't fit breaks on the floor. When all are taken,
/// each full row sends a tile to its wall, which scores for the tiles it joins. On the open wall (the back of the
/// board in Azul) no place has a colour of its own: each player chooses where in the line the tile goes, as long as
/// no line or column gets a colour twice. A full row that can go nowhere breaks on the floor.
/// <para>
/// 30×30 grid. Each player has a block 12 wide and 8 high (at rows 0 and 9, columns 0 and 13): the rows to fill
/// in columns 0–4 (row r uses the last r + 1), the wall in columns 6–10, the floor in line 6 and the points in
/// line 7. Trays of four are in rows 18 and 19, the middle in row 20 (tiles 1–5; <see cref="FirstTile"/> is the marker that goes first).
/// Rows 21 to 24 hold the shuffled bag (secret); after it come how many are drawn, the tiles thrown in the box,
/// the seed for shuffling those again, and the round.
/// </para>
/// </summary>
public sealed class TilewrightRules(Random random) : TableGame(random)
{
    public TilewrightRules() : this(new Random()) { }

    public const int Size = 30, Colours = 5, Rows5 = 5, FloorSpaces = 7, FirstTile = 6;
    public const int TrayRow = 18, Centre = 20 * Size, BagCells = 21 * Size, DrawnCell = BagCells + 100, BoxCells = DrawnCell + 1, SeedCell = BoxCells + 5,
        RoundCell = SeedCell + 1, BagSizeCell = SeedCell + 2, TilingCell = SeedCell + 3;

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] Variants = ["Coloured wall", "Open wall"];
    /// <summary>Whether players choose where on the wall a colour goes.</summary>
    public static bool IsOpen(Board board) => board.Variant == 1;
    private static bool Tiling(Board board) => board.GetCount(TilingCell) == 1;
    public static readonly string[] ColourNames = ["blue", "yellow", "red", "green", "white"];
    private static readonly int[] FloorCost = [0, 1, 2, 4, 6, 8, 11, 14];

    public override GameType Type => GameType.Tilewright;
    protected override int GridSize => Size;
    protected override string DealLabel => "Fill the trays";

    // ── Where things lie ────────────────────────────────────────────

    public static int Corner(Player p) => ((int)p - 1) / 2 * 9 * Size + ((int)p - 1) % 2 * 13;
    /// <summary>A place in a row to fill: k counts from the right, where filling starts.</summary>
    public static int RowCell(Player p, int row, int k) => Corner(p) + row * Size + 4 - k;
    public static int WallCell(Player p, int row, int col) => Corner(p) + row * Size + 6 + col;
    public static int FloorCell(Player p, int k) => Corner(p) + 6 * Size + k;
    public static int PointsCell(Player p) => Corner(p) + 7 * Size;
    public static int TrayCell(int tray, int k) => (TrayRow + tray / 5) * Size + tray % 5 * 5 + k;
    public static int Trays(int players) => 2 * players + 1;
    /// <summary>Where a colour (0–4) goes on the wall in this row: each row and column has every colour once.</summary>
    public static int WallColumn(int row, int colour) => (colour + 2 * row) % 5;
    public static int WallColour(int row, int col) => ((col - 2 * row) % 5 + 5) % 5;

    private static bool IsSupply(int cell) => cell / Size == TrayRow && cell % Size < 24 && cell % Size % 5 < 4 || cell / Size == TrayRow + 1 && cell % Size < 19 && cell % Size % 5 < 4 || cell / Size == 20;
    /// <summary>The tray a cell belongs to, or 9 for the middle.</summary>
    private static int TrayOf(int cell) => cell / Size == 20 ? 9 : (cell / Size - TrayRow) * 5 + cell % Size / 5;

    /// <summary>What part of whose board a cell is: 'r' row, 'w' wall, 'f' floor, 'p' points, or ' '.</summary>
    public static (Player Owner, char Part, int Row, int Col) PartOf(int cell)
    {
        int r = cell / Size, c = cell % Size;
        if (r >= 17 || r == 8 || c is 12 or >= 25) return (Player.None, ' ', 0, 0);
        var p = (Player)(r / 9 * 2 + c / 13 + 1);
        r %= 9; c %= 13;
        return r < 5 && c < 5 ? (c >= 4 - r ? (p, 'r', r, 4 - c) : (Player.None, ' ', 0, 0))
            : r < 5 && c is >= 6 and < 11 ? (p, 'w', r, c - 6)
            : r == 6 && c < FloorSpaces ? (p, 'f', 0, c)
            : r == 7 && c == 0 ? (p, 'p', 0, 0) : (Player.None, ' ', 0, 0);
    }

    // ── The state of a round, for the rules and the computer alike ──

    private sealed class Table(int players, bool open)
    {
        public readonly int Players = players;
        public readonly bool Open = open;
        public int[] Paint = new int[players * 25];  // the wall by place: the tile there (1 to 5), or 0
        public int[] Supply = new int[10 * Colours]; // ten places (nine trays, the middle) × colours
        public bool Marker;                          // the first-player tile still lies in the middle
        public int[] Kind = new int[players * 5], Fill = new int[players * 5], Wall = new int[players], Floor = new int[players], Score = new int[players];
        public int[] FloorTiles = new int[players * FloorSpaces], Box = new int[Colours];
        public int Starter = -1, Turn;

        public Table Copy()
        {
            var t = (Table)MemberwiseClone();
            (t.Supply, t.Kind, t.Fill, t.Wall, t.Floor, t.Score, t.FloorTiles, t.Box, t.Paint) = ([.. Supply], [.. Kind], [.. Fill], [.. Wall], [.. Floor], [.. Score], [.. FloorTiles], [.. Box], [.. Paint]);
            return t;
        }

        public bool Empty => Array.TrueForAll(Supply, n => n == 0);
        public static int Bit(int row, int col) => 1 << (row * 5 + col);
        public bool CanFill(int p, int row, int colour) => Fill[p * 5 + row] is var f && f <= row && (f == 0 ? !LineHas(p, row, colour) : Kind[p * 5 + row] == colour);

        private bool LineHas(int p, int row, int colour)
        {
            if (!Open) return (Wall[p] & Bit(row, WallColumn(row, colour))) != 0;
            for (int c = 0; c < 5; c++) if (Paint[p * 25 + row * 5 + c] == colour + 1) return true;
            return false;
        }

        /// <summary>Whether a colour may go here: its own place on the coloured wall, or on the open one any whose column hasn't got it.</summary>
        public bool CanTile(int p, int row, int col, int colour)
        {
            if ((Wall[p] & Bit(row, col)) != 0) return false;
            if (!Open) return col == WallColumn(row, colour);
            for (int r = 0; r < 5; r++) if (Paint[p * 25 + r * 5 + col] == colour + 1) return false;
            return true;
        }

        /// <summary>The column that suits this colour best on such a wall, or -1 if it can go nowhere.</summary>
        public int BestColumn(int p, int wall, int row, int colour)
        {
            if (!Open) return WallColumn(row, colour);
            int best = -1;
            double top = double.MinValue;
            for (int c = 0; c < 5; c++)
                if ((wall & Bit(row, c)) == 0 && CanTile(p, row, c, colour) && Joins(wall, row, c) + 0.35 * Column(wall, c) - 0.02 * Math.Abs(c - 2) is var v && v > top) (best, top) = (c, v);
            return best;
        }

        /// <summary>Row 5 is the floor.</summary>
        public void Take(int place, int colour, int row)
        {
            int p = Turn, n = Supply[place * Colours + colour];
            Supply[place * Colours + colour] = 0;
            if (place == 9) { if (Marker) { Marker = false; Starter = p; Drop(p, FirstTile); } }
            else for (int c = 0; c < Colours; c++) { Supply[9 * Colours + c] += Supply[place * Colours + c]; Supply[place * Colours + c] = 0; }
            if (row < 5)
            {
                Kind[p * 5 + row] = colour;
                int room = Math.Min(n, row + 1 - Fill[p * 5 + row]);
                Fill[p * 5 + row] += room;
                n -= room;
            }
            for (; n > 0; n--) Drop(p, colour + 1);
            Turn = (p + 1) % Players;
        }

        private void Drop(int p, int tile)
        {
            if (Floor[p] < FloorSpaces) FloorTiles[p * FloorSpaces + Floor[p]++] = tile;
            else if (tile != FirstTile) Box[tile - 1]++;
        }

        /// <summary>What a tile put here on this wall scores.</summary>
        public static int Joins(int wall, int row, int col)
        {
            int across = 1, down = 1;
            for (int c = col - 1; c >= 0 && (wall & Bit(row, c)) != 0; c--) across++;
            for (int c = col + 1; c < 5 && (wall & Bit(row, c)) != 0; c++) across++;
            for (int r = row - 1; r >= 0 && (wall & Bit(r, col)) != 0; r--) down++;
            for (int r = row + 1; r < 5 && (wall & Bit(r, col)) != 0; r++) down++;
            return across == 1 && down == 1 ? 1 : (across > 1 ? across : 0) + (down > 1 ? down : 0);
        }

        /// <summary>A full row sends its tile to this column of the wall and is cleared; with no column to go to (-1) it breaks on the floor.</summary>
        public void TileRow(int p, int r, int col)
        {
            int colour = Kind[p * 5 + r];
            Fill[p * 5 + r] = 0;
            if (col < 0) { for (int k = 0; k <= r; k++) Drop(p, colour + 1); return; }
            Score[p] += Joins(Wall[p], r, col);
            Wall[p] |= Bit(r, col);
            Paint[p * 25 + r * 5 + col] = colour + 1;
            Box[colour] += r;
        }

        /// <summary>The first full row of a player, from the top, or -1.</summary>
        public int FullRow(int p) { for (int r = 0; r < 5; r++) if (Fill[p * 5 + r] > r) return r; return -1; }

        /// <summary>On the open wall: moves all the tiles there is no choice about, and stops at the first player who has one, whose turn it then is.</summary>
        public bool AwaitsChoice()
        {
            for (int p = 0; p < Players; p++)
                for (int r = FullRow(p); r >= 0; r = FullRow(p))
                {
                    int colour = Kind[p * 5 + r], only = -1, places = 0;
                    for (int c = 0; c < 5; c++) if (CanTile(p, r, c, colour)) (only, places) = (c, places + 1);
                    if (places > 1) { Turn = p; return true; }
                    TileRow(p, r, only);
                }
            return false;
        }

        /// <summary>The end of a round: full rows go to the wall and score, then the floor costs points. Rows still full go where they do best.</summary>
        public void Tile()
        {
            for (int p = 0; p < Players; p++)
            {
                for (int r = 0; r < 5; r++) if (Fill[p * 5 + r] > r) TileRow(p, r, BestColumn(p, Wall[p], r, Kind[p * 5 + r]));
                Score[p] = Math.Max(0, Score[p] - FloorCost[Floor[p]]);
                for (int k = 0; k < Floor[p]; k++) if (FloorTiles[p * FloorSpaces + k] is var t && t != FirstTile) Box[t - 1]++;
                Floor[p] = 0;
            }
        }

        public static int FullRows(int wall) => Enumerable.Range(0, 5).Count(r => (wall >> (r * 5) & 31) == 31);
        public static int Column(int wall, int c) => BitOperations.PopCount((uint)(wall & 0x108421 << c));
        /// <summary>How many tiles of a colour a player's wall has.</summary>
        public int Colour(int p, int colour) { int n = 0; for (int k = p * 25; k < p * 25 + 25; k++) if (Paint[k] == colour + 1) n++; return n; }
        public int Bonus(int p)
        {
            int wall = Wall[p], b = 2 * FullRows(wall);
            for (int c = 0; c < 5; c++) b += (Column(wall, c) == 5 ? 7 : 0) + (Colour(p, c) == 5 ? 10 : 0);
            return b;
        }
        public bool GameEnds { get { foreach (int w in Wall) if (FullRows(w) > 0) return true; return false; } }

        /// <summary>For the computer: how good a player's position is once a round is over.</summary>
        public double Worth(int p, bool over)
        {
            int w = Wall[p];
            if (over) return Score[p] + Bonus(p);
            double v = Score[p];
            for (int c = 0; c < 5; c++) { int a = Column(w, c), b = Colour(p, c); v += a * a * 0.22 + b * b * 0.2; }
            for (int r = 0; r < 5; r++) if (Fill[p * 5 + r] is var f and > 0) v += 1.6 * f / (r + 1) * (0.6 + 0.25 * r) + (BestColumn(p, w, r, Kind[p * 5 + r]) is >= 0 and var at ? 0.4 * Joins(w, r, at) : -3) * f / (r + 1);
            return v;
        }

        /// <summary>A quick guess at what taking these is worth to the player to move.</summary>
        public double Guess(int place, int colour, int row)
        {
            int p = Turn, n = Supply[place * Colours + colour], broken = place == 9 && Marker ? 1 : 0;
            double v = broken * 0.6;
            if (row < 5)
            {
                int have = Fill[p * 5 + row], room = row + 1 - have, laid = Math.Min(n, room);
                broken += n - laid;
                int wall = Wall[p];
                for (int r = 0; r < row; r++) if (Fill[p * 5 + r] > r && BestColumn(p, wall, r, Kind[p * 5 + r]) is >= 0 and var up) wall |= Bit(r, up);
                int col = BestColumn(p, wall, row, colour);
                double gain = col < 0 ? -2 - row : Joins(wall, row, col) + 0.35 * Column(wall, col) + 0.4 * Colour(p, colour) + 0.35 * row;
                v += laid == room ? gain + 0.6 : gain * 0.55 * (have + laid) / (row + 1) - 0.25 * (room - laid);
            }
            else broken += n;
            return v - (FloorCost[Math.Min(7, Floor[p] + broken)] - FloorCost[Floor[p]]) - (row == 5 ? 0.5 : 0);
        }

        public List<(int Place, int Colour, int Row)> Moves()
        {
            var list = new List<(int, int, int)>();
            for (int place = 0; place < 10; place++)
                for (int c = 0; c < Colours; c++)
                {
                    if (Supply[place * Colours + c] == 0) continue;
                    for (int r = 0; r < 5; r++) if (CanFill(Turn, r, c)) list.Add((place, c, r));
                    list.Add((place, c, 5));
                }
            return list;
        }
    }

    private Table Read(Board board)
    {
        int n = PlayersIn(board);
        var t = new Table(n, IsOpen(board)) { Turn = (int)ToAct(board) - 1, Marker = board.GetCount(Centre) == FirstTile };
        for (int tray = 0; tray < Trays(n); tray++) for (int k = 0; k < 4; k++) if (board.GetCount(TrayCell(tray, k)) is var c and > 0) t.Supply[tray * Colours + c - 1]++;
        for (int k = 0; k < Size; k++) if (board.GetCount(Centre + k) is var c and > 0 and < FirstTile) t.Supply[9 * Colours + c - 1]++;
        for (int i = 0; i < n; i++)
        {
            var p = (Player)(i + 1);
            for (int r = 0; r < 5; r++)
            {
                for (int k = 0; k <= r; k++) if (board.GetCount(RowCell(p, r, k)) is var c and > 0) { t.Kind[i * 5 + r] = c - 1; t.Fill[i * 5 + r]++; }
                for (int c = 0; c < 5; c++) if (board.GetCount(WallCell(p, r, c)) is var w and > 0) { t.Wall[i] |= Table.Bit(r, c); t.Paint[i * 25 + r * 5 + c] = w; }
            }
            for (int k = 0; k < FloorSpaces; k++)
                if (board.GetCount(FloorCell(p, k)) is var f and > 0) { t.FloorTiles[i * FloorSpaces + t.Floor[i]++] = f; if (f == FirstTile) t.Starter = i; }
            t.Score[i] = board.GetCount(PointsCell(p));
        }
        for (int c = 0; c < Colours; c++) t.Box[c] = board.GetCount(BoxCells + c);
        return t;
    }

    private static void Lay(Board board, int cell, Player owner, int tile)
    {
        if (tile == 0) { if (board.GetCount(cell) > 0) board.UndoMove(cell); }
        else if (board.GetCount(cell) != tile || board[cell] != owner) Set(board, cell, owner, PieceType.Mark, tile);
    }

    private static void Write(Board board, Table t)
    {
        for (int tray = 0; tray < Trays(t.Players); tray++)
        {
            if (Enumerable.Range(0, Colours).All(c => t.Supply[tray * Colours + c] == 0)) for (int k = 0; k < 4; k++) Lay(board, TrayCell(tray, k), Player.None, 0);
        }
        int at = 0;
        if (t.Marker) Lay(board, Centre + at++, Player.None, FirstTile);
        for (int c = 0; c < Colours; c++) for (int k = 0; k < t.Supply[9 * Colours + c]; k++) Lay(board, Centre + at++, Player.None, c + 1);
        for (; at < Size; at++) Lay(board, Centre + at, Player.None, 0);
        for (int i = 0; i < t.Players; i++)
        {
            var p = (Player)(i + 1);
            for (int r = 0; r < 5; r++)
            {
                for (int k = 0; k <= r; k++) Lay(board, RowCell(p, r, k), p, k < t.Fill[i * 5 + r] ? t.Kind[i * 5 + r] + 1 : 0);
                for (int c = 0; c < 5; c++) Lay(board, WallCell(p, r, c), p, t.Paint[i * 25 + r * 5 + c]);
            }
            for (int k = 0; k < FloorSpaces; k++) Lay(board, FloorCell(p, k), p, k < t.Floor[i] ? t.FloorTiles[i * FloorSpaces + k] : 0);
            Set(board, PointsCell(p), p, PieceType.King, t.Score[i]);
        }
        for (int c = 0; c < Colours; c++) board.SetCount(BoxCells + c, t.Box[c]);
    }

    // ── The deal and the moves ──────────────────────────────────────

    protected override void LayOut(Board board)
    {
        foreach (var p in Everyone(board))
        {
            Set(board, PointsCell(p), p, PieceType.King, 0);
            // A place on the open wall belongs to its player from the start: that is how the labels know it has no colour.
            if (IsOpen(board)) for (int r = 0; r < 5; r++) for (int c = 0; c < 5; c++) board.MakeMove(WallCell(p, r, c), p, PieceType.None);
        }
    }

    protected override void Deal(Board board, Random rng)
    {
        int[] order = Shuffled(100, rng);
        for (int k = 0; k < 100; k++) board.SetCount(BagCells + k, order[k] / 20 + 1);
        board.SetCount(BagSizeCell, 100);
        board.SetCount(SeedCell, 1 + rng.Next(1_000_000));
        SetTurn(board, (Player)(1 + rng.Next(PlayersIn(board))));
        NewRound(board);
    }

    private void NewRound(Board board)
    {
        board.SetCount(RoundCell, board.GetCount(RoundCell) + 1);
        for (int tray = 0; tray < Trays(PlayersIn(board)); tray++)
        {
            var tiles = Enumerable.Range(0, 4).Select(_ => Draw(board)).Where(t => t > 0).Order().ToList();
            for (int k = 0; k < tiles.Count; k++) Lay(board, TrayCell(tray, k), Player.None, tiles[k]);
        }
        Lay(board, Centre, Player.None, FirstTile);
    }

    /// <summary>The next tile from the bag. When it is empty the tiles in the box are shuffled into it.</summary>
    private static int Draw(Board board)
    {
        int drawn = board.GetCount(DrawnCell);
        if (drawn >= board.GetCount(BagSizeCell))
        {
            var tiles = Enumerable.Range(0, Colours).SelectMany(c => Enumerable.Repeat(c + 1, board.GetCount(BoxCells + c))).ToList();
            if (tiles.Count == 0) return 0;
            int[] order = Shuffled(tiles.Count, new Random(board.GetCount(SeedCell) + board.GetCount(RoundCell)));
            for (int k = 0; k < tiles.Count; k++) board.SetCount(BagCells + k, tiles[order[k]]);
            for (int c = 0; c < Colours; c++) board.SetCount(BoxCells + c, 0);
            board.SetCount(BagSizeCell, tiles.Count);
            drawn = 0;
        }
        board.SetCount(DrawnCell, drawn + 1);
        return board.GetCount(BagCells + drawn);
    }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        var t = Read(board);
        if (Tiling(board))
        {
            int row = t.FullRow(t.Turn);
            for (int c = 0; c < 5; c++) if (t.CanTile(t.Turn, row, c, t.Kind[t.Turn * 5 + row])) into.Add((-1, WallCell(player, row, c)));
            return;
        }
        var targets = new List<int>[Colours];
        for (int c = 0; c < Colours; c++)
        {
            targets[c] = [];
            for (int r = 0; r < 5; r++) if (t.CanFill(t.Turn, r, c)) for (int k = t.Fill[t.Turn * 5 + r]; k <= r; k++) targets[c].Add(RowCell(player, r, k));
            targets[c].Add(FloorCell(player, Math.Min(t.Floor[t.Turn], FloorSpaces - 1)));
        }
        for (int cell = TrayRow * Size; cell < Centre + Size; cell++)
            if (IsSupply(cell) && board.GetCount(cell) is var tile and > 0 and < FirstTile) foreach (int to in targets[tile - 1]) into.Add((cell, to));
    }

    protected override void Play(Board board, int from, int to, Player player)
    {
        var t = Read(board);
        var part = PartOf(to);
        if (Tiling(board)) t.TileRow(t.Turn, part.Row, part.Col);
        else t.Take(TrayOf(from), board.GetCount(from) - 1, part.Part == 'f' ? 5 : part.Row);
        bool tiling = t.Open && t.Empty && t.AwaitsChoice();
        board.SetCount(TilingCell, tiling ? 1 : 0);
        if (!t.Empty || tiling) { Write(board, t); SetTurn(board, (Player)(t.Turn + 1)); return; }
        t.Tile();
        bool over = t.GameEnds;
        if (over) for (int p = 0; p < t.Players; p++) t.Score[p] += t.Bonus(p);
        Write(board, t);
        SetTurn(board, (Player)(Math.Max(0, t.Starter) + 1));
        if (over) { Finish(board); return; }
        NewRound(board);
        if (Read(board).Empty) Finish(board); // every tile is on a wall or in a row: nothing left to take
    }

    public override int ScoreOf(Board board, Player player) => IsValidBoard(board) ? board.GetCount(PointsCell(player)) : 0;
    /// <summary>Equal points: whoever has finished more rows of the wall.</summary>
    protected override int TieBreak(Board board, Player player) => Enumerable.Range(0, 5).Count(r => Enumerable.Range(0, 5).All(c => board.GetCount(WallCell(player, r, c)) > 0));

    // ── The computer ────────────────────────────────────────────────

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        var t = Read(board);
        if (Tiling(board))
        {
            int row = t.FullRow(t.Turn), colour = t.Kind[t.Turn * 5 + row];
            int[] places = [.. Enumerable.Range(0, 5).Where(c => t.CanTile(t.Turn, row, c, colour))];
            return Encode(-1, WallCell(player, row, difficulty == Difficulty.Easy ? places[Random.Next(places.Length)] : t.BestColumn(t.Turn, t.Wall[t.Turn], row, colour)));
        }
        var ranked = t.Moves().Select(m => (Move: m, Value: t.Guess(m.Place, m.Colour, m.Row) + Random.NextDouble() * 0.05)).OrderByDescending(m => m.Value).ToList();
        var pick = difficulty switch
        {
            Difficulty.Easy => ranked[Random.Next(Math.Min(ranked.Count, 6))].Move,
            Difficulty.Medium => ranked[0].Move,
            _ => PlayedOut(t, [.. ranked.Take(14).Select(m => m.Move)])
        };
        int from = Enumerable.Range(TrayRow * Size, 3 * Size).First(c => IsSupply(c) && TrayOf(c) == pick.Place && board.GetCount(c) == pick.Colour + 1);
        int to = pick.Row == 5 ? FloorCell(player, Math.Min(t.Floor[t.Turn], FloorSpaces - 1)) : RowCell(player, pick.Row, t.Fill[t.Turn * 5 + pick.Row]);
        return Encode(from, to);
    }

    /// <summary>
    /// Hard: tries each likely move by playing the rest of the round many times, everyone taking what looks good
    /// with a little chance in it, and compares where that leaves this player with the best of the others.
    /// </summary>
    private (int Place, int Colour, int Row) PlayedOut(Table start, List<(int Place, int Colour, int Row)> moves)
    {
        if (moves.Count == 1) return moves[0];
        int me = start.Turn;
        var sums = new double[moves.Count];
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int round = 0; round < 80 && (round < 2 || clock.ElapsedMilliseconds < 600); round++)
        {
            for (int i = 0; i < moves.Count; i++)
            {
                var t = start.Copy();
                t.Take(moves[i].Place, moves[i].Colour, moves[i].Row);
                while (!t.Empty)
                {
                    var (best, top) = ((0, 0, 0), double.MinValue);
                    foreach (var m in t.Moves())
                    {
                        double v = t.Guess(m.Place, m.Colour, m.Row) + Random.NextDouble() * 1.2;
                        if (v > top) (best, top) = (m, v);
                    }
                    t.Take(best.Item1, best.Item2, best.Item3);
                }
                t.Tile();
                bool over = t.GameEnds;
                double other = double.MinValue;
                for (int p = 0; p < t.Players; p++) if (p != me) other = Math.Max(other, t.Worth(p, over));
                sums[i] += t.Worth(me, over) - other + (t.Starter == me && !over ? 1 : 0);
            }
            // Halfway through, drop those that are clearly behind.
            if (round == 12 && moves.Count > 5)
            {
                var keep = Enumerable.Range(0, moves.Count).OrderByDescending(i => sums[i]).Take(5).ToList();
                (moves, sums) = ([.. keep.Select(i => moves[i])], [.. keep.Select(i => sums[i])]);
            }
        }
        return moves[Array.IndexOf(sums, sums.Max())];
    }

    // ── Words ───────────────────────────────────────────────────────

    protected override string? Hint(Board board, Player player, Func<Player, string> name) => Tiling(board)
        ? Read(board) is var t && t.FullRow(t.Turn) is var row ? $"Row {row + 1} is full. Choose where on your wall its {ColourNames[t.Kind[t.Turn * 5 + row]]} tile goes." : null :
        "Take a colour: click one of its tiles, then the row it goes in. What doesn't fit falls on the floor and costs points.";

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom && from < DealFrom + Seeds) return "Trays filled";
        if (from == -1 && PartOf(to) is { Part: 'w' } spot)
            return $"tile from row {spot.Row + 1} to column {spot.Col + 1}{(StageOf(after) == Stage.Over ? "; last round scored" : after.GetCount(RoundCell) != before.GetCount(RoundCell) ? "; round scored" : "")}";
        if (!IsSupply(from)) return null;
        int tile = before.GetCount(from), place = TrayOf(from);
        int n = Enumerable.Range(TrayRow * Size, 3 * Size).Count(c => IsSupply(c) && TrayOf(c) == place && before.GetCount(c) == tile);
        var part = PartOf(to);
        string s = $"{n} {ColourNames[tile - 1]} {(part.Part == 'f' ? "to the floor" : $"to row {part.Row + 1}")}";
        return StageOf(after) == Stage.Over ? s + "; last round scored" : after.GetCount(RoundCell) != before.GetCount(RoundCell) ? s + "; round scored" : s;
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => Size;
    public override int Rows(int size) => 21;
    public override bool HidesInformation => true;
    public override bool IsSecret(int cell) => cell >= BagCells && cell < BagCells + 100 || cell == SeedCell;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("◆", true);

    private static string TileName(int tile) => tile == FirstTile ? "first-player marker" : $"{ColourNames[tile - 1]} tile";

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        var part = PartOf(cell);
        if (part.Part == 'p') return owner == Player.None ? "" : Counted.Of(count, "point");
        if (part.Part != ' ')
        {
            string where = part.Part switch { 'r' => $"row {part.Row + 1}", 'w' => $"wall, line {part.Row + 1}, column {part.Col + 1}", _ => $"floor, place {part.Col + 1}" };
            return count > 0 ? $"{TileName(count)}, {where}" : part.Part == 'w' && owner == Player.None ? $"{where}, for {ColourNames[WallColour(part.Row, part.Col)]}" : $"{where}, empty";
        }
        return IsSupply(cell) && count > 0 ? $"{TileName(count)}, {(TrayOf(cell) == 9 ? "in the middle" : $"tray {TrayOf(cell) + 1}")}" : "";
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        var part = PartOf(cell);
        if (part.Part == 'p') return owner == Player.None ? ("", "look-off") : ($"{count}", LookOf(owner));
        if (count > 0 && (part.Part != ' ' || IsSupply(cell))) return (count == FirstTile ? "1st" : $"{"BYRGW"[count - 1]}", "look-tile");
        return part.Part == 'w' && owner == Player.None ? ($"{"byrgw"[WallColour(part.Row, part.Col)]}", "") : part.Part != ' ' ? ("", "") : ("", "look-off");
    }
}
