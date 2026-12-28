using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// The shared part of the rummies played with 106 numbered tiles on racks (Okey and Remi pe tablă): fourteen tiles
/// each and fifteen for the first player, who only discards; then take the last discard or draw, and discard one,
/// round to the right. A player whose hand is finished says so with the last discard. Tiles alike share a number (see
/// <see cref="TileMelds"/>), and <see cref="Joker"/> is the tile without a number.
/// <para>
/// The last discard of seat s lies in place s of the table. <see cref="CardTable.Where"/> counts how many of each tile
/// have been discarded.
/// </para>
/// </summary>
public abstract class RackRummyRules(Random random) : CardRules(random)
{
    public const int Joker = 52, DrawStage = 1, DiscardStage = 2;
    /// <summary>Codes: draw from the stock, take the last discard, show the tile like the one turned up, finish (plus the tile discarded).</summary>
    public const int Draw = 110, TakeDiscard = 111, Show = 112, CallOff = 113, Finish = 200;
    private const int ActedAt = CardTable.Free, UnderAt = CardTable.Free + 1, WonAt = CardTable.Free + 5, WonHowAt = CardTable.Free + 6, WonByAt = CardTable.Free + 7, TookAt = CardTable.Free + 8, CalledOffAt = CardTable.Free + 9;

    public override Pack Pack => Pack.Tiles;
    protected override bool PlaysWith(int players) => players is >= 2 and <= 4;
    protected override string DealLabel => "🀫 Mix the tiles and deal";
    protected override bool MayHold(CardTable t, int seat, int card) => true;

    // ── What a game provides ────────────────────────────────────────

    /// <summary>Whether a tile is wild.</summary>
    public abstract bool IsWild(CardTable t, int tile);
    /// <summary>The numbered tile a tile counts as.</summary>
    protected virtual int Counts(CardTable t, int tile) => tile;
    /// <summary>What a finished hand of fourteen is worth from each other player, with the kind of hand; 0 if it isn't finished.</summary>
    protected abstract (int Points, int Kind) Worth(CardTable t, IReadOnlyList<int> hand, int discard);
    protected abstract string KindWord(int kind);
    /// <summary>What showing the tile like the one turned up is worth from each other player.</summary>
    protected abstract int ShowPoints { get; }
    protected abstract void Pay(CardTable t, int seat, int points);
    /// <summary>Whether the seat to move may call the deal off, before its first discard.</summary>
    protected virtual bool MayCallOff(CardTable t) => false;
    /// <summary>Whether the seat to move took a discard this turn, rather than drawing.</summary>
    protected static bool TookDiscard(CardTable t) => t.Numbers[TookAt] == 1;
    /// <summary>Whether a seat has left the game, in a rule set where players do.</summary>
    protected virtual bool HasLeft(CardTable t, int seat) => false;

    // ── The deal ────────────────────────────────────────────────────

    protected override void DealHand(CardTable t, Random rng)
    {
        var tiles = Shuffle(Enumerable.Range(0, 106).Select(k => k >= 104 ? Joker : k % 52), rng);
        int turned = tiles.FindLastIndex(k => k != Joker);
        t.Turned = tiles[turned];
        tiles.RemoveAt(turned);
        SeatOut(t);
        int first = t.Next(t.Dealer), seat = first;
        do { t.Hands[seat].AddRange(Take(tiles, seat == first ? 15 : 14)); seat = t.Next(seat); } while (seat != first);
        t.Stock.AddRange(tiles);
        t.Stage = DiscardStage;
        t.Turn = first;
    }

    private void SeatOut(CardTable t)
    {
        var left = Enumerable.Range(0, t.Players).Where(s => HasLeft(t, s)).Take(2).ToList();
        if (left.Count == 1) t.Aside = left[0];
        else if (left.Count == 2) t.SetAside(left[0], left[1]);
    }

    /// <summary>Whoever plays before a seat.</summary>
    private static int Before(CardTable t, int seat)
    {
        do seat = (seat + t.Players - 1) % t.Players; while (t.IsAside(seat));
        return seat;
    }

    /// <summary>A deal called off is dealt again by the same player.</summary>
    protected override int NextDealer(CardTable t) => t.Numbers[CalledOffAt] > 0 ? t.Dealer : t.Next(t.Dealer);

