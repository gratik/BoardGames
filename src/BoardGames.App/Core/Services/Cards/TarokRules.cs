using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Slovenian Tarok for three, as Pagat gives it:
/// <list type="bullet">
/// <item>54 cards: eight in each suit, and 22 taroks, trumps from I (the pagat) to XXI (the mond) and the fool (škis).
/// Sixteen each and six in the talon.</item>
/// <item>The highest bidder plays alone: three, two or one take that many cards of the talon, beggar is to take no
/// trick, and solo without leaves the talon alone. If all pass, everyone plays klop, to take few points.</item>
/// <item>Follow suit; if you can't, you must play a tarok. When fool, mond and pagat meet, the pagat wins.</item>
/// <item>Kings and the three great taroks are worth 5, queens 4, knights 3, jacks 2, the rest 1, counted in threes:
/// 70 in all, and 36 win.</item>
/// </list>
/// Card points are kept in thirds, so that a card alone is worth (3 × its value − 2) and the pack 210.
/// </summary>
public sealed class TarokRules(Random random) : SoloRules(random)
{
    public TarokRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [3];
    public static readonly string[] Variants = ["6 deals", "12 deals", "24 deals"];
    public const int PickStage = 4;
    /// <summary>Contracts, lowest first; klop is what's left when all pass. A bid is <see cref="SoloRules.Pass"/> + the contract.</summary>
    public const int Klop = 0, Three = 1, Two = 2, One = 3, Beggar = 4, Without = 5;
    public const int PickSet = 110;
    public const int Pagat = CardWords.FirstTarot, Mond = Pagat + 20, Skis = Pagat + 21;
    /// <summary>Where the talon lies open on the table while the lone player picks from it.</summary>
    public const int TalonSlot = 4;
    private const int PassedAt = Own, GainAt = Own + 1, DiffAt = Own + 2, BonusAt = Own + 3, LastAt = Own + 4, BuriesAt = Own + 5;
    private static readonly int[] AllCards = BuildPack();

    private static int[] BuildPack()
    {
        var pack = new List<int>();
        for (int s = 0; s < 4; s++)
        {
            pack.AddRange((s is 1 or 2 ? [4, 3, 2, 1] : new[] { 7, 8, 9, 10 }).Select(r => Card.Of(s, r)));
            pack.AddRange([Card.Of(s, 11), CardWords.FirstKnight + s, Card.Of(s, 12), Card.Of(s, 13)]);
        }
        pack.AddRange(Enumerable.Range(Pagat, 22));
        return [.. pack];
    }

    public override GameType Type => GameType.Tarok;
    public override Pack Pack => Pack.Tarock;
    protected override bool PlaysWith(int players) => players == 3;
    protected override IReadOnlyList<int> PackCards => AllCards;
    public override int Deals(CardTable t) => t.Variant switch { 1 => 12, 2 => 24, _ => 6 };
    protected override int TalonSize => 3; // at most; see Call
    public override int Trumps(CardTable t) => 4;
    protected override int SuitOf(CardTable t, int card) => CardWords.IsTarot(card) ? 4 : CardWords.IsKnight(card) ? card - CardWords.FirstKnight : Card.Suit(card);
    public override int Strength(CardTable t, int card) => CardWords.IsTarot(card) ? card - Pagat + 1 : Order(card);
    /// <summary>A suit card's place among its eight, from 1.</summary>
    private static int Order(int card) => CardWords.IsKnight(card) ? 6 : Card.Rank(card) switch { 13 => 8, 12 => 7, 11 => 5, var r and >= 7 => r - 6, var r => 5 - r };

    /// <summary>What a card is worth: 5 for a king, the fool, the mond and the pagat, down to 1.</summary>
    public static int Worth(int card) => card is Pagat or Mond or Skis ? 5 : CardWords.IsTarot(card) ? 1 : Order(card) switch { 8 => 5, 7 => 4, 6 => 3, 5 => 2, _ => 1 };
    public override int Points(CardTable t, int card) => Worth(card) * 3 - 2;
    private static int Whole(int thirds) => (thirds + 1) / 3;
    protected override string PointWord(int points) => Whole(points) == 0 ? "nothing" : Count(Whole(points), "point");
    protected override bool Avoids(CardTable t, int seat) => t.Stage == PlayStage && (Declarer(t) < 0 || Contract(t) == Beggar && seat == Declarer(t));
    private static bool Negative(CardTable t) => Contract(t) is Klop or Beggar;

    protected override void DealHand(CardTable t, Random rng)
    {
        var pack = Shuffle(AllCards, rng);
        for (int k = 1; k <= 3; k++) t.Hands[(t.Dealer + k) % 3].AddRange(Take(pack, 16));
        t.Stock.AddRange(pack);
        t.Stage = BidStage;
        t.Turn = t.Next(t.Dealer);
    }

