using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Motley, a tile game for 2 to 4 in the family of Qwirkle (Susan McKinley Ross, 2006), under its own name. 108
/// tiles in six colours and six shapes, three of each. A turn lays one or more tiles in one row; every row and
/// column on the table must share a colour and differ in shape, or the other way round. Each row made or made
/// longer scores its length, and six more when it is complete at six.
/// <para>
/// The grid is 30 × 30. The table is its first 21 rows and columns; a cell's count is its tile (1 + colour × 6 +
/// shape), + <see cref="Fresh"/> while the turn that laid it is on. Row 21 holds the hands, six cells a player (+
/// <see cref="Fresh"/> on a tile picked to be swapped), row 22 the points, rows 23 to 26 the bag in its order,
/// and row 27 the next tile in it, whether tiles are being swapped, and the turns passed in a row.
/// </para>
/// </summary>
public sealed class MotleyRules(Random random) : TableGame(random)
{
    public override GameType Type => GameType.Motley;
    public MotleyRules() : this(new Random()) { }

    public const int Size = 30, Area = 21, Kinds = 6, HandSize = 6, Tiles = 108, Fresh = 100, LineBonus = 6;
    public const int HandRow = 21, PointsRow = 22, BagRow = 23, NextCell = 27 * Size, SwapCell = NextCell + 1, PassCell = NextCell + 2;
    public const int DoneFrom = 200_000, BackFrom = 200_001, SwapFrom = 200_002, PassFrom = 200_003, ThrowFrom = 10_000, ThrowSeeds = 80_000;
    public static readonly int[] PlayerCounts = [2, 3, 4];

    private static readonly string[] Colours = ["red", "orange", "yellow", "green", "blue", "purple"];
    private static readonly string[] Shapes = ["disc", "square", "diamond", "star", "clover", "cross"];
    private static readonly string[] Glyphs = ["●", "■", "◆", "★", "♣", "✖"];

    protected override int GridSize => Size;
    protected override string DealLabel => "Fill the hands";

    public static int Cell(int row, int col) => row * Size + col;
    public static int Middle => Cell(Area / 2, Area / 2);
    public static bool OnTable(int cell) => cell >= 0 && cell / Size < Area && cell % Size < Area;
    public static int HandCell(Player p, int k) => HandRow * Size + ((int)p - 1) * HandSize + k;
    private static bool IsHand(int cell) => cell / Size == HandRow && cell % Size < 4 * HandSize;
    private static int PointsCell(Player p) => PointsRow * Size + (int)p - 1;
    public static int Tile(int colour, int shape) => 1 + colour * Kinds + shape;
    private static string Points(int n) => n == 1 ? "1 point" : $"{n} points";
    private static int TileAt(Board board, int cell) => board.GetCount(cell) % Fresh;
    private static string NameOf(int tile) => $"{Colours[(tile - 1) / Kinds]} {Shapes[(tile - 1) % Kinds]}";
    public static int InBag(Board board) => Tiles - board.GetCount(NextCell);
    private static bool Swapping(Board board) => board.GetCount(SwapCell) > 0;
    public override int ScoreOf(Board board, Player player) => board.GetCount(PointsCell(player));
    private static IEnumerable<int> HandCells(Board board, Player p) => Enumerable.Range(0, HandSize).Select(k => HandCell(p, k)).Where(c => board.GetCount(c) > 0);

    // ── Dealing ─────────────────────────────────────────────────────

    protected override void LayOut(Board board)
    {
        foreach (var p in Everyone(board)) Set(board, PointsCell(p), p, PieceType.King, 0);
    }

    protected override void Deal(Board board, Random rng)
    {
        int[] order = Shuffled(Tiles, rng);
        for (int i = 0; i < Tiles; i++) board.SetCount(BagRow * Size + i, order[i] % (Kinds * Kinds) + 1);
        foreach (var p in Everyone(board)) Draw(board, p);
        // Whoever can lay the longest row to begin with starts.
        SetTurn(board, Everyone(board).MaxBy(p => LongestSet([.. HandCells(board, p).Select(board.GetCount)])));
    }

