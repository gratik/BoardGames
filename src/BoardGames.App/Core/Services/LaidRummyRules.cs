using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// The shared part of the tile rummies whose sets are laid out on the table as the deal goes on: Okey 101 and Remi
/// etalat. Draw a tile or take a discard, lay down what you like, and discard one. The first sets must be worth
/// enough; after that a player may add to anyone's. Whoever lays down all but the last tile, and discards that, is out.
/// <para>
/// Tiles are numbered as in <see cref="TileRummySolver"/>, with 105 and 106 always the wild ones. In Okey the
/// wild tiles are the two okeys, so an okey is stored as 105 or 106 and the blank tile that stands for its number as that number.
/// </para>
/// <para>
/// 32×32 grid. Rows 0 to 7, columns 0 to 25: the table, a set side by side in its proper order. From row 9: the
/// racks, 45 cells a player. Row 15: a plate a player (tiles left) and the tile turned up. Rows 16 to 19: the wall
/// (secret). Rows 20 to 22: the discards, in order; those just taken stay as a miss until the turn is over. Rows 23
/// to 30: the table as it was when the turn began. Row 31: the bookkeeping.
/// </para>
/// </summary>
public abstract class LaidRummyRules(Random random) : TableGame(random), IPartnerships
{
    public const int Size = 32, TableRows = 8, TableCols = 26, RackSize = 45, Racks = 9 * Size, Plates = 15 * Size, TurnedCell = Plates + 6, Wall = 16 * Size, Tiles = 106,
        Discards = 20 * Size, MostDiscards = 3 * Size, Before = 23 * Size, Books = 31 * Size,
        DrawnCell = Books, StageCell = Books + 1, TookCell = Books + 2, ThrownCell = Books + 3, PickCells = Books + 4, DealerCell = Books + 6, PauseCell = Books + 7,
        DealCell = Books + 8, OutCell = Books + 9, VoidCell = Books + 10, JokerCell = Books + 11, OpenCells = Books + 12, ExtraCells = Books + 16, TotalCells = Books + 20, SortCells = Books + 24, MixedCell = Books + 28, AtuCell = Books + 29;
    protected const int Zero = 100_000;
    public const int DrawFrom = 200_000, UndoTakeFrom = 200_001, LayFrom = 200_002, BackFrom = 200_003, SortFrom = 200_004, ThrowFrom = 200_005, HelpFrom = 200_006, GoOutFrom = 200_007, ComputerThrow = 200_100, NextFrom = 10_000, NextSeeds = 80_000;
    /// <summary>The two halves of a turn, and how a player has opened.</summary>
    public const int DrawStage = 1, PlayStage = 2, WithSets = 1, WithPairs = 2;
    private const int MostVoid = 5, MostMixed = 2;

    public static readonly int[] PlayerCounts = [2, 3, 4];

    protected override int GridSize => Size;
    protected override string DealLabel => "Build the wall and deal";

    // ── What a game provides ────────────────────────────────────────

    /// <summary>What the first sets must be worth.</summary>
    protected abstract int Need(Board board);
    /// <summary>Whether laying this tile earns something of its own.</summary>
    protected virtual bool EarnsBonus(Board board, int tile) => false;
    /// <summary>A player is about to take the tile turned up and go out.</summary>
    protected virtual void TakeTurned(Board board, Player player) { }
    /// <summary>Whether a 1 may also follow the 13.</summary>
    protected abstract bool HighOne { get; }
    /// <summary>Whether the first sets must have a run among them.</summary>
    protected abstract bool NeedsRun { get; }
    /// <summary>Whether a player may open with five pairs instead, and lay only pairs from then on.</summary>
    protected abstract bool Pairs { get; }
    /// <summary>Whether a wild tile may be taken from the table for the tile it stands for.</summary>
    protected abstract bool FreesJokers { get; }
    /// <summary>Whether any discard may be taken, with all those after it, rather than the last one only.</summary>
    protected abstract bool DeepDiscards { get; }
    /// <summary>Whether only players who have opened may take discards.</summary>
    protected abstract bool TakesOnlyOpen { get; }
    /// <summary>What one tile of a set is worth when the first sets are counted.</summary>
    protected abstract int Worth(int number, bool inRun);
    /// <summary>Whether these make too free with the wild tiles.</summary>
    protected virtual bool TooWild(IReadOnlyCollection<int> set) => false;
    protected abstract string NameOf(Board board, int tile);
    /// <summary>What a discard costs, if anything, when it isn't the last tile.</summary>
    protected virtual int Penalty(Board board, int tile) => 0;
    /// <summary>Called when a turn's tiles are down for good: <paramref name="laid"/> with the number each stands for and its set.</summary>
    protected virtual void Settle(Board board, Player player, IReadOnlyList<(int Tile, int Number, bool InRun)> laid) { }
    /// <summary>Counts a deal: <paramref name="winner"/> is out, or nobody when the wall is spent. Adds to <see cref="AddTotal"/>.</summary>
    protected abstract void Score(Board board, Player winner, int last, bool atOnce);
    /// <summary>Whether a deal that nobody finished is dealt again and not counted.</summary>
    protected virtual bool VoidUnfinished => false;
    /// <summary>Whether the discards are mixed into a new wall when the old one is spent, and the tile turned up may be taken to go out.</summary>
    protected virtual bool MixesAgain => false;
    protected abstract bool IsLastDeal(Board board);
    /// <summary>Whether the two who sit across from each other share their points.</summary>
    protected virtual bool InPairs(Board board) => false;
    public bool ArePartners(Board board, Player a, Player b) => a != b && InPairs(board) && ((int)a - (int)b) % 2 == 0;

    // ── Reading the table ───────────────────────────────────────────

    public static bool OnTable(int cell) => cell >= 0 && cell / Size < TableRows && cell % Size < TableCols;
    public static int RackCell(Player p, int k) => Racks + ((int)p - 1) * RackSize + k;
    public static Player RackOwner(int cell) => cell >= Racks && cell < Racks + 4 * RackSize ? (Player)((cell - Racks) / RackSize + 1) : Player.None;
    public static bool IsWild(int tile) => TileRummySolver.IsJoker(tile);
    protected static int Number(int tile) => TileRummySolver.NumberOf(tile);
    protected static int Colour(int tile) => TileRummySolver.ColourOf(tile);
    public static int Opened(Board board, Player p) => board.GetCount(OpenCells + (int)p - 1);
    public static int InWall(Board board) => Tiles - 1 - board.GetCount(DrawnCell);
    protected static int Total(Board board, Player p) => board.GetCount(TotalCells + (int)p - 1) - Zero;
    protected static void AddTotal(Board board, Player p, int points) => board.SetCount(TotalCells + (int)p - 1, board.GetCount(TotalCells + (int)p - 1) + points);
    /// <summary>A game's own running count for a player in this deal: penalties, or points laid down.</summary>
    protected static int Extra(Board board, Player p) => board.GetCount(ExtraCells + (int)p - 1);
    protected static void AddExtra(Board board, Player p, int points) => board.SetCount(ExtraCells + (int)p - 1, Extra(board, p) + points);
    protected static int Deals(Board board) => board.GetCount(DealCell);
    private static bool Pausing(Board board) => board.GetCount(PauseCell) == 1;

    private static IEnumerable<int> TableCells() => Enumerable.Range(0, TableRows * Size).Where(OnTable);
    public static List<int> RackOf(Board board, Player p) => [.. Enumerable.Range(0, RackSize).Select(k => board.GetCount(RackCell(p, k))).Where(t => t > 0)];

