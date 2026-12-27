using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Five Hundred, the national card game of Australia, for four in partnerships, or two, three, five or six, as Pagat gives it:
/// <list type="bullet">
/// <item>43 cards: the fours up in red, the fives up in black, and a joker. Ten each and three in the kitty.</item>
/// <item>Bids name tricks and trumps from six spades (40) to ten no trumps (520), in the order spades, clubs,
/// diamonds, hearts, none. Misère (250, once someone has bid seven) and open misère (500) are to lose every trick,
/// alone. A pass is final.</item>
/// <item>The winner takes the kitty, lays three cards away, and leads. The joker, the jack of trumps and the other jack
/// of its colour are the highest trumps.</item>
/// <item>Make the bid and score it, with at least 250 for all ten tricks; fail and lose it. The others score 10 a
/// trick. A side wins by reaching 500 on its own contract, and loses at 500 below.</item>
/// <item>Three play each for themselves with 33 cards, the bidder against the other two. Five use the whole pack: the
/// bidder calls a card whose holder is their secret partner, or plays alone. Six play three against three, with 63
/// cards (11s, 12s and red 13s).</item>
/// <item>Two each have ten cards in hand and five face up before them, each on a face-down card, and play one of each
/// to every trick. When a face-up card has been played, the one under it is turned up. There is no open misère, and
/// misère needs no bid of seven before it.</item>
/// </list>
/// </summary>
public sealed class FiveHundredRules(Random random) : SoloRules(random)
{
    public FiveHundredRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [2, 3, 4, 5, 6];
    public const int CallStage = 4;
    /// <summary>Codes for five: a card to call (added to the card), and playing alone.</summary>
    public const int CallCard = 400, Alone = 399;
    public const int Joker = Card.BigJoker, NoTrumps = 4;
    /// <summary>Codes: misère, open misère, and a bid of tricks × 5 + its suit's place in <see cref="BidSuits"/>.</summary>
    public const int Misere = 101, OpenMisere = 102, SuitBid = 200, LeadJoker = 300;
    /// <summary>The order of the suits in the bidding, lowest first.</summary>
    public static readonly int[] BidSuits = [0, 3, 2, 1, NoTrumps];
    // SoloRules' contract holds the code bid.
    private const int PassedAt = Own, JokerSuitAt = Own + 1, LedAt = Own + 2, GainAt = Own + 3, SevenAt = Own + 4, CalledAt = Own + 5, PartnerAt = Own + 6, UnderAt = Own + 7, Unders = 10;
    // Kept beside the scores: the side, or player, that has won, + 1.
    private static int WonAt(CardTable t) => Sides(t) ? 2 : 5;
    private static readonly int[] AllCards = [.. Enumerable.Range(0, Card.Count).Where(c => Card.Rank(c) is 1 or >= 5 || Card.Rank(c) == 4 && Card.Suit(c) is 1 or 2), Joker];
    private static readonly int[] Short = [.. Enumerable.Range(0, Card.Count).Where(c => Card.Rank(c) is 1 or >= 7), Joker],
        Full = [.. Enumerable.Range(0, Card.Count), Joker], Every = [.. Full, .. Enumerable.Range(CardWords.FirstEleven, 10)];
    private static IReadOnlyList<int> PackFor(int players) => players switch { 3 => Short, 5 => Full, 6 => Every, _ => AllCards };
    /// <summary>Whether partners sit across, two or three to a side.</summary>
    private static bool Sides(CardTable t) => t.Players % 2 == 0;
    private static int Suited(int card) => CardWords.IsExtra(card) ? CardWords.ExtraSuit(card) : Card.Suit(card);
    /// <summary>A card's rank for counting tricks, from 2 to 14; the 11s, 12s and 13s are no better than a ten there.</summary>
    private static int Rank14(int card) => CardWords.IsExtra(card) ? 10 : Card.Rank(card) == 1 ? 14 : Card.Rank(card);