    private static int Seniority(CardTable t, int seat) => (seat - t.Dealer + 2) % 3; // 0 for the player after the dealer

    protected override IReadOnlyList<int> Calls(CardTable t)
    {
        if (t.Stage == PickStage) return [.. Enumerable.Range(PickSet, Contract(t) == Three ? 2 : Contract(t) == Two ? 3 : 6)];
        if (t.Stage != BidStage) return base.Calls(t);
        // A senior player may take over a bid by matching it.
        int least = Declarer(t) < 0 ? Three : Seniority(t, t.Turn) < Seniority(t, Declarer(t)) ? Contract(t) : Contract(t) + 1;
        return [Pass, .. Enumerable.Range(least, Without - least + 1).Select(c => Pass + c)];
    }

    protected override bool MayBury(CardTable t, int card) => Worth(card) < 5;

    protected override void Call(CardTable t, int code)
    {
        int seat = t.Turn;
        switch (t.Stage)
        {
            case BidStage:
                if (code == Pass) { t.Numbers[PassedAt] |= 1 << seat; t.Plates[seat] = CardWords.Plate("pass"); }
                else
                {
                    if (Declarer(t) >= 0 && Declarer(t) != seat) t.Plates[Declarer(t)] = 0;
                    SetDeclarer(t, seat);
                    SetContract(t, code - Pass);
                    t.Plates[seat] = Contract(t) switch { Beggar => CardWords.Plate("misère"), Without => CardWords.Plate("solo"), var c => CardWords.Plate("takes", 4 - c) };
                }
                if (t.Numbers[PassedAt] == 7) { Lead(t, t.Next(t.Dealer)); return; } // klop
                if (Declarer(t) >= 0 && (t.Numbers[PassedAt] | 1 << Declarer(t)) == 7) { Begin(t); return; }
                do t.Turn = t.Next(t.Turn); while ((t.Numbers[PassedAt] >> t.Turn & 1) == 1);
                return;
            case PickStage:
                int size = 4 - Contract(t), pick = code - PickSet;
                for (int k = 0; k < 6; k++)
                {
                    int card = t.Table[TalonSlot + k];
                    if (k / size == pick) { t.Hands[seat].Add(card); t.Where[card] = CardTable.InHand + seat + 1; }
                    else
                    {
                        // The rest goes to the others, and a mond left lying there costs as much as one that is caught.
                        AddPoints(t, t.Next(seat), Points(t, card));
                        t.Where[card] = CardTable.Gone;
                        if (card == Mond) t.AddScore(seat, -21);
                    }
                }
                t.ClearTable();
                t.Numbers[BuriesAt] = size;
                t.Stage = BuryStage;
                return;
            default:
                base.Call(t, code);
                if (t.Stage == BuryStage && Buried(t) == t.Numbers[BuriesAt]) AfterBury(t);
                return;
        }
    }

    private static void Begin(CardTable t)
    {
        int alone = Declarer(t);
        for (int s = 0; s < 3; s++) if (s != alone) t.Plates[s] = 0;
        t.Turn = alone;
        if (Contract(t) >= Beggar) { Lead(t, alone); return; }
        for (int k = 0; k < 6; k++) t.Table[TalonSlot + k] = t.Stock[k];
        t.Stock.Clear();
        t.Stage = PickStage;
    }

    // ── Play ────────────────────────────────────────────────────────

    public override List<int> Legal(CardTable t)
    {
        var hand = t.Hands[t.Turn];
        var legal = hand.ToList();
        if (t.TrickCount > 0 && !t.TrickFull)
        {
            var trick = t.Trick();
            int led = SuitOf(t, trick[0].Card);
            var follow = hand.Where(c => SuitOf(t, c) == led).ToList();
            legal = follow.Count > 0 ? follow : hand.Where(c => SuitOf(t, c) == 4).ToList() is { Count: > 0 } taroks ? taroks : legal;
            if (Negative(t))
            {
                int best = trick.First(x => x.Seat == Winning(t, trick)).Card;
                if (legal.Where(c => Beats(t, c, best)).ToList() is { Count: > 0 } beat) legal = beat;
            }
        }
        if (Negative(t) && legal.Count > 1 && !(t.TrickCount is 1 or 2 && t.Trick().Select(x => x.Card).Order().SequenceEqual([Mond, Skis]))) legal.Remove(Pagat);
        return legal;
    }

    /// <summary>The emperor's trick: with the fool, the mond and the pagat all in it, the pagat wins.</summary>
    protected override int Taker(CardTable t, IReadOnlyList<(int Seat, int Card)> trick) =>
        trick.Count == 3 && trick.All(x => x.Card is Pagat or Mond or Skis) ? trick.First(x => x.Card == Pagat).Seat : Winning(t, trick);

