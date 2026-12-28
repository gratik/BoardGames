using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Briscola, the Italian game of trumps, as Pagat gives it, for two, three, four in partnerships, or five with a
/// secret partner:
/// <list type="bullet">
/// <item>The 40 Latin cards. In every suit the order is ace, 3, king, horseman, page, 7, 6, 5, 4, 2, worth
/// 11, 10, 4, 3 and 2 points for the first five: 120 in all.</item>
/// <item>Three cards each, and the next is turned up under the stock: its suit is trumps (the briscola).</item>
/// <item>Any card may be played to a trick: there is no following suit. The highest trump wins, or else the
/// highest card of the suit led. The winner draws first, then the others; the turned card goes last.</item>
/// <item>More than half the points wins the hand. Two players at 60 each draw it. With three, one of the 2s
/// is left out and the most points win.</item>
/// <item>Four partners may look at each other's last three cards, once the stock is gone.</item>
/// <item>Five play <em>briscola chiamata</em>: eight cards each, and an auction for a card to call, from the ace down
/// to the 2, then for more points with a 2. The winner names the trumps, and whoever holds that trump is the secret
/// partner. The two of them need 61 points against the other three.</item>
/// </list>
/// Variants: a match to two hands won, to three, or a single hand. Five play three hands, five or one, and go on
/// while the lead is shared.
/// </summary>
public sealed class BriscolaRules(Random random) : TrickRules(random)
{
    public BriscolaRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [2, 3, 4, 5];
    public static readonly string[] Variants = ["Best of three hands", "Best of five hands", "A single hand"];
    private const int TrumpAt = CardTable.Free;

    // Five players. The rank called is its Strength (9 for the ace, 0 for the 2) + 1, and the points to make 61 or more.
    public const int BidStage = 2, TrumpStage = 3, Pass = 100, BidRank = 110, BidPoints = 200, NameTrumps = 400;
    private const int RankAt = CardTable.Free + 1, NeedAt = CardTable.Free + 2, BidderAt = CardTable.Free + 3, PassedAt = CardTable.Free + 4,
        PartnerAt = CardTable.Free + 5, GainAt = CardTable.Free + 6;
    private const int Half = 61, All = 120;
    private static readonly int[] AllCards = [.. Suited(1, 2, 3, 4, 5, 6, 7, 11, 12, 13)];
    /// <summary>The 2 left out when three play.</summary>
    private static readonly int LeftOut = Card.Of(2, 2);

    public override GameType Type => GameType.Briscola;
    public override Pack Pack => Pack.Latin;
    protected override bool PlaysWith(int players) => players is >= 2 and <= 5;
    protected override bool Partners(int players) => players == 4;
    protected override IReadOnlyList<int> PackCards => AllCards;
    public override int Trumps(CardTable t) => t.Numbers[TrumpAt] - 1;
    protected override bool MustFollow(CardTable t) => false;
    public override List<int> Legal(CardTable t) => [.. t.Hands[t.Turn]];

    private static bool Five(CardTable t) => t.Players == 5;
    /// <summary>Five players: who won the bidding (or leads it), or −1.</summary>
    public static int Bidder(CardTable t) => t.Numbers[BidderAt] - 1;
    /// <summary>The card called, or −1 before the trumps are named.</summary>
    public static int Called(CardTable t) => !Five(t) || t.Numbers[TrumpAt] == 0 ? -1 : Card.Of(t.Numbers[TrumpAt] - 1, Order[t.Numbers[RankAt] - 1]);
    /// <summary>The bidder's partner once the called card has been played (the bidder itself, playing alone), or −1.</summary>
    public static int Partner(CardTable t) => t.Numbers[PartnerAt] - 1;

    /// <summary>
    /// With five, two seats play together as far as the player to move can tell: the partner knows who they are,
    /// and nobody else does until the called card is played.
    /// </summary>
    protected override bool Together(CardTable t, int a, int b)
    {
        if (!Five(t) || a == b) return base.Together(t, a, b);
        int bidder = Bidder(t), partner = Partner(t);
        if (bidder < 0) return false;
        bool Theirs(int s) => s == bidder || s == partner;
        if (partner >= 0) return Theirs(a) == Theirs(b);
        return Called(t) is var card and >= 0 && t.Hands[t.Turn].Contains(card)
            && (t.Turn == bidder ? a != bidder && b != bidder : a == t.Turn && b == bidder || b == t.Turn && a == bidder);
    }

    /// <summary>The bidder is taken not to hold the card it called.</summary>
    protected override bool MayHold(CardTable t, int seat, int card) => !(Five(t) && seat == Bidder(t) && card == Called(t)) && base.MayHold(t, seat, card);