    public override GameType Type => GameType.FiveHundred;
    protected override bool PlaysWith(int players) => players is >= 2 and <= 6;
    /// <summary>What lies under the face-up cards with two players: the upper card × 100 + the lower + 1.</summary>
    protected override bool IsSecretNumber(int number) => number is >= UnderAt and < UnderAt + Unders;
    public override void InitializeBoard(Board board) { if (board.Players == 2) CardTable.Double(board); }
    protected override int NextDealer(CardTable t) => t.Doubled ? 1 - t.Dealer : base.NextDealer(t);
    protected override bool Partners(int players) => players % 2 == 0;
    protected override string SideNames(CardTable t, int seat, Func<int, string> name) => t.Doubled ? name(seat) : t.Players == 6 ? $"{name(seat)}, {name(seat + 2)} and {name(seat + 4)}" : base.SideNames(t, seat, name);
    protected override IReadOnlyList<int> PackCards => Every;
    public override int Deals(CardTable t) => int.MaxValue;
    protected override int TalonSize => 3;
    /// <summary>With five, two seats play together as far as the player to move can tell: the partner knows who they are.</summary>
    protected override bool Together(CardTable t, int a, int b)
    {
        if (a == b) return true;
        if (Sides(t)) return a % 2 == b % 2;
        int partner = Partner(t) >= 0 ? Partner(t) : Called(t) >= 0 && t.Hands[t.Turn].Contains(Called(t)) ? t.Turn : -1;
        return OnContract(t, a, partner) == OnContract(t, b, partner);
    }
    private static bool OnContract(CardTable t, int seat, int partner) => seat == Declarer(t) || seat == partner;
    /// <summary>The card called with five players, or −1.</summary>
    public static int Called(CardTable t) => t.Numbers[CalledAt] - 1;
    /// <summary>Who has shown the card called, or −1.</summary>
    public static int Partner(CardTable t) => t.Numbers[PartnerAt] - 1;
    protected override bool MayHold(CardTable t, int seat, int card) => !(seat == Declarer(t) && card == Called(t)) && base.MayHold(t, seat, card);
    /// <summary>The tricks of the bidder's side.</summary>
    private static int ContractTricks(CardTable t) =>
        Enumerable.Range(0, t.Players).Where(s => Sides(t) ? s % 2 == Declarer(t) % 2 : OnContract(t, s, Partner(t))).Sum(s => TricksOf(t, s));
    private static bool IsMisere(CardTable t) => Contract(t) is Misere or OpenMisere;
    protected override bool Avoids(CardTable t, int seat) => IsMisere(t) && t.Person(seat) == Declarer(t);
    protected override bool KnowsStock(CardTable t, int seat) => base.KnowsStock(t, t.Person(seat));
    /// <summary>The tricks a lone player in a misère has taken.</summary>
    private static int LoneTricks(CardTable t) => TricksOf(t, Declarer(t)) + (t.Doubled ? TricksOf(t, Declarer(t) + 2) : 0);
    protected override double TrickWorth(CardTable t) => 5;

    /// <summary>The trump suit: 0 to 3, or 5 (the joker alone) without trumps.</summary>
    public override int Trumps(CardTable t) => Contract(t) >= SuitBid && BidSuits[(Contract(t) - SuitBid) % 5] is var s && s != NoTrumps ? s : 5;
    private static int SameColour(int suit) => 3 - suit;
    protected override int SuitOf(CardTable t, int card)
    {
        int trumps = Trumps(t);
        if (card == Joker) return trumps < 5 ? trumps : t.Numbers[JokerSuitAt] > 0 ? t.Numbers[JokerSuitAt] - 1 : 5;
        return trumps < 5 && !CardWords.IsExtra(card) && Card.Rank(card) == 11 && Card.Suit(card) == SameColour(trumps) ? trumps : Suited(card);
    }
    public override int Strength(CardTable t, int card)
    {
        if (card == Joker) return 30;
        if (CardWords.IsExtra(card)) return CardWords.ExtraRank(card);
        int rank = Card.Rank(card) == 1 ? 14 : Card.Rank(card), trumps = Trumps(t);
        if (t.Players == 6 && rank >= 11) rank += 3; // above the 11s, 12s and red 13s
        return Card.Rank(card) == 11 && trumps < 5 ? Card.Suit(card) == trumps ? 20 : Card.Suit(card) == SameColour(trumps) ? 19 : rank : rank;
    }
    protected override string SuitName(CardTable t, int suit) => suit < 4 ? base.SuitName(t, suit) : "the joker";
    protected override int SortKey(CardTable t, int card) => card == Joker && Contract(t) == 0 ? 2000 : base.SortKey(t, card);

