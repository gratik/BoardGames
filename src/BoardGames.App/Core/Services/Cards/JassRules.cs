using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Schieber, the best known form of Jass, the card game of Switzerland and Liechtenstein, as Pagat gives it:
/// <list type="bullet">
/// <item>36 cards from 6 to ace, nine each, partners opposite. The player after the dealer names the contract, or
/// pushes (<em>schieben</em>) the choice to their partner: a trump suit, Obenabe (no trumps, high cards win) or
/// Undenufe (no trumps, low cards win).</item>
/// <item>In trumps the jack (20) and the nine (14) are highest. You may trump at any time, even when you can follow,
/// but not play under a trump already there unless you hold nothing else. A lone trump jack is never forced out.</item>
/// <item>Runs of three or more and fours of a kind (<em>Weis</em>) score for the side with the best one; king and
/// queen of trumps (<em>Stöck</em>) 20; the last trick 5; every trick 100.</item>
/// <item>Black suits count once, red ones twice, Obenabe three times and Undenufe four times. The first side at 3000
/// points wins, even in the middle of a hand.</item>
/// </list>
/// Three more forms are rule sets of their own:
/// <list type="bullet">
/// <item>Differenzler: everyone for themselves, trumps by chance. Say beforehand how many of the 157 points you will
/// take, and be charged the difference.</item>
/// <item>Coiffeur: each side plays every contract once, for one to eight times a tenth of its points.</item>
/// <item>Sidi Barrani: an auction for how many points the side will take, which can be doubled.</item>
/// </list>
/// </summary>
public sealed class JassRules(Random random) : TrickRules(random)
{
    public JassRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [4];
    public static readonly string[] Variants = ["To 3000", "To 1000, everything single", "Differenzler, 8 deals (say what you will take)", "Coiffeur, 16 deals (every contract once)", "Sidi Barrani, to 2000 (an auction)"];
    public const int Differenzler = 2, Coiffeur = 3, Sidi = 4;
    public const int NameStage = 2, PredictStage = 3, BidStage = 4;
    /// <summary>Codes of the other forms: the tens and then the units of a prediction, a bid (its place in <see cref="Bids"/>), a double, and Coiffeur's two jokers (+ the contract).</summary>
    public const int Tens = 300, Units = 320, Bid = 140, Double = 102, Joker = 120;
    public static readonly int[] Bids = [40, 50, 60, 70, 80, 90, 100, 110, 120, 130, 140, 150, 157, 257];
    /// <summary>Contracts beside the four suits.</summary>
    public const int Obenabe = 4, Undenufe = 5;
    public const int Push = 101, NameGame = 110;
    private const int ContractAt = CardTable.Free, PushedAt = CardTable.Free + 1, WeisAt = CardTable.Free + 2, WeisSeatAt = CardTable.Free + 3,
        StockSeenAt = CardTable.Free + 4, StockAt = CardTable.Free + 5, NamedByAt = CardTable.Free + 6,
        SaidAt = CardTable.Free + 7, BidAt = CardTable.Free + 12, BidderAt = CardTable.Free + 13, QuietAt = CardTable.Free + 14, DoubledAt = CardTable.Free + 15, RowAt = CardTable.Free + 16, GainAt = CardTable.Free + 17;
    private const int DoneScore = 2; // Coiffeur: beside the two scores, the contracts each side has played (bits)
    private static readonly int[] AllCards = [.. Suited(1, 6, 7, 8, 9, 10, 11, 12, 13)];

    public override GameType Type => GameType.Jass;
    protected override bool PlaysWith(int players) => players == 4;
    protected override bool Partners(int players) => true;
    protected override bool Partners(CardTable t) => t.Variant != Differenzler;
    /// <summary>What a seat has said it will take in Differenzler, or −1.</summary>
    public static int Said(CardTable t, int seat) => t.Numbers[SaidAt + seat] - 1;
    /// <summary>The points bid in Sidi Barrani, 0 for none.</summary>
    public static int BidOf(CardTable t) => t.Numbers[BidAt] == 0 ? 0 : Bids[t.Numbers[BidAt] - 1];
    private static bool Done(CardTable t, int side, int row) => (t.Score(DoneScore + side) >> row & 1) == 1;
    private static bool AllDone(CardTable t, int side) => t.Score(DoneScore + side) == 255;
    private static bool HasWeis(CardTable t) => t.Variant is not (Differenzler or Coiffeur);
    private const int DeferredAt = CardTable.Free + 18, SilentAt = CardTable.Free + 19;
    public const int SilentFrom = 1000;
    protected override int DealVersionSlot(CardTable t) => HasWeis(t) ? DeferredAt : -1;
    protected override bool IsSecretNumber(int number) => number == SilentAt;

