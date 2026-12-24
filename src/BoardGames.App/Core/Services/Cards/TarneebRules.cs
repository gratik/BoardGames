using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Tarneeb, the bidding game of the Levant, as Pagat gives it:
/// <list type="bullet">
/// <item>Thirteen cards each, partners opposite. Bids say how many tricks the side will take, from 7 to 13, each
/// higher than the last. A player who passes is out of the bidding. If all pass, the same player deals again.</item>
/// <item>The highest bidder names the trumps (or none) and leads. Follow suit if you can.</item>
/// <item>A side that makes its bid scores the tricks it took. One that fails loses its bid, and the others score
/// the tricks they took. All thirteen tricks score 16, or 26 if thirteen were bid; failing a bid of 13 costs 16
/// and doubles the others' tricks.</item>
/// <item>The first side to 31 wins.</item>
/// </list>
/// Variants: to 41; the Egyptian game to 41, where a bid names its trumps too, a pass isn't final and the other
/// side's bid can be doubled, and redoubled by the bidders; and a Lebanese table to 41 where everyone bids once and
/// the dealer, who speaks last, may take over the highest bid without raising it.
/// </summary>
public sealed class TarneebRules(Random random) : TrickRules(random)
{
    public TarneebRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [4];
    public static readonly string[] Variants = ["To 31", "To 41", "Egyptian, to 41", "Lebanese, one bid each, to 41"];
    public const int BidStage = 2, TrumpStage = 3;
    public const int Pass = 100, Double = 101, Redouble = 102, NameTrumps = 120, SuitBid = 200;
    private const int NoTrumps = 4;
    private const int TrumpAt = CardTable.Free, BidAt = CardTable.Free + 1, BidderAt = CardTable.Free + 2, PassedAt = CardTable.Free + 3,
        QuietAt = CardTable.Free + 4, DoubledAt = CardTable.Free + 5, GainAt = CardTable.Free + 6, OthersAt = CardTable.Free + 7;
    private static readonly int[] AllCards = [.. Enumerable.Range(0, Card.Count)];
    /// <summary>The Egyptian order of trumps, lowest first: clubs, diamonds, hearts, spades, none.</summary>
    private static readonly int[] BidSuits = [3, 2, 1, 0, NoTrumps];

    public override GameType Type => GameType.Tarneeb;
    protected override bool PlaysWith(int players) => players == 4;
    protected override bool Partners(int players) => true;
    protected override IReadOnlyList<int> PackCards => AllCards;
    /// <summary>−1 while unnamed or when there are none.</summary>
    public override int Trumps(CardTable t) => t.Numbers[TrumpAt] is var n and > 0 and <= 4 ? n - 1 : -1;
    public override int Strength(CardTable t, int card) => Card.Rank(card) == 1 ? 14 : Card.Rank(card);
    protected override double TrickWorth(CardTable t) => 5;

    public static int Target(CardTable t) => t.Variant == 0 ? 31 : 41;
    private static bool Egyptian(CardTable t) => t.Variant == 2;
    private static bool OneBid(CardTable t) => t.Variant == 3;
    /// <summary>What the bidders' win or loss is multiplied by.</summary>
    public static int Stakes(CardTable t) => 1 << t.Numbers[DoubledAt];
    /// <summary>The tricks bid so far.</summary>
    public static int Bid(CardTable t) => t.Numbers[BidAt];
    /// <summary>The highest bidder, or −1.</summary>
    public static int Bidder(CardTable t) => t.Numbers[BidderAt] - 1;

    protected override void DealHand(CardTable t, Random rng)
    {
        var pack = Shuffle(AllCards, rng);
        for (int k = 1; k <= 4; k++) t.Hands[(t.Dealer + k) % 4].AddRange(Take(pack, 13));
        t.Stage = BidStage;
        t.Turn = t.Next(t.Dealer);
    }

    /// <summary>If everyone passed, the same player deals again.</summary>
    protected override int NextDealer(CardTable t) => t.HandNo > 0 && Bidder(t) < 0 ? t.Dealer : t.Next(t.Dealer);