    protected override int SortKey(CardTable t, int card) => IsWild(t, card) ? 10_000 : Counts(t, card) is var c ? Card.Suit(c) * 100 + Card.Rank(c) : 0;

    public (List<int> Tiles, int Wild) Split(CardTable t, IEnumerable<int> hand)
    {
        var tiles = new List<int>(15);
        int wild = 0;
        foreach (int k in hand) if (IsWild(t, k)) wild++; else tiles.Add(Counts(t, k));
        return (tiles, wild);
    }

    private static List<int> Without(IEnumerable<int> hand, int tile) { var rest = hand.ToList(); rest.Remove(tile); return rest; }

    // ── A turn ──────────────────────────────────────────────────────

    /// <summary>The discard the seat to move may take: the last player's.</summary>
    public static int Offered(CardTable t) => t.Table[Before(t, t.Turn)];
    protected static bool FirstTurn(CardTable t) => (t.Numbers[ActedAt] >> t.Turn & 1) == 0;

    /// <summary>The discard that finishes a hand of fifteen for the most points, or −1.</summary>
    public int Finisher(CardTable t)
    {
        var hand = t.Hands[t.Turn];
        int best = -1, points = 0;
        foreach (int tile in hand.Distinct())
            if (Worth(t, Without(hand, tile), tile).Points is var p && p > points) (best, points) = (tile, p);
        return best;
    }

    public override IReadOnlyList<int> Moves(CardTable t)
    {
        var moves = new List<int>(18);
        if (FirstTurn(t) && t.Hands[t.Turn].Contains(t.Turned)) moves.Add(Show);
        if (MayCallOff(t)) moves.Add(CallOff);
        if (t.Stage == DrawStage)
        {
            if (t.Stock.Count > 0) moves.Add(Draw);
            if (Offered(t) >= 0) moves.Add(TakeDiscard);
            return moves;
        }
        if (Finisher(t) is >= 0 and var tile) moves.Add(Finish + tile);
        moves.AddRange(t.Hands[t.Turn].Distinct());
        return moves;
    }

    public override void Play(CardTable t, int code)
    {
        int seat = t.Turn, previous = Before(t, seat);
        switch (code)
        {
            case Show:
                t.Numbers[ActedAt] |= 1 << seat;
                Pay(t, seat, ShowPoints);
                t.Plates[seat] = CardWords.Plate("points", ShowPoints);
                if (Winner(t) != -1) End(t);
                return;
            case CallOff:
                t.Numbers[CalledOffAt] = seat + 1;
                t.Open |= 1 << seat; // the doubles are shown
                End(t);
                return;
            case Draw:
                t.Numbers[TookAt] = 0;
                t.Hands[seat].AddRange(Take(t.Stock, 1));
                break;
            case TakeDiscard:
                t.Numbers[TookAt] = 1;
                t.Where[t.Table[previous]]--;
                t.Hands[seat].Add(t.Table[previous]);
                t.Table[previous] = t.Numbers[UnderAt + previous] - 1;
                t.Numbers[UnderAt + previous] = 0;
                break;
            default:
                Discard(t, seat, code);
                return;
        }
        t.Stage = DiscardStage;
    }

    private void Discard(CardTable t, int seat, int code)
    {
        int tile = code >= Finish ? code - Finish : code;
        t.Hands[seat].Remove(tile);
        t.Where[tile]++;
        t.Numbers[UnderAt + seat] = t.Table[seat] + 1;
        t.Table[seat] = tile;
        t.Numbers[ActedAt] |= 1 << seat;
        if (code >= Finish)
        {
            var (points, kind) = Worth(t, t.Hands[seat], tile);
            Pay(t, seat, points);
            t.Plates[seat] = CardWords.Plate("out", points);
            t.Numbers[WonAt] = points;
            t.Numbers[WonHowAt] = kind;
            t.Numbers[WonByAt] = seat + 1;
            t.Open = (1 << t.Players) - 1;
            End(t);
            return;
        }
        t.Turn = t.Next(seat);
        t.Stage = DrawStage;
        if (t.Stock.Count == 0) End(t); // the last tile has been drawn and nobody is out
    }

