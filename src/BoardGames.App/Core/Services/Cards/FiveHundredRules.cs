using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Five Hundred, the national card game of Australia, for four in partnerships, as Pagat gives it:
/// <list type="bullet">
/// <item>43 cards: the fours up in red, the fives up in black, and a joker. Ten each and three in the kitty.</item>
/// <item>Bids name tricks and trumps from six spades (40) to ten no trumps (520), in the order spades, clubs,
/// diamonds, hearts, none. Misère (250, once someone has bid seven) and open misère (500) are to lose every trick,
/// alone. A pass is final.</item>
/// <item>The winner takes the kitty, lays three cards away, and leads. The joker, the jack of trumps and the other jack
/// of its colour are the highest trumps.</item>
/// <item>Make the bid and score it, with at least 250 for all ten tricks; fail and lose it. The others score 10 a
/// trick. A side wins by reaching 500 on its own contract, and loses at 500 below.</item>
/// </list>
/// </summary>
public sealed class FiveHundredRules(Random random) : SoloRules(random)
{
    public FiveHundredRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [4];
    public const int Joker = Card.BigJoker, NoTrumps = 4;
    /// <summary>Codes: misère, open misère, and a bid of tricks × 5 + its suit's place in <see cref="BidSuits"/>.</summary>
    public const int Misere = 101, OpenMisere = 102, SuitBid = 200, LeadJoker = 300;
    /// <summary>The order of the suits in the bidding, lowest first.</summary>
    public static readonly int[] BidSuits = [0, 3, 2, 1, NoTrumps];
    // SoloRules' contract holds the code bid.
    private const int PassedAt = Own, JokerSuitAt = Own + 1, LedAt = Own + 2, GainAt = Own + 3, SevenAt = Own + 4;
    private const int WonSide = 2; // kept beside the two scores: the side that has won, + 1
    private static readonly int[] AllCards = [.. Enumerable.Range(0, Card.Count).Where(c => Card.Rank(c) is 1 or >= 5 || Card.Rank(c) == 4 && Card.Suit(c) is 1 or 2), Joker];

    public override GameType Type => GameType.FiveHundred;
    protected override bool PlaysWith(int players) => players == 4;
    protected override bool Partners(int players) => true;
    protected override IReadOnlyList<int> PackCards => AllCards;
    public override int Deals(CardTable t) => int.MaxValue;
    protected override int TalonSize => 3;
    protected override bool Together(CardTable t, int a, int b) => a % 2 == b % 2;
    private static bool IsMisere(CardTable t) => Contract(t) is Misere or OpenMisere;
    protected override bool Avoids(CardTable t, int seat) => IsMisere(t) && seat == Declarer(t);
    protected override double TrickWorth(CardTable t) => 5;

    /// <summary>The trump suit: 0 to 3, or 5 (the joker alone) without trumps.</summary>
    public override int Trumps(CardTable t) => Contract(t) >= SuitBid && BidSuits[(Contract(t) - SuitBid) % 5] is var s && s != NoTrumps ? s : 5;
    private static int SameColour(int suit) => 3 - suit;
    protected override int SuitOf(CardTable t, int card)
    {
        int trumps = Trumps(t);
        if (card == Joker) return trumps < 5 ? trumps : t.Numbers[JokerSuitAt] > 0 ? t.Numbers[JokerSuitAt] - 1 : 5;
        return trumps < 5 && Card.Rank(card) == 11 && Card.Suit(card) == SameColour(trumps) ? trumps : Card.Suit(card);
    }
    public override int Strength(CardTable t, int card)
    {
        if (card == Joker) return 30;
        int rank = Card.Rank(card) == 1 ? 14 : Card.Rank(card), trumps = Trumps(t);
        return rank == 11 && trumps < 5 ? Card.Suit(card) == trumps ? 20 : Card.Suit(card) == SameColour(trumps) ? 19 : 11 : rank;
    }
    protected override string SuitName(CardTable t, int suit) => suit < 4 ? base.SuitName(t, suit) : "the joker";
    protected override int SortKey(CardTable t, int card) => card == Joker && Contract(t) == 0 ? 2000 : base.SortKey(t, card);

    /// <summary>What a bid is worth, which is also its rank.</summary>
    public static int Worth(int code) => code switch { Misere => 250, OpenMisere => 500, _ => (code - SuitBid) / 5 * 100 - 560 + (code - SuitBid) % 5 * 20 };
    private static int Rank(int code) => code switch { 0 => 0, Misere => 230, OpenMisere => 490, _ => Worth(code) };