    private static int LongestSet(int[] hand)
    {
        var kinds = hand.Distinct().Select(t => t - 1).ToList();
        return Enumerable.Range(0, Kinds).Max(k => Math.Max(kinds.Count(t => t / Kinds == k), kinds.Count(t => t % Kinds == k)));
    }

    private static void Draw(Board board, Player p)
    {
        for (int k = 0; k < HandSize; k++)
        {
            int next = board.GetCount(NextCell);
            if (next >= Tiles) return;
            if (board.GetCount(HandCell(p, k)) > 0) continue;
            Set(board, HandCell(p, k), p, PieceType.Pawn, board.GetCount(BagRow * Size + next));
            board.SetCount(NextCell, next + 1);
        }
    }

    // ── Laying tiles ────────────────────────────────────────────────

    /// <summary>The tiles in line with a cell, both ways along a step, not counting the cell itself.</summary>
    private static List<int> LineThrough(Board board, int cell, int step)
    {
        var line = new List<int>();
        foreach (int d in new[] { -step, step })
            for (int c = cell + d; OnTable(c) && (step != 1 || c / Size == cell / Size) && board.GetCount(c) > 0; c += d) line.Add(c);
        return line;
    }

    /// <summary>Whether these tiles can stand in one row: all of a colour with different shapes, or the other way round.</summary>
    public static bool Match(IReadOnlyList<int> tiles)
    {
        if (tiles.Count <= 1) return true;
        if (tiles.Count > Kinds) return false;
        int colours = 0, shapes = 0;
        foreach (int t in tiles) { colours |= 1 << (t - 1) / Kinds; shapes |= 1 << (t - 1) % Kinds; }
        int a = System.Numerics.BitOperations.PopCount((uint)colours), b = System.Numerics.BitOperations.PopCount((uint)shapes);
        return a == 1 && b == tiles.Count || b == 1 && a == tiles.Count;
    }

    private static List<int> FreshCells(Board board) => [.. Enumerable.Range(0, Area * Size).Where(c => OnTable(c) && board.GetCount(c) > Fresh)];

    private static bool Fits(Board board, int cell, int tile, List<int> fresh)
    {
        if (!OnTable(cell) || board.GetCount(cell) > 0) return false;
        var across = LineThrough(board, cell, 1);
        var down = LineThrough(board, cell, Size);
        if (across.Count + down.Count == 0) return cell == Middle && board.GetCount(Middle) == 0;
        if (fresh.Count > 0)
        {
            // In one row with the others laid this turn, with no gap between them.
            bool row = fresh.All(across.Contains), column = fresh.All(down.Contains);
            if (!row && !column) return false;
        }
        return Match([tile, .. across.Select(c => TileAt(board, c))]) && Match([tile, .. down.Select(c => TileAt(board, c))]);
    }

    /// <summary>The empty cells beside a tile, or the middle of an empty table.</summary>
    private static List<int> Edge(Board board)
    {
        if (board.GetCount(Middle) == 0) return [Middle];
        var list = new List<int>();
        for (int c = 0; c < Area * Size; c++)
        {
            if (!OnTable(c) || board.GetCount(c) > 0) continue;
            foreach (int d in new[] { -1, 1, -Size, Size })
                if (OnTable(c + d) && (Math.Abs(d) > 1 || (c + d) / Size == c / Size) && board.GetCount(c + d) > 0) { list.Add(c); break; }
        }
        return list;
    }