    private void End(CardTable t)
    {
        t.Stage = DealStage;
        SeatOut(t);
        t.Turn = NextDealer(t);
    }

    // ── Words ───────────────────────────────────────────────────────

    protected override int? ButtonCell(CardTable t, int code) => code switch
    {
        Draw => CardTable.StockCell,
        TakeDiscard => CardTable.TableCell(Before(t, t.Turn)),
        Show => CardTable.TurnedCell,
        _ => null,
    };

    protected override bool IsMain(CardTable t, int code) => code >= Finish;

    protected override string Label(CardTable t, int code) => code switch
    {
        Draw => "Draw a tile",
        TakeDiscard => $"Take the {Name(Offered(t))}",
        Show => $"Show your {Name(t.Turned)}",
        CallOff => "Call the deal off: three doubles",
        _ => $"🏁 Finish, discarding the {Name(code - Finish)}",
    };

    protected override string Tell(CardTable before, CardTable after, int code) => code switch
    {
        Draw => "draws a tile",
        TakeDiscard => $"takes the {Name(Offered(before))}",
        Show => $"shows a {Name(before.Turned)}",
        CallOff => "calls the deal off",
        >= Finish => $"discards the {Name(code - Finish)} and is out",
        _ => $"discards the {Name(code)}",
    };

    protected override string HandText(CardTable t, Func<int, string> name) =>
        t.Numbers[CalledOffAt] is > 0 and var off ? $"{Capital(name(off - 1))} had three doubles and called the deal off."
        : t.Numbers[WonByAt] is > 0 and var who ? $"{Capital(name(who - 1))} went out with {KindWord(t.Numbers[WonHowAt])}, for {t.Numbers[WonAt]} from each of the {(Partners(t) ? "other side" : "others")}."
        : t.Stock.Count == 0 && t.HandNo > 0 ? "The tiles ran out, and nobody scored." : "";

    protected override string Prompt(CardTable t, Func<int, string> name) =>
        t.Stage == DrawStage ? $"Draw a tile{(Offered(t) >= 0 ? $" or take the {Name(Offered(t))}" : "")}."
        : Finisher(t) >= 0 ? "You can finish!" : "Discard a tile.";

    protected override string? TableWord(int slot) => $"discarded by {Seat(slot)}";

    // ── The computer ────────────────────────────────────────────────

    /// <summary>How many tiles short of finished a hand must be for the computer to call the deal off.</summary>
    protected virtual int PoorHand => 5;

    protected int Distance(CardTable t, IEnumerable<int> hand) => Split(t, hand) is var (tiles, wild) ? TileMelds.Distance(tiles, wild) : 14;

    protected override double Value(CardTable t, int seat) => t.Score(seat) - Enumerable.Range(0, t.Players).Where(s => s != seat).Average(s => t.Score(s));

    /// <summary>How well tiles go with the others in a hand: likes in other colours and neighbours in their own.</summary>
    private static double Company(IReadOnlyList<int> tiles)
    {
        double sum = 0;
        for (int i = 0; i < tiles.Count; i++)
            for (int j = i + 1; j < tiles.Count; j++)
            {
                int a = tiles[i], b = tiles[j], gap = Math.Abs(a % 13 - b % 13);
                if (a / 13 != b / 13) sum += gap == 0 ? 1 : 0;
                else sum += gap switch { 0 => 0.3, 1 => 1.1, 2 => 0.6, 12 => 0.8, _ => 0 };
            }
        return sum;
    }

    protected override int Policy(CardTable t, IReadOnlyList<int> moves, Random rng) => Choose(t, moves, rng, careful: false);

    /// <summary>
    /// Easy draws and finishes as Medium does, but half its discards are any tile that isn't wild. With every move
    /// left to chance nobody ever finished a hand, and a game between Easy players hardly ever ended.
    /// </summary>
    protected override int Easy(CardTable t, IReadOnlyList<int> moves)
    {
        if (t.Stage != DiscardStage || moves.Any(m => m >= Show) || Random.Next(2) == 0) return Policy(t, moves, Random);
        var plain = moves.Where(m => !IsWild(t, m)).ToList();
        return plain.Count > 0 ? base.Easy(t, plain) : moves[0];
    }