    /// <summary>What a bid is worth, which is also its rank.</summary>
    public static int Worth(int code) => code switch { Misere => 250, OpenMisere => 500, _ => (code - SuitBid) / 5 * 100 - 560 + (code - SuitBid) % 5 * 20 };
    private static int Rank(int code) => code switch { 0 => 0, Misere => 230, OpenMisere => 490, _ => Worth(code) };

    protected override void DealHand(CardTable t, Random rng)
    {
        var pack = Shuffle(PackFor(t.Players), rng);
        for (int k = 1; k <= t.Players; k++) t.Hands[(t.Dealer + k) % t.Players].AddRange(Take(pack, 10));
        if (t.Doubled)
        {
            // Seats 2 and 3 were dealt ten each: five to lie face up, each on one of the others. They don't bid.
            for (int s = 2; s < 4; s++)
            {
                var under = Take(t.Hands[s], 5);
                for (int k = 0; k < 5; k++) t.Numbers[UnderAt + (s - 2) * 5 + k] = t.Hands[s][k] * 100 + under[k] + 1;
                foreach (int c in t.Hands[s]) { t.Where[c] = CardTable.InHand + s + 1; t.Covering.Add(c); }
            }
            t.Open = 0b1100;
            t.Numbers[PassedAt] = 0b1100;
        }
        t.Stock.AddRange(pack);
        t.Stage = BidStage;
        t.Turn = NextDealer(t);
    }

    protected override IReadOnlyList<int> Calls(CardTable t)
    {
        if (t.Stage == CallStage)
        {
            // A high card from outside the bidder's hand and discards; the joker and the bowers can't be called.
            return [Alone, .. BidSuits.Take(4).Reverse().SelectMany(s => new[] { 1, 13, 12, 11, 10 }.Select(r => Card.Of(s, r)))
                .Where(c => !t.Hands[t.Turn].Contains(c) && !t.Stock.Contains(c) && Strength(t, c) < 19).Select(c => CallCard + c)];
        }
        if (t.Stage != BidStage) return base.Calls(t);
        var calls = new List<int> { Pass };
        for (int n = 30; n < 55; n++) if (Rank(SuitBid + n) > Rank(Contract(t))) calls.Add(SuitBid + n);
        if ((t.Numbers[SevenAt] == 1 || t.Doubled) && Rank(Contract(t)) < Rank(Misere)) calls.Add(Misere);
        if (!t.Doubled && Rank(Contract(t)) < Rank(OpenMisere)) calls.Add(OpenMisere);
        return calls;
    }

    protected override void Call(CardTable t, int code)
    {
        if (t.Stage == CallStage)
        {
            t.Numbers[CalledAt] = code == Alone ? 0 : code - CallCard + 1;
            if (code == Alone) t.Plates[t.Turn] = CardWords.Plate("alone");
            Lead(t, t.Turn);
            return;
        }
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
        int all = (1 << t.Players) - 1;
        if (t.Numbers[PassedAt] == all) { t.Stage = DealStage; t.Turn = NextDealer(t); return; }
        if (Declarer(t) >= 0 && (t.Numbers[PassedAt] | 1 << Declarer(t)) == all)
        {
            for (int s = 0; s < t.Players; s++) if (s != Declarer(t)) t.Plates[s] = 0;
            TakeTalon(t, Declarer(t));
            return;
        }
        do t.Turn = t.Next(t.Turn); while ((t.Numbers[PassedAt] >> t.Turn & 1) == 1);
    }