    /// <summary>What the tiles laid this turn score.</summary>
    public static int Worth(Board board, IReadOnlyList<int> fresh)
    {
        if (fresh.Count == 0) return 0;
        var seen = new HashSet<(int, int)>();
        int score = 0;
        foreach (int c in fresh)
            foreach (int step in new[] { 1, Size })
            {
                var line = LineThrough(board, c, step);
                if (line.Count == 0 || !seen.Add((step, line.Append(c).Min()))) continue;
                score += line.Count + 1 + (line.Count + 1 == Kinds ? LineBonus : 0);
            }
        return Math.Max(1, score);
    }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        if (Swapping(board)) { foreach (int h in HandCells(board, player)) into.Add((-1, h)); return; }
        var fresh = FreshCells(board);
        var edge = Edge(board);
        foreach (int h in HandCells(board, player))
            foreach (int c in edge) if (Fits(board, c, board.GetCount(h), fresh)) into.Add((h, c));
    }

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        if (Swapping(board))
        {
            int picked = HandCells(board, player).Count(h => board.GetCount(h) > Fresh);
            if (picked > 0) yield return new GameAction($"Swap {(picked == 1 ? "this tile" : $"these {picked}")}", ThrowFrom + Random.Next(ThrowSeeds), 0, Primary: true);
            yield return new GameAction("Never mind", BackFrom, 0);
            yield break;
        }
        var fresh = FreshCells(board);
        if (fresh.Count > 0)
        {
            yield return new GameAction($"Done: {Points(Worth(board, fresh))}", DoneFrom, 0, Primary: true);
            yield return new GameAction("Take them back", BackFrom, 0);
        }
        else if (InBag(board) > 0) yield return new GameAction("Swap tiles", SwapFrom, 0);
        else yield return new GameAction("Pass", PassFrom, 0);
    }

    protected override bool AllowsHidden(Board board, Player player, int from, int to) => to == 0 && Swapping(board)
        && from >= ThrowFrom && from < ThrowFrom + ThrowSeeds && HandCells(board, player).Any(h => board.GetCount(h) > Fresh);

    protected override void Play(Board board, int from, int to, Player player)
    {
        if (from == -1) { board.SetCount(to, (board.GetCount(to) + Fresh) % (2 * Fresh)); return; }
        if (IsHand(from))
        {
            Set(board, to, Player.None, PieceType.Mark, board.GetCount(from) + Fresh);
            board.UndoMove(from);
            return;
        }
        switch (from)
        {
            case SwapFrom: board.SetCount(SwapCell, 1); return;
            case BackFrom:
                board.SetCount(SwapCell, 0);
                foreach (int h in HandCells(board, player)) board.SetCount(h, board.GetCount(h) % Fresh);
                foreach (int c in FreshCells(board))
                {
                    Set(board, Enumerable.Range(0, HandSize).Select(k => HandCell(player, k)).First(h => board.GetCount(h) == 0), player, PieceType.Pawn, TileAt(board, c));
                    board.UndoMove(c);
                }
                return;
            case DoneFrom:
                var fresh = FreshCells(board);
                int points = Worth(board, fresh);
                foreach (int c in fresh) board.SetCount(c, TileAt(board, c));
                board.SetCount(PassCell, 0);
                Draw(board, player);
                bool outNow = !HandCells(board, player).Any();
                board.SetCount(PointsCell(player), ScoreOf(board, player) + points + (outNow ? LineBonus : 0));
                if (outNow) { Finish(board); return; }
                break;
            case PassFrom:
                board.SetCount(PassCell, board.GetCount(PassCell) + 1);
                if (board.GetCount(PassCell) >= PlayersIn(board)) { Finish(board); return; }
                break;
            default:
                Throw(board, player, new Random(from));
                break;
        }
        SetTurn(board, After(board, player));
    }

    /// <summary>Draws in place of the tiles picked, then shuffles those back into the bag.</summary>
    private static void Throw(Board board, Player player, Random rng)
    {
        board.SetCount(SwapCell, 0);
        var picked = HandCells(board, player).Where(h => board.GetCount(h) > Fresh).ToList();
        var back = new List<int>();
        foreach (int h in picked.Take(InBag(board)))
        {
            int next = board.GetCount(NextCell);
            back.Add(TileAt(board, h));
            board.SetCount(h, board.GetCount(BagRow * Size + next));
            board.SetCount(NextCell, next + 1);
        }
        foreach (int h in HandCells(board, player)) board.SetCount(h, TileAt(board, h));
        int first = board.GetCount(NextCell) - back.Count;
        var bag = back.Concat(Enumerable.Range(first + back.Count, Tiles - first - back.Count).Select(i => board.GetCount(BagRow * Size + i))).ToList();
        int[] order = Shuffled(bag.Count, rng);
        for (int i = 0; i < bag.Count; i++) board.SetCount(BagRow * Size + first + i, bag[order[i]]);
        board.SetCount(NextCell, first);
        board.SetCount(PassCell, 0);
    }

    // ── The computer ────────────────────────────────────────────────

    private sealed record Lay(List<(int Hand, int Cell)> Steps, int Points);

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        var fresh = FreshCells(board);
        if (Swapping(board))
        {
            var some = HandCells(board, player).Where(h => board.GetCount(h) > Fresh).ToList();
            return some.Count > 0 ? Encode(ThrowFrom + Random.Next(ThrowSeeds), 0) : Encode(BackFrom, 0);
        }
        if (fresh.Count > 0) return Encode(DoneFrom, 0);

        var lays = Lays(board, player);
        if (lays.Count == 0)
        {
            if (InBag(board) == 0) return Encode(PassFrom, 0);
            // Keep the best start of a set and swap the rest.
            var hand = HandCells(board, player).ToList();
            var keep = Enumerable.Range(0, 2 * Kinds).Select(k => hand.Where(h => (k < Kinds ? (board.GetCount(h) - 1) / Kinds : (board.GetCount(h) - 1) % Kinds) == k % Kinds).DistinctBy(board.GetCount).ToList()).MaxBy(g => g.Count)!;
            var clicks = new List<int> { Encode(SwapFrom, 0) };
            clicks.AddRange(hand.Where(h => !keep.Contains(h)).DefaultIfEmpty(hand[0]).Take(InBag(board)).Select(h => Encode(-1, h)));
            clicks.Add(Encode(ThrowFrom + Random.Next(ThrowSeeds), 0));
            return Plan(board, player, clicks);
        }
        var ranked = lays.OrderByDescending(l => l.Points + Random.NextDouble() * 0.1).ToList();
        var best = difficulty switch { Difficulty.Easy => ranked[Random.Next(Math.Max(1, ranked.Count / 2))], Difficulty.Medium => ranked[0], _ => BestAgainstGuesses(board, player, ranked) };
        return Plan(board, player, [.. best.Steps.Select(s => Encode(s.Hand, s.Cell)), Encode(DoneFrom, 0)]);
    }

    /// <summary>The empty cells at the ends of the rows through the tiles laid so far.</summary>
    private static IEnumerable<int> Ends(Board board, List<int> cells) => Edge(board).Where(c => cells.All(x => x / Size == c / Size) || cells.All(x => x % Size == c % Size));

    /// <summary>How many of each tile a player can't see: in the bag or in other hands.</summary>
    private int[] Unseen(Board board, Player player)
    {
        var left = new int[Kinds * Kinds + 1];
        Array.Fill(left, Tiles / (Kinds * Kinds));
        for (int c = 0; c < Area * Size; c++) if (OnTable(c) && board.GetCount(c) > 0) left[TileAt(board, c)]--;
        foreach (int h in HandCells(board, player)) left[TileAt(board, h)]--;
        return left;
    }

    /// <summary>Every way to lay tiles in one turn, with what it scores.</summary>
    private static List<Lay> Lays(Board board, Player player)
    {
        var lays = new List<Lay>();
        var work = board.Clone();
        var seen = new HashSet<string>();
        var hand = Enumerable.Range(0, HandSize).Select(k => HandCell(player, k)).ToArray();
        void Extend(List<(int Hand, int Cell)> steps)
        {
            var cells = steps.Select(s => s.Cell).ToList();
            var places = steps.Count == 0 ? Edge(work) : [.. Ends(work, cells)];
            foreach (int h in hand)
            {
                int tile = work.GetCount(h);
                if (tile == 0 || steps.Count == 0 && hand.Any(o => o < h && work.GetCount(o) == tile)) continue;
                foreach (int c in places)
                {
                    if (!Fits(work, c, tile, cells)) continue;
                    work.SetCount(c, tile + Fresh);
                    work.SetCount(h, 0);
                    steps.Add((h, c));
                    if (seen.Add(string.Join(',', steps.Select(s => s.Cell * 40 + TileAt(work, s.Cell)).Order())))
                    {
                        lays.Add(new Lay([.. steps], Worth(work, [.. steps.Select(s => s.Cell)])));
                        Extend(steps);
                    }
                    steps.RemoveAt(steps.Count - 1);
                    work.SetCount(c, 0);
                    work.SetCount(h, tile);
                }
            }
        }
        Extend([]);
        return lays;
    }

    /// <summary>
    /// Hard: guesses the next player's hand a number of times from the tiles it can't see, and sets what a lay
    /// scores against the best answer to it. What stays in hand counts for a little too.
    /// </summary>
    private Lay BestAgainstGuesses(Board board, Player player, List<Lay> ranked)
    {
        var next = After(board, player);
        int held = HandCells(board, next).Count();
        int[] unseen = Unseen(board, player);
        var pool = Enumerable.Range(1, Kinds * Kinds).SelectMany(t => Enumerable.Repeat(t, Math.Max(0, unseen[t]))).ToArray();
        var guesses = Enumerable.Range(0, 8).Select(_ => Shuffled(pool.Length, Random).Take(held).Select(i => pool[i]).ToArray()).ToList();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var (best, bestValue) = (ranked[0], double.MinValue);
        foreach (var lay in ranked.Take(10))
        {
            if (clock.ElapsedMilliseconds > 700) break;
            var after = board.Clone();
            foreach (var (h, c) in lay.Steps) { after.SetCount(c, after.GetCount(h)); after.SetCount(h, 0); }
            var kept = HandCells(after, player).Select(h => TileAt(after, h)).ToArray();
            double value = lay.Points + (kept.Length > 0 ? LongestSet(kept) * 0.5 : 0);
            if (InBag(board) == 0) value += kept.Length == 0 ? LineBonus : 0;
            if (InBag(board) > 0 || kept.Length > 0)
            {
                double answers = 0;
                foreach (int[] guess in guesses)
                {
                    for (int k = 0; k < HandSize; k++) after.SetCount(HandCell(next, k), k < guess.Length ? guess[k] : 0);
                    answers += Lays(after, next).Select(l => l.Points).DefaultIfEmpty(0).Max();
                }
                value -= answers / guesses.Count * (PlayersIn(board) == 2 ? 1 : 0.6);
            }
            if (value > bestValue) (best, bestValue) = (lay, value);
        }
        return best;
    }

    // ── Words ───────────────────────────────────────────────────────

    protected override string? Hint(Board board, Player player, Func<Player, string> name) =>
        Swapping(board) ? "Click the tiles you want to swap. It uses up your turn."
        : FreshCells(board).Count > 0 ? "Lay more tiles in the same row, or press Done."
        : $"Pick a tile, then a place for it. {InBag(board)} left in the bag.";

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom && from < DealFrom + Seeds) return "Hands filled";
        if (IsHand(from)) return $"{char.ToUpperInvariant(NameOf(before.GetCount(from))[0])}{NameOf(before.GetCount(from))[1..]}";
        if (from == -1) return "Picked a tile to swap";
        if (from == DoneFrom) return $"{Points(Worth(before, FreshCells(before)))}{(StageOf(after) == Stage.Over ? $", and {LineBonus} for going out" : "")}";
        return from switch { BackFrom => "Took them back", SwapFrom => "Swapping…", PassFrom => "Pass", _ => "Swapped tiles" };
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => 4 * HandSize;
    public override int Rows(int size) => PointsRow + 1;
    public override bool HidesInformation => true;
    public override bool IsPrivate(int cell, PieceType piece) => IsHand(cell);
    public override bool IsSecret(int cell) => cell / Size is >= BagRow and < BagRow + 4;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("■", true);

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (OnTable(cell)) return count == 0 ? $"Row {cell / Size + 1}, column {cell % Size + 1}, empty" : $"{NameOf(count % Fresh)}, row {cell / Size + 1}, column {cell % Size + 1}{(count > Fresh ? ", laid this turn" : "")}";
        if (IsHand(cell)) return count == 0 && visible ? "Empty place in a hand" : visible ? $"In hand: {NameOf(count % Fresh)}{(count > Fresh ? ", to be swapped" : "")}" : "A tile in another hand";
        return cell / Size == PointsRow && owner != Player.None ? Counted.Of(count, "point") : "";
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (cell / Size == PointsRow) return owner == Player.None ? ("", "look-off") : ($"{count}", LookOf(owner));
        if (count == 0) return ("", OnTable(cell) || IsHand(cell) && owner != Player.None ? "" : "look-off");
        if (!visible) return ("?", LookOf(owner));
        int t = count % Fresh - 1;
        return ($"{"ROYGBP"[t / Kinds]}{Glyphs[t % Kinds]}", IsHand(cell) ? LookOf(owner) : "look-tile");
    }
}