    protected override IReadOnlyList<int> Candidates(CardTable t, IReadOnlyList<int> moves, Random rng) => [Choose(t, moves, rng, careful: true)];

    private int Choose(CardTable t, IReadOnlyList<int> moves, Random rng, bool careful)
    {
        var hand = t.Hands[t.Turn];
        if (moves.Contains(Show)) return Show;
        if (moves.Contains(CallOff) && Distance(t, hand) >= PoorHand) return CallOff;
        if (moves.FirstOrDefault(m => m >= Finish) is > 0 and var finish) return finish;
        if (t.Stage == DrawStage)
        {
            if (!moves.Contains(TakeDiscard)) return Draw;
            if (!moves.Contains(Draw)) return TakeDiscard;
            int offered = Offered(t);
            if (IsWild(t, offered)) return TakeDiscard;
            int now = Distance(t, hand), with = BestDiscard(t, [.. hand, offered], rng, false).Distance;
            return with < now ? TakeDiscard : Draw;
        }
        return BestDiscard(t, hand, rng, careful).Tile;
    }

    /// <summary>The tile a hand of fifteen misses least, and how far from finished that leaves it.</summary>
    private (int Tile, int Distance) BestDiscard(CardTable t, IReadOnlyList<int> hand, Random rng, bool careful)
    {
        var options = hand.Distinct().Where(k => !IsWild(t, k)).Select(tile =>
        {
            var rest = Without(hand, tile);
            var (tiles, wild) = Split(t, rest);
            return (Tile: tile, Tiles: tiles, Wild: wild, Distance: TileMelds.Distance(tiles, wild), Company: Company(tiles) + rng.NextDouble() * 0.01);
        }).ToList();
        if (options.Count == 0) return (hand[0], 0);
        int near = options.Min(o => o.Distance);
        var best = options.Where(o => o.Distance == near).OrderByDescending(o => o.Company).ToList();
        if (!careful || best.Count == 1 || near == 0) return (best[0].Tile, near);
        // Count the tiles still about that would bring each hand nearer, and don't hand the next player a tile for nothing.
        var pick = best.Take(5).MaxBy(o => Helpful(t, hand, o.Tiles, o.Wild, near) + o.Company * 0.15 - (t.Where[o.Tile] == 0 ? 0.3 : 0));
        return (pick.Tile, near);
    }

    private double Helpful(CardTable t, IReadOnlyList<int> hand, List<int> tiles, int wild, int near)
    {
        double sum = 0;
        for (int k = 0; k < TileMelds.Kinds; k++)
        {
            int left = 2 - t.Where[k] - hand.Count(h => h == k) - (t.Turned == k ? 1 : 0);
            if (left <= 0) continue;
            // With k in hand a tile can go: fifteen tiles, one of which may be left out.
            tiles.Add(k);
            if (TileMelds.Fits(tiles, wild + near - 1, near) || TileMelds.Pairs(tiles, wild) >= 8 - near) sum += left;
            tiles.RemoveAt(tiles.Count - 1);
        }
        return sum;
    }
}