    private static readonly int[] Order = [2, 4, 5, 6, 7, 11, 12, 13, 3, 1];
    private static readonly int[] Strengths = [.. Enumerable.Range(0, 14).Select(r => Array.IndexOf(Order, r))];
    public override int Strength(CardTable t, int card) => Strengths[Card.Rank(card)];
    public override int Points(CardTable t, int card) => Card.Rank(card) switch { 1 => 11, 3 => 10, 13 => 4, 12 => 3, 11 => 2, _ => 0 };

    private static int Sides(CardTable t) => t.Players == 4 ? 2 : t.Players;
    /// <summary>How many hands five players play.</summary>
    private static int Hands(CardTable t) => t.Variant switch { 1 => 5, 2 => 1, _ => 3 };
    private static int Target(CardTable t) => t.Variant switch { 1 => 3, 2 => 1, _ => 2 };

    protected override void DealHand(CardTable t, Random rng)
    {
        if (Five(t))
        {
            var all = Shuffle(AllCards, rng);
            foreach (var hand in t.Hands) hand.AddRange(Take(all, 8));
            t.Stage = BidStage;
            t.Turn = t.Next(t.Dealer);
            return;
        }
        var pack = Shuffle(t.Players == 3 ? AllCards.Where(c => c != LeftOut) : AllCards, rng);
        if (t.Players == 3) t.Where[LeftOut] = CardTable.Gone;
        for (int k = 1; k <= t.Players; k++) t.Hands[(t.Dealer + k) % t.Players].AddRange(Take(pack, 3));
        t.Turned = Take(pack, 1)[0];
        t.Where[t.Turned] = CardTable.Gone; // face up on the table: nobody holds it yet
        t.Numbers[TrumpAt] = Card.Suit(t.Turned) + 1;
        t.Stock.AddRange(pack);
        Lead(t, t.Next(t.Dealer));
    }

    protected override void AfterTrick(CardTable t, int winner, IReadOnlyList<(int Seat, int Card)> trick)
    {
        for (int k = 0; k < t.Players && (t.Stock.Count > 0 || t.Turned >= 0); k++)
        {
            int seat = (winner + k) % t.Players;
            if (t.Stock.Count > 0) t.Hands[seat].AddRange(Take(t.Stock, 1));
            else
            {
                t.Hands[seat].Add(t.Turned);
                t.Where[t.Turned] = CardTable.InHand + seat + 1;
                t.Turned = -1;
            }
        }
        if (t.Players == 4 && t.Stock.Count == 0 && t.Turned < 0) t.PartnersShow = true;
    }

    public override void Play(CardTable t, int code)
    {
        if (t.Stage == PlayStage && code == Called(t)) t.Numbers[PartnerAt] = t.Turn + 1;
        base.Play(t, code);
    }

    // ── Five: the bidding ───────────────────────────────────────────

    protected override IReadOnlyList<int> Calls(CardTable t)
    {
        if (t.Stage == TrumpStage) return [.. Enumerable.Range(NameTrumps, 4)];
        var calls = new List<int> { Pass };
        int lowest = t.Numbers[RankAt], need = t.Numbers[NeedAt];
        for (int r = (lowest == 0 ? 11 : lowest) - 1; r >= 1; r--) calls.Add(BidRank + r);
        // After a 2, for more points: one more, or a round number.
        if (lowest == 1) calls.AddRange(Enumerable.Range(need + 1, All - need).Where(n => n == need + 1 || n % 10 == 0 && n <= need + 30).Select(n => BidPoints + n));
        return calls;
    }

    protected override void Call(CardTable t, int code)
    {
        int seat = t.Turn;
        if (t.Stage == TrumpStage)
        {
            t.Numbers[TrumpAt] = code - NameTrumps + 1;
            t.Plates[seat] = RankPlate("calls", t.Numbers[RankAt], code - NameTrumps);
            Lead(t, t.Next(t.Dealer));
            return;
        }
        if (code == Pass)
        {
            t.Numbers[PassedAt] |= 1 << seat;
            t.Plates[seat] = CardWords.Plate("pass");
        }
        else
        {
            t.Numbers[RankAt] = code >= BidPoints ? 1 : code - BidRank;
            t.Numbers[NeedAt] = code >= BidPoints ? code - BidPoints : Half;
            t.Numbers[BidderAt] = seat + 1;
            t.Plates[seat] = code >= BidPoints ? CardWords.Plate("points", code - BidPoints) : RankPlate("bid", code - BidRank);
        }
        bool Out(int s) => (t.Numbers[PassedAt] >> s & 1) == 1;
        int left = Enumerable.Range(0, 5).Count(s => !Out(s));
        if (left == 0) { t.Stage = DealStage; t.Turn = t.Dealer; return; } // all passed: the same dealer deals again
        if (left == 1 && Bidder(t) >= 0 || t.Numbers[NeedAt] == All)
        {
            for (int s = 0; s < 5; s++) if (s != Bidder(t)) t.Plates[s] = 0;
            t.Stage = TrumpStage;
            t.Turn = Bidder(t);
            return;
        }
        do t.Turn = t.Next(t.Turn); while (Out(t.Turn));
    }