    protected override void AfterBury(CardTable t)
    {
        int alone = Declarer(t);
        if (IsMisere(t) && t.Players == 4 && !t.Doubled) t.Aside = (alone + 2) % 4;
        if (IsMisere(t) && t.Players == 6) t.SetAside((alone + 2) % 6, (alone + 4) % 6);
        if (t.Players == 5 && !IsMisere(t)) t.Stage = CallStage;
        else Lead(t, alone);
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
            if (code == Called(t)) t.Numbers[PartnerAt] = t.Turn + 1;
            if (code >= LeadJoker) { t.Numbers[JokerSuitAt] = code - LeadJoker + 1; code = Joker; }
            if (leads && SuitOf(t, code) < 4) t.Numbers[LedAt] |= 1 << SuitOf(t, code);
        }
        base.Play(t, code);
    }

    protected override void AfterTrick(CardTable t, int winner, IReadOnlyList<(int Seat, int Card)> trick)
    {
        if (IsMisere(t) && t.Piles.Sum() == 1 && Contract(t) == OpenMisere) t.Open = 1 << Declarer(t);
        if (!t.Doubled) return;
        if (winner > 1) { t.Piles[winner - 2]++; t.Piles[winner]--; } // one pile a person
        foreach (var (seat, card) in trick)
            for (int k = 0; k < Unders; k++)
            {
                if (t.Numbers[UnderAt + k] == 0 || t.Numbers[UnderAt + k] / 100 != card) continue;
                int up = t.Numbers[UnderAt + k] % 100 - 1;
                t.Numbers[UnderAt + k] = 0;
                t.Covering.Remove(card);
                t.Hands[seat].Add(up);
                t.Where[up] = CardTable.InHand + seat + 1;
            }
    }

    protected override bool HandDone(CardTable t) => IsMisere(t) ? LoneTricks(t) > 0 || t.Hands[Declarer(t)].Count == 0 : base.HandDone(t);

    protected override void EndHand(CardTable t)
    {
        int alone = Declarer(t), side = Sides(t) ? alone % 2 : alone, worth = Worth(Contract(t)), took = ContractTricks(t);
        bool made = IsMisere(t) ? LoneTricks(t) == 0 : took >= (Contract(t) - SuitBid) / 5;
        int gain = !made ? -worth : !IsMisere(t) && took == 10 ? Math.Max(250, worth) : worth;
        t.Numbers[GainAt] = gain;
        if (!Sides(t))
        {
            // Partners share the contract; everyone against it scores for their own tricks.
            int partner = Partner(t);
            for (int s = 0; s < t.Players; s++)
                t.AddScore(s, OnContract(t, s, partner) ? partner >= 0 ? gain / 2 : gain : IsMisere(t) ? 0 : 10 * TricksOf(t, s));
            if (made && t.Score(alone) >= 500) t.SetScore(WonAt(t), alone + 1);
            else if (made && partner >= 0 && t.Score(partner) >= 500) t.SetScore(WonAt(t), partner + 1);
            else if (Enumerable.Range(0, t.Players).Any(s => t.Score(s) <= -500)) t.SetScore(WonAt(t), Enumerable.Range(0, t.Players).MaxBy(t.Score) + 1);
            return;
        }
        t.AddScore(side, gain);
        if (!IsMisere(t)) t.AddScore(1 - side, 10 * (10 - took));
        if (made && t.Score(side) >= 500) t.SetScore(WonAt(t), side + 1);
        else if (t.Score(side) <= -500) t.SetScore(WonAt(t), 2 - side);
    }

    protected override int Winner(CardTable t) => t.Score(WonAt(t)) - 1;

    protected override double Value(CardTable t, int seat) => !Sides(t)
        ? t.Score(seat) - Enumerable.Range(0, t.Players).Where(s => s != seat).Average(t.Score) + (t.Score(WonAt(t)) == seat + 1 ? 300 : t.Score(WonAt(t)) > 0 ? -300 : 0)
        : t.Score(seat % 2) - t.Score(1 - seat % 2) + (t.Score(WonAt(t)) == seat % 2 + 1 ? 300 : t.Score(WonAt(t)) > 0 ? -300 : 0) + (IsMisere(t) ? 0 : SideTricks(t, seat));

    // With two, the cards under the face-up ones are as unknown as the kitty.
    protected override int HideMore(CardTable t, int me, List<int> pool)
    {
        int n = 0;
        for (int k = 0; k < Unders; k++) if (t.Doubled && t.Numbers[UnderAt + k] > 0) { pool.Add(t.Numbers[UnderAt + k] % 100 - 1); n++; }
        return n;
    }

    protected override void PutHidden(CardTable t, List<int> cards)
    {
        int n = 0;
        for (int k = 0; k < Unders; k++) if (t.Numbers[UnderAt + k] is var both and > 0) t.Numbers[UnderAt + k] = both / 100 * 100 + cards[n++] + 1;
    }

    // ── Medium ──────────────────────────────────────────────────────

    /// <summary>About how many tricks a hand takes with the given trumps (4 for none).</summary>
    public static double Estimate(IReadOnlyCollection<int> hand, int trumps)
    {
        double tricks = hand.Contains(Joker) ? 1 : 0;
        int length = 0;
        for (int s = 0; s < 4; s++)
        {
            var own = hand.Where(c => c != Joker && Suited(c) == s).Select(Rank14).ToList();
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
        if (trumps < 4 && length >= 4) tricks += Enumerable.Range(0, 4).Count(s => s != trumps && !hand.Any(c => c != Joker && Suited(c) == s)) * 0.7;
        return tricks;
    }

    /// <summary>A partner's tricks, and the kitty's.</summary>
    private static double Help(int players) => players switch { 3 => 1.6, 5 => 1.9, 6 => 3.0, _ => 2.6 };

    private const double TwoHelp = 2.8;

    protected override int CallPolicy(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        if (t.Stage == BuryStage) return BuryPolicy(t, moves);
        var hand = t.Hands[t.Turn];
        if (t.Stage == CallStage)
        {
            // The highest trump missing, or an ace beside a short suit.
            int trumps = Trumps(t);
            return moves.Where(m => m != Alone).DefaultIfEmpty(Alone).MaxBy(m => m == Alone ? 0 : Strength(t, m - CallCard) + (SuitOf(t, m - CallCard) == trumps ? 3 : 0) + (hand.Any(c => SuitOf(t, c) == SuitOf(t, m - CallCard)) ? 1 : 0));
        }
        if (!t.Doubled && moves.Contains(Misere) && hand.Count(c => c == Joker || Rank14(c) > 10) == 0) return Misere;
        if (t.Doubled)
        {
            // The hand, the cards face up on the table, and something for the kitty and the cards under them.
            double Both(int s) => Estimate(hand, s) + Estimate(t.Hands[t.Turn + 2], s) * 0.8 - Estimate(t.Hands[3 - t.Turn], s) * 0.3 + TwoHelp;
            int best = Enumerable.Range(0, 5).MaxBy(Both), most = (int)Math.Floor(Both(best)), at = Array.IndexOf(BidSuits, best);
            return moves.Where(m => m >= SuitBid && (m - SuitBid) % 5 == at && (m - SuitBid) / 5 <= most).DefaultIfEmpty(Pass).Min();
        }
        double able = Sides(t) && Declarer(t) >= 0 && Declarer(t) % 2 == t.Turn % 2 ? Help(t.Players) - 1 : Help(t.Players);
        int suit = Enumerable.Range(0, 5).MaxBy(s => Estimate(hand, s)), limit = (int)Math.Floor(Estimate(hand, suit) + able), place = Array.IndexOf(BidSuits, suit);
        return moves.Where(m => m >= SuitBid && (m - SuitBid) % 5 == place && (m - SuitBid) / 5 <= limit).DefaultIfEmpty(Pass).Min();
    }

    protected override IReadOnlyList<int> Candidates(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        if (t.Stage == BuryStage) return [Policy(t, moves, rng), .. moves.OrderBy(m => Strength(t, m - Bury) + (SuitOf(t, m - Bury) == Trumps(t) ? 50 : 0)).Take(4)];
        if (t.Stage == CallStage) return [Alone, .. moves.Where(m => m != Alone).OrderByDescending(m => m == Policy(t, moves, rng) ? 100 : Strength(t, m - CallCard)).Take(4)];
        if (t.Stage != BidStage) return moves;
        var hand = t.Hands[t.Turn];
        var some = new List<int> { Pass, Policy(t, moves, rng) };
        foreach (int s in Enumerable.Range(0, 5).OrderByDescending(s => Estimate(hand, s)).Take(2))
            some.AddRange(moves.Where(m => m >= SuitBid && (m - SuitBid) % 5 == Array.IndexOf(BidSuits, s)).Take(2));
        some.AddRange(moves.Where(m => m is Misere or OpenMisere && hand.Count(c => c == Joker || Rank14(c) > 11) <= 1));
        return some;
    }

    protected override int TrickPolicy(CardTable t, IReadOnlyList<int> legal)
    {
        var cards = legal.Where(c => c < LeadJoker).ToList();
        if (cards.Count == 0) return legal[0];
        if (cards.Count < legal.Count && !Avoids(t, t.Turn) && t.Hands[t.Turn].Count <= 4)
        {
            // Cash the joker in the suit the hand is longest in, to run it afterwards.
            return legal.Where(c => c >= LeadJoker).MaxBy(c => t.Hands[t.Turn].Count(x => x != Joker && Suited(x) == c - LeadJoker));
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
        Pass => "Pass", Alone => "Play alone", >= CallCard => $"Call the {Name(code - CallCard)}", >= LeadJoker => $"Lead the joker as {Card.SuitWords[code - LeadJoker]}",
        Misere => "Misère (250)", OpenMisere => "Open misère (500)",
        _ => $"{(code - SuitBid) / 5}{(BidSuits[(code - SuitBid) % 5] is var s && s == NoTrumps ? " NT" : Card.Suits[s])} ({Worth(code)})",
    };

    protected override string TellCall(CardTable before, CardTable after, int code) =>
        before.Stage == BuryStage ? "lays a card away" : code == Alone ? "plays alone" : code >= CallCard ? $"calls the {Name(code - CallCard)}" : code == Pass ? "passes" : $"bids {BidWord(code)}";

    protected override string Tell(CardTable before, CardTable after, int code) =>
        before.Stage == PlayStage && code >= LeadJoker ? $"leads the joker as {Card.SuitWords[code - LeadJoker]}" : base.Tell(before, after, code);

    protected override string HandText(CardTable t, Func<int, string> name)
    {
        if (Declarer(t) < 0) return "Everyone passed.";
        int side = Declarer(t) % 2, gain = t.Numbers[GainAt];
        string who = IsMisere(t) || !Sides(t) && Partner(t) < 0 ? name(Declarer(t)) : Sides(t) ? SideNames(t, side, name) : $"{name(Declarer(t))}, with {name(Partner(t))},";
        int took = IsMisere(t) ? LoneTricks(t) : ContractTricks(t);
        return $"{who} bid {BidWord(Contract(t))} and took {Count(took, "trick")}: {(gain > 0 ? "+" : "−")}{Math.Abs(gain)}{(Partner(t) >= 0 ? ", half each" : "")}.";
    }

    protected override string ScoreText(CardTable t, Func<int, string> name) => Sides(t)
        ? $"{SideNames(t, 0, name)} {t.Score(0)}; {SideNames(t, 1, name)} {t.Score(1)}."
        : $"Score: {string.Join(", ", Enumerable.Range(0, t.Players).Select(s => $"{name(s)} {t.Score(s)}"))}, to 500.";

    protected override string Prompt(CardTable t, Func<int, string> name)
    {
        if (t.Stage == BidStage) return Declarer(t) < 0 ? "Bid, or pass." : $"{name(Declarer(t))} bids {BidWord(Contract(t))}. Bid higher, or pass.";
        if (t.Stage == BuryStage) return $"You play {BidWord(Contract(t))}. Lay {Count(3 - Buried(t), "card")} away: pick a card, then the kitty.";
        if (t.Stage == CallStage) return $"You play {BidWord(Contract(t))}. Call a card: whoever holds it is your partner, and only they know until they play it. Or play alone for the whole score.";
        string who = Declarer(t) == t.Person(t.Turn) ? "You play" : $"{name(Declarer(t))} plays";
        string tricks = IsMisere(t) ? "" : $"Tricks: yours {SideTricks(t, t.Turn)}, theirs {t.Piles.Sum() - SideTricks(t, t.Turn)}. " + (Called(t) < 0 ? "" : Partner(t) >= 0 ? $"{name(Partner(t))} is {name(Declarer(t))}'s partner. "
            : t.Hands[t.Turn].Contains(Called(t)) ? $"You hold the {Name(Called(t))}, so you are the secret partner. " : $"The {Name(Called(t))} is called. ");
        string from = !t.Doubled ? "" : t.Turn > 1 ? "Now a face-up card. " : "From your hand. ";
        return $"{who} {BidWord(Contract(t))}. {tricks}{from}{TrickPrompt(t)}";
    }
}