    public static bool PrivateWeis(Board board) => board.GetCount(CardTable.NumberStart + DeferredAt) != 0;

    public static bool CanKeepQuiet(CardTable t) => t.Numbers[DeferredAt] != 0 && t.Stage == PlayStage
        && t.Hands[t.Turn].Count == 9 && Melds(t.Hands[t.Turn], Contract(t), t.Variant == Sidi).Count != 0;

    protected override IReadOnlyList<int>? ExtraDestinations(CardTable t, int from)
    {
        int cell = from - SilentFrom;
        if (!CardTable.IsHandCell(cell)) return null;
        int slot = CardTable.HandSlot(cell);
        return CardTable.HandSeat(cell) == t.Turn && CanKeepQuiet(t) && slot < 9 && Legal(t).Contains(t.Hands[t.Turn][slot])
            ? [CardTable.TableCell(t.Turn)] : [];
    }

    protected override int DecodeSource(CardTable t, int from)
    {
        if (!CardTable.IsHandCell(from - SilentFrom)) return from;
        t.Numbers[SilentAt] |= 1 << t.Turn;
        return from - SilentFrom;
    }

    protected override int HideMore(CardTable t, int me, List<int> pool)
    {
        if (t.Numbers[DeferredAt] == 0) return 0;
        t.Numbers[SilentAt] &= 1 << me;
        pool.Sort();
        return 0;
    }

    protected override IReadOnlyList<int> PackCards => AllCards;
    protected override double TrickWorth(CardTable t) => 2;

    /// <summary>0 to 3 for a trump suit, <see cref="Obenabe"/> or <see cref="Undenufe"/>; −1 while nothing is named.</summary>
    public static int Contract(CardTable t) => t.Numbers[ContractAt] - 1;
    public override int Trumps(CardTable t) => Contract(t) is var c and <= 3 ? c : -1;
    private static int Natural(int card) => Card.Rank(card) == 1 ? 14 : Card.Rank(card);
    private static readonly int[] TrumpOrder = [6, 7, 8, 10, 12, 13, 1, 9, 11];
    public override int Strength(CardTable t, int card) =>
        Contract(t) == Undenufe ? 20 - Natural(card) : Contract(t) == Card.Suit(card) ? 6 + Array.IndexOf(TrumpOrder, Card.Rank(card)) : Natural(card);
    public override int Points(CardTable t, int card) => CardPoints(Contract(t), card);

    public static int CardPoints(int contract, int card) => (Card.Rank(card), Card.Suit(card) == contract) switch
    {
        (11, true) => 20, (9, true) => 14, (8, _) when contract >= Obenabe => 8,
        (1, _) => 11, (10, _) => 10, (13, _) => 4, (12, _) => 3, (11, _) => 2, _ => 0,
    };

    private static int Target(CardTable t) => t.Variant switch { 1 => 1000, Sidi => 2000, _ => 3000 };
    /// <summary>How many times a contract counts.</summary>
    public static int Times(CardTable t, int contract) => t.Variant != 0 ? 1 : contract switch { 0 or 3 => 1, 1 or 2 => 2, Obenabe => 3, _ => 4 };

    protected override void DealHand(CardTable t, Random rng)
    {
        var pack = Shuffle(AllCards, rng);
        for (int k = 1; k <= 4; k++) t.Hands[(t.Dealer + k) % 4].AddRange(Take(pack, 9));
        t.Stage = NameStage;
        t.Turn = t.Next(t.Dealer);
        switch (t.Variant)
        {
            case Differenzler:
                // The dealer's last card says what trumps are, and lies open until the play.
                int shown = t.Hands[t.Dealer][^1];
                t.Numbers[ContractAt] = Card.Suit(shown) + 1;
                t.Where[shown] = CardTable.InHand + t.Dealer + 1;
                t.Turned = shown;
                t.Stage = PredictStage;
                break;
            case Coiffeur when AllDone(t, t.Turn % 2): t.Turn = t.Next(t.Turn); break;
            case Sidi: t.Stage = BidStage; break;
        }
    }

    protected override IReadOnlyList<int> Calls(CardTable t) => t.Stage switch
    {
        PredictStage => t.Numbers[RowAt] == 0 ? [.. Enumerable.Range(Tens, 16)] : [.. Enumerable.Range(Units, t.Numbers[RowAt] == 16 ? 8 : 10)],
        BidStage => [Pass, .. t.Numbers[BidderAt] > 0 && (t.Numbers[BidderAt] - 1) % 2 != t.Turn % 2 ? [Double] : Array.Empty<int>(), .. Enumerable.Range(Bid + t.Numbers[BidAt], Bids.Length - t.Numbers[BidAt])],
        _ when t.Variant == Coiffeur => Rows(t),
        _ when t.Variant == Sidi => [.. Enumerable.Range(NameGame, 6)],
        _ => Names(t),
    };
    private const int Pass = 100;