    /// <summary>The sets on the table (or, from <see cref="Before"/>, as the turn found it), each with its first cell.</summary>
    public static List<(int Cell, List<int> Tiles)> Sets(Board board, int start = 0)
    {
        var sets = new List<(int, List<int>)>();
        for (int r = 0; r < TableRows; r++)
        {
            List<int>? now = null;
            for (int c = 0; c < TableCols; c++)
            {
                int tile = board.GetCount(start + r * Size + c);
                if (tile == 0) { now = null; continue; }
                if (now is null) sets.Add((r * Size + c, now = []));
                now.Add(tile);
            }
        }
        return sets;
    }

    private static HashSet<int> Laid(Board board)
    {
        var now = TableCells().Select(board.GetCount).Where(t => t > 0).ToHashSet();
        now.ExceptWith(TableCells().Select(c => board.GetCount(Before + c)));
        return now;
    }

    private static bool Changed(Board board) => TableCells().Any(c => board.GetCount(c) != board.GetCount(Before + c));

    // ── What a set is ───────────────────────────────────────────────

    private static bool IsPair(IReadOnlyCollection<int> tiles) => tiles.Count == 2;

    /// <summary>Whether two tiles are alike, or one of them is wild.</summary>
    public static bool AsPair(IReadOnlyList<int> tiles) => tiles.Count == 2 && (tiles.Any(IsWild) || (tiles[0] - 1) / 26 == (tiles[1] - 1) / 26 && Number(tiles[0]) == Number(tiles[1]));

    /// <summary>These tiles in the order of a run or a group, or null if they make neither.</summary>
    public List<int>? Order(IReadOnlyCollection<int> tiles)
    {
        if (TooWild(tiles)) return null;
        if (TileRummySolver.AsSet(tiles) is { } made) return made.Tiles;
        if (!HighOne || tiles.Count < 3) return null;
        // With the 1 after the 13: the run without it must reach the 13, with wild tiles in the gaps.
        var real = tiles.Where(t => !IsWild(t)).OrderBy(t => Number(t) == 1 ? 14 : Number(t)).ToList();
        if (real.Count == 0 || Number(real[^1]) != 1 || real.Select(Colour).Distinct().Count() > 1 || real.Select(Number).Distinct().Count() != real.Count) return null;
        int first = 15 - tiles.Count;
        if (first < 2 || real.Count > 1 && Number(real[0]) < first) return null;
        var wild = new Queue<int>(tiles.Where(IsWild));
        var run = new List<int>();
        for (int n = first, k = 0; n <= 14; n++)
            if (k < real.Count && (Number(real[k]) == 1 ? 14 : Number(real[k])) == n) run.Add(real[k++]);
            else if (wild.Count > 0) run.Add(wild.Dequeue());
            else return null;
        return run;
    }

    /// <summary>A set in its order: whether it is a run, and the number its first tile stands for (14 is a 1 after the 13).</summary>
    public static (bool Run, int First) Read(IReadOnlyList<int> set)
    {
        var real = set.Where(t => !IsWild(t)).ToList();
        int at = 0;
        while (IsWild(set[at])) at++;
        int n = Number(set[at]);
        if (set.Count <= 4 && real.All(t => Number(t) == n)) return (false, n);
        return (true, (n == 1 && at > 0 ? 14 : n) - at);
    }

    private static int NumberAt(IReadOnlyList<int> set, int k) => Read(set) is var (run, first) && run ? (first + k - 1) % 13 + 1 : first;

    public int Value(IReadOnlyList<int> set)
    {
        var (run, first) = Read(set);
        return Enumerable.Range(0, set.Count).Sum(k => Worth(run ? first + k : first, run));
    }

    /// <summary>A set with one more tile, or null if it doesn't go there. What is on the table stays as it lies.</summary>
    public List<int>? Extend(IReadOnlyList<int> set, int tile)
    {
        if (IsPair(set)) return null;
        var (run, first) = Read(set);
        List<int>? longer = null;
        if (!run) { if (set.Count < 4 && (IsWild(tile) || Number(tile) == first && set.All(t => IsWild(t) || Colour(t) != Colour(tile)))) longer = [.. set, tile]; }
        else
        {
            int last = first + set.Count - 1, colour = Colour(set.First(t => !IsWild(t)));
            bool Is(int n) => IsWild(tile) || Colour(tile) == colour && (Number(tile) == n || n == 14 && Number(tile) == 1);
            if (last < (HighOne ? 14 : 13) && Is(last + 1)) longer = [.. set, tile];
            else if (first > 1 && Is(first - 1)) longer = [tile, .. set];
        }
        return longer is null || TooWild(longer) ? null : longer;
    }

    /// <summary>A set with all of these added, in whatever order they go, or null.</summary>
    private List<int>? Extend(IReadOnlyList<int> set, IEnumerable<int> tiles)
    {
        var left = tiles.OrderBy(t => IsWild(t) ? 1 : 0).ToList();
        List<int> now = [.. set];
        while (left.Count > 0)
        {
            int at = left.FindIndex(t => Extend(now, t) is not null);
            if (at < 0) return null;
            now = Extend(now, left[at])!;
            left.RemoveAt(at);
        }
        return now;
    }

    /// <summary>Whether a tile could be added to something on the table.</summary>
    public bool FitsTable(Board board, int tile) => Sets(board).Any(s => Extend(s.Tiles, tile) is not null);

    /// <summary>Where in a set a wild tile stands for this one, or -1. In a group short of a colour that isn't settled, so it must be full.</summary>
    private int Frees(IReadOnlyList<int> set, int tile)
    {
        if (!FreesJokers || IsWild(tile) || IsPair(set)) return -1;
        var (run, first) = Read(set);
        int colour = Colour(set.First(t => !IsWild(t)));
        for (int k = 0; k < set.Count; k++)
        {
            if (!IsWild(set[k])) continue;
            if (run ? Colour(tile) == colour && Number(tile) == NumberAt(set, k) : set.Count == 4 && Number(tile) == first && set.All(t => IsWild(t) || Colour(t) != Colour(tile))) return k;
        }
        return -1;
    }

    // ── The deal ────────────────────────────────────────────────────

    protected override void LayOut(Board board)
    {
        foreach (var p in Everyone(board)) Set(board, Plates + (int)p - 1, p, PieceType.King, 0);
        for (int k = 0; k < 4; k++) board.SetCount(TotalCells + k, Zero);
    }

    protected override void Deal(Board board, Random rng)
    {
        foreach (int c in TableCells()) { Lay(board, c, Player.None, 0); board.SetCount(Before + c, 0); }
        for (int k = 0; k < MostDiscards; k++) board.UndoMove(Discards + k);
        foreach (int c in new[] { DrawnCell, TookCell, ThrownCell, PauseCell, OutCell, JokerCell, AtuCell, MixedCell }) board.SetCount(c, 0);
        for (int k = 0; k < 4; k++) { board.SetCount(OpenCells + k, 0); board.SetCount(ExtraCells + k, 0); }
        ClearPicks(board);

        int[] order = Shuffled(Tiles, rng);
        int up = Array.FindIndex(order, t => !IsWild(t + 1));
        Set(board, TurnedCell, Player.None, PieceType.Mark, order[up] + 1);
        int at = 0;
        for (int k = 0; k < Tiles; k++) if (k != up) board.SetCount(Wall + at++, Stored(order[up] + 1, order[k] + 1));

        var first = board.GetCount(DealerCell) is var d and > 0 ? After(board, (Player)d) : (Player)(1 + rng.Next(PlayersIn(board)));
        if (board.GetCount(DealerCell) == 0) board.SetCount(DealerCell, ((int)first + PlayersIn(board) - 2) % PlayersIn(board) + 1);
        foreach (var p in Everyone(board))
        {
            var rack = new List<int>();
            for (int k = 0; k < HandTiles + (p == first ? 1 : 0); k++) rack.Add(Take(board));
            SetRack(board, p, rack);
        }
        board.SetCount(DealCell, Deals(board) + 1);
        board.SetCount(StageCell, PlayStage);
        SetTurn(board, first);
    }