    protected override void AfterTrick(CardTable t, int winner, IReadOnlyList<(int Seat, int Card)> trick)
    {
        if (Declarer(t) < 0 && t.Stock.Count > 0) AddPoints(t, winner, Points(t, Take(t.Stock, 1)[0])); // in klop the talon goes with the first tricks
        if (!Negative(t) && trick.Any(x => x.Card == Skis) && trick.Any(x => x.Card == Mond)) t.AddScore(trick.First(x => x.Card == Mond).Seat, -21);
        if (t.Hands[winner].Count == 0) t.Numbers[LastAt] = trick.Any(x => x.Card == Pagat && x.Seat == winner) ? winner + 1 : 0;
    }

    protected override bool HandDone(CardTable t) => base.HandDone(t) || Contract(t) == Beggar && TricksOf(t, Declarer(t)) > 0;

    private static int Round5(int n) => (int)Math.Round(n / 5.0, MidpointRounding.AwayFromZero) * 5;

    protected override void EndHand(CardTable t)
    {
        int alone = Declarer(t);
        if (alone < 0)
        {
            var points = Enumerable.Range(0, 3).Select(s => Whole(PointsOf(t, s))).ToArray();
            bool special = Enumerable.Range(0, 3).Any(s => points[s] > 35 || TricksOf(t, s) == 0);
            for (int s = 0; s < 3; s++) t.AddScore(s, special ? points[s] > 35 ? -70 : TricksOf(t, s) == 0 ? 70 : 0 : -Round5(points[s]));
            return;
        }
        AddPoints(t, Contract(t) == Without ? t.Next(alone) : alone, t.Stock.Sum(c => Points(t, c)));
        int gain;
        if (Contract(t) == Beggar) gain = TricksOf(t, alone) == 0 ? 70 : -70;
        else
        {
            int points = Whole(PointsOf(t, alone)), diff = Round5(Math.Abs(points - 35));
            bool won = points >= 36;
            t.Numbers[DiffAt] = diff;
            gain = Contract(t) == Without ? won ? 80 : -80 : (Contract(t) * 10 + diff) * (won ? 1 : -1);
            int bonus = Contract(t) == Without ? 0 : Bonus(t, alone);
            if (SideTricks(t, alone) is 0 or 16 && Contract(t) != Without) gain = SideTricks(t, alone) == 16 ? 250 : -250;
            else { t.Numbers[BonusAt] = bonus; gain += bonus; }
        }
        t.AddScore(alone, gain);
        t.Numbers[GainAt] = gain;
    }

    /// <summary>The quiet bonuses, for the lone player or (negative) against: all three great taroks, all four kings, the last trick with the pagat.</summary>
    private static int Bonus(CardTable t, int alone)
    {
        int Side(int card) => t.Where[card] - 1 == alone ? 1 : t.Where[card] is >= 1 and <= 3 ? -1 : 0;
        int Whole(int[] cards, int worth) => cards.All(c => Side(c) == 1) ? worth : cards.All(c => Side(c) == -1) ? -worth : 0;
        int bonus = Whole([Pagat, Mond, Skis], 10) + Whole([.. Enumerable.Range(0, 4).Select(s => Card.Of(s, 13))], 10);
        if (t.Numbers[LastAt] > 0) bonus += t.Numbers[LastAt] - 1 == alone ? 25 : -25;
        return bonus;
    }

    protected override double Value(CardTable t, int seat)
    {
        double others = Enumerable.Range(0, 3).Where(s => s != seat).Average(t.Score);
        return t.Score(seat) - others + (Negative(t) ? 0 : SidePoints(t, seat) * 0.02);
    }

    // ── Medium ──────────────────────────────────────────────────────

    private static double Power(IReadOnlyCollection<int> hand)
    {
        double power = 0;
        foreach (int c in hand) power += CardWords.IsTarot(c) ? 2 + (c - Pagat) * 0.17 + (c >= Mond ? 3 : 0) : Worth(c) switch { 5 => 4, 4 => 1.8, _ => 0 };
        return power;
    }

