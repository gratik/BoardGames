using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Grumpy Donkey: load a beach donkey with a day's worth of seaside things until it has had enough, for 2 to 4, in
/// the manner of Buckaroo. Whoever makes it buck is out and the donkey starts again; the last one in wins, and so
/// does anyone who gets the very last thing on.
/// <para>
/// No dice and nothing hidden. The donkey's temper is the sum of the load (<see cref="LoadCost"/> a unit of weight),
/// how far it is out of balance (<see cref="TiltCost"/> a unit, side to side and front to back), and the jolt of
/// putting something down. It bucks when that is more than it will stand for today.
/// </para>
/// <para>
/// 16×16 grid. Row 0: the things still on the sand. Rows 1 and 2: the nine places on the donkey, two deep (three
/// across, from the tail to the neck). Row 3: the players' plates, row 4: who is out (1). Row 5: what it will
/// stand, the thing and the place picked, how often it has bucked, who made it and the last jolt.
/// </para>
/// </summary>
public sealed class GrumpyDonkeyRules(Random random) : TableGame(random)
{
    public GrumpyDonkeyRules() : this(new Random()) { }

    public const int Size = 16, Things = 12, Places = 9, Deep = 2;
    public const int BackCells = Size, PlateCells = 3 * Size, OutCells = 4 * Size, PatienceCell = 5 * Size, ThingCell = PatienceCell + 1, PlaceCell = PatienceCell + 2, BucksCell = PatienceCell + 3, BuckerCell = PatienceCell + 4, JoltCell = PatienceCell + 5;
    public const int LowerFrom = 5_000, PlainLower = 3;
    public const double LoadCost = 1.5, TiltCost = 5;

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] Variants = ["A different temper each game", "Easy-going donkey", "Touchy donkey", "The saddle is loaded first"];
    private const int Saddle = 4;

    /// <summary>What there is to load, by number from 1.</summary>
    public static readonly (string Name, int Weight)[] Load =
        [("", 0), ("sun hat", 1), ("beach ball", 1), ("stick of rock", 2), ("bucket and spade", 2), ("towel", 3), ("fishing net", 3), ("radio", 3), ("windbreak", 4), ("rubber ring", 4), ("deckchair", 5), ("picnic hamper", 5), ("crate of pop", 6)];

    public static readonly string[] PlaceNames = ["left, by the tail", "on its rump", "right, by the tail", "left side", "on the saddle", "right side", "left, by the neck", "on its neck", "right, by the neck"];

    public override GameType Type => GameType.GrumpyDonkey;
    protected override int GridSize => Size;
    protected override string DealLabel => "Fetch the donkey";

    // ── Where things lie ────────────────────────────────────────────

    public static int BackCell(int place, int level) => BackCells + level * Size + place;
    private static bool IsBack(int cell) => cell >= BackCells && cell < PlateCells && cell % Size < Places;
    public static int PlateCell(Player p) => PlateCells + (int)p - 1;
    public static int OutCell(Player p) => OutCells + (int)p - 1;
    public static bool IsOut(Board board, Player p) => board.GetCount(OutCell(p)) > 0;

    // ── Its temper ──────────────────────────────────────────────────

    /// <summary>What the donkey carries, for the rules and the computer alike.</summary>
    public struct Burden
    {
        public int Weight, Side, End, Left; // Left: a bit for each thing still on the sand
        public long Filled;                 // two bits a place: how many things are there
        public double Patience;
        public bool SaddleFirst;

        public readonly int At(int place) => (int)(Filled >> 2 * place & 3);
        public readonly bool Room(int place) => At(place) < Deep && (!SaddleFirst || Filled != 0 || place == Saddle);

        public readonly Burden With(int thing, int place)
        {
            var b = this;
            int w = Load[thing].Weight;
            b.Weight += w; b.Side += w * (place % 3 - 1); b.End += w * (place / 3 - 1);
            b.Left &= ~(1 << thing); b.Filled += 1L << 2 * place;
            return b;
        }

        public readonly int Tilt => Math.Abs(Side) + Math.Abs(End);
        public readonly double Temper => Weight * LoadCost + Tilt * TiltCost;
        /// <summary>How hard a jolt it would still stand.</summary>
        public readonly double Spare => Patience - Temper;
    }

    public static Burden Read(Board board)
    {
        var b = new Burden { Patience = board.GetCount(PatienceCell), SaddleFirst = board.Variant == 3 };
        for (int place = 0; place < Places; place++)
            for (int level = 0; level < Deep; level++)
                if (board.GetCount(BackCell(place, level)) is var t and > 0) b = b.With(t, place);
        for (int k = 0; k < Things; k++) if (board.GetCount(k) > 0) b.Left |= 1 << board.GetCount(k);
        return b;
    }

    /// <summary>The jolt of putting down a thing, let go <paramref name="digit"/> (0 just touching to 9) above its back.</summary>
    public static double Jolt(int thing, int digit) => digit * digit / 81.0 * (10 + 5 * Load[thing].Weight);

    /// <summary>The highest it can be let go from without a buck, or -1 if even the gentlest touch is too much.</summary>
    public static int Highest(Burden after, int thing)
    {
        int d = -1;
        while (d < 9 && Jolt(thing, d + 1) <= after.Spare) d++;
        return d;
    }

    // ── The deal and the moves ──────────────────────────────────────

    protected override void LayOut(Board board)
    {
        foreach (var p in Everyone(board)) Set(board, PlateCell(p), p, PieceType.King, 1);
        PutBack(board);
        board.SetCount(PatienceCell, 70);
    }

    private static void PutBack(Board board)
    {
        for (int place = 0; place < Places; place++) for (int level = 0; level < Deep; level++) board.UndoMove(BackCell(place, level));
        for (int k = 0; k < Things; k++) Set(board, k, Player.None, PieceType.Pawn, k + 1);
    }

    protected override void Deal(Board board, Random rng)
    {
        // Everything together, perfectly balanced, comes to 58.5.
        board.SetCount(PatienceCell, board.Variant switch { 1 => 76 + rng.Next(9), 2 => 44 + rng.Next(11), _ => 62 + rng.Next(17) });
        SetTurn(board, (Player)(rng.Next(PlayersIn(board)) + 1));
    }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        int thing = board.GetCount(ThingCell);
        for (int k = 0; k < Things; k++) if (board.GetCount(k) > 0 && board.GetCount(k) != thing) into.Add((-1, k));
        if (thing == 0) return;
        var b = Read(board);
        for (int place = 0; place < Places; place++)
            if (b.Room(place) && place != board.GetCount(PlaceCell) - 1) into.Add((-1, BackCell(place, b.At(place))));
    }

    /// <summary>The cell a thing would go to in the place picked, or -1.</summary>
    private static int Landing(Board board) => board.GetCount(ThingCell) > 0 && board.GetCount(PlaceCell) is var p and > 0 ? BackCell(p - 1, Read(board).At(p - 1)) : -1;

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        if (Landing(board) is not (var to and >= 0)) yield break;
        int thing = board.GetCount(ThingCell), high = Highest(Read(board).With(thing, to % Size), thing);
        yield return new GameAction($"Lower the {Load[thing].Name}", LowerFrom, to, Primary: true, Cell: to,
            Hand: new HandControl("lower", "Stop it in the green", Room(high), (high + 1) / 10.0, 0.2 + 0.025 * Load[thing].Weight, PlainLower, "Gently does it", "Oh dear…"), AtOnce: true);
    }

    protected override IEnumerable<int> SkillDestinations(Board board, Player player, int from) =>
        from > LowerFrom && from < LowerFrom + 10 && Landing(board) is var to and >= 0 ? [to] : [];

    protected override void Play(Board board, int from, int to, Player player)
    {
        if (from == -1)
        {
            if (IsBack(to)) board.SetCount(PlaceCell, to % Size + 1);
            else board.SetCount(ThingCell, board.GetCount(to));
            return;
        }
        int thing = board.GetCount(ThingCell);
        var after = Read(board).With(thing, to % Size);
        double jolt = Jolt(thing, from - LowerFrom);
        board.SetCount(ThingCell, 0);
        board.SetCount(PlaceCell, 0);
        board.SetCount(JoltCell, (int)Math.Round(jolt));
        if (jolt <= after.Spare)
        {
            board.UndoMove(thing - 1);
            Set(board, to, Player.None, PieceType.Pawn, thing);
            if (after.Left == 0) { board.SetCount(BuckerCell, 0); FinishFor(board, player); }
            else SetTurn(board, NextIn(board, player));
            return;
        }
        board.SetCount(BucksCell, board.GetCount(BucksCell) + 1);
        board.SetCount(BuckerCell, (int)player);
        board.SetCount(OutCell(player), 1);
        board.SetCount(PlateCell(player), 0);
        PutBack(board);
        var still = Everyone(board).Where(p => !IsOut(board, p)).ToList();
        if (still.Count == 1) FinishFor(board, still[0]); else SetTurn(board, NextIn(board, player));
    }

    private void FinishFor(Board board, Player winner)
    {
        foreach (var p in Everyone(board)) board.SetCount(PlateCell(p), p == winner ? 2 : board.GetCount(PlateCell(p)));
        Finish(board);
    }

    private Player NextIn(Board board, Player p)
    {
        do p = After(board, p); while (IsOut(board, p));
        return p;
    }

    /// <summary>2 for the winner, 1 for anyone still in, 0 for anyone out.</summary>
    public override int ScoreOf(Board board, Player player) => IsValidBoard(board) ? board.GetCount(PlateCell(player)) : 0;

    public override string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (!IsValidBoard(board) || StageOf(board) != Stage.Over) return null;
        var winner = name(Winners(board)[0]);
        return board.GetCount(BuckerCell) is var b and > 0 ? $"{name((Player)b)} was one too many for the donkey. {winner} wins." : $"Everything is on, and the donkey hasn't stirred! {winner} wins.";
    }

    // ── The computer ────────────────────────────────────────────────

    private static readonly double[]?[] Hands = new double[3 * 7][];

    /// <summary>How likely a hand of this level is to let go of a thing higher than this.</summary>
    private static double TooHigh(Difficulty difficulty, int thing, int highest)
    {
        if (highest < 0) return 1;
        int d = difficulty switch { Difficulty.Easy => 0, Difficulty.Medium => 1, _ => 2 }, w = Load[thing].Weight;
        var hand = Hands[d * 7 + w] ??= SteadyHand.Samples(1000, r => SteadyHand.Try(r, difficulty, w / 6.0));
        return SteadyHand.Above(hand, highest);
    }

    private static List<(int Thing, int Place, double Risk, Burden After)> Options(Burden b, Difficulty difficulty)
    {
        var list = new List<(int, int, double, Burden)>();
        for (int t = 1; t <= Things; t++)
        {
            if ((b.Left >> t & 1) == 0) continue;
            for (int p = 0; p < Places; p++)
                if (b.Room(p)) { var after = b.With(t, p); list.Add((t, p, TooHigh(difficulty, t, Highest(after, t)), after)); }
        }
        return list;
    }

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        var options = Options(Read(board), difficulty);
        var pick = difficulty switch
        {
            // Easy only half minds the balance; Medium does what is safest now; Hard also leaves the others as little as it can.
            Difficulty.Easy => options.MinBy(o => o.Risk + Random.NextDouble() * 1.5),
            Difficulty.Medium => options.MinBy(o => o.Risk * 10 + o.After.Tilt * 0.05 + Random.NextDouble() * 0.3),
            _ => options.Select(o => (Option: o, Value: (1 - o.Risk) * (1 - Chance(o.After, 3)))).MaxBy(o => o.Value + Random.NextDouble() * 1e-4).Option
        };
        var steps = new List<int>();
        if (board.GetCount(ThingCell) != pick.Thing) steps.Add(Encode(-1, pick.Thing - 1));
        int to = BackCell(pick.Place, Read(board).At(pick.Place));
        if (board.GetCount(PlaceCell) - 1 != pick.Place) steps.Add(Encode(-1, to));
        steps.Add(Encode(LowerFrom + SteadyHand.Try(Random, difficulty, Load[pick.Thing].Weight / 6.0), to));
        return Plan(board, player, steps);
    }

    /// <summary>About how likely the player to load is to come out on top, looking a few turns on at the likeliest choices.</summary>
    private static double Chance(Burden b, int depth)
    {
        if (b.Left == 0) return 0; // the one before got the last thing on
        var options = Options(b, Difficulty.Hard);
        if (options.Count == 0) return 0;
        if (depth == 0) return (1 - options.Min(o => o.Risk)) * 0.5;
        double best = 0;
        // Of all the safe choices, the ones that leave the donkey crossest are the ones to look at.
        foreach (var o in options.OrderBy(o => Math.Round(o.Risk, 1)).ThenBy(o => o.After.Spare).Take(depth == 3 ? 10 : 5))
            best = Math.Max(best, (1 - o.Risk) * (1 - Chance(o.After, depth - 1)));
        return best;
    }

    // ── Words ───────────────────────────────────────────────────────

    private static string Room(int highest) => highest switch { < 0 => "This will be too much", 0 => "Barely a hair to spare", < 3 => "Very gently", < 6 => "Gently", _ => "Plenty to spare" };

    /// <summary>How the donkey looks, by how much of its patience is gone.</summary>
    public static string Mood(Burden b) => (b.Temper / Math.Max(1, b.Patience)) switch { < 0.3 => "dozing", < 0.55 => "awake", < 0.75 => "grumpy", < 0.9 => "very cross", _ => "about to blow" };

    private static string Lean(Burden b)
    {
        var parts = new List<string>();
        if (b.Side != 0) parts.Add($"{Math.Abs(b.Side)} to the {(b.Side < 0 ? "left" : "right")}");
        if (b.End != 0) parts.Add($"{Math.Abs(b.End)} to the {(b.End < 0 ? "tail" : "neck")}");
        return parts.Count == 0 ? "evenly loaded" : "leaning " + string.Join(" and ", parts);
    }

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        var b = Read(board);
        int thing = board.GetCount(ThingCell);
        string donkey = $"The donkey is {Mood(b)} and {Lean(b)}.";
        if (thing == 0) return $"Pick something from the sand. {donkey}";
        string what = char.ToUpperInvariant(Load[thing].Name[0]) + Load[thing].Name[1..] + $", weight {Load[thing].Weight}";
        if (Landing(board) is not (var to and >= 0)) return $"{what}. {(b.SaddleFirst && b.Filled == 0 ? "The first thing goes on the saddle: click it." : "Now click where it goes on the donkey.")} {donkey}";
        var after = b.With(thing, to % Size);
        return $"{what}, {PlaceNames[to % Size]}: that leaves it {Lean(after)}. {Room(Highest(after, thing))}.";
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom) return "Fetched the donkey";
        if (from == -1) return IsBack(to) ? $"Chose {PlaceNames[to % Size]}" : $"Picked up the {Load[before.GetCount(to)].Name}";
        string s = $"The {Load[before.GetCount(ThingCell)].Name}, {PlaceNames[to % Size]}";
        return after.GetCount(BucksCell) > before.GetCount(BucksCell) ? $"{s}: it bucked!" : s;
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => Things;
    public override int Rows(int size) => 4;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("🫏", false);

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (IsBack(cell)) return $"On the donkey, {PlaceNames[cell % Size]}{(cell / Size == 2 ? ", on top" : "")}: {(count > 0 ? Load[count].Name : "nothing")}";
        if (piece == PieceType.None) return "";
        return cell < Things ? $"{Load[count].Name}, weight {Load[count].Weight}" : $"Player {(int)owner} is {(count == 0 ? "out" : "in")}";
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (IsBack(cell)) return (count > 0 ? Load[count].Name : "·", count > 0 ? "look-tile" : "look-note");
        if (piece == PieceType.None) return ("", "look-off");
        return cell < Things ? ($"{Load[count].Name} {Load[count].Weight}", "look-tile") : (count == 0 ? "out" : "in", LookOf(owner));
    }
}