    private static int Rank(CardTable t) => Bid(t) == 0 ? -1 : Bid(t) * 5 + Array.IndexOf(BidSuits, t.Numbers[TrumpAt] - 1);

    protected override IReadOnlyList<int> Calls(CardTable t)
    {
        if (t.Stage == TrumpStage) return [.. Enumerable.Range(NameTrumps, 5)];
        var calls = new List<int> { Pass };
        if (!Egyptian(t))
        {
            for (int n = Math.Max(7, Bid(t) + (OneBid(t) && t.Turn == t.Dealer ? 0 : 1)); n <= 13; n++) calls.Add(100 + n);
            return calls;
        }
        for (int n = Math.Max(35, Rank(t) + 1); n < 70; n++) calls.Add(SuitBid + n);
        if (Bidder(t) >= 0 && Bidder(t) % 2 != t.Turn % 2 && t.Numbers[DoubledAt] == 0) calls.Add(Double);
        if (Bidder(t) >= 0 && Bidder(t) % 2 == t.Turn % 2 && t.Numbers[DoubledAt] == 1) calls.Add(Redouble);
        return calls;
    }

    protected override void Call(CardTable t, int code)
    {
        int seat = t.Turn;
        if (t.Stage == TrumpStage)
        {
            t.Numbers[TrumpAt] = code - NameTrumps + 1;
            t.Plates[seat] = CardWords.Plate("", Bid(t), code - NameTrumps);
            Lead(t, seat);
            return;
        }
        if (code == Pass)
        {
            t.Plates[seat] = CardWords.Plate("pass");
            t.Numbers[PassedAt] |= 1 << seat;
            t.Numbers[QuietAt]++;
        }
        else if (code is Double or Redouble)
        {
            t.Plates[seat] = CardWords.Plate(code == Double ? "double" : "redouble");
            t.Numbers[DoubledAt] = code == Double ? 1 : 2;
            t.Numbers[QuietAt] = 1;
        }
        else
        {
            bool suit = code >= SuitBid;
            t.Numbers[BidAt] = suit ? (code - SuitBid) / 5 : code - 100;
            if (suit) t.Numbers[TrumpAt] = BidSuits[(code - SuitBid) % 5] + 1;
            t.Numbers[BidderAt] = seat + 1;
            t.Numbers[DoubledAt] = 0;
            t.Numbers[QuietAt] = 0;
            if (OneBid(t)) t.Numbers[PassedAt] |= 1 << seat;
            t.Plates[seat] = CardWords.Plate("", Bid(t), suit ? BidSuits[(code - SuitBid) % 5] : -1);
        }

        int bidder = Bidder(t);
        if (bidder < 0 && t.Numbers[QuietAt] == 4) { t.Stage = DealStage; t.Turn = t.Dealer; return; }
        if (Egyptian(t))
        {
            // The auction ends once everyone else has let the last bid (or double) stand.
            if (bidder >= 0 && t.Numbers[QuietAt] == (t.Numbers[DoubledAt] > 0 ? 4 : 3)) Begin(t, bidder);
            else t.Turn = t.Next(seat);
            return;
        }
        if (bidder >= 0 && (Bid(t) == 13 && !OneBid(t) || Enumerable.Range(0, 4).All(s => s == bidder || (t.Numbers[PassedAt] >> s & 1) == 1)))
        {
            Begin(t, bidder);
            return;
        }
        do t.Turn = t.Next(t.Turn); while ((t.Numbers[PassedAt] >> t.Turn & 1) == 1);
    }

    private static void Begin(CardTable t, int bidder)
    {
        for (int s = 0; s < 4; s++) if (s != bidder && !(t.Plates[s] == CardWords.Plate("double") || t.Plates[s] == CardWords.Plate("redouble"))) t.Plates[s] = 0;
        t.Turn = bidder;
        if (Egyptian(t)) Lead(t, bidder);
        else t.Stage = TrumpStage;
    }

