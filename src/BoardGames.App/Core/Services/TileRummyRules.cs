using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Tile Rummy for 2 to 4, in the manner of Rummikub. Make runs and groups from your rack, and once your first
/// thirty points are down, rearrange everything on the table as you like, so long as it is all in sets again when
/// you finish. The first with an empty rack wins.
/// <para>
/// 30×30 grid. Rows 0 to 8, columns 0 to 25: the table, where tiles side by side make a set. From row 9: the
/// racks, 45 cells a player. Row 15: a plate for each player with the number of tiles they hold. Rows 16 to 19:
/// the pool (secret), then the bookkeeping. Rows 20 to 28 keep the table as it was when the turn began, so that
/// it can be put back. A tile is its number in <see cref="TileRummySolver"/>.
/// </para>
/// </summary>
public sealed class TileRummyRules(Random random) : TableGame(random)
{
    public TileRummyRules() : this(new Random()) { }

    public const int Size = 30, TableRows = 9, TableCols = 26, RackSize = 45, Racks = 9 * Size, Plates = 15 * Size, Pool = 16 * Size, Tiles = 106,
        DrawnCell = Pool + 110, PassCell = DrawnCell + 1, SortCells = DrawnCell + 2, MeldCells = DrawnCell + 6, Before = 20 * Size;
    public const int HandTiles = 14, FirstMeld = 30, JokerCost = 30;
    public const int DoneFrom = 200_000, BackFrom = 200_001, DrawFrom = 200_002, SortFrom = 200_003, SolveFrom = 200_010;

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] ColourNames = ["black", "red", "blue", "orange"];

    public override GameType Type => GameType.TileRummy;
    protected override int GridSize => Size;
    protected override string DealLabel => "Take the tiles";

    // ── Reading the table ───────────────────────────────────────────

    public static bool OnTable(int cell) => cell >= 0 && cell / Size < TableRows && cell % Size < TableCols;
    public static int RackCell(Player p, int k) => Racks + ((int)p - 1) * RackSize + k;
    public static Player RackOwner(int cell) => cell >= Racks && cell < Racks + 4 * RackSize ? (Player)((cell - Racks) / RackSize + 1) : Player.None;
    public static int InPool(Board board) => Tiles - board.GetCount(DrawnCell);
    private static bool HasMelded(Board board, Player p) => board.GetCount(MeldCells + (int)p - 1) > 0;

    private static List<int> TilesAt(Board board, IEnumerable<int> cells) => [.. cells.Select(board.GetCount).Where(t => t > 0)];
    private static IEnumerable<int> TableCells() => Enumerable.Range(0, TableRows * Size).Where(OnTable);
    public static List<int> RackOf(Board board, Player p) => TilesAt(board, Enumerable.Range(0, RackSize).Select(k => RackCell(p, k)));

    /// <summary>The tiles standing side by side, as lists of cells.</summary>
    private static List<List<int>> Sets(Board board, int start = 0)
    {
        var sets = new List<List<int>>();
        for (int r = 0; r < TableRows; r++)
        {
            List<int>? now = null;
            for (int c = 0; c < TableCols; c++)
            {
                int cell = r * Size + c;
                if (board.GetCount(start + cell) == 0) { now = null; continue; }
                if (now is null) sets.Add(now = []);
                now.Add(cell);
            }
        }
        return sets;
    }

    /// <summary>The tiles this player has put down in this turn.</summary>
    private static HashSet<int> Laid(Board board)
    {
        var now = TableCells().Select(board.GetCount).Where(t => t > 0).ToHashSet();
        now.ExceptWith(TableCells().Select(c => board.GetCount(Before + c)));
        return now;
    }

    private static bool Changed(Board board) => TableCells().Any(c => board.GetCount(c) != board.GetCount(Before + c));

    /// <summary>What still stands in the way of ending the turn, or null if nothing does.</summary>
    private static string? Trouble(Board board, Player player)
    {
        var laid = Laid(board);
        if (laid.Count == 0) return "Put down at least one tile of your own.";
        int first = 0;
        foreach (var set in Sets(board))
        {
            var tiles = TilesAt(board, set);
            if (TileRummySolver.AsSet(tiles) is not { } made) return $"{string.Join(", ", tiles.Take(5).Select(NameOf))}{(tiles.Count > 5 ? "…" : "")} isn't a set yet.";
            if (tiles.All(laid.Contains)) first += made.Value;
            else if (!HasMelded(board, player) && tiles.Any(laid.Contains)) return "Your first sets must stand on their own.";
        }
        return HasMelded(board, player) || first >= FirstMeld ? null : $"Your first sets must come to {FirstMeld}. They come to {first}.";
    }

    // ── The deal and the moves ──────────────────────────────────────

    protected override void LayOut(Board board)
    {
        foreach (var p in Everyone(board)) Set(board, Plates + (int)p - 1, p, PieceType.King, 0);
    }

    protected override void Deal(Board board, Random rng)
    {
        int[] order = Shuffled(Tiles, rng);
        for (int k = 0; k < Tiles; k++) board.SetCount(Pool + k, order[k] + 1);
        foreach (var p in Everyone(board)) for (int k = 0; k < HandTiles; k++) Draw(board, p);
        SetTurn(board, (Player)(1 + rng.Next(PlayersIn(board))));
    }

    private static void Draw(Board board, Player p)
    {
        int drawn = board.GetCount(DrawnCell);
        var rack = RackOf(board, p);
        if (drawn >= Tiles || rack.Count >= RackSize) return;
        board.SetCount(DrawnCell, drawn + 1);
        SetRack(board, p, [.. rack, board.GetCount(Pool + drawn)]);
    }

    /// <summary>Stands these tiles on a rack in the order its owner likes.</summary>
    private static void SetRack(Board board, Player p, IReadOnlyCollection<int> tiles)
    {
        bool byNumber = board.GetCount(SortCells + (int)p - 1) == 1;
        var sorted = tiles.OrderBy(t => TileRummySolver.IsJoker(t) ? 1 : 0)
            .ThenBy(t => byNumber ? TileRummySolver.NumberOf(t) : TileRummySolver.ColourOf(t))
            .ThenBy(t => byNumber ? TileRummySolver.ColourOf(t) : TileRummySolver.NumberOf(t)).ToList();
        for (int k = 0; k < RackSize; k++) Lay(board, RackCell(p, k), p, k < sorted.Count ? sorted[k] : 0);
        board.SetCount(Plates + (int)p - 1, sorted.Count);
    }

    private static void Lay(Board board, int cell, Player owner, int tile)
    {
        if (board.GetCount(cell) == tile) return;
        if (tile == 0) board.UndoMove(cell); else Set(board, cell, owner, PieceType.Mark, tile);
    }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        var free = TableCells().Where(c => board.GetCount(c) == 0).ToList();
        foreach (int k in Enumerable.Range(0, RackSize))
            if (board.GetCount(RackCell(player, k)) > 0) foreach (int to in free) into.Add((RackCell(player, k), to));
        var laid = Laid(board);
        bool melded = HasMelded(board, player);
        int home = Enumerable.Range(0, RackSize).Select(k => RackCell(player, k)).FirstOrDefault(c => board.GetCount(c) == 0, -1);
        foreach (int c in TableCells())
        {
            if (board.GetCount(c) is not (var tile and > 0)) continue;
            bool own = laid.Contains(tile);
            if (own && home >= 0) into.Add((c, home));
            if (own || melded) foreach (int to in free) into.Add((c, to));
        }
    }

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        if (Changed(board))
        {
            if (Trouble(board, player) is null) yield return new GameAction("End turn", DoneFrom, 0, Primary: true);
            yield return new GameAction("Put it all back", BackFrom, 0);
        }
        else yield return new GameAction(InPool(board) > 0 ? "Draw a tile" : "Pass", DrawFrom, 0);
        yield return new GameAction(board.GetCount(SortCells + (int)player - 1) == 1 ? "Sort by colour" : "Sort by number", SortFrom, 0);
    }

    /// <summary>The computer's whole turn in one move: <see cref="SolveFrom"/> + how far it looks (see <see cref="Found"/>).</summary>
    protected override bool AllowsHidden(Board board, Player player, int from, int to) =>
        to == 0 && from >= SolveFrom && from < SolveFrom + 3 && !Changed(board) && Found(board, player, from - SolveFrom) is not null;

    protected override void Play(Board board, int from, int to, Player player)
    {
        switch (from)
        {
            case SortFrom:
                board.SetCount(SortCells + (int)player - 1, 1 - board.GetCount(SortCells + (int)player - 1));
                SetRack(board, player, RackOf(board, player));
                return;
            case BackFrom:
                var mine = RackOf(board, player);
                mine.AddRange(Laid(board));
                foreach (int c in TableCells()) Lay(board, c, Player.None, board.GetCount(Before + c));
                SetRack(board, player, mine);
                return;
            case DrawFrom:
                if (InPool(board) > 0) { Draw(board, player); board.SetCount(PassCell, 0); }
                else board.SetCount(PassCell, board.GetCount(PassCell) + 1);
                if (board.GetCount(PassCell) >= PlayersIn(board)) { Finish(board); return; }
                break;
            case DoneFrom:
                // Each set is put in order where it stands.
                foreach (var set in Sets(board))
                {
                    var tiles = TileRummySolver.AsSet(TilesAt(board, set))!.Value.Tiles;
                    for (int k = 0; k < set.Count; k++) Lay(board, set[k], Player.None, tiles[k]);
                }
                Close(board, player);
                break;
            case >= SolveFrom:
                var found = Found(board, player, from - SolveFrom)!;
                var used = found.SelectMany(s => s).ToHashSet();
                SetRack(board, player, RackOf(board, player).Where(t => !used.Contains(t)).ToList());
                Arrange(board, found);
                Close(board, player);
                break;
            default:
                int tile = board.GetCount(from);
                board.UndoMove(from);
                if (OnTable(to)) Set(board, to, Player.None, PieceType.Mark, tile);
                if (RackOwner(from) == player) SetRack(board, player, RackOf(board, player));
                else if (!OnTable(to)) SetRack(board, player, [.. RackOf(board, player), tile]);
                return;
        }
        if (StageOf(board) != Stage.Over) SetTurn(board, After(board, player));
    }

    private static void Close(Board board, Player player)
    {
        board.SetCount(PassCell, 0);
        board.SetCount(MeldCells + (int)player - 1, 1);
        foreach (int c in TableCells()) board.SetCount(Before + c, board.GetCount(c));
        if (RackOf(board, player).Count == 0) Finish(board);
    }

    /// <summary>Lays these sets on the table: those already there stay where they are, the others go where there is room.</summary>
    private static void Arrange(Board board, List<List<int>> sets)
    {
        var ordered = sets.Select(s => TileRummySolver.AsSet(s)!.Value.Tiles).ToList();
        var there = Sets(board).ToDictionary(s => string.Join(',', TilesAt(board, s)), s => s[0]);
        var plan = ordered.Select(s => (Tiles: s, Cell: there.GetValueOrDefault(string.Join(',', s), -1))).ToList();
        if (!Fit(plan)) { plan = [.. ordered.OrderByDescending(s => s.Count).Select(s => (s, -1))]; Fit(plan); }
        var table = new int[TableRows * Size];
        foreach (var (tiles, cell) in plan) for (int k = 0; k < tiles.Count; k++) table[cell + k] = tiles[k];
        foreach (int c in TableCells()) Lay(board, c, Player.None, table[c]);
    }

    private static bool Fit(List<(List<int> Tiles, int Cell)> plan)
    {
        var taken = new bool[TableRows, TableCols + 1];
        void Take(int cell, int n) { for (int c = Math.Max(0, cell % Size - 1); c <= Math.Min(TableCols, cell % Size + n); c++) taken[cell / Size, c] = true; }
        foreach (var (tiles, cell) in plan) if (cell >= 0) Take(cell, tiles.Count);
        for (int i = 0; i < plan.Count; i++)
        {
            if (plan[i].Cell >= 0) continue;
            int n = plan[i].Tiles.Count, at = -1;
            for (int r = 0; r < TableRows && at < 0; r++)
                for (int c = 0; c + n <= TableCols && at < 0; c++)
                    if (Enumerable.Range(c, n).All(x => !taken[r, x])) at = r * Size + c;
            if (at < 0) return false;
            plan[i] = (plan[i].Tiles, at);
            Take(at, n);
        }
        return true;
    }

    // ── The end ─────────────────────────────────────────────────────

    /// <summary>Points against a player for the tiles left on the rack, as less than nothing.</summary>
    public override int ScoreOf(Board board, Player player) => !IsValidBoard(board) || StageOf(board) != Stage.Over ? 0
        : -RackOf(board, player).Sum(t => TileRummySolver.IsJoker(t) ? JokerCost : TileRummySolver.NumberOf(t));

    public override int HeuristicEvaluate(Board board, Player maximizer) => !IsValidBoard(board) ? 0
        : Everyone(board).Where(p => p != maximizer).Min(p => RackOf(board, p).Count) - RackOf(board, maximizer).Count;

    public override string? DescribeResult(Board board, Func<Player, string> name) => !IsValidBoard(board) || StageOf(board) != Stage.Over ? null
        : "Left on the racks: " + string.Join(", ", Everyone(board).Select(p => $"{name(p)} {-ScoreOf(board, p)}")) + ".";

    // ── The computer ────────────────────────────────────────────────

    /// <summary>
    /// The table as the computer would leave it, or null if it can't put anything down. 0: only whole sets from the
    /// rack. 1: those, and tiles added to the sets already there. 2: anything the table can be turned into.
    /// </summary>
    private static List<List<int>>? Found(Board board, Player player, int depth)
    {
        var rack = RackOf(board, player);
        var table = Sets(board).Select(s => TilesAt(board, s)).ToList();
        if (!HasMelded(board, player))
        {
            var first = TileRummySolver.Solve([], rack, byValue: true)!;
            if (first.Sum(s => TileRummySolver.AsSet(s)!.Value.Value) < FirstMeld) return null;
            return [.. table, .. first];
        }
        if (depth >= 2) return TileRummySolver.Solve([.. table.SelectMany(s => s)], rack) is { } all && all.Sum(s => s.Count) > table.Sum(s => s.Count) ? all : null;
        var own = TileRummySolver.Solve([], rack)!;
        var left = rack.Except(own.SelectMany(s => s)).ToList();
        table.AddRange(own);
        bool any = own.Count > 0;
        if (depth == 1)
            for (bool more = true; more;)
            {
                more = false;
                foreach (int t in left)
                {
                    int at = table.FindIndex(s => TileRummySolver.AsSet([.. s, t]) is not null);
                    if (at < 0 || TileRummySolver.IsJoker(t) && left.Count > 1) continue;
                    table[at] = [.. table[at], t];
                    left.Remove(t);
                    any = more = true;
                    break;
                }
            }
        return any ? table : null;
    }

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        // A turn begun by someone else, say after a change of players, is put back first.
        if (Changed(board)) return Encode(BackFrom, 0);
        int depth = difficulty switch { Difficulty.Easy => 0, Difficulty.Medium => 1, _ => 2 };
        return Found(board, player, depth) is not null ? Encode(SolveFrom + depth, 0) : Encode(DrawFrom, 0);
    }

    // ── Words ───────────────────────────────────────────────────────

    public static string NameOf(int tile) => TileRummySolver.IsJoker(tile) ? "joker" : $"{ColourNames[TileRummySolver.ColourOf(tile)]} {TileRummySolver.NumberOf(tile)}";
    

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        if (Changed(board)) return Trouble(board, player) ?? "Everything is in sets. End your turn, or go on.";
        string pool = $"{InPool(board)} left to draw.";
        return HasMelded(board, player) ? $"Add to the table or rearrange it, or draw a tile. {pool}" : $"Your first sets must come to {FirstMeld} points, all from your own rack. {pool}";
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom && from < DealFrom + Seeds) return "Racks filled";
        int Laid(Board b) => b.GetCount(Plates + (int)mover - 1);
        switch (from)
        {
            case DrawFrom: return InPool(before) > 0 ? "Drew a tile" : "Pass";
            case BackFrom: return "Put it back";
            case SortFrom: return "Sorted the rack";
            case DoneFrom: return "Ended the turn" + (Laid(after) == 0 ? ": out!" : "");
            case >= SolveFrom and < SolveFrom + 3: int n = Laid(before) - Laid(after); return $"Laid {n} tile{(n == 1 ? "" : "s")}{(Laid(after) == 0 ? ": out!" : "")}";
            default: return before.GetCount(from) is var t and > 0 and <= Tiles ? char.ToUpperInvariant(NameOf(t)[0]) + NameOf(t)[1..] : null;
        }
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => Size;
    public override int Rows(int size) => 16;
    public override bool HidesInformation => true;
    public override bool MarksEveryChoice => false;
    public override bool IsPrivate(int cell, PieceType piece) => RackOwner(cell) != Player.None;
    public override bool IsSecret(int cell) => cell >= Pool && cell < Pool + Tiles;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("▮", true);

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (OnTable(cell)) return count > 0 ? $"{NameOf(count)}, row {cell / Size + 1}, place {cell % Size + 1}" : $"Row {cell / Size + 1}, place {cell % Size + 1}, empty";
        if (RackOwner(cell) != Player.None) return !visible ? "A tile on another rack" : count > 0 ? $"On your rack: {NameOf(count)}" : "";
        return cell >= Plates && cell < Plates + 4 && owner != Player.None ? $"{count} tiles left" : "";
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (cell >= Plates) return owner == Player.None || cell >= Plates + 4 ? ("", "look-off") : ($"{count}", LookOf(owner));
        if (count == 0) return ("", OnTable(cell) ? "" : "look-off");
        if (!visible) return ("?", LookOf(owner));
        return (TileRummySolver.IsJoker(count) ? "★" : $"{"krbo"[TileRummySolver.ColourOf(count)]}{TileRummySolver.NumberOf(count)}", OnTable(cell) ? "look-tile" : LookOf(owner));
    }
}