    protected override void DealHand(CardTable t, Random rng)
    {
        var pack = Shuffle(AllCards, rng);
        for (int k = 1; k <= 4; k++) t.Hands[(t.Dealer + k) % 4].AddRange(Take(pack, 10));
        t.Stock.AddRange(pack);
        t.Stage = BidStage;
        t.Turn = t.Next(t.Dealer);
    }

    protected override IReadOnlyList<int> Calls(CardTable t)
    {
        if (t.Stage != BidStage) return base.Calls(t);
        var calls = new List<int> { Pass };
        for (int n = 30; n < 55; n++) if (Rank(SuitBid + n) > Rank(Contract(t))) calls.Add(SuitBid + n);
        if (t.Numbers[SevenAt] == 1 && Rank(Contract(t)) < Rank(Misere)) calls.Add(Misere);
        if (Rank(Contract(t)) < Rank(OpenMisere)) calls.Add(OpenMisere);
        return calls;
    }

    protected override void Call(CardTable t, int code)
    {
        if (t.Stage != BidStage) { base.Call(t, code); return; }
        int seat = t.Turn;
        if (code == Pass)
        {
            t.Numbers[PassedAt] |= 1 << seat;
            t.Plates[seat] = CardWords.Plate("pass");
        }
        else
        {
            SetDeclarer(t, seat);
            SetContract(t, code);
            if (code >= SuitBid + 35) t.Numbers[SevenAt] = 1;
            t.Plates[seat] = code >= SuitBid ? CardWords.Plate("", (code - SuitBid) / 5, BidSuits[(code - SuitBid) % 5]) : CardWords.Plate("misère");
        }
        if (t.Numbers[PassedAt] == 15) { t.Stage = DealStage; t.Turn = t.Next(t.Dealer); return; }
        if (Declarer(t) >= 0 && (t.Numbers[PassedAt] | 1 << Declarer(t)) == 15)
        {
            for (int s = 0; s < 4; s++) if (s != Declarer(t)) t.Plates[s] = 0;
            TakeTalon(t, Declarer(t));
            return;
        }
        do t.Turn = t.Next(t.Turn); while ((t.Numbers[PassedAt] >> t.Turn & 1) == 1);
    }

    protected override void AfterBury(CardTable t)
    {
        int alone = Declarer(t);
        if (IsMisere(t)) t.Aside = (alone + 2) % 4;
        Lead(t, alone);
    }

    // ── Play ────────────────────────────────────────────────────────

    /// <summary>Without trumps the joker may only be led for a suit not yet led, or to the last trick.</summary>
    public override IReadOnlyList<int> Moves(CardTable t)
    {
        if (t.Stage != PlayStage) return Calls(t);
        var legal = Legal(t);
        if (Trumps(t) < 5 || !legal.Contains(Joker)) return legal;
        if (t.TrickCount == 0 || t.TrickFull)
        {
            if (legal.Count == 1) return legal;
            legal.Remove(Joker);
            for (int s = 0; s < 4; s++) if ((t.Numbers[LedAt] >> s & 1) == 0) legal.Add(LeadJoker + s);
            return legal;
        }
        return IsMisere(t) ? [Joker] : legal; // out of the suit led in a misère, it must be played
    }

    protected override (int Card, int Cell)? PlayedTo(CardTable t, int code) => code >= LeadJoker && t.Stage == PlayStage ? null : base.PlayedTo(t, code);

    public override bool Beats(CardTable t, int card, int best) => best != Joker && (card == Joker || base.Beats(t, card, best));

    public override void Play(CardTable t, int code)
    {
        if (t.Stage == PlayStage)
        {
            bool leads = t.TrickCount == 0 || t.TrickFull;
            if (leads) t.Numbers[JokerSuitAt] = 0;
            if (code >= LeadJoker) { t.Numbers[JokerSuitAt] = code - LeadJoker + 1; code = Joker; }
            if (leads && SuitOf(t, code) < 4) t.Numbers[LedAt] |= 1 << SuitOf(t, code);
        }
        base.Play(t, code);
    }

    protected override void AfterTrick(CardTable t, int winner, IReadOnlyList<(int Seat, int Card)> trick)
    {
        if (IsMisere(t) && t.Piles.Sum() == 1 && Contract(t) == OpenMisere) t.Open = 1 << Declarer(t);
    }