    protected override void EndHand(CardTable t)
    {
        int side = Bidder(t) % 2, bid = Bid(t), took = SideTricks(t, side), times = Stakes(t);
        int gain, others = 0;
        if (took >= bid) gain = (took == 13 ? bid == 13 ? 26 : 16 : took) * times;
        else
        {
            gain = -(bid == 13 ? 16 : bid) * times;
            others = (13 - took) * (bid == 13 ? 2 : 1);
        }
        t.AddScore(side, gain);
        t.AddScore(1 - side, others);
        t.Numbers[GainAt] = gain;
        t.Numbers[OthersAt] = others;
    }

    protected override int Winner(CardTable t) =>
        Math.Max(t.Score(0), t.Score(1)) < Target(t) ? -1 : t.Score(0) >= t.Score(1) ? 0 : 1;

    protected override double Value(CardTable t, int seat)
    {
        int side = seat % 2;
        return t.Score(side) - t.Score(1 - side) + SideTricks(t, seat) * 0.1;
    }

    // ── Medium's bidding ────────────────────────────────────────────

    /// <summary>About how many tricks a hand takes by itself with the given trumps (4 for none).</summary>
    public static double Estimate(IReadOnlyList<int> hand, int trumps)
    {
        double tricks = 0;
        for (int s = 0; s < 4; s++)
        {
            var ranks = hand.Where(c => Card.Suit(c) == s).Select(c => Card.Rank(c) == 1 ? 14 : Card.Rank(c)).ToHashSet();
            int n = ranks.Count;
            if (ranks.Contains(14)) tricks += 1;
            if (ranks.Contains(13)) tricks += ranks.Contains(14) ? 0.95 : n >= 2 ? 0.65 : 0.25;
            if (ranks.Contains(12)) tricks += n >= 3 ? ranks.Contains(14) || ranks.Contains(13) ? 0.6 : 0.3 : 0.1;
            if (s == trumps) tricks += Math.Max(0, n - 3) * 0.9;
            else if (trumps < 4)
            {
                int trumpCount = hand.Count(c => Card.Suit(c) == trumps);
                if (n <= 1 && trumpCount >= 3) tricks += n == 0 ? 1 : 0.6;
            }
            else if (n >= 5 && ranks.Contains(14)) tricks += (n - 4) * 0.7;
        }
        return trumps == 4 ? tricks - 0.5 : tricks;
    }

    private const double PartnerTricks = 3.1;

    private static int BestSuit(IReadOnlyList<int> hand) => Enumerable.Range(0, 5).MaxBy(s => Estimate(hand, s));

    protected override int CallPolicy(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        var hand = t.Hands[t.Turn];
        int suit = BestSuit(hand);
        if (t.Stage == TrumpStage) return NameTrumps + suit;
        double able = Estimate(hand, suit) + PartnerTricks;
        bool partnerHolds = Bidder(t) == (t.Turn + 2) % 4;
        if (partnerHolds) able -= 0.5; // leave a partner's bid alone unless clearly better
        int limit = (int)Math.Floor(able);
        if (Egyptian(t))
        {
            // Only a sure thing: about two tricks more than the bid.
            if (moves.Contains(Redouble)) return Estimate(hand, t.Numbers[TrumpAt] - 1) + PartnerTricks >= Bid(t) + 2 ? Redouble : Pass;
            if (moves.Contains(Double) && Estimate(hand, t.Numbers[TrumpAt] - 1) >= 14.3 - Bid(t)) return Double;
            int index = Array.IndexOf(BidSuits, suit);
            return moves.Where(m => m >= SuitBid && (m - SuitBid) % 5 == index && (m - SuitBid) / 5 <= limit).DefaultIfEmpty(Pass).Min();
        }
        // With a single bid each there is no second chance: say what the hand is worth.
        var bids = moves.Where(m => m > 102 && m - 100 <= limit).DefaultIfEmpty(Pass);
        return OneBid(t) && t.Turn != t.Dealer ? bids.Max() : bids.Min();
    }