    /// <summary>Coiffeur: the contracts a side has left, the jokers standing for any of the six; the first player must choose once everyone has passed.</summary>
    private static List<int> Rows(CardTable t)
    {
        int side = t.Turn % 2, asked = AllDone(t, 1 - side) ? 2 : 4;
        var rows = new List<int>();
        if (t.Numbers[PushedAt] < asked) rows.Add(Push);
        for (int c = 0; c < 6; c++) if (!Done(t, side, RowOf(c))) rows.Add(NameGame + c);
        for (int j = 0; j < 2; j++) if (!Done(t, side, 6 + j)) for (int c = 0; c < 6; c++) rows.Add(Joker + j * 10 + c);
        return rows;
    }
    /// <summary>The row of Coiffeur's table a contract stands in: spades, clubs, diamonds, hearts, Obenabe, Undenufe. It counts its row + 1 times.</summary>
    private static int RowOf(int contract) => contract switch { 1 => 3, 3 => 1, _ => contract };

    private static IReadOnlyList<int> Names(CardTable t) =>
        [.. t.Numbers[PushedAt] == 0 ? [Push] : Array.Empty<int>(), .. Enumerable.Range(NameGame, 6)];

    protected override void Call(CardTable t, int code)
    {
        if (t.Stage == PredictStage) { Predict(t, code); return; }
        if (t.Stage == BidStage) { Auction(t, code); return; }
        if (t.Variant == Coiffeur)
        {
            if (code == Push)
            {
                t.Numbers[PushedAt]++;
                do t.Turn = t.Next(t.Turn); while (AllDone(t, t.Turn % 2));
                return;
            }
            int row = code >= Joker ? 6 + (code - Joker) / 10 : RowOf(code - NameGame);
            t.Numbers[RowAt] = row + 1;
            t.AddScore(DoneScore + t.Turn % 2, 1 << row);
            code = NameGame + (code >= Joker ? (code - Joker) % 10 : code - NameGame);
        }
        if (code == Push)
        {
            t.Numbers[PushedAt] = 1;
            t.Turn = (t.Turn + 2) % 4;
            return;
        }
        int contract = code - NameGame;
        t.Numbers[ContractAt] = contract + 1;
        t.Numbers[NamedByAt] = t.Turn;
        t.Plates[t.Turn] = contract <= 3 ? CardWords.Plate("trumps", -1, contract) : CardWords.Plate(contract == Obenabe ? "big" : "small");
        if (HasWeis(t) && t.Numbers[DeferredAt] == 0) ScoreWeis(t);
        Lead(t, t.Next(t.Dealer));
        if (Reached(t)) Finish(t);
    }

    private static void Predict(CardTable t, int code)
    {
        if (code < Units) { t.Numbers[RowAt] = code - Tens + 1; return; }
        int said = (t.Numbers[RowAt] - 1) * 10 + code - Units;
        t.Numbers[SaidAt + t.Turn] = said + 1;
        t.Plates[t.Turn] = CardWords.Plate("points", said);
        t.Numbers[RowAt] = 0;
        t.Turn = t.Next(t.Turn);
        if (Said(t, t.Turn) < 0) return;
        t.Turned = -1;
        Lead(t, t.Next(t.Dealer));
    }

    /// <summary>Three passes after a bid, a double or 257 end the auction; the bidder then names what it was bid on.</summary>
    private static void Auction(CardTable t, int code)
    {
        if (code == Pass)
        {
            t.Plates[t.Turn] = CardWords.Plate("pass");
            t.Numbers[QuietAt]++;
            t.Turn = t.Next(t.Turn);
            if (t.Numbers[BidderAt] == 0 && t.Numbers[QuietAt] == 4) { t.Stage = DealStage; t.Turn = t.Next(t.Dealer); return; }
            if (t.Numbers[BidderAt] == 0 || t.Numbers[QuietAt] < 3) return;
        }
        else if (code == Double)
        {
            t.Plates[t.Turn] = CardWords.Plate("double");
            t.Numbers[DoubledAt] = 1;
        }
        else
        {
            t.Numbers[BidAt] = code - Bid + 1;
            t.Numbers[BidderAt] = t.Turn + 1;
            t.Numbers[QuietAt] = 0;
            t.Plates[t.Turn] = CardWords.Plate("bid", BidOf(t));
            t.Turn = t.Next(t.Turn);
            return;
        }
        t.Turn = t.Numbers[BidderAt] - 1;
        t.Stage = NameStage;
        t.Numbers[PushedAt] = 1;
    }