    protected abstract int HandTiles { get; }
    /// <summary>How a tile is stored, given the one turned up.</summary>
    protected virtual int Stored(int turned, int tile) => tile;

    private static int Take(Board board)
    {
        int n = board.GetCount(DrawnCell);
        board.SetCount(DrawnCell, n + 1);
        return board.GetCount(Wall + n);
    }

    private static void SetRack(Board board, Player p, IReadOnlyCollection<int> tiles)
    {
        bool byNumber = board.GetCount(SortCells + (int)p - 1) == 1;
        var sorted = tiles.OrderBy(t => IsWild(t) ? 1 : 0).ThenBy(t => byNumber ? Number(t) : Colour(t)).ThenBy(t => byNumber ? Colour(t) : Number(t)).ToList();
        for (int k = 0; k < RackSize; k++) Lay(board, RackCell(p, k), p, k < sorted.Count ? sorted[k] : 0);
        board.SetCount(Plates + (int)p - 1, sorted.Count);
        ClearPicks(board);
    }

    private static void Lay(Board board, int cell, Player owner, int tile)
    {
        if (board.GetCount(cell) == tile) return;
        if (tile == 0) board.UndoMove(cell); else Set(board, cell, owner, PieceType.Mark, tile);
    }

    // ── Tiles picked from the rack ──────────────────────────────────

    private const int PickHalf = 24;
    private static bool IsPicked(Board board, int k) => (board.GetCount(PickCells + k / PickHalf) >> k % PickHalf & 1) != 0;
    private static void ClearPicks(Board board) { board.SetCount(PickCells, 0); board.SetCount(PickCells + 1, 0); }
    private static List<int> Picked(Board board, Player p) => [.. Enumerable.Range(0, RackSize).Where(k => IsPicked(board, k)).Select(k => board.GetCount(RackCell(p, k))).Where(t => t > 0)];

    // ── The moves ───────────────────────────────────────────────────

    /// <summary>The discards that lie there to be taken.</summary>
    private static int Thrown(Board board) => board.GetCount(ThrownCell);
    public static int DiscardAt(Board board, int k) => board.GetCount(Discards + k);

    private bool MayTake(Board board, Player player, int k) => k >= 0 && k < Thrown(board) && (DeepDiscards || k == Thrown(board) - 1)
        && (!TakesOnlyOpen || Opened(board, player) > 0) && RackOf(board, player).Count + Thrown(board) - k <= RackSize;

    /// <summary>How the seat to move may lay: the way it opened, or for one that hasn't, the way of what it has laid this turn; 0 for either.</summary>
    private int Way(Board board, Player player)
    {
        if (Opened(board, player) is var o and > 0) return o;
        var fresh = Fresh(board);
        return fresh.Count == 0 ? 0 : IsPair(fresh[0]) ? WithPairs : WithSets;
    }

    /// <summary>The sets laid down whole this turn.</summary>
    private static List<List<int>> Fresh(Board board) { var laid = Laid(board); return [.. Sets(board).Select(s => s.Tiles).Where(s => s.All(laid.Contains))]; }

    /// <summary>What a player's first sets still lack, or null if they will do.</summary>
    private string? Short(Board board, IReadOnlyList<List<int>> sets)
    {
        if (sets.Count > 0 && IsPair(sets[0])) return sets.Count >= 5 ? null : $"You need five pairs to open, and have {sets.Count}.";
        int sum = sets.Sum(Value);
        if (sum < Need(board)) return $"Your first sets must come to {Need(board)}{(Pairs ? ", or be five pairs" : "")}. They come to {sum}.";
        return NeedsRun && !sets.Any(s => Read(s).Run) ? "One of your first sets must be a run." : null;
    }

    private bool MayAdd(Board board, Player player) => Opened(board, player) > 0 || Fresh(board) is { Count: > 0 } fresh && Short(board, fresh) is null;