    /// <summary>Passing, the cheapest bids in the hand's two best suits, and whatever Medium would say.</summary>
    protected override IReadOnlyList<int> Candidates(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        if (t.Stage != BidStage) return moves;
        var hand = t.Hands[t.Turn];
        var suits = Enumerable.Range(0, 5).OrderByDescending(s => Estimate(hand, s)).Take(2).Select(s => Array.IndexOf(BidSuits, s)).ToList();
        var some = moves.Where(m => m is Pass or Double or Redouble).ToList();
        some.Add(Policy(t, moves, rng));
        if (Egyptian(t)) foreach (int s in suits) some.AddRange(moves.Where(m => m >= SuitBid && (m - SuitBid) % 5 == s).Take(2));
        else some.AddRange(moves.Where(m => m > 102).Take(OneBid(t) ? 3 : 2));
        return some;
    }

    // ── Words ───────────────────────────────────────────────────────

    private static string TrumpWord(int suit) => suit == NoTrumps ? "no trumps" : Card.SuitWords[suit];

    protected override string Label(CardTable t, int code) => code switch
    {
        Pass => "Pass",
        Double => "Double",
        Redouble => "Redouble",
        >= SuitBid => $"{(code - SuitBid) / 5} {(BidSuits[(code - SuitBid) % 5] is var s && s == NoTrumps ? "no trumps" : Card.Suits[s])}",
        >= NameTrumps => code - NameTrumps == NoTrumps ? "No trumps" : $"{Card.Suits[code - NameTrumps]} {Capital(Card.SuitWords[code - NameTrumps])}",
        _ => $"Bid {code - 100}",
    };

    protected override string TellCall(CardTable before, CardTable after, int code) => code switch
    {
        Pass => "passes",
        Double => "doubles",
        Redouble => "redoubles",
        >= SuitBid => $"bids {(code - SuitBid) / 5} {TrumpWord(BidSuits[(code - SuitBid) % 5])}",
        >= NameTrumps => code - NameTrumps == NoTrumps ? "plays without trumps" : $"makes {TrumpWord(code - NameTrumps)} trumps",
        _ => $"bids {code - 100}",
    };

    protected override string HandText(CardTable t, Func<int, string> name)
    {
        if (Bidder(t) < 0) return "Everyone passed.";
        int side = Bidder(t) % 2, gain = t.Numbers[GainAt], others = t.Numbers[OthersAt];
        string pair = $"{name(side)} and {name(side + 2)}";
        return gain >= 0 ? $"{pair} bid {Bid(t)} and took {SideTricks(t, side)}: {gain} points."
            : $"{pair} bid {Bid(t)} and took only {SideTricks(t, side)}: {-gain} points lost, and {others} for the other side.";
    }

    protected override string ScoreText(CardTable t, Func<int, string> name) => $"Points: {name(0)} and {name(2)} {t.Score(0)}, {name(1)} and {name(3)} {t.Score(1)}.";

    protected override string Prompt(CardTable t, Func<int, string> name)
    {
        if (t.Stage == TrumpStage) return "You won the bidding. Name the trumps.";
        if (t.Stage == BidStage)
            return Bidder(t) < 0 ? OneBid(t) ? "Bid the tricks your side will take, or pass. You speak only once." : "Bid the tricks your side will take, or pass."
                : $"{name(Bidder(t))} bids {Bid(t)}{(Egyptian(t) ? " " + TrumpWord(t.Numbers[TrumpAt] - 1) : "")}{(t.Numbers[DoubledAt] switch { 1 => ", doubled", 2 => ", redoubled", _ => "" })}. {(OneBid(t) && t.Turn == t.Dealer ? "As the dealer you may take the bid over, raise it, or pass" : "Bid higher, or pass")}.";
        int side = Bidder(t) % 2;
        return $"{name(side)} and {name(side + 2)} need {Bid(t)} tricks and have {SideTricks(t, side)}. {(Trumps(t) < 0 ? "There are no trumps." : $"Trumps are {TrumpWord(Trumps(t))}.")} {TrickPrompt(t)}";
    }
}