    /// <summary>Schieber stops as soon as a side has reached the target.</summary>
    private bool Reached(CardTable t) => t.Variant <= 1 && Enumerable.Range(0, 2).Any(side => t.Score(side) + SidePoints(t, side) * Times(t, Contract(t)) >= Target(t));
    private void Finish(CardTable t) { EndHand(t); t.Stage = DealStage; t.Turn = NextDealer(t); }
    protected override bool HandDone(CardTable t) => base.HandDone(t) || Reached(t);

    // ── Weis ────────────────────────────────────────────────────────

    /// <summary>A meld: its points, its cards, and how it compares (the highest key wins).</summary>
    public readonly record struct Weis(int Points, int Key, IReadOnlyList<int> Cards);

    /// <summary>The melds in a hand. A card may count in a run and in a four.</summary>
    public static List<Weis> Melds(IReadOnlyCollection<int> hand, int contract, bool sidi = false)
    {
        var melds = new List<Weis>();
        int Top(int natural) => contract == Undenufe ? 20 - natural : natural;
        for (int s = 0; s < 4; s++)
        {
            var ranks = hand.Where(c => Card.Suit(c) == s).Select(Natural).Order().ToList();
            for (int i = 0; i < ranks.Count;)
            {
                int j = i;
                while (j + 1 < ranks.Count && ranks[j + 1] == ranks[j] + 1) j++;
                int n = j - i + 1;
                if (n >= 3)
                {
                    int points = n == 3 ? 20 : sidi && n > 5 ? 100 : (n - 3) * 50;
                    int top = Math.Max(Top(ranks[i]), Top(ranks[j]));
                    melds.Add(new Weis(points, points * 1000 + n * 40 + top * 2 + (s == contract ? 1 : 0), [.. ranks.Skip(i).Take(n).Select(r => Card.Of(s, r == 14 ? 1 : r))]));
                }
                i = j + 1;
            }
        }
        foreach (int rank in sidi ? new[] { 1, 10, 11, 12, 13 } : new[] { 1, 9, 10, 11, 12, 13 })
        {
            var four = Enumerable.Range(0, 4).Select(s => Card.Of(s, rank)).ToList();
            if (!four.All(hand.Contains)) continue;
            int points = rank == 11 ? 200 : rank == 9 ? 150 : 100;
            melds.Add(new Weis(points, points * 1000 + 900 + Top(rank == 1 ? 14 : rank) * 2, four)); // a four beats a run of the same points
        }
        if (!sidi) return melds;
        // Here a card counts in one meld only: the best ones first.
        var kept = new List<Weis>();
        foreach (var m in melds.OrderByDescending(m => m.Key)) if (!kept.Any(k => k.Cards.Intersect(m.Cards).Any())) kept.Add(m);
        return kept;
    }

    /// <summary>The side with the best meld scores all of its own; among equals, the one who plays first.</summary>
    private static void ScoreWeis(CardTable t)
    {
        List<Weis> Announced(int seat)
        {
            if ((t.Numbers[SilentAt] & (1 << seat)) != 0) return [];
            var hand = t.Hands[seat];
            return Melds(t.Numbers[DeferredAt] == 0 ? hand : [.. hand, t.Table[seat]], Contract(t), t.Variant == Sidi);
        }
        var announcements = Enumerable.Range(0, 4).Select(Announced).ToArray();
        t.Numbers[SilentAt] = 0;
        int contract = Contract(t), best = -1, holder = -1;
        for (int k = 1; k <= 4; k++)
        {
            int seat = (t.Dealer + k) % 4;
            foreach (var m in announcements[seat]) if (m.Key > best) { best = m.Key; holder = seat; }
        }
        if (holder < 0) return;
        int total = 0;
        foreach (int seat in new[] { holder, (holder + 2) % 4 })
            foreach (var m in announcements[seat])
            {
                total += m.Points;
                foreach (int c in m.Cards.Where(t.Hands[seat].Contains)) t.Where[c] = CardTable.InHand + seat + 1; // shown to everyone
            }
        t.Numbers[WeisAt] = total;
        t.Numbers[WeisSeatAt] = holder + 1;
        t.AddScore(holder % 2, total * Times(t, contract));
    }

    // ── Play ────────────────────────────────────────────────────────