/// <summary>
/// Okey, Turkey's tile rummy, by Pagat's rules:
/// <list type="bullet">
/// <item>A tile is turned up. The next one of its colour (after 13, the 1) is the <em>okey</em>, and both of those are
/// wild. The two tiles without a number stand for the okey's own number, and aren't wild.</item>
/// <item>Finish with fourteen tiles in sets and runs, or in seven pairs.</item>
/// <item>Everybody starts with 20 points. A finish costs each of the others 2, or 4 with seven pairs or when the last
/// discard is an okey. Showing the tile like the one turned up, before a first turn is over, costs them 1.</item>
/// <item>When a score reaches 0 the game is over, and the most points win.</item>
/// </list>
/// In two later rule sets four play as partners with one score a side, or players without points leave and the rest go on.
/// </summary>
public sealed class OkeyRules(Random random) : RackRummyRules(random)
{
    public OkeyRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] Variants = ["From 20 points", "From 10 points", "From 20 points, one colour doubles", "Partners share 20 points (for four)", "Players without points leave, the last one in wins"];
    private const int Plain = 0, SevenPairs = 1, OkeyOut = 2, OneColour = 3, Pairs = 3, Leaving = 4;

    public override GameType Type => GameType.Okey;
    private static int Start(CardTable t) => t.Variant == 1 ? 10 : 20;

    /// <summary>In partners each seat keeps its side's score.</summary>
    protected override bool Partners(CardTable t) => t.Variant == Pairs && t.Players == 4;
    protected override bool HasLeft(CardTable t, int seat) => t.Variant == Leaving && t.Score(seat) <= 0;

    /// <summary>The wild tile: the next after the one turned up, in its colour.</summary>
    public static int Okey(CardTable t) => t.Turned / 13 * 13 + (t.Turned % 13 + 1) % 13;
    public override bool IsWild(CardTable t, int tile) => tile == Okey(t);
    protected override int Counts(CardTable t, int tile) => tile == Joker ? Okey(t) : tile;
    protected override int ShowPoints => 1;

    protected override void DealHand(CardTable t, Random rng)
    {
        if (t.HandNo == 1) for (int s = 0; s < t.Players; s++) t.SetScore(s, Start(t));
        base.DealHand(t, rng);
    }

    protected override (int Points, int Kind) Worth(CardTable t, IReadOnlyList<int> hand, int discard)
    {
        var (tiles, wild) = Split(t, hand);
        bool pairs = TileMelds.Pairs(tiles, wild) >= 7;
        if (!pairs && !TileMelds.Fits(tiles, wild)) return (0, 0);
        bool okey = IsWild(t, discard), single = t.Variant == 2 && tiles.Select(k => k / 13).Distinct().Count() == 1;
        int points = okey || pairs ? 4 : 2;
        return (single ? points * 2 : points, single ? OneColour : okey ? OkeyOut : pairs ? SevenPairs : Plain);
    }

    protected override string KindWord(int kind) => kind switch { SevenPairs => "seven pairs", OkeyOut => "an okey as the last discard", OneColour => "a hand of one colour", _ => "sets and runs" };

    protected override void Pay(CardTable t, int seat, int points)
    {
        for (int s = 0; s < t.Players; s++) if (s != seat && !t.IsAside(s) && !(Partners(t) && s % 2 == seat % 2)) t.AddScore(s, -points);
    }

    protected override int Winner(CardTable t)
    {
        if (t.HandNo == 0) return -1;
        var scores = Enumerable.Range(0, t.Players).Select(t.Score).ToList();
        if (t.Variant == Leaving) return scores.Count(s => s > 0) == 1 ? scores.FindIndex(s => s > 0) : -1;
        if (scores.Min() > 0) return -1;
        if (Partners(t)) return scores[0] > scores[1] ? 0 : 1;
        int top = scores.Max();
        return scores.Count(s => s == top) > 1 ? -2 : scores.IndexOf(top);
    }

    protected override string ScoreText(CardTable t, Func<int, string> name) =>
        t.HandNo == 0 ? "" : Partners(t) ? $"Points left: {name(0)} and {name(2)} {t.Score(0)}, {name(1)} and {name(3)} {t.Score(1)}." : $"Points left: {string.Join(", ", Enumerable.Range(0, t.Players).Select(s => $"{name(s)} {(HasLeft(t, s) ? "out" : t.Score(s))}"))}.";

    protected override string Prompt(CardTable t, Func<int, string> name) => $"The {Name(Okey(t))} is wild. {base.Prompt(t, name)}";
}