    /// <summary>What still stands in the way of a discard, or null.</summary>
    private string? Trouble(Board board, Player player)
    {
        if (board.GetCount(TookCell) is var took and > 0 && RackOf(board, player).Contains(took)) return $"The {NameOf(board, took)} you took must go down this turn.";
        // A joker freed from its set must go down in a new one.
        var laid = Laid(board);
        foreach (var (_, was) in Sets(board, Before))
            foreach (int wild in was.Where(IsWild))
            {
                var now = Sets(board).Select(s => s.Tiles).FirstOrDefault(s => s.Contains(wild));
                if (now is null || !now.Any(t => t != wild && was.Contains(t)) && !now.All(t => t == wild || laid.Contains(t))) return "The joker you freed must go down in a new set with two or more tiles of yours.";
            }
        return Opened(board, player) > 0 || !Changed(board) ? null : Short(board, Fresh(board));
    }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        if (Pausing(board)) return;
        if (board.GetCount(StageCell) == DrawStage)
        {
            for (int k = 0; k < Thrown(board); k++) if (MayTake(board, player, k)) into.Add((-1, Discards + k));
            return;
        }
        for (int k = 0; k < RackSize; k++) if (board.GetCount(RackCell(player, k)) > 0) into.Add((-1, RackCell(player, k)));
        var picked = Picked(board, player);
        if (picked.Count == 0 || !MayAdd(board, player)) return;
        bool room = RackOf(board, player).Count > picked.Count;
        foreach (var (cell, set) in Sets(board))
        {
            int free = picked.Count == 1 ? Frees(set, picked[0]) : -1;
            bool adds = room && Extend(set, picked) is not null;
            for (int k = 0; k < set.Count; k++) if (adds || k == free) into.Add((-1, cell + k));
        }
    }

    /// <summary>The tiles picked, as the set they would make, or null.</summary>
    private List<int>? PickedSet(Board board, Player player)
    {
        var picked = Picked(board, player);
        if (RackOf(board, player).Count <= picked.Count) return null;
        int way = Way(board, player);
        if (Pairs && way != WithSets && AsPair(picked)) return picked;
        return way != WithPairs ? Order(picked) : null;
    }

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        if (Pausing(board)) { yield return new GameAction("Next deal", NextFrom + Random.Next(NextSeeds), 0, Primary: true); yield break; }
        if (board.GetCount(StageCell) == DrawStage)
        {
            yield return new GameAction(InWall(board) > 0 ? "Draw a tile" : CanMix(board) ? "Mix the discards into a new wall and draw" : "The wall is empty: end the deal", DrawFrom, 0, Primary: true);
            int last = Thrown(board) - 1;
            if (MayTake(board, player, last)) yield return new GameAction($"Take the {NameOf(board, DiscardAt(board, last))}", -1, Discards + last);
        }
        else
        {
            if (PickedSet(board, player) is { } set)
                yield return new GameAction(IsPair(set) ? "Lay the pair down" : $"Lay the {(Read(set).Run ? "run" : "group")} down{(Opened(board, player) == 0 ? $" ({Value(set)})" : "")}", LayFrom, 0, Primary: true);
            var picked = Picked(board, player);
            if (picked.Count == 1 && Trouble(board, player) is null)
            {
                bool last = RackOf(board, player).Count == 1;
                int costs = last ? 0 : Penalty(board, picked[0]);
                yield return new GameAction($"Discard the {NameOf(board, picked[0])}{(last ? " and go out" : costs > 0 ? $" (costs {costs})" : "")}", ThrowFrom, 0, Primary: last || costs == 0);
            }
            if (GoingOut(board, player) is not null) yield return new GameAction($"Take the {NameOf(board, board.GetCount(TurnedCell))} turned up and go out", GoOutFrom, 0, Primary: true);
            if (Changed(board)) yield return new GameAction("Take it all back", BackFrom, 0);
            else if (Found(board, player) is not null) yield return new GameAction(Opened(board, player) == 0 ? "Open for me" : "Lay down what I can", HelpFrom, 0);
            if (!Changed(board) && board.GetCount(TookCell) > 0) yield return new GameAction("Put it back and draw instead", UndoTakeFrom, 0);
        }
        yield return new GameAction(board.GetCount(SortCells + (int)player - 1) == 1 ? "Sort by colour" : "Sort by number", SortFrom, 0);
    }

    protected override bool AllowsHidden(Board board, Player player, int from, int to)
    {
        if (to != 0) return false;
        if (Pausing(board)) return from >= NextFrom && from < NextFrom + NextSeeds;
        return from >= ComputerThrow && from < ComputerThrow + RackSize && board.GetCount(StageCell) == PlayStage
            && board.GetCount(RackCell(player, from - ComputerThrow)) > 0 && Trouble(board, player) is null;
    }

    protected override void Play(Board board, int from, int to, Player player)
    {
        switch (from)
        {
            case >= NextFrom and < NextFrom + NextSeeds: Deal(board, new Random(from)); return;
            case SortFrom:
                board.SetCount(SortCells + (int)player - 1, 1 - board.GetCount(SortCells + (int)player - 1));
                SetRack(board, player, RackOf(board, player));
                return;
            case DrawFrom:
                if (InWall(board) == 0 && !Mix(board)) { EndDeal(board, Player.None, 0, false); return; }
                SetRack(board, player, [.. RackOf(board, player), Take(board)]);
                board.SetCount(StageCell, PlayStage);
                return;
            case UndoTakeFrom:
                int back = Thrown(board);
                var rack = RackOf(board, player);
                while (back < MostDiscards && board.GetPiece(Discards + back) == PieceType.Miss)
                {
                    rack.Remove(DiscardAt(board, back));
                    Set(board, Discards + back, Player.None, PieceType.Mark, DiscardAt(board, back));
                    back++;
                }
                board.SetCount(ThrownCell, back);
                board.SetCount(TookCell, 0);
                SetRack(board, player, rack);
                board.SetCount(StageCell, DrawStage);
                Play(board, DrawFrom, 0, player);
                return;
            case BackFrom:
                var mine = RackOf(board, player).Concat(TableCells().Select(board.GetCount)).Where(t => t > 0).ToList();
                foreach (int c in TableCells()) { mine.Remove(board.GetCount(Before + c)); Lay(board, c, Player.None, board.GetCount(Before + c)); }
                SetRack(board, player, mine);
                return;
            case LayFrom: PutDown(board, player, [.. Sets(board).Select(s => s.Tiles), PickedSet(board, player)!]); return;
            case HelpFrom: PutDown(board, player, Found(board, player)!); return;
            case GoOutFrom:
                var all0 = GoingOut(board, player)!;
                TakeTurned(board, player);
                SetRack(board, player, [.. RackOf(board, player), board.GetCount(TurnedCell)]);
                board.UndoMove(TurnedCell);
                PutDown(board, player, all0);
                Throw(board, player, RackOf(board, player)[0]);
                return;
            case ThrowFrom: Throw(board, player, Picked(board, player)[0]); return;
            case >= ComputerThrow: Throw(board, player, board.GetCount(RackCell(player, from - ComputerThrow))); return;
        }
        if (RackOwner(to) == player)
        {
            int k = to - RackCell(player, 0);
            board.SetCount(PickCells + k / PickHalf, board.GetCount(PickCells + k / PickHalf) ^ 1 << k % PickHalf);
            return;
        }
        if (to >= Discards)
        {
            int k = to - Discards;
            var taken = Enumerable.Range(k, Thrown(board) - k).Select(n => DiscardAt(board, n)).ToList();
            for (int n = 0; n < taken.Count; n++) Set(board, to + n, Player.None, PieceType.Miss, taken[n]);
            board.SetCount(TookCell, taken[0]);
            board.SetCount(ThrownCell, k);
            SetRack(board, player, [.. RackOf(board, player), .. taken]);
            board.SetCount(StageCell, PlayStage);
            return;
        }
        // Adding to a set, or taking a wild tile out of it for the one it stands for.
        var picked = Picked(board, player);
        var sets = Sets(board);
        int at = sets.FindIndex(s => to >= s.Cell && to < s.Cell + s.Tiles.Count), free = picked.Count == 1 ? Frees(sets[at].Tiles, picked[0]) : -1;
        var all = sets.Select(s => s.Tiles).ToList();
        if (free >= 0 && (to == sets[at].Cell + free || Extend(all[at], picked) is null))
        {
            int wild = all[at][free];
            all[at][free] = picked[0];
            Arrange(board, all);
            SetRack(board, player, [.. RackOf(board, player).Where(t => t != picked[0]), wild]);
            return;
        }
        all[at] = Extend(all[at], picked)!;
        PutDown(board, player, all);
    }

    private bool CanMix(Board board) => MixesAgain && Thrown(board) > 1 && board.GetCount(MixedCell) < MostMixed;

    /// <summary>All the discards but the first are mixed into a new wall. The order follows from the tiles, so a replay gets the same.</summary>
    private bool Mix(Board board)
    {
        if (!CanMix(board)) return false;
        var tiles = Enumerable.Range(1, Thrown(board) - 1).Select(k => DiscardAt(board, k)).ToList();
        int seed = tiles.Aggregate(17, (h, t) => unchecked(h * 31 + t));
        var order = Shuffled(tiles.Count, new Random(seed));
        int from = Tiles - 1 - tiles.Count;
        for (int k = 0; k < tiles.Count; k++) { board.SetCount(Wall + from + k, tiles[order[k]]); board.UndoMove(Discards + 1 + k); }
        board.SetCount(DrawnCell, from);
        board.SetCount(ThrownCell, 1);
        board.SetCount(MixedCell, board.GetCount(MixedCell) + 1);
        return true;
    }

    /// <summary>The table with which this player goes out by taking the tile turned up, or null. Only for that may it be taken.</summary>
    private List<List<int>>? GoingOut(Board board, Player player)
    {
        if (!MixesAgain || board.GetCount(TurnedCell) is not (var up and > 0) || Changed(board) || board.GetCount(TookCell) > 0) return null;
        List<int> rack = [.. RackOf(board, player), up];
        return Found(board, player, rack, up) is { } all && all.Sum(s => s.Count) - Sets(board).Sum(s => s.Tiles.Count) == rack.Count - 1 ? all : null;
    }

    private static void PutDown(Board board, Player player, List<List<int>> sets)
    {
        Arrange(board, sets);
        var down = sets.SelectMany(s => s).ToHashSet();
        SetRack(board, player, [.. RackOf(board, player).Where(t => !down.Contains(t))]);
    }

    private void Throw(Board board, Player player, int tile)
    {
        bool atOnce = Opened(board, player) == 0 && Everyone(board).All(p => Opened(board, p) == 0);
        var laid = Laid(board);
        if (laid.Count > 0)
        {
            var worth = new List<(int, int, bool)>();
            foreach (var (_, set) in Sets(board))
            {
                var (run, first) = Read(set);
                for (int k = 0; k < set.Count; k++) if (laid.Contains(set[k])) worth.Add((set[k], run ? first + k : first, run));
            }
            Settle(board, player, worth);
            if (Opened(board, player) == 0) board.SetCount(OpenCells + (int)player - 1, Way(board, player));
            foreach (int c in TableCells()) board.SetCount(Before + c, board.GetCount(c));
        }
        var rack = RackOf(board, player);
        rack.Remove(tile);
        if (rack.Count > 0) AddExtra(board, player, Penalty(board, tile));
        SetRack(board, player, rack);
        int n = Thrown(board);
        for (int k = n; k < MostDiscards; k++) board.UndoMove(Discards + k);
        Set(board, Discards + n, Player.None, PieceType.Mark, tile);
        board.SetCount(ThrownCell, n + 1);
        board.SetCount(TookCell, 0);
        if (rack.Count == 0) { EndDeal(board, player, tile, atOnce); return; }
        if (Everyone(board).All(p => Opened(board, p) == WithPairs)) { EndDeal(board, Player.None, 0, false); return; }
        board.SetCount(StageCell, DrawStage);
        SetTurn(board, After(board, player));
    }

    private void EndDeal(Board board, Player winner, int last, bool atOnce)
    {
        Score(board, winner, last, atOnce);
        board.SetCount(OutCell, (int)winner);
        bool again = winner == Player.None && VoidUnfinished && board.GetCount(VoidCell) < MostVoid;
        if (again)
        {
            board.SetCount(VoidCell, board.GetCount(VoidCell) + 1);
            board.SetCount(DealCell, Deals(board) - 1);
        }
        else
        {
            if (IsLastDeal(board)) { Finish(board); return; }
            board.SetCount(DealerCell, (int)After(board, (Player)board.GetCount(DealerCell)));
        }
        board.SetCount(PauseCell, 1);
        SetTurn(board, Player.X);
    }

    // ── Room on the table ───────────────────────────────────────────

    /// <summary>Lays these sets out: one that is there already, or has grown, stays where it is if there is room; the rest go where they can.</summary>
    private static void Arrange(Board board, List<List<int>> sets)
    {
        var there = Sets(board);
        var plan = new List<(List<int> Tiles, int Cell)>();
        foreach (var s in sets)
        {
            int was = there.FindIndex(o => o.Tiles.Any(s.Contains));
            // One added in front pushes the set along to the left, so what lay there stays put.
            plan.Add((s, was < 0 ? -1 : there[was].Cell - Math.Max(0, s.FindIndex(t => t == there[was].Tiles[0]))));
        }
        var table = Fit(plan) ?? Fit([.. sets.OrderByDescending(s => s.Count).Select(s => (s, -1))]) ?? throw new InvalidOperationException("The table is full.");
        foreach (int c in TableCells()) Lay(board, c, Player.None, table[c]);
    }

    private static int[]? Fit(List<(List<int> Tiles, int Cell)> plan)
    {
        var table = new int[TableRows * Size];
        var taken = new bool[TableRows * Size];
        bool Free(int cell, int n) => cell >= 0 && cell % Size + n <= TableCols && Enumerable.Range(cell, n).All(c => !taken[c]);
        void Take(int cell, List<int> tiles)
        {
            for (int k = -1; k <= tiles.Count; k++) if (cell % Size + k >= 0) taken[cell + k] = true;
            for (int k = 0; k < tiles.Count; k++) table[cell + k] = tiles[k];
        }
        var left = new List<List<int>>();
        foreach (var (tiles, cell) in plan) if (cell >= 0 && Free(cell, tiles.Count)) Take(cell, tiles); else left.Add(tiles);
        foreach (var tiles in left)
        {
            int at = TableCells().FirstOrDefault(c => Free(c, tiles.Count), -1);
            if (at < 0) return null;
            Take(at, tiles);
        }
        return table;
    }

    // ── The computer ────────────────────────────────────────────────

    /// <summary>
    /// The table as it would be with all this player can put down, or null if that is nothing (or not enough to open).
    /// At least one tile is kept to discard, and a tile taken from the discards must be among those laid.
    /// </summary>
    public List<List<int>>? Found(Board board, Player player) => Found(board, player, RackOf(board, player), board.GetCount(TookCell));

    private List<List<int>>? Found(Board board, Player player, List<int> rack, int must)
    {
        var table = Sets(board).Select(s => s.Tiles).ToList();
        int way = Opened(board, player);
        List<List<int>>? best = null;
        int most = 0;
        foreach (var fresh in Openings(rack, way))
        {
            if (way == 0 && (fresh.Count == 0 || Short(board, fresh) is not null)) continue;
            var all = table.Concat(fresh.Select(s => s.ToList())).ToList();
            var down = fresh.SelectMany(s => s).ToHashSet();
            var left = rack.Where(t => !down.Contains(t)).OrderBy(t => t == must ? 0 : IsWild(t) ? 2 : 1).ToList();
            for (bool more = true; more && left.Count > 1;)
            {
                more = false;
                foreach (int t in left)
                {
                    if (IsWild(t) && left.Count > 3) continue; // worth keeping till near the end
                    int at = all.FindIndex(s => Extend(s, t) is not null);
                    if (at < 0) continue;
                    all[at] = Extend(all[at], t)!;
                    left.Remove(t);
                    more = true;
                    break;
                }
            }
            if (left.Count == 0 && !Spare(all, table, rack, must)) continue;
            int laid = all.Sum(s => s.Count) - table.Sum(s => s.Count);
            if (laid <= most || must > 0 && !all.Any(s => s.Contains(must)) || way == 0 && Short(board, [.. all.Where(s => s.All(rack.Contains))]) is not null) continue;
            (best, most) = (all, laid);
        }
        return FreesJokers && way > 0 && must == 0 ? Freeing(best ?? table, rack) ?? best : best;
    }

    /// <summary>The table with a joker freed for a tile from the rack and laid again with two more, if that can be done.</summary>
    private List<List<int>>? Freeing(List<List<int>> table, List<int> rack)
    {
        var down = table.SelectMany(s => s).ToHashSet();
        var left = rack.Where(t => !down.Contains(t) && !IsWild(t)).ToList();
        if (left.Count < 4) return null;
        for (int k = 0; k < table.Count; k++)
            foreach (int t in left)
            {
                if (Frees(table[k], t) is not (var at and >= 0) || rack.Contains(table[k][at])) continue;
                int wild = table[k][at];
                foreach (int a in left)
                    foreach (int b in left)
                        if (a < b && a != t && b != t && Order([a, b, wild]) is { } made)
                        {
                            var all = table.Select(s => s.ToList()).ToList();
                            all[k][at] = t;
                            all.Add(made);
                            return all;
                        }
            }
        return null;
    }

    /// <summary>The sets a rack could put down: those of the most tiles, and those of the highest numbers; pairs where they may be laid.</summary>
    private IEnumerable<List<List<int>>> Openings(List<int> rack, int way)
    {
        List<List<int>> Proper(List<List<int>>? sets) => [.. (sets ?? []).Select(Order).OfType<List<int>>()];
        if (way != WithPairs)
        {
            yield return Proper(TileRummySolver.Solve([], rack));
            if (way == 0) yield return Proper(TileRummySolver.Solve([], rack, byValue: true));
        }
        if (!Pairs || way == WithSets) yield break;
        var pairs = rack.Where(t => !IsWild(t)).GroupBy(t => Colour(t) * 13 + Number(t)).Where(g => g.Count() == 2).Select(g => g.ToList()).ToList();
        var wild = rack.Where(IsWild).ToList();
        foreach (int t in rack.Where(t => !IsWild(t) && !pairs.Any(p => p.Contains(t))).Take(way == 0 ? Math.Max(0, 5 - pairs.Count) : 0).ToList())
            if (wild.Count > 0) { pairs.Add([t, wild[0]]); wild.RemoveAt(0); }
        yield return pairs;
    }

    /// <summary>Takes one tile back out of what is to be laid, so that there is one to discard.</summary>
    private bool Spare(List<List<int>> all, List<List<int>> table, List<int> rack, int must)
    {
        for (int k = 0; k < all.Count; k++)
            foreach (int end in new[] { all[k].Count - 1, 0 })
            {
                int t = all[k][end];
                var rest = all[k].Where((_, n) => n != end).ToList();
                if (!rack.Contains(t) || t == must || rest.Count < 3 || Order(rest) is null) continue;
                all[k] = rest;
                return true;
            }
        return false;
    }

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        if (Pausing(board)) return Encode(NextFrom + Random.Next(NextSeeds), 0);
        var rack = RackOf(board, player);
        if (board.GetCount(StageCell) == DrawStage)
        {
            // A discard is worth taking if it lets something go down; deeper ones bring more tiles with them, which Hard counts.
            int last = Thrown(board) - 1, best = -1, gain = 0;
            for (int k = last; k >= 0 && k > last - (difficulty == Difficulty.Easy ? 1 : difficulty == Difficulty.Medium ? 3 : 8) && MayTake(board, player, k); k--)
            {
                var taken = Enumerable.Range(k, last - k + 1).Select(n => DiscardAt(board, n)).ToList();
                if (Found(board, player, [.. rack, .. taken], taken[0]) is not { } with) continue;
                int down = with.Sum(s => s.Count) - Sets(board).Sum(s => s.Tiles.Count), stays = rack.Count + taken.Count - down;
                int value = InWall(board) == 0 ? 1 : 2 * down - (difficulty == Difficulty.Hard ? 2 : 1) * Math.Max(0, stays - rack.Count) - taken.Count;
                if (value > gain) (best, gain) = (k, value);
            }
            return best >= 0 ? Encode(-1, Discards + best) : Encode(DrawFrom, 0);
        }
        if (GoingOut(board, player) is not null) return Encode(GoOutFrom, 0);
        if (Trouble(board, player) is not null) return Encode(Changed(board) ? BackFrom : Found(board, player) is not null ? HelpFrom : UndoTakeFrom, 0);
        // Easy often overlooks what it could lay down.
        if (!Changed(board) && Found(board, player) is { } plan && (difficulty != Difficulty.Easy || Random.Next(3) > 0))
        {
            // In Okey, keep the table bare until someone opens, the wall runs low or we can go out.
            if (difficulty != Difficulty.Hard || !Pairs || Everyone(board).Any(p => Opened(board, p) != 0)
                || InWall(board) < 8 || plan.Sum(s => s.Count) - Sets(board).Sum(s => s.Tiles.Count) >= rack.Count - 1)
                return Encode(HelpFrom, 0);
        }
        if (Pairs && difficulty == Difficulty.Hard) return Encode(ComputerThrow + OkeyDiscardSlot(board, player, rack), 0);
        bool closed = Opened(board, player) == 0 && difficulty != Difficulty.Easy;
        int slot = Enumerable.Range(0, rack.Count).MinBy(k => Keep(board, player, rack, rack[k], difficulty) + Random.NextDouble() * (difficulty == Difficulty.Easy ? 3 : 0.01)
            - (closed ? 12 * Nearness(board, [.. rack.Where(t => t != rack[k])]) : 0));
        return Encode(ComputerThrow + slot, 0);
    }

    private int OkeyDiscardSlot(Board board, Player player, List<int> rack)
    {
        if (rack.Count == 1) return 0;
        bool closed = Way(board, player) == 0;
        var table = Sets(board);
        var down = closed ? TileRummySolver.Solve([], rack, byValue: true)!.Select(Order).OfType<List<int>>()
            .SelectMany(s => s).ToHashSet() : [];
        int[,] unseen = new int[4, 14];
        for (int c = 0; c < 4; c++)
            for (int n = 1; n <= 13; n++) unseen[c, n] = 2;
        foreach (int t in rack.Concat(table.SelectMany(s => s.Tiles)).Concat(Enumerable.Range(0, Thrown(board))
            .Select(k => DiscardAt(board, k))).Append(board.GetCount(TurnedCell)))
            if (t > 0 && !IsWild(t)) unseen[Colour(t), Number(t)]--;

        // A link on the rack (4) outranks both unseen copies (2). Don't rely on
        // breaking a finished set to complete another one.
        double KeepTile(int tile)
        {
            if (IsWild(tile)) return 200;
            int c = Colour(tile), n = Number(tile);
            bool fits = table.Any(s => Extend(s.Tiles, tile) != null);
            double score = (fits ? 100 : 0) + (down.Contains(tile) ? 15 : 0);
            int Link(int colour, int number)
            {
                if (number < 1 || number > 13) return 0;
                return rack.Any(t => !IsWild(t) && Colour(t) == colour && Number(t) == number && !down.Contains(t))
                    ? 4 : unseen[colour, number];
            }
            // Each three-tile pattern gives either a live draw or a possible gift to the next seat.
            double Pattern(int a, int b) => a == 4 ? b : b == 4 ? a : 0.12 * a * b;
            for (int a = 0; a < 4; a++)
                for (int b = a + 1; b < 4; b++)
                    if (a != c && b != c) score += Pattern(Link(a, n), Link(b, n));
            score += Pattern(Link(c, n - 2), Link(c, n - 1))
                + Pattern(Link(c, n - 1), Link(c, n + 1))
                + Pattern(Link(c, n + 1), Link(c, n + 2));
            return score * (closed ? 0.5 + Worth(n, true) / 12.0 : 1) - (closed ? 0 : 0.06 * Worth(n, true));
        }
        return Enumerable.Range(0, rack.Count).MinBy(k => KeepTile(rack[k]));
    }

    /// <summary>How near a rack is to opening, 1 being there. Trying every next tile as well was slow and won no more games.</summary>
    private double Nearness(Board board, List<int> rack)
    {
        double sets = TileRummySolver.Solve([], rack, byValue: true)!.Select(Order).OfType<List<int>>().Sum(Value) / (double)Need(board);
        double pairs = !Pairs ? 0 : (rack.Where(t => !IsWild(t)).GroupBy(t => Colour(t) * 13 + Number(t)).Count(g => g.Count() == 2) + rack.Count(IsWild)) / 5.0;
        return Math.Min(1.2, Math.Max(sets, pairs * pairs));
    }

    /// <summary>How much a tile is worth keeping.</summary>
    private double Keep(Board board, Player player, List<int> rack, int tile, Difficulty difficulty)
    {
        if (rack.Count == 1) return 0;
        double cost = Penalty(board, tile) / 5.0;
        // As good as two neighbours.
        if (difficulty != Difficulty.Easy && EarnsBonus(board, tile)) cost += 2;
        if (IsWild(tile)) return 100 + cost;
        // Tiles that go with it, counting only those still to come when it matters.
        double sum = cost;
        int gone(int colour, int number) => difficulty != Difficulty.Hard ? 0
            : Sets(board).SelectMany(s => s.Tiles).Concat(Enumerable.Range(0, Thrown(board)).Select(k => DiscardAt(board, k))).Count(t => !IsWild(t) && Colour(t) == colour && Number(t) == number);
        foreach (int t in rack)
        {
            if (t == tile || IsWild(t)) continue;
            int gap = Math.Abs(Number(t) - Number(tile));
            if (Colour(t) != Colour(tile)) { if (gap == 0) sum += 1 - 0.1 * Enumerable.Range(0, 4).Where(c => c != Colour(t) && c != Colour(tile)).Sum(c => gone(c, Number(tile))); }
            else if (gap is 1 or 2) sum += (gap == 1 ? 1.1 : 0.7) - 0.15 * (gap == 2 ? gone(Colour(t), (Number(t) + Number(tile)) / 2) : gone(Colour(t), Math.Min(13, Math.Max(Number(t), Number(tile)) + 1)));
            else if (gap == 0) sum += Way(board, player) == WithPairs ? 3 : 0.2;
        }
        // Before opening, high numbers count for more; afterwards what is left on the rack counts against its owner.
        sum += (Opened(board, player) == 0 ? 0.04 : -0.1) * Number(tile);
        if (difficulty == Difficulty.Hard && Penalty(board, tile) == 0 && FitsTable(board, tile)) sum += 1.5;
        return sum;
    }

    // ── The end ─────────────────────────────────────────────────────

    public override int HeuristicEvaluate(Board board, Player maximizer) => !IsValidBoard(board) ? 0
        : Everyone(board).Where(p => p != maximizer && !ArePartners(board, p, maximizer)).Min(p => RackOf(board, p).Count) - RackOf(board, maximizer).Count;

    /// <summary>Partners have the same score, so they are first together.</summary>
    public override GameResult CheckResult(Board board, Player playerToMove = Player.None) =>
        IsValidBoard(board) && StageOf(board) == Stage.Over && InPairs(board) && Winners(board) is [var a, var b] && ArePartners(board, a, b) ? a.WinFor() : base.CheckResult(board, playerToMove);

    protected string Totals(Board board, Func<Player, string> name) => InPairs(board)
        ? string.Join(", ", new[] { Player.X, Player.O }.Select(p => $"{name(p)} and {name((Player)((int)p + 2))} {ScoreOf(board, p)}")) : string.Join(", ", Everyone(board).Select(p => $"{name(p)} {ScoreOf(board, p)}"));

    private string Ending(Board board, Func<Player, string> name) =>
        board.GetCount(OutCell) is var o and > 0 ? $"{name((Player)o)} went out." : VoidUnfinished ? "Nobody could finish, so the deal doesn't count." : "The wall ran out.";

    public override string? DescribeResult(Board board, Func<Player, string> name) =>
        !IsValidBoard(board) || StageOf(board) != Stage.Over ? null : $"{Ending(board, name)} Points: {Totals(board, name)}.";

    // ── Words ───────────────────────────────────────────────────────

    protected static string Plain(int tile) => $"{TileRummyRules.ColourNames[Colour(tile)]} {Number(tile)}";

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        if (Pausing(board)) return $"{Ending(board, name)} Points: {Totals(board, name)}.";
        string wall = $"{InWall(board)} left in the wall.{(Deals(board) > 1 ? $" Points: {Totals(board, name)}." : "")}";
        if (board.GetCount(StageCell) == DrawStage)
            return MayTake(board, player, Thrown(board) - 1)
                ? $"Draw a tile, or take {(DeepDiscards ? "a discard and all those after it" : "the last discard")}, which must go down this turn. {wall}"
                : $"Draw a tile. {wall}";
        if (Trouble(board, player) is { } trouble) return trouble;
        if (Opened(board, player) == 0 && !Changed(board)) return $"Pick tiles to lay down as sets, at least {Need(board)} in all{(Pairs ? " or five pairs" : "")}, or pick one to discard. {wall}";
        return $"Pick tiles to lay down, or to add to a set by clicking it. Then pick one to discard. {wall}";
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        string Capital(string s) => char.ToUpperInvariant(s[0]) + s[1..];
        switch (from)
        {
            case >= DealFrom and < DealFrom + Seeds: return "Dealt the tiles";
            case >= NextFrom and < NextFrom + NextSeeds: return "Next deal";
            case DrawFrom: return InWall(before) > 0 ? "Drew a tile" : CanMix(before) ? "Mixed the discards and drew" : "The wall is empty";
            case UndoTakeFrom: return "Put it back and drew";
            case BackFrom: return "Took it all back";
            case SortFrom: return "Sorted the rack";
            case LayFrom or HelpFrom: int n = RackOf(before, mover).Count - RackOf(after, mover).Count; return $"Laid down {Counted.Of(n, "tile")}";
            case ThrowFrom or GoOutFrom or >= ComputerThrow:
                int tile = DiscardAt(after, Thrown(after) - 1);
                return $"Discarded the {NameOf(before, tile)}{(after.GetCount(OutCell) == (int)mover ? ": out!" : "")}";
        }
        if (to >= Discards && to < Before) return $"Took the {NameOf(before, before.GetCount(to))}{(Thrown(before) - (to - Discards) is var many and > 1 ? $" and {many - 1} more" : "")}";
        if (RackOwner(to) == mover) return null;
        int fewer = RackOf(before, mover).Count - RackOf(after, mover).Count;
        return fewer == 0 ? "Freed a joker" : $"{Capital(string.Join(", ", Picked(before, mover).Select(t => NameOf(before, t))))}, added to a set";
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => Size;
    public override int Rows(int size) => 23;
    public override bool HidesInformation => true;
    public override bool MarksEveryChoice => false;
    public override bool IsPrivate(int cell, PieceType piece) => RackOwner(cell) != Player.None;
    public override bool IsSecret(int cell) => cell >= Wall && cell < Wall + Tiles;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("▮", true);

    protected static string Bare(int tile) => IsWild(tile) ? "wild tile" : Plain(tile);

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (OnTable(cell)) return count > 0 ? $"On the table, row {cell / Size + 1}: {Bare(count)}" : "";
        if (RackOwner(cell) != Player.None) return !visible ? "A tile on another rack" : count > 0 ? $"On your rack: {Bare(count)}" : "";
        if (cell == TurnedCell) return count > 0 ? $"Turned up: {Bare(count)}" : "";
        if (cell >= Discards && cell < Before) return piece == PieceType.Mark ? $"Discard {cell - Discards + 1}: {Bare(count)}" : "";
        return cell >= Plates && cell < Plates + 4 && owner != Player.None ? $"Player {(int)owner} has {Counted.Of(count, "tile")} left" : "";
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (cell >= Plates && cell < Plates + 4) return owner == Player.None ? ("", "look-off") : ($"{count}", LookOf(owner));
        if (count == 0 || piece != PieceType.Mark) return ("", OnTable(cell) ? "" : "look-off");
        if (!visible) return ("?", LookOf(owner));
        return (IsWild(count) ? "★" : $"{"krbo"[Colour(count)]}{Number(count)}", RackOwner(cell) == Player.None ? "look-tile" : LookOf(owner));
    }
}