    private static int RankPlate(string word, int rank, int suit = -1) => Order[rank - 1] switch
    {
        1 => CardWords.Plate("ace", -1, suit), 13 => CardWords.Plate("king", -1, suit), 12 => CardWords.Plate("horse", -1, suit), 11 => CardWords.Plate("page", -1, suit),
        var n => CardWords.Plate(word, n, suit),
    };

    protected override int NextDealer(CardTable t) => Five(t) && t.HandNo > 0 && Bidder(t) < 0 ? t.Dealer : base.NextDealer(t);

    private static void EndCalledHand(CardTable t)
    {
        int bidder = Bidder(t), partner = Partner(t);
        bool Theirs(int s) => s == bidder || s == partner;
        int points = Enumerable.Range(0, 5).Where(Theirs).Sum(s => PointsOf(t, s)), tricks = Enumerable.Range(0, 5).Where(Theirs).Sum(s => TricksOf(t, s));
        int stake = (points >= t.Numbers[NeedAt] ? 1 : -1) * (tricks is 0 or 8 ? 2 : 1);
        for (int s = 0; s < 5; s++) t.AddScore(s, stake * (s == bidder ? partner == bidder ? 4 : 2 : s == partner ? 1 : -1));
        t.Numbers[GainAt] = stake;
    }

    protected override void EndHand(CardTable t)
    {
        if (Five(t)) { EndCalledHand(t); return; }
        int best = Enumerable.Range(0, Sides(t)).Max(s => SidePoints(t, s));
        var top = Enumerable.Range(0, Sides(t)).Where(s => SidePoints(t, s) == best).ToList();
        if (top.Count == 1) t.AddScore(top[0], 1);
        else if (Target(t) == 1) t.SetScore(5, 1); // a single hand can be drawn
    }

    protected override int Winner(CardTable t)
    {
        if (Five(t))
        {
            if (t.Stage != DealStage || t.HandNo < Hands(t)) return -1;
            var best = Enumerable.Range(0, 5).GroupBy(t.Score).MaxBy(g => g.Key)!.ToList();
            return best.Count == 1 ? best[0] : t.HandNo >= Hands(t) + 10 ? -2 : -1;
        }
        for (int s = 0; s < Sides(t); s++) if (t.Score(s) >= Target(t)) return s;
        return t.Score(5) == 1 ? -2 : -1;
    }

    protected override double Value(CardTable t, int seat)
    {
        if (Five(t)) return t.Score(seat) * 60 + (Bidder(t) < 0 ? 0 : SidePoints(t, seat));
        int mine = SidePoints(t, seat), best = Enumerable.Range(0, Sides(t)).Where(s => !Together(t, s, seat)).Max(s => SidePoints(t, s));
        return Math.Sign(mine - best) * 60 + mine - best;
    }

    /// <summary>A trump is worth keeping, and an ace or a 3 isn't led while it can be trumped.</summary>
    protected override double Cost(CardTable t, int card) =>
        Points(t, card) * 2.5 + Strength(t, card) * 0.3 + (Card.Suit(card) == Trumps(t) ? 9 : 0);

    protected override double WorthATrump => 8;

    /// <summary>Five: how much a hand is worth with a suit for trumps; about 24 is an even chance with an ace called.</summary>
    private double Power(CardTable t, int suit)
    {
        var hand = t.Hands[t.Turn];
        return hand.Sum(c => Card.Suit(c) == suit ? 4 + Strength(t, c) * 0.7 : Points(t, c) * 0.35);
    }

    /// <summary>The best suit to call: strong in the hand, but without the card called.</summary>
    private int BestSuit(CardTable t, int rank) =>
        Enumerable.Range(0, 4).MaxBy(s => Power(t, s) - (t.Hands[t.Turn].Contains(Card.Of(s, Order[rank - 1])) ? 9 : 0));

    protected override int CallPolicy(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        if (t.Stage == TrumpStage) return NameTrumps + BestSuit(t, t.Numbers[RankAt]);
        foreach (int code in moves.Where(m => m is > BidRank and < BidPoints))
        {
            int rank = code - BidRank, suit = BestSuit(t, rank);
            if (t.Hands[t.Turn].Contains(Card.Of(suit, Order[rank - 1]))) continue; // that would be playing alone
            if (Power(t, suit) >= FirstBid + (10 - rank) * 0.9) return code;
        }
        return Pass;
    }

    private const double FirstBid = 22;