/// <summary>
/// Remi pe tablă, Romania's tile rummy played on the rack, by the rules of Remi-Online:
/// <list type="bullet">
/// <item>The two jokers are wild. The tile turned up is the <em>atu</em>: a player dealt its twin may show it, for 100
/// from each of the others.</item>
/// <item>A finished hand of sets and runs is worth 250 from each, 200 with a joker in it and 150 with two. All in two
/// colours, all from 1 to 7, or all from 8 to 1 it is worth 500 (400, 300), and all in one colour 1,000 (900, 800).
/// Seven pairs are worth 1,000, and a mosaic, the numbers 1 to 13 and another 1 in any colours, 250.</item>
/// <item>Finishing by discarding a joker is worth 500, or 1,000 with one of the better hands.</item>
/// <item>Eight tiles of one number, the <em>grand careu</em>, are worth 1,000 whatever the other six are.</item>
/// <item>A player with three doubles, dealt or with the first tile drawn, may call the deal off.</item>
/// </list>
/// The first to the target wins.
/// </summary>
public sealed class RemiRules(Random random) : RackRummyRules(random)
{
    public RemiRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] Variants = ["To 1,000 points", "To 2,500 points"];
    private const int Simple = 0, Mosaic = 1, TwoColours = 2, Minor = 3, Major = 4, Doubles = 5, OneColour = 6, GrandCareu = 7;

    public override GameType Type => GameType.Remi;
    private static int Target(CardTable t) => t.Variant == 1 ? 2500 : 1000;
    public override bool IsWild(CardTable t, int tile) => tile == Joker;
    protected override int ShowPoints => 100;

    /// <summary>
    /// Three pairs of tiles alike, dealt or completed by the first tile from the stock. Jokers and the atu's twin
    /// don't count, and a discard taken doesn't help.
    /// </summary>
    protected override bool MayCallOff(CardTable t) => FirstTurn(t) && !(t.Stage == DiscardStage && TookDiscard(t))
        && t.Hands[t.Turn].Where(k => k != Joker && k != t.Turned).GroupBy(k => k).Count(g => g.Count() == 2) >= 3;

    protected override (int Points, int Kind) Worth(CardTable t, IReadOnlyList<int> hand, int discard)
    {
        var (tiles, wild) = Split(t, hand);
        bool free = discard == Joker;
        (int Points, int Kind) best = (0, 0);
        void Try(bool fits, int points, int kind) { if (fits && points > best.Points) best = (points, kind); }
        Try(TileMelds.Pairs(tiles, wild) >= 7, 1000, Doubles);
        int alike = tiles.Count == 0 ? 0 : tiles.GroupBy(k => k % 13).Max(g => g.Count());
        Try(alike + wild >= 8, free ? 1000 : 1000 - 100 * Math.Clamp(8 - alike, 0, 2), GrandCareu);
        Try(IsMosaic(tiles), free ? 500 : 250, Mosaic);
        if (best.Points == 1000 || !TileMelds.Fits(tiles, wild)) return best;
        int colours = tiles.Select(k => k / 13).Distinct().Count();
        int less = 100 * wild;
        Try(true, free ? 500 : 250 - less / 2, Simple);
        Try(colours <= 2, free ? 1000 : 500 - less, TwoColours);
        Try(tiles.All(k => k % 13 < 7), free ? 1000 : 500 - less, Minor);
        Try(tiles.All(k => k % 13 is 0 or >= 7), free ? 1000 : 500 - less, Major);
        Try(colours == 1, free ? 1000 : 1000 - less, OneColour);
        return best;
    }

    /// <summary>The numbers 1 to 13 and one more 1, in any colours, with jokers for any that are missing.</summary>
    public static bool IsMosaic(IReadOnlyList<int> tiles) => tiles.GroupBy(k => k % 13).All(g => g.Count() <= (g.Key == 0 ? 2 : 1));

    protected override string KindWord(int kind) => kind switch
    {
        Mosaic => "a mosaic", TwoColours => "a hand of two colours", Minor => "a minor hand, 1 to 7", Major => "a major hand, 8 to 1",
        Doubles => "seven doubles", OneColour => "a hand of one colour", GrandCareu => "a grand careu, eight of a number", _ => "sets and runs",
    };

    protected override void Pay(CardTable t, int seat, int points)
    {
        for (int s = 0; s < t.Players; s++) t.AddScore(s, s == seat ? points * (t.Players - 1) : -points);
    }

    protected override int Winner(CardTable t)
    {
        int top = Enumerable.Range(0, t.Players).Max(t.Score);
        return top >= Target(t) ? Enumerable.Range(0, t.Players).First(s => t.Score(s) == top) : -1;
    }

    protected override string ScoreText(CardTable t, Func<int, string> name) =>
        t.HandNo == 0 ? "" : $"Score: {string.Join(", ", Enumerable.Range(0, t.Players).Select(s => $"{name(s)} {t.Score(s)}"))}.";
}