    public override List<int> Legal(CardTable t)
    {
        var hand = t.Hands[t.Turn];
        if (t.TrickCount == 0 || t.TrickFull) return [.. hand];
        var trick = t.Trick();
        int led = Card.Suit(trick[0].Card), trumps = Trumps(t);
        var follow = hand.Where(c => Card.Suit(c) == led).ToList();
        if (led == trumps) return follow.Count == 0 || follow.Count == 1 && Card.Rank(follow[0]) == 11 ? [.. hand] : follow;
        var legal = follow.Count == 0 ? hand.ToList() : trumps < 0 ? follow : [.. follow, .. hand.Where(c => Card.Suit(c) == trumps)];
        // Differenzler: overtrump only when out of the suit led.
        if (t.Variant == Differenzler && follow.Count > 0 && trick.Any(x => Card.Suit(x.Card) == trumps)) return follow;
        int over = trick.Where(x => Card.Suit(x.Card) == trumps).Select(x => Strength(t, x.Card)).DefaultIfEmpty(-1).Max();
        if (over < 0 || hand.All(c => Card.Suit(c) == trumps)) return legal;
        return legal.Where(c => Card.Suit(c) != trumps || Strength(t, c) > over).ToList() is { Count: > 0 } fair ? fair : legal;
    }

    protected override bool ShowsVoid(CardTable t, int card) =>
        Card.Suit(card) != Card.Suit(t.Table[t.Leader]) && Card.Suit(card) != Trumps(t) && Card.Suit(t.Table[t.Leader]) != Trumps(t);

    public override void Play(CardTable t, int code)
    {
        if (t.Stage == PlayStage && HasWeis(t) && Card.Suit(code) == Trumps(t) && Card.Rank(code) is 12 or 13 && Card.Suit(code) == Trumps(t))
        {
            // The second of the king and queen of trumps from one hand is Stöck.
            if (t.Numbers[StockSeenAt] == t.Turn + 1)
            {
                t.Numbers[StockAt] = t.Turn + 1;
                t.AddScore(t.Turn % 2, 20 * Times(t, Contract(t)));
            }
            t.Numbers[StockSeenAt] = t.Turn + 1;
        }
        base.Play(t, code);
    }

    protected override void AfterTrick(CardTable t, int winner, IReadOnlyList<(int Seat, int Card)> trick)
    {
        if (t.Numbers[DeferredAt] != 0 && t.Hands[winner].Count == 8) ScoreWeis(t);
        if (t.Hands[winner].Count == 0) AddPoints(t, winner, 5);
    }

    protected override void EndHand(CardTable t)
    {
        if (t.Variant == Differenzler)
        {
            for (int s = 0; s < 4; s++) t.AddScore(s, -Math.Abs(Said(t, s) - PointsOf(t, s)));
            return;
        }
        if (t.Variant == Coiffeur)
        {
            int side = t.Numbers[NamedByAt] % 2, row = t.Numbers[RowAt];
            t.Numbers[GainAt] = Total(t, side) / 10 * row;
            t.AddScore(side, t.Numbers[GainAt]);
            return;
        }
        if (t.Variant == Sidi)
        {
            int side = (t.Numbers[BidderAt] - 1) % 2;
            bool made = Total(t, side) >= BidOf(t);
            for (int s = 0; s < 2; s++) t.AddScore(s, Total(t, s));
            t.AddScore(made ? side : 1 - side, BidOf(t) << t.Numbers[DoubledAt]);
            return;
        }
        for (int side = 0; side < 2; side++)
            t.AddScore(side, (SidePoints(t, side) + (SideTricks(t, side) == 9 ? 100 : 0)) * Times(t, Contract(t)));
    }

    /// <summary>A side's card points, with 100 for taking every trick.</summary>
    private int Total(CardTable t, int side) => SidePoints(t, side) + (SideTricks(t, side) == 9 ? 100 : 0);

    protected override int Winner(CardTable t) => t.Variant switch
    {
        Differenzler => t.HandNo < 8 ? -1 : Enumerable.Range(0, 4).Where(s => t.Score(s) == Enumerable.Range(0, 4).Max(t.Score)).ToList() is { Count: 1 } one ? one[0] : -2,
        Coiffeur => !AllDone(t, 0) || !AllDone(t, 1) ? -1 : Ahead(t),
        Sidi => Math.Max(t.Score(0), t.Score(1)) < Target(t) || t.Score(0) == t.Score(1) ? -1 : Ahead(t),
        _ => Math.Max(t.Score(0), t.Score(1)) < Target(t) ? -1 : Ahead(t),
    };
    private static int Ahead(CardTable t) => t.Score(0) == t.Score(1) ? -2 : t.Score(0) > t.Score(1) ? 0 : 1;

    protected override double Value(CardTable t, int seat) => t.Variant == Differenzler ? t.Score(seat) - Enumerable.Range(0, 4).Where(s => s != seat).Average(t.Score) * 0.3 : t.Score(seat % 2) - t.Score(1 - seat % 2);

    // ── Medium ──────────────────────────────────────────────────────