/// <summary>
/// Okey 101, by Pagat's rules: 21 tiles each and 22 for the first; open with sets worth 101 or with five pairs; the
/// last discard may be taken only to use at once. Points are bad: the winner of a deal takes 101 off, the others add
/// what they have left, twice for those who opened with pairs, and 202 for not opening at all. All of it doubles when the winner
/// went out with pairs, with an okey as the last discard, or in a single turn before anyone had opened. Discarding an
/// okey, or a tile that fits the table, costs 101.
/// </summary>
public sealed class Okey101Rules(Random random) : LaidRummyRules(random)
{
    public Okey101Rules() : this(new Random()) { }

    public static readonly string[] Variants = ["One deal", "Three deals", "Seven deals", "One deal, in pairs", "Three deals, in pairs"];
    private static readonly int[] HowMany = [1, 3, 7, 1, 3];
    public const int Base = 101;

    public override GameType Type => GameType.Okey101;
    protected override int HandTiles => 21;
    protected override int Need(Board board) => Base;
    protected override bool HighOne => false;
    protected override bool NeedsRun => false;
    protected override bool Pairs => true;
    protected override bool FreesJokers => false;
    protected override bool DeepDiscards => false;
    protected override bool TakesOnlyOpen => false;
    protected override bool VoidUnfinished => true;
    protected override bool InPairs(Board board) => board.Variant >= 3 && PlayersIn(board) == 4;
    protected override int Worth(int number, bool inRun) => number;
    protected override bool IsLastDeal(Board board) => Deals(board) >= HowMany[Math.Clamp(board.Variant, 0, HowMany.Length - 1)];