    protected override bool HandDone(CardTable t) => IsMisere(t) ? TricksOf(t, Declarer(t)) > 0 || t.Hands[Declarer(t)].Count == 0 : base.HandDone(t);

    protected override void EndHand(CardTable t)
    {
        int side = Declarer(t) % 2, worth = Worth(Contract(t)), took = SideTricks(t, side);
        bool made = IsMisere(t) ? TricksOf(t, Declarer(t)) == 0 : took >= (Contract(t) - SuitBid) / 5;
        int gain = !made ? -worth : !IsMisere(t) && took == 10 ? Math.Max(250, worth) : worth;
        t.AddScore(side, gain);
        if (!IsMisere(t)) t.AddScore(1 - side, 10 * (10 - took));
        t.Numbers[GainAt] = gain;
        if (made && t.Score(side) >= 500) t.SetScore(WonSide, side + 1);
        else if (t.Score(side) <= -500) t.SetScore(WonSide, 2 - side);
    }

    protected override int Winner(CardTable t) => t.Score(WonSide) - 1;

    protected override double Value(CardTable t, int seat) =>
        t.Score(seat % 2) - t.Score(1 - seat % 2) + (t.Score(WonSide) == seat % 2 + 1 ? 300 : t.Score(WonSide) > 0 ? -300 : 0) + (IsMisere(t) ? 0 : SideTricks(t, seat));

    // ── Medium ──────────────────────────────────────────────────────

    /// <summary>About how many tricks a hand takes with the given trumps (4 for none).</summary>
    public static double Estimate(IReadOnlyCollection<int> hand, int trumps)
    {
        double tricks = hand.Contains(Joker) ? 1 : 0;
        int length = 0;
        for (int s = 0; s < 4; s++)
        {
            var own = hand.Where(c => c != Joker && Card.Suit(c) == s).Select(c => Card.Rank(c) == 1 ? 14 : Card.Rank(c)).ToList();
            if (s == trumps)
            {
                length = own.Count + (hand.Contains(Joker) ? 1 : 0) + (hand.Contains(Card.Of(SameColour(s), 11)) ? 1 : 0);
                tricks += (own.Contains(11) ? 1 : 0) + (hand.Contains(Card.Of(SameColour(s), 11)) ? 0.9 : 0) + (own.Contains(14) ? 0.75 : 0) + (own.Contains(13) ? 0.5 : 0);
                tricks += Math.Max(0, length - 4) * 0.75;
            }
            else
            {
                if (own.Contains(14)) tricks += 0.9;
                if (own.Contains(13)) tricks += own.Contains(14) ? 0.85 : own.Count >= 2 ? 0.5 : 0.15;
                if (own.Contains(12) && own.Count >= 3) tricks += 0.25;
                if (trumps == NoTrumps && own.Count >= 5 && own.Contains(14)) tricks += (own.Count - 4) * 0.7;
            }
        }
        if (trumps < 4 && length >= 4) tricks += Enumerable.Range(0, 4).Count(s => s != trumps && !hand.Any(c => c != Joker && Card.Suit(c) == s)) * 0.7;
        return tricks;
    }

    private const double Help = 2.6; // a partner's tricks, and the kitty's

    protected override int CallPolicy(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        if (t.Stage == BuryStage) return BuryPolicy(t, moves);
        var hand = t.Hands[t.Turn];
        if (moves.Contains(Misere) && hand.Count(c => c == Joker || (Card.Rank(c) == 1 ? 14 : Card.Rank(c)) > 10) == 0) return Misere;
        double able = Declarer(t) >= 0 && Declarer(t) % 2 == t.Turn % 2 ? Help - 1 : Help;
        int suit = Enumerable.Range(0, 5).MaxBy(s => Estimate(hand, s)), limit = (int)Math.Floor(Estimate(hand, suit) + able), place = Array.IndexOf(BidSuits, suit);
        return moves.Where(m => m >= SuitBid && (m - SuitBid) % 5 == place && (m - SuitBid) / 5 <= limit).DefaultIfEmpty(Pass).Min();
    }