    private static double Power(IReadOnlyCollection<int> hand, int contract)
    {
        double power = 0;
        foreach (int c in hand)
        {
            int r = Natural(c);
            if (contract <= 3) power += Card.Suit(c) == contract ? r switch { 11 => 34, 9 => 24, 14 => 17, _ => 11 } : r == 14 ? 12 : r == 13 ? 4 : 0;
            else
            {
                int high = contract == Obenabe ? r : 20 - r;
                power += high switch { 14 => 19, 13 => 11, 12 => 6, 11 => 3, _ => 0 };
            }
        }
        return power;
    }

    protected override int CallPolicy(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        var hand = t.Hands[t.Turn];
        if (t.Stage == PredictStage)
        {
            int guess = Math.Clamp((int)Expected(hand, Contract(t)), 0, 157);
            return t.Numbers[RowAt] == 0 ? Tens + Math.Min(15, guess / 10) : Units + Math.Min(moves.Count - 1, guess / 10 == t.Numbers[RowAt] - 1 ? guess % 10 : 5);
        }
        if (t.Stage == BidStage || t.Variant == Sidi)
        {
            int trump = Enumerable.Range(0, 6).MaxBy(c => SideExpects(hand, c));
            if (t.Stage == NameStage) return NameGame + trump;
            double most = SideExpects(hand, trump);
            bool theirs = t.Numbers[BidderAt] > 0 && (t.Numbers[BidderAt] - 1) % 2 != t.Turn % 2, ours = t.Numbers[BidderAt] > 0 && !theirs;
            if (theirs && BidOf(t) >= 100 && 157 - SideExpects(hand, 0, average: true) < BidOf(t) - 25) return Double;
            int next = moves.Where(m => m >= Bid && Bids[m - Bid] <= most - (ours ? 12 : 0)).DefaultIfEmpty(0).Min();
            return next > 0 ? next : Pass;
        }
        if (t.Variant == Coiffeur)
        {
            // How much better than an ordinary deal the row would go, for as many times as it counts.
            double Gain(int m)
            {
                if (m == Push) return 6;
                int contract = m >= Joker ? (m - Joker) % 10 : m - NameGame, times = m >= Joker ? 7 + (m - Joker) / 10 : RowOf(contract) + 1;
                return (SideExpects(hand, contract) - (m >= Joker ? 122 : contract <= 3 ? 104 : 100)) * times / 10.0;
            }
            return moves.MaxBy(Gain);
        }
        double Worth(int contract) => (Power(hand, contract) - (contract <= 3 ? 52 : 58)) * Times(t, contract) + Melds(hand, contract).Sum(m => m.Points) * Times(t, contract) * 0.3;
        int best = Enumerable.Range(0, 6).MaxBy(Worth);
        return moves.Contains(Push) && Worth(best) < 22 ? Push : NameGame + best;
    }

    /// <summary>About how many points a hand takes alone in Differenzler.</summary>
    private static double Expected(IReadOnlyCollection<int> hand, int trumps)
    {
        double points = 0;
        foreach (int c in hand)
        {
            int r = Natural(c);
            points += Card.Suit(c) == trumps ? r switch { 11 => 27, 9 => 21, 14 => 15, 13 => 9, _ => 7 } : r switch { 14 => 13, 13 => 5, 12 => 2, 10 => 1.5, _ => 0.3 };
        }
        return points;
    }

    /// <summary>About how many of the 157 points a hand and an unknown partner take, with the given contract or with somebody else's.</summary>
    private static double SideExpects(IReadOnlyCollection<int> hand, int contract, bool average = false) =>
        average ? 78 + (Enumerable.Range(0, 4).Average(c => Power(hand, c)) - 40) * 0.6 : (contract <= 3 ? 56 : 60) + Power(hand, contract) * 0.75;

    /// <summary>Differenzler: win while more points are wanted, and lose the rest.</summary>
    protected override int TrickPolicy(CardTable t, IReadOnlyList<int> legal)
    {
        if (t.Variant != Differenzler || legal.Count == 1) return base.TrickPolicy(t, legal);
        int need = Said(t, t.Turn) - PointsOf(t, t.Turn);
        bool leading = t.TrickCount == 0 || t.TrickFull;
        if (leading) return need > 12 ? base.TrickPolicy(t, legal) : legal.MinBy(c => Strength(t, c) + (Card.Suit(c) == Trumps(t) ? 8 : 0));
        var trick = t.Trick();
        int winning = trick.First(x => x.Seat == Winning(t, trick)).Card, worth = trick.Sum(x => Points(t, x.Card));
        var beats = legal.Where(c => Beats(t, c, winning)).ToList();
        var under = legal.Where(c => !Beats(t, c, winning)).ToList();
        bool last = trick.Count == 3;
        if (need > 0 && beats.Count > 0 && (!last || worth + beats.Min(c => Points(t, c)) <= need + 6))
        {
            if (last) return beats.MinBy(c => Math.Abs(need - worth - Points(t, c)) > need ? 100 : -Points(t, c));
            if (need > 10) return beats.MaxBy(c => Strength(t, c) + (Card.Suit(c) == Trumps(t) ? worth > 8 ? 6 : -20 : 0));
        }
        // Throw points away once the target is met, keep them while it isn't.
        if (under.Count > 0) return need > 25 ? under.MinBy(c => Cost(t, c)) : under.MaxBy(c => Points(t, c) * 2 + Strength(t, c));
        return beats.MinBy(c => last ? Points(t, c) : Strength(t, c));
    }