    protected override IReadOnlyList<int> Candidates(CardTable t, IReadOnlyList<int> moves, Random rng) =>
        t.Stage != BidStage ? moves : [Pass, .. moves.Where(m => m != Pass).Take(2), Policy(t, moves, rng)];

    private static string RankWord(int rank) => Order[rank - 1] switch { 1 => "ace", 13 => "king", 12 => "horse", 11 => "page", var n => $"{n}" };

    protected override string Label(CardTable t, int code) => code switch
    {
        Pass => "Pass",
        >= NameTrumps => Capital(SuitName(t, code - NameTrumps)),
        >= BidPoints => $"A 2, for {code - BidPoints} points",
        > BidRank => $"{(code - BidRank == 10 ? "An" : "A")} {RankWord(code - BidRank)}",
        _ => base.Label(t, code),
    };

    protected override string TellCall(CardTable before, CardTable after, int code) => code switch
    {
        Pass => "passes",
        >= NameTrumps => $"calls the {Name(Called(after))}",
        >= BidPoints => $"bids a 2 for {code - BidPoints} points",
        _ => $"bids {(code - BidRank == 10 ? "an" : "a")} {RankWord(code - BidRank)}",
    };

    protected override string HandText(CardTable t, Func<int, string> name)
    {
        if (Five(t))
        {
            int bidder = Bidder(t), partner = Partner(t), stake = t.Numbers[GainAt];
            if (bidder < 0) return "Everyone passed.";
            string who = partner == bidder ? $"{name(bidder)}, alone," : $"{name(bidder)} and {name(partner)}";
            int took = PointsOf(t, bidder) + (partner == bidder ? 0 : PointsOf(t, partner));
            return $"{who} needed {t.Numbers[NeedAt]} points and took {took}: {(stake > 0 ? "won" : "lost")}{(Math.Abs(stake) == 2 ? ", with every trick to one side" : "")}.";
        }
        var points = Enumerable.Range(0, Sides(t)).Select(s => $"{SideName(t, s, name)} {SidePoints(t, s)}");
        return $"Points: {string.Join(", ", points)}.";
    }

    private static string SideName(CardTable t, int side, Func<int, string> name) => t.Players == 4 ? $"{name(side)} and {name(side + 2)}" : name(side);

    protected override string ScoreText(CardTable t, Func<int, string> name) => Five(t)
        ? $"Hand {Math.Max(1, t.HandNo)} of {Math.Max(Hands(t), t.HandNo)}. Score: {string.Join(", ", Enumerable.Range(0, 5).Select(s => $"{name(s)} {t.Score(s)}"))}." : Target(t) == 1 ? "" :
        $"Hands won: {string.Join(", ", Enumerable.Range(0, Sides(t)).Select(s => $"{SideName(t, s, name)} {t.Score(s)}"))}.";

    protected override string Prompt(CardTable t, Func<int, string> name)
    {
        if (Five(t)) return CalledPrompt(t, name);
        string left = t.Stock.Count > 0 ? $"{Count(t.Stock.Count + 1, "card")} to draw." : "No cards left to draw.";
        return $"The briscola is {SuitName(t, Trumps(t))}. You have {Counted.Of(SidePoints(t, t.Turn), "point")}. {left} {(t.TrickCount == 0 || t.TrickCount == t.Players ? "Your lead: play any card." : "Play any card.")}{(t.PartnersShow ? " You and your partner can see each other's cards." : "")}";
    }

    private string CalledPrompt(CardTable t, Func<int, string> name)
    {
        int bidder = Bidder(t), need = t.Numbers[NeedAt];
        if (t.Stage == TrumpStage) return $"You won the bidding. Name the trumps: whoever holds the {RankWord(t.Numbers[RankAt])} of that suit is your secret partner.";
        if (t.Stage == BidStage)
            return bidder < 0 ? "Bid for a card to call, lower than the last bid, or pass. Its holder will be your secret partner."
                : $"{name(bidder)} bids {(need > Half ? $"a 2 for {need} points" : $"{(t.Numbers[RankAt] == 10 ? "an" : "a")} {RankWord(t.Numbers[RankAt])}")}. Bid {(t.Numbers[RankAt] == 1 ? "more points" : "a lower card")}, or pass.";
        int card = Called(t), partner = Partner(t);
        string side = partner == bidder ? $"{name(bidder)} plays alone"
            : partner >= 0 ? $"{name(bidder)} and {name(partner)} play together"
            : t.Turn != bidder && t.Hands[t.Turn].Contains(card) ? "You are the secret partner"
            : "Nobody has shown the card yet";
        return $"{name(bidder)} called the {Name(card)} and needs {need} points. {side}. {(t.TrickCount == 0 || t.TrickFull ? "Your lead: play any card." : "Play any card.")}";
    }
}