    /// <summary>The number of the okey, wild in this deal: the next after the tile turned up, in its colour.</summary>
    public static int OkeyOf(int turned) => (turned - 1) / 26 * 26 + Number(turned) % 13 + 1;

    protected override int Stored(int turned, int tile)
    {
        int okey = OkeyOf(turned);
        return tile == okey ? 105 : tile == okey + 13 ? 106 : tile == 105 ? okey : tile == 106 ? okey + 13 : tile;
    }

    protected override string NameOf(Board board, int tile) => IsWild(tile) ? $"okey ({Plain(OkeyOf(board.GetCount(TurnedCell)))})" : Plain(tile);

    protected override int Penalty(Board board, int tile) => IsWild(tile) || FitsTable(board, tile) ? Base : 0;

    protected override void Score(Board board, Player winner, int last, bool atOnce)
    {
        int times = winner == Player.None ? 0 : (Opened(board, winner) == WithPairs ? 2 : 1) * (IsWild(last) ? 2 : 1) * (atOnce ? 2 : 1);
        foreach (var p in Everyone(board))
        {
            var rack = RackOf(board, p);
            AddTotal(board, p, Extra(board, p) + (
                winner == Player.None ? rack.Any(IsWild) ? Base : 0
                : p == winner ? -Base * Math.Min(times, 4)
                : ArePartners(board, p, winner) ? 0 // whatever is left on their rack
                // As the source has it, the 202 of a player who hasn't opened is doubled once for a pairs win, whatever the last discard was.
                : Opened(board, p) == 0 ? 2 * Base * (Opened(board, winner) == WithPairs && !atOnce ? 2 : times)
                : times * (Opened(board, p) == WithPairs ? 2 : 1) * rack.Sum(t => IsWild(t) ? Base : Number(t))));
        }
    }