    protected override IReadOnlyList<int> Candidates(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        if (t.Stage == PlayStage) return moves;
        int plan = Policy(t, moves, rng);
        return t.Stage == PredictStage ? t.Numbers[RowAt] == 0 ? [.. moves.Where(m => Math.Abs(m - plan) <= 2)] : [Units + 2, Units + 5, Units + 7]
            : t.Stage == BidStage ? [Pass, plan, .. moves.Where(m => m >= Bid).Take(2)]
            : t.Variant == Coiffeur ? [plan] : moves;
    }

    protected override double Cost(CardTable t, int card) => Points(t, card) * 1.6 + Strength(t, card) * 0.6 + (Card.Suit(card) == Trumps(t) ? 10 : 0);

    // ── Words ───────────────────────────────────────────────────────

    private static string ContractWord(int contract) => contract switch { Obenabe => "Obenabe", Undenufe => "Undenufe", _ => $"{Card.SuitWords[contract]} as trumps" };

    protected override string Label(CardTable t, int code) => t.Stage switch
    {
        PredictStage => code < Units ? $"{(code - Tens) * 10}–{Math.Min(157, (code - Tens) * 10 + 9)}" : $"{(t.Numbers[RowAt] - 1) * 10 + code - Units}",
        BidStage => code == Pass ? "Pass" : code == Double ? "Double" : code == Bid + 13 ? "257 (every trick)" : $"{Bids[code - Bid]}",
        _ when t.Variant == Sidi => Capital(ContractWord(code - NameGame)),
        _ when t.Variant == Coiffeur => code == Push ? "Pass" : code >= Joker ? $"Joker ×{7 + (code - Joker) / 10}: {ContractWord((code - Joker) % 10)}" : $"{Capital(ContractWord(code - NameGame))} (×{RowOf(code - NameGame) + 1})",
        _ => NameLabel(t, code),
    };

    private static string NameLabel(CardTable t, int code) => code == Push ? "Push to your partner"
        : code - NameGame <= 3 ? $"{Card.Suits[code - NameGame]} {Capital(Card.SuitWords[code - NameGame])} (×{Times(t, code - NameGame)})"
        : $"{ContractWord(code - NameGame)} (×{Times(t, code - NameGame)})";

    protected override string Tell(CardTable before, CardTable after, int code)
    {
        string text = base.Tell(before, after, code);
        return before.Stage == PlayStage && before.Numbers[WeisAt] == 0 && after.Numbers[WeisAt] > 0
            ? $"{text}; {Seat(after.Numbers[WeisSeatAt] - 1)}'s side shows Weis for {after.Numbers[WeisAt]}" : text;
    }

    protected override string TellCall(CardTable before, CardTable after, int code)
    {
        if (before.Stage == PredictStage) return code < Units ? "thinks about it" : $"says {Counted.Of(Said(after, before.Turn), "point")}";
        if (before.Stage == BidStage) return code == Pass ? "passes" : code == Double ? "doubles" : $"bids {Bids[code - Bid]}";
        if (before.Variant == Coiffeur) return code == Push ? "passes" : code >= Joker ? $"plays a joker (×{after.Numbers[RowAt]}): {ContractWord(Contract(after))}" : $"names {ContractWord(code - NameGame)} (×{after.Numbers[RowAt]})";
        if (code == Push) return "pushes the choice to their partner";
        string weis = after.Numbers[WeisAt] > 0 ? $"; {Seat(after.Numbers[WeisSeatAt] - 1)}'s side shows Weis for {after.Numbers[WeisAt]}" : "";
        return $"names {ContractWord(code - NameGame)}{weis}";
    }