    protected override IReadOnlyList<int> Candidates(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        if (t.Stage == BuryStage) return [Policy(t, moves, rng), .. moves.OrderBy(m => Strength(t, m - Bury) + (SuitOf(t, m - Bury) == Trumps(t) ? 50 : 0)).Take(4)];
        if (t.Stage != BidStage) return moves;
        var hand = t.Hands[t.Turn];
        var some = new List<int> { Pass, Policy(t, moves, rng) };
        foreach (int s in Enumerable.Range(0, 5).OrderByDescending(s => Estimate(hand, s)).Take(2))
            some.AddRange(moves.Where(m => m >= SuitBid && (m - SuitBid) % 5 == Array.IndexOf(BidSuits, s)).Take(2));
        some.AddRange(moves.Where(m => m is Misere or OpenMisere && hand.Count(c => c == Joker || (Card.Rank(c) == 1 ? 14 : Card.Rank(c)) > 11) <= 1));
        return some;
    }

    protected override int TrickPolicy(CardTable t, IReadOnlyList<int> legal)
    {
        var cards = legal.Where(c => c < LeadJoker).ToList();
        if (cards.Count == 0) return legal[0];
        if (cards.Count < legal.Count && !Avoids(t, t.Turn) && t.Hands[t.Turn].Count <= 4)
        {
            // Cash the joker in the suit the hand is longest in, to run it afterwards.
            return legal.Where(c => c >= LeadJoker).MaxBy(c => t.Hands[t.Turn].Count(x => x != Joker && Card.Suit(x) == c - LeadJoker));
        }
        return base.TrickPolicy(t, cards);
    }

    // ── Words ───────────────────────────────────────────────────────

    private static string BidWord(int code) => code switch
    {
        Misere => "misère", OpenMisere => "open misère",
        _ => $"{(code - SuitBid) / 5} {(BidSuits[(code - SuitBid) % 5] is var s && s == NoTrumps ? "no trumps" : Card.SuitWords[s])}",
    };

    protected override string Label(CardTable t, int code) => code switch
    {
        Pass => "Pass", >= LeadJoker => $"Lead the joker as {Card.SuitWords[code - LeadJoker]}",
        Misere => "Misère (250)", OpenMisere => "Open misère (500)",
        _ => $"{(code - SuitBid) / 5}{(BidSuits[(code - SuitBid) % 5] is var s && s == NoTrumps ? " NT" : Card.Suits[s])} ({Worth(code)})",
    };

    protected override string TellCall(CardTable before, CardTable after, int code) =>
        before.Stage == BuryStage ? "lays a card away" : code == Pass ? "passes" : $"bids {BidWord(code)}";

    protected override string Tell(CardTable before, CardTable after, int code) =>
        before.Stage == PlayStage && code >= LeadJoker ? $"leads the joker as {Card.SuitWords[code - LeadJoker]}" : base.Tell(before, after, code);

    protected override string HandText(CardTable t, Func<int, string> name)
    {
        if (Declarer(t) < 0) return "Everyone passed.";
        int side = Declarer(t) % 2, gain = t.Numbers[GainAt];
        string who = IsMisere(t) ? name(Declarer(t)) : $"{name(side)} and {name(side + 2)}";
        int took = IsMisere(t) ? TricksOf(t, Declarer(t)) : SideTricks(t, side);
        return $"{who} bid {BidWord(Contract(t))} and took {Count(took, "trick")}: {(gain > 0 ? "+" : "−")}{Math.Abs(gain)}.";
    }

    protected override string ScoreText(CardTable t, Func<int, string> name) => $"{name(0)} and {name(2)} {t.Score(0)}, {name(1)} and {name(3)} {t.Score(1)}.";

    protected override string Prompt(CardTable t, Func<int, string> name)
    {
        if (t.Stage == BidStage) return Declarer(t) < 0 ? "Bid, or pass." : $"{name(Declarer(t))} bids {BidWord(Contract(t))}. Bid higher, or pass.";
        if (t.Stage == BuryStage) return $"You play {BidWord(Contract(t))}. Lay {Count(3 - Buried(t), "card")} away: pick a card, then the kitty.";
        string who = Declarer(t) == t.Turn ? "You play" : $"{name(Declarer(t))} plays";
        string tricks = IsMisere(t) ? "" : $"Tricks: yours {SideTricks(t, t.Turn)}, theirs {SideTricks(t, (t.Turn + 1) % 4)}. ";
        return $"{who} {BidWord(Contract(t))}. {tricks}{TrickPrompt(t)}";
    }
}