    /// <summary>Points are against you, so fewer is better: shown as they are, compared as less than nothing.</summary>
    public override int ScoreOf(Board board, Player player) => !IsValidBoard(board) || StageOf(board) == Stage.Undealt ? 0
        : -Total(board, player) - (InPairs(board) ? Total(board, (Player)(((int)player + 1) % 4 + 1)) : 0);

    protected override string? Hint(Board board, Player player, Func<Player, string> name) =>
        base.Hint(board, player, name) is { } hint ? $"{hint} The {Plain(OkeyOf(board.GetCount(TurnedCell)))} is the okey, wild." : null;
}

/// <summary>
/// Remi etalat, Romania's tile rummy laid out on the table, by Pagat's rules: 14 tiles each and 15 for the first; open
/// with 50 points and at least one run; then any discard may be taken with all those after it, if it goes down at once,
/// and a joker may be freed for the tile it stands for. Tiles laid down count for you and those left against you.
/// Two rule sets follow remi-online.ro instead: open with 45, and a bonus for the twin of the tile turned up, the atu.
/// </summary>
public sealed class RemiEtalatRules(Random random) : LaidRummyRules(random)
{
    public RemiEtalatRules() : this(new Random()) { }

    public static readonly string[] Variants = ["To 500 points", "To 1,000 points", "One deal", "From 45, with the atu, to 500 points", "From 45, with the atu, one deal"];
    public const int OutBonus = 100, AtOnceBonus = 100, Nothing = 200, JokerDown = 50, JokerLeft = 25;
    public const int AtuBonus = 50, AtuOut = 50;
    /// <summary>In the atu's cell, beside who has earned its bonus: the tile was taken to go out, and it had doubled the deal.</summary>
    private const int TookDouble = 8;