    protected override string HandText(CardTable t, Func<int, string> name)
    {
        if (Contract(t) < 0) return "Everyone passed.";
        if (t.Variant == Differenzler) return $"Said and took: {string.Join(", ", Enumerable.Range(0, 4).Select(s => $"{name(s)} {Said(t, s)} and {PointsOf(t, s)}"))}.";
        string sides = $"{Capital(ContractWord(Contract(t)))}: {name(0)} and {name(2)} took {Counted.Of(Total(t, 0), "point")}, {name(1)} and {name(3)} {Total(t, 1)}.";
        if (t.Variant == Coiffeur) return $"{sides} {name(t.Numbers[NamedByAt])}'s side scores {Total(t, t.Numbers[NamedByAt] % 2) / 10} × {t.Numbers[RowAt]} = {t.Numbers[GainAt]}.";
        if (t.Variant == Sidi)
        {
            int side = (t.Numbers[BidderAt] - 1) % 2;
            bool made = Total(t, side) >= BidOf(t);
            sides += $" {name(t.Numbers[BidderAt] - 1)} bid {BidOf(t)}{(t.Numbers[DoubledAt] == 1 ? ", doubled," : "")} and {(made ? "made it" : "fell short")}: {BidOf(t) << t.Numbers[DoubledAt]} more for {(made ? "them" : "the other side")}.";
            return t.Numbers[WeisAt] > 0 ? $"{sides} Weis: {t.Numbers[WeisAt]} for {name(t.Numbers[WeisSeatAt] - 1)}'s side." : sides;
        }
        string text = $"{Capital(ContractWord(Contract(t)))}: {name(0)} and {name(2)} took {Counted.Of(SidePoints(t, 0), "point")}, {name(1)} and {name(3)} {SidePoints(t, 1)}{(Times(t, Contract(t)) > 1 ? $", counted {Times(t, Contract(t))} times" : "")}.";
        if (t.Numbers[WeisAt] > 0) text += $" Weis: {t.Numbers[WeisAt]} for {name(t.Numbers[WeisSeatAt] - 1)}'s side.";
        if (t.Numbers[StockAt] > 0) text += $" Stöck for {name(t.Numbers[StockAt] - 1)}.";
        if (t.Hands.Any(h => h.Count > 0)) text += " The target is reached, so the hand stops here.";
        else if (SideTricks(t, 0) is 0 or 9) text += " Every trick: a match, 100 more.";
        return text;
    }

    protected override string ScoreText(CardTable t, Func<int, string> name) =>
        t.Variant == Differenzler ? $"Deal {Math.Max(1, t.HandNo)} of 8. Charged so far: {string.Join(", ", Enumerable.Range(0, 4).Select(s => $"{name(s)} {-t.Score(s)}"))}."
        : t.Variant == Coiffeur ? $"Deal {Math.Max(1, t.HandNo)} of 16. {name(0)} and {name(2)} {t.Score(0)}, {name(1)} and {name(3)} {t.Score(1)}."
        : $"{name(0)} and {name(2)} {t.Score(0)}, {name(1)} and {name(3)} {t.Score(1)}, to {Target(t)}.";

    protected override string Prompt(CardTable t, Func<int, string> name)
    {
        if (t.Stage == PredictStage)
            return t.Numbers[RowAt] == 0 ? $"Trumps are {Card.SuitWords[Contract(t)]}. How many of the 157 points will you take? First the tens." : "And exactly?";
        if (t.Stage == BidStage)
            return t.Numbers[BidderAt] == 0 ? "Bid how many points your side will take, or pass. You say what in if nobody goes higher." : $"{name(t.Numbers[BidderAt] - 1)} bids {BidOf(t)}. Bid higher, or pass{((t.Numbers[BidderAt] - 1) % 2 != t.Turn % 2 ? ", or double" : "")}.";
        if (t.Stage == NameStage && t.Variant == Sidi) return $"The bid is yours at {BidOf(t)}{(t.Numbers[DoubledAt] == 1 ? ", doubled" : "")}. Say what you play it in.";
        if (t.Stage == NameStage && t.Variant == Coiffeur)
            return Rows(t).Contains(Push) ? "Name one of the contracts your side has left, or pass." : "Everyone passed, so you must name one of the contracts your side has left.";
        if (t.Stage == NameStage) return t.Numbers[PushedAt] == 1 ? "Your partner pushed the choice to you. Name the contract." : "Name the contract, or push the choice to your partner.";
        string text = t.Variant == Differenzler ? $"Trumps are {Card.SuitWords[Contract(t)]}. You said {Said(t, t.Turn)} and have {PointsOf(t, t.Turn)}. "
            : $"{name(t.Numbers[NamedByAt])} named {ContractWord(Contract(t))}. Points: yours {SidePoints(t, t.Turn)}, theirs {SidePoints(t, t.Next(t.Turn))}. ";
        if (t.TrickCount == 0 || t.TrickFull) return text + "Your lead.";
        int led = Card.Suit(t.Table[t.Leader]);
        return text + (t.Hands[t.Turn].Any(c => Card.Suit(c) == led) ? $"Follow with {Card.SuitWords[led]}{(led != Trumps(t) && Trumps(t) >= 0 ? ", or trump" : "")}." : "You can't follow: play any card, but no lower trump.");
    }
}