    protected override int CallPolicy(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        var hand = t.Hands[t.Turn];
        if (t.Stage == PickStage)
        {
            int size = 4 - Contract(t);
            return moves.MaxBy(m => Enumerable.Range((m - PickSet) * size, size).Sum(k => t.Table[TalonSlot + k] is var c && CardWords.IsTarot(c) ? 8 + (c - Pagat) * 0.4 + (Worth(c) == 5 ? 6 : 0) : Worth(c) * 2.0));
        }
        if (t.Stage == BuryStage)
        {
            // Points in short suits first, and no taroks if it can be helped.
            return moves.MaxBy(m => m - Bury is var c && CardWords.IsTarot(c) ? -100 - Strength(t, c) : Worth(c) * 3 - hand.Count(x => SuitOf(t, x) == SuitOf(t, c)) * 2.5);
        }
        double power = Power(hand);
        int most = power >= 62 ? Without : power >= 50 ? One : power >= 43 ? Two : power >= 36 ? Three : 0;
        int best = moves.Where(m => m > Pass && m != Pass + Beggar && m - Pass <= most).DefaultIfEmpty(Pass).Min();
        if (best == Pass && moves.Contains(Pass + Beggar) && hand.Count(c => CardWords.IsTarot(c)) <= 3 && hand.All(c => CardWords.IsTarot(c) ? c < Pagat + 8 : Worth(c) < 5)) return Pass + Beggar;
        return best;
    }

    protected override double Cost(CardTable t, int card) => Points(t, card) * 1.5 + Strength(t, card) * 0.4 + (CardWords.IsTarot(card) ? 6 : 0);
    protected override double WorthATrump => 6;

    protected override IReadOnlyList<int> Candidates(CardTable t, IReadOnlyList<int> moves, Random rng) =>
        t.Stage == BuryStage ? [Policy(t, moves, rng), .. moves.Where(m => !CardWords.IsTarot(m - Bury)).OrderByDescending(m => Worth(m - Bury)).Take(4)] : moves;

    // ── Words ───────────────────────────────────────────────────────

    private static string Word(int contract) => contract switch { Klop => "klop", Three => "three", Two => "two", One => "one", Beggar => "beggar", _ => "solo without" };

    protected override string Label(CardTable t, int code)
    {
        if (code == Pass) return "Pass";
        if (t.Stage != PickStage) return (code - Pass) switch { Three => "Three (take 3 cards)", Two => "Two (take 2)", One => "One (take 1)", Beggar => "Beggar (no trick)", _ => "Solo without" };
        int size = 4 - Contract(t);
        return "Take " + Names(Enumerable.Range((code - PickSet) * size, size).Select(k => t.Table[TalonSlot + k]));
    }

    protected override string TellCall(CardTable before, CardTable after, int code) => before.Stage switch
    {
        BuryStage => "lays a card away",
        PickStage => "takes " + Names(Enumerable.Range((code - PickSet) * (4 - Contract(before)), 4 - Contract(before)).Select(k => before.Table[TalonSlot + k])),
        _ => code == Pass ? "passes" : $"bids {Word(code - Pass)}",
    };

    protected override string? TableWord(int slot) => slot < 3 ? base.TableWord(slot) : "in the talon";

    protected override string HandText(CardTable t, Func<int, string> name)
    {
        int alone = Declarer(t), gain = t.Numbers[GainAt];
        if (alone < 0) return $"Klop. Points taken: {string.Join(", ", Enumerable.Range(0, 3).Select(s => $"{name(s)} {Whole(PointsOf(t, s))}"))}.";
        string took = Contract(t) == Beggar ? TricksOf(t, alone) == 0 ? "took no trick" : "took a trick" : $"took {Whole(PointsOf(t, alone))} of 70 points";
        string bonus = t.Numbers[BonusAt] != 0 ? $", with {Math.Abs(t.Numbers[BonusAt])} in bonuses {(t.Numbers[BonusAt] > 0 ? "for" : "against")} them" : "";
        return $"{name(alone)} played {Word(Contract(t))} and {took}{bonus}: {(gain > 0 ? "+" : "−")}{Math.Abs(gain)}.";
    }

    protected override string Prompt(CardTable t, Func<int, string> name)
    {
        int alone = Declarer(t);
        switch (t.Stage)
        {
            case BidStage: return alone < 0 ? "Bid to play alone, or pass." : $"{name(alone)} bids {Word(Contract(t))}. Bid higher, or pass.";
            case PickStage: return "Pick your cards from the talon. The rest goes to the others.";
            case BuryStage: return $"Lay {Count(t.Numbers[BuriesAt] - Buried(t), "card")} away, but no king, fool, mond or pagat: pick a card, then the stock.";
        }
        string rule = t.TrickCount == 0 || t.TrickFull ? "Your lead." : $"Follow suit, or play a tarok if you can't{(Negative(t) ? ". You must beat the trick if you can" : "")}.";
        if (alone < 0) return $"Klop: take as few points as you can. You have {Whole(PointsOf(t, t.Turn))}. {rule}";
        string who = alone == t.Turn ? "You play" : $"{name(alone)} plays";
        return $"{who} {Word(Contract(t))}. {(Contract(t) == Beggar ? "" : $"Points: your side {Whole(SidePoints(t, t.Turn))}. ")}{rule}";
    }

    protected override string SuitName(CardTable t, int suit) => suit < 4 ? base.SuitName(t, suit) : "taroks";
}