    private static bool WithAtu(Board board) => board.Variant >= 3;
    private static bool Doubles(int atu) => atu > 0 && (IsWild(atu) || Number(atu) == 1);
    private static bool DoubleDeal(Board board) => WithAtu(board) && (Doubles(board.GetCount(TurnedCell)) || (board.GetCount(AtuCell) & TookDouble) != 0);
    private static Player AtuHolder(Board board) => (Player)(board.GetCount(AtuCell) % TookDouble);

    /// <summary>The other tile like the one turned up, until somebody has laid it.</summary>
    protected override bool EarnsBonus(Board board, int tile) => WithAtu(board) && AtuHolder(board) == Player.None && board.GetCount(TurnedCell) is var atu and > 0
        && (IsWild(atu) ? IsWild(tile) : !IsWild(tile) && Colour(tile) == Colour(atu) && Number(tile) == Number(atu));

    protected override void TakeTurned(Board board, Player player)
    {
        if (!WithAtu(board)) return;
        var holder = AtuHolder(board) is var had and not Player.None ? had : player;
        board.SetCount(AtuCell, (int)holder + (Doubles(board.GetCount(TurnedCell)) ? TookDouble : 0));
    }

    public override GameType Type => GameType.RemiEtalat;
    protected override int HandTiles => 14;
    protected override int Need(Board board) => WithAtu(board) ? 45 : 50;
    protected override bool HighOne => true;
    protected override bool NeedsRun => true;
    protected override bool Pairs => false;
    protected override bool FreesJokers => true;
    protected override bool DeepDiscards => true;
    protected override bool TakesOnlyOpen => true;
    protected override bool MixesAgain => true;

    /// <summary>2 to 9 are worth 5 and 10 to 13 are worth 10; a 1 is worth 5 before the 2, 10 after the 13 and 25 in a group.</summary>
    protected override int Worth(int number, bool inRun) => number == 14 ? 10 : number >= 10 ? 10 : number > 1 ? 5 : inRun ? 5 : 25;
    /// <summary>At least twice as many real tiles as jokers.</summary>
    protected override bool TooWild(IReadOnlyCollection<int> set) => set.Count(IsWild) is var wild && set.Count - wild < 2 * wild;
    protected override string NameOf(Board board, int tile) => IsWild(tile) ? "joker" : Plain(tile);

    protected override void Settle(Board board, Player player, IReadOnlyList<(int Tile, int Number, bool InRun)> laid)
    {
        foreach (var (tile, number, inRun) in laid)
        {
            int bit = IsWild(tile) ? 1 << tile - 105 : 0;
            // A joker counts for the first to lay it down; freed and laid again, it is only the tile it stands for.
            bool first = bit != 0 && (board.GetCount(JokerCell) & bit) == 0;
            if (first) board.SetCount(JokerCell, board.GetCount(JokerCell) | bit);
            AddExtra(board, player, first ? JokerDown : Worth(number, inRun));
            if (EarnsBonus(board, tile)) board.SetCount(AtuCell, (int)player);
        }
    }

    protected override void Score(Board board, Player winner, int last, bool atOnce)
    {
        int times = DoubleDeal(board) ? 2 : 1;
        foreach (var p in Everyone(board))
        {
            int points = p == winner
                ? Extra(board, p) * times + (WithAtu(board) ? AtuOut * times : OutBonus) + (atOnce ? AtOnceBonus : 0)
                : Opened(board, p) == 0 ? -Nothing
                : Extra(board, p) * times - RackOf(board, p).Sum(t => IsWild(t) ? JokerLeft : Worth(Number(t), inRun: true));
            if (AtuHolder(board) == p) points += AtuBonus * times;
            AddTotal(board, p, points);
        }
    }

    public override int ScoreOf(Board board, Player player) => !IsValidBoard(board) || StageOf(board) == Stage.Undealt ? 0 : Total(board, player);

    protected override bool IsLastDeal(Board board) =>
        board.Variant is 2 or 4
        || Deals(board) >= 25
        || Everyone(board).Max(p => Total(board, p)) >= (board.Variant == 1 ? 1000 : 500);

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        if (base.Hint(board, player, name) is not { } hint) return null;
        if (!WithAtu(board) || board.GetCount(TurnedCell) is not (var atu and > 0)) return hint;
        string bonus = AtuHolder(board) == Player.None ? $" Atu: {NameOf(board, atu)}. Lay its twin for {AtuBonus} points." : "";
        return $"{hint}{bonus}{(DoubleDeal(board) ? " This deal counts double." : "")}";
    }

    public override string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (base.DescribeResult(board, name) is not { } result) return null;
        return AtuHolder(board) is var holder and not Player.None
            ? $"{result} {name(holder)} earned {AtuBonus * (DoubleDeal(board) ? 2 : 1)} for the atu in the last deal." : result;
    }
}
