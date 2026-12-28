using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Tile Rummy for 2 to 4, in the manner of Rummikub. Make runs and groups from your rack, and once your first
/// thirty points are down, rearrange everything on the table as you like, so long as it is all in sets again when
/// you finish. The first with an empty rack wins. By choice a joker on the table is tied to its set until the tile it
/// stands for takes its place, a turn has a clock, and a match goes over four rounds with points.
/// <para>
/// 30×30 grid. Rows 0 to 8, columns 0 to 25: the table, where tiles side by side make a set. From row 9: the
/// racks, 45 cells a player. Row 15: a plate for each player with the number of tiles they hold. Rows 16 to 19:
/// the pool (secret), then the bookkeeping. Rows 20 to 28 keep the table as it was when the turn began, so that
/// it can be put back, and row 29 the round, the turn and the points of a match. A tile is its number in <see cref="TileRummySolver"/>.
/// </para>
/// </summary>
public sealed class TileRummyRules(Random random) : TableGame(random), ITimedRounds
{
    public TileRummyRules() : this(new Random()) { }

    public const int Size = 30, TableRows = 9, TableCols = 26, RackSize = 45, Racks = 9 * Size, Plates = 15 * Size, Pool = 16 * Size, Tiles = 106,
        DrawnCell = Pool + 110, PassCell = DrawnCell + 1, SortCells = DrawnCell + 2, MeldCells = DrawnCell + 6, Before = 20 * Size,
        RoundCell = 29 * Size, PauseCell = RoundCell + 1, TurnNumberCell = RoundCell + 2, TotalCells = RoundCell + 3;
    public const int HandTiles = 14, FirstMeld = 30, JokerCost = 30, Rounds = 4, TurnSeconds = 120, Penalty = 3;
    private const int Zero = 10_000; // the points of a match may be less than nothing, which a cell can't hold
    public const int DoneFrom = 200_000, BackFrom = 200_001, DrawFrom = 200_002, SortFrom = 200_003, SolveFrom = 200_010, TimeFrom = 200_020, NextFrom = 10_000, NextSeeds = 80_000;

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] ColourNames = ["black", "red", "blue", "orange"];

    public static readonly string[] Variants = ["One round", "One round, jokers must be replaced", "One round, two minutes a turn", "Match of four rounds", "Match, jokers replaced, two minutes a turn"];
    public static bool TiesJokers(Board board) => board.Variant is 1 or 4;
    public static bool HasClock(Board board) => board.Variant is 2 or 4;
    public static bool IsMatch(Board board) => board.Variant is 3 or 4;
    private static bool Pausing(Board board) => board.GetCount(PauseCell) == 1;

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
        if (TiesJokers(board) && JokerTrouble([.. Sets(board, Before).Select(s => TilesAt(board, s.Select(c => Before + c)))], [.. Sets(board).Select(s => TilesAt(board, s))]) is { } tied) return tied;
        return HasMelded(board, player) || first >= FirstMeld ? null : $"Your first sets must come to {FirstMeld}. They come to {first}.";
    }

    /// <summary>
    /// What is wrong with how the jokers were moved, or null. A joker's set may be added to as it is. To take
    /// anything from it, the tile the joker stands for must be on the table in its place first, from a rack or from another set.
    /// </summary>
    public static string? JokerTrouble(IReadOnlyList<List<int>> before, IReadOnlyList<List<int>> after)
    {
        var there = after.SelectMany(s => s).ToHashSet();
        foreach (var set in before)
            foreach (int joker in set.Where(TileRummySolver.IsJoker))
            {
                if (after.Any(s => set.All(s.Contains))) continue;
                var stands = StandsFor(set, joker);
                int stand = there.FirstOrDefault(t => stands.Contains(t) && !set.Contains(t));
                if (stand == 0) return $"To free the joker, first put {string.Join(" or ", stands.Select(NameOf).Distinct())} in its place.";
                there.Remove(stand); // one tile can't free two jokers
            }
        return null;
    }

    /// <summary>The tiles a joker in this set could be: one place in a run, any missing colour in a group.</summary>
    private static List<int> StandsFor(List<int> set, int joker)
    {
        if (TileRummySolver.AsSet(set) is not { } made) return [];
        var real = set.Where(t => !TileRummySolver.IsJoker(t)).ToList();
        IEnumerable<(int Colour, int Number)> faces;
        // A single tile with two jokers may be read either way; the solver reads it as a group.
        if (real.All(t => TileRummySolver.NumberOf(t) == TileRummySolver.NumberOf(real[0])))
            faces = Enumerable.Range(0, TileRummySolver.Colours).Except(real.Select(TileRummySolver.ColourOf)).Select(c => (c, TileRummySolver.NumberOf(real[0])));
        else
        {
            int at = made.Tiles.FindIndex(t => !TileRummySolver.IsJoker(t));
            faces = [(TileRummySolver.ColourOf(real[0]), TileRummySolver.NumberOf(made.Tiles[at]) + made.Tiles.IndexOf(joker) - at)];
        }
        return [.. faces.SelectMany(f => new[] { f.Colour * 26 + f.Number, f.Colour * 26 + f.Number + 13 })];
    }

    // ── The deal and the moves ──────────────────────────────────────

    protected override void LayOut(Board board)
    {
        foreach (var p in Everyone(board)) Set(board, Plates + (int)p - 1, p, PieceType.King, 0);
        for (int k = 0; k < 4; k++) board.SetCount(TotalCells + k, Zero);
    }

    protected override void Deal(Board board, Random rng)
    {
        // A later round of a match starts from a clean table.
        foreach (int c in TableCells()) { Lay(board, c, Player.None, 0); board.SetCount(Before + c, 0); }
        foreach (var p in Everyone(board)) { SetRack(board, p, []); board.SetCount(MeldCells + (int)p - 1, 0); }
        foreach (int c in new[] { DrawnCell, PassCell, PauseCell }) board.SetCount(c, 0);
        board.SetCount(RoundCell, board.GetCount(RoundCell) + 1);
        board.SetCount(TurnNumberCell, board.GetCount(TurnNumberCell) + 1);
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
        if (Pausing(board)) return;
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
        if (Pausing(board))
        {
            yield return new GameAction("Next round", NextFrom + Random.Next(NextSeeds), 0, Primary: true);
            yield break;
        }
        if (Changed(board))
        {
            if (Trouble(board, player) is null) yield return new GameAction("End turn", DoneFrom, 0, Primary: true);
            yield return new GameAction("Put it all back", BackFrom, 0);
        }
        else yield return new GameAction(InPool(board) > 0 && RackOf(board, player).Count < RackSize ? "Draw a tile" : "Pass", DrawFrom, 0);
        yield return new GameAction(board.GetCount(SortCells + (int)player - 1) == 1 ? "Sort by colour" : "Sort by number", SortFrom, 0);
    }

    /// <summary>The computer's whole turn in one move: <see cref="SolveFrom"/> + how far it looks (see <see cref="Found"/>).</summary>
    protected override bool AllowsHidden(Board board, Player player, int from, int to) =>
        to == 0 && Pausing(board) ? from >= NextFrom && from < NextFrom + NextSeeds : to == 0 && from == TimeFrom ? HasClock(board) :
        to == 0 && from >= SolveFrom && from < SolveFrom + 3 && !Changed(board) && Found(board, player, from - SolveFrom) is not null;

    protected override void Play(Board board, int from, int to, Player player)
    {
        if (from == TimeFrom)
        {
            // Time is up. A turn that stands is over; one left half done is put back, and costs three tiles.
            bool tried = Changed(board);
            if (tried && Trouble(board, player) is null) from = DoneFrom;
            else
            {
                if (tried) Play(board, BackFrom, 0, player);
                for (int k = 1; tried && k < Penalty; k++) Draw(board, player);
                from = DrawFrom;
            }
        }
        switch (from)
        {
            case >= NextFrom and < NextFrom + NextSeeds: Deal(board, new Random(from)); return;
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
                if (board.GetCount(PassCell) >= PlayersIn(board)) { EndRound(board); return; }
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
        if (StageOf(board) == Stage.Over || Pausing(board)) return;
        board.SetCount(TurnNumberCell, board.GetCount(TurnNumberCell) + 1);
        SetTurn(board, After(board, player));
    }

    /// <summary>
    /// Someone is out, or nobody can go on. In a match whoever has least left takes from each of the others what they
    /// have more (which is all of it when the winner is out), and the next round waits for a click.
    /// </summary>
    private void EndRound(Board board)
    {
        if (!IsMatch(board)) { Finish(board); return; }
        var left = Everyone(board).ToDictionary(p => p, p => LeftOn(board, p));
        int least = left.Values.Min(), winners = left.Values.Count(v => v == least), pot = left.Values.Sum(v => v - least);
        foreach (var (p, v) in left) board.SetCount(TotalCells + (int)p - 1, board.GetCount(TotalCells + (int)p - 1) + (v == least ? pot / winners : least - v));
        if (board.GetCount(RoundCell) >= Rounds) { Finish(board); return; }
        board.SetCount(PauseCell, 1);
        SetTurn(board, Player.X);
    }

    /// <summary>What the tiles on a rack count against its owner.</summary>
    private static int LeftOn(Board board, Player p) => RackOf(board, p).Sum(t => TileRummySolver.IsJoker(t) ? JokerCost : TileRummySolver.NumberOf(t));

    public TimedRound? RoundNow(Board board)
    {
        if (!IsValidBoard(board) || !HasClock(board) || StageOf(board) != Stage.Playing || Pausing(board)) return null;
        int game = 17;
        for (int k = 0; k < Tiles; k++) game = unchecked(game * 31 + board.GetCount(Pool + k));
        return new TimedRound($"rummy|{game}|{board.GetCount(TurnNumberCell)}", ToAct(board), TurnSeconds, TimeFrom, 0);
    }

    private void Close(Board board, Player player)
    {
        board.SetCount(PassCell, 0);
        board.SetCount(MeldCells + (int)player - 1, 1);
        foreach (int c in TableCells()) board.SetCount(Before + c, board.GetCount(c));
        if (RackOf(board, player).Count == 0) EndRound(board);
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

    /// <summary>The points of a match so far; in a single round, those against a player for the tiles left on the rack, as less than nothing.</summary>
    public override int ScoreOf(Board board, Player player) => !IsValidBoard(board) || StageOf(board) == Stage.Undealt ? 0
        : IsMatch(board) ? board.GetCount(TotalCells + (int)player - 1) - Zero
        : StageOf(board) != Stage.Over ? 0 : -LeftOn(board, player);

    public override int HeuristicEvaluate(Board board, Player maximizer) => !IsValidBoard(board) ? 0
        : Everyone(board).Where(p => p != maximizer).Min(p => RackOf(board, p).Count) - RackOf(board, maximizer).Count;

    public override string? DescribeResult(Board board, Func<Player, string> name) => !IsValidBoard(board) || StageOf(board) != Stage.Over ? null
        : IsMatch(board) ? $"After {Rounds} rounds: {Totals(board, name)}."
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
        if (depth >= 2)
        {
            int had = table.Sum(s => s.Count);
            var all = TileRummySolver.Solve([.. table.SelectMany(s => s)], rack);
            if (all is not null && TiesJokers(board) && JokerTrouble(table, all) is not null)
            {
                // Leave the sets with jokers as they are and turn round the rest.
                var tied = table.Where(s => s.Any(TileRummySolver.IsJoker)).ToList();
                all = TileRummySolver.Solve([.. table.Except(tied).SelectMany(s => s)], rack);
                all?.AddRange(tied);
                if (all is null || all.Sum(s => s.Count) <= had) return Found(board, player, 1);
            }
            return all is not null && all.Sum(s => s.Count) > had ? all : null;
        }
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
        if (Pausing(board)) return Encode(NextFrom + Random.Next(NextSeeds), 0);
        // A turn begun by someone else, say after a change of players, is put back first.
        if (Changed(board)) return Encode(BackFrom, 0);
        int depth = difficulty switch { Difficulty.Easy => 0, Difficulty.Medium => 1, _ => 2 };
        return Found(board, player, depth) is not null ? Encode(SolveFrom + depth, 0) : Encode(DrawFrom, 0);
    }

    // ── Words ───────────────────────────────────────────────────────

    public static string NameOf(int tile) => TileRummySolver.IsJoker(tile) ? "joker" : $"{ColourNames[TileRummySolver.ColourOf(tile)]} {TileRummySolver.NumberOf(tile)}";

    private string Totals(Board board, Func<Player, string> name) => string.Join(", ", Everyone(board).Select(p => $"{name(p)} {ScoreOf(board, p)}"));

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        if (Pausing(board)) return $"Round {board.GetCount(RoundCell)} of {Rounds} is over. Points: {Totals(board, name)}.";
        if (Changed(board)) return Trouble(board, player) ?? "Everything is in sets. End your turn, or go on.";
        string pool = $"{InPool(board)} left to draw.{(IsMatch(board) ? $" Round {board.GetCount(RoundCell)} of {Rounds}. Points: {Totals(board, name)}." : "")}";
        return HasMelded(board, player) ? $"Add to the table or rearrange it, or draw a tile. {pool}" : $"Your first sets must come to {FirstMeld} points, all from your own rack. {pool}";
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom && from < DealFrom + Seeds) return "Racks filled";
        if (from >= NextFrom && from < NextFrom + NextSeeds) return "Next round";
        if (from == TimeFrom) return Changed(before) && Trouble(before, mover) is null ? "Time up: ended the turn" : Changed(before) ? $"Time up: put it back and drew {Penalty}" : "Time up: drew a tile";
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
        return cell >= Plates && cell < Plates + 4 && owner != Player.None ? $"{Counted.Of(count, "tile")} left" : "";
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (cell >= Plates) return owner == Player.None || cell >= Plates + 4 ? ("", "look-off") : ($"{count}", LookOf(owner));
        if (count == 0) return ("", OnTable(cell) ? "" : "look-off");
        if (!visible) return ("?", LookOf(owner));
        return (TileRummySolver.IsJoker(count) ? "★" : $"{"krbo"[TileRummySolver.ColourOf(count)]}{TileRummySolver.NumberOf(count)}", OnTable(cell) ? "look-tile" : LookOf(owner));
    }
}
