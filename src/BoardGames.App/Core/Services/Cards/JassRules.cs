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
/// <item>Black suits count once, red ones twice, Obenabe three times and Undenufe four times. 3000 points win.</item>
/// </list>
/// </summary>
public sealed class JassRules(Random random) : TrickRules(random)
{
    public JassRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [4];
    public static readonly string[] Variants = ["To 3000", "To 1000, everything single"];
    public const int NameStage = 2;
    /// <summary>Contracts beside the four suits.</summary>
    public const int Obenabe = 4, Undenufe = 5;
    public const int Push = 101, NameGame = 110;
    private const int ContractAt = CardTable.Free, PushedAt = CardTable.Free + 1, WeisAt = CardTable.Free + 2, WeisSeatAt = CardTable.Free + 3,
        StockSeenAt = CardTable.Free + 4, StockAt = CardTable.Free + 5, NamedByAt = CardTable.Free + 6;
    private static readonly int[] AllCards = [.. Suited(1, 6, 7, 8, 9, 10, 11, 12, 13)];

    public override GameType Type => GameType.Jass;
    protected override bool PlaysWith(int players) => players == 4;
    protected override bool Partners(int players) => true;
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

    private static int Target(CardTable t) => t.Variant == 1 ? 1000 : 3000;
    /// <summary>How many times a contract counts.</summary>
    public static int Times(CardTable t, int contract) => t.Variant == 1 ? 1 : contract switch { 0 or 3 => 1, 1 or 2 => 2, Obenabe => 3, _ => 4 };

    protected override void DealHand(CardTable t, Random rng)
    {
        var pack = Shuffle(AllCards, rng);
        for (int k = 1; k <= 4; k++) t.Hands[(t.Dealer + k) % 4].AddRange(Take(pack, 9));
        t.Stage = NameStage;
        t.Turn = t.Next(t.Dealer);
    }

    protected override IReadOnlyList<int> Calls(CardTable t) =>
        [.. t.Numbers[PushedAt] == 0 ? [Push] : Array.Empty<int>(), .. Enumerable.Range(NameGame, 6)];

    protected override void Call(CardTable t, int code)
    {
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
        ScoreWeis(t);
        Lead(t, t.Next(t.Dealer));
    }

    // ── Weis ────────────────────────────────────────────────────────

    /// <summary>A meld: its points, its cards, and how it compares (the highest key wins).</summary>
    public readonly record struct Weis(int Points, int Key, IReadOnlyList<int> Cards);

    /// <summary>The melds in a hand. A card may count in a run and in a four.</summary>
    public static List<Weis> Melds(IReadOnlyCollection<int> hand, int contract)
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
                    int points = n == 3 ? 20 : (n - 3) * 50;
                    int top = Math.Max(Top(ranks[i]), Top(ranks[j]));
                    melds.Add(new Weis(points, points * 1000 + n * 40 + top * 2 + (s == contract ? 1 : 0), [.. ranks.Skip(i).Take(n).Select(r => Card.Of(s, r == 14 ? 1 : r))]));
                }
                i = j + 1;
            }
        }
        foreach (int rank in new[] { 1, 9, 10, 11, 12, 13 })
        {
            var four = Enumerable.Range(0, 4).Select(s => Card.Of(s, rank)).ToList();
            if (!four.All(hand.Contains)) continue;
            int points = rank == 11 ? 200 : rank == 9 ? 150 : 100;
            melds.Add(new Weis(points, points * 1000 + 900 + Top(rank == 1 ? 14 : rank) * 2, four)); // a four beats a run of the same points
        }
        return melds;
    }

    /// <summary>The side with the best meld scores all of its own; among equals, the one who plays first.</summary>
    private static void ScoreWeis(CardTable t)
    {
        int contract = Contract(t), best = -1, holder = -1;
        for (int k = 1; k <= 4; k++)
        {
            int seat = (t.Dealer + k) % 4;
            foreach (var m in Melds(t.Hands[seat], contract)) if (m.Key > best) { best = m.Key; holder = seat; }
        }
        if (holder < 0) return;
        int total = 0;
        foreach (int seat in new[] { holder, (holder + 2) % 4 })
            foreach (var m in Melds(t.Hands[seat], contract))
            {
                total += m.Points;
                foreach (int c in m.Cards) t.Where[c] = CardTable.InHand + seat + 1; // shown to everyone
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
        int over = trick.Where(x => Card.Suit(x.Card) == trumps).Select(x => Strength(t, x.Card)).DefaultIfEmpty(-1).Max();
        if (over < 0 || hand.All(c => Card.Suit(c) == trumps)) return legal;
        return legal.Where(c => Card.Suit(c) != trumps || Strength(t, c) > over).ToList() is { Count: > 0 } fair ? fair : legal;
    }

    protected override bool ShowsVoid(CardTable t, int card) =>
        Card.Suit(card) != Card.Suit(t.Table[t.Leader]) && Card.Suit(card) != Trumps(t) && Card.Suit(t.Table[t.Leader]) != Trumps(t);

    public override void Play(CardTable t, int code)
    {
        if (t.Stage == PlayStage && Card.Suit(code) == Trumps(t) && Card.Rank(code) is 12 or 13 && Card.Suit(code) == Trumps(t))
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
        if (t.Hands[winner].Count == 0) AddPoints(t, winner, 5);
    }

    protected override void EndHand(CardTable t)
    {
        for (int side = 0; side < 2; side++)
            t.AddScore(side, (SidePoints(t, side) + (SideTricks(t, side) == 9 ? 100 : 0)) * Times(t, Contract(t)));
    }

    protected override int Winner(CardTable t) =>
        Math.Max(t.Score(0), t.Score(1)) < Target(t) ? -1 : t.Score(0) == t.Score(1) ? -2 : t.Score(0) > t.Score(1) ? 0 : 1;

    protected override double Value(CardTable t, int seat) => t.Score(seat % 2) - t.Score(1 - seat % 2);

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
        double Worth(int contract) => (Power(hand, contract) - (contract <= 3 ? 52 : 58)) * Times(t, contract) + Melds(hand, contract).Sum(m => m.Points) * Times(t, contract) * 0.3;
        int best = Enumerable.Range(0, 6).MaxBy(Worth);
        return moves.Contains(Push) && Worth(best) < 22 ? Push : NameGame + best;
    }

    protected override double Cost(CardTable t, int card) => Points(t, card) * 1.6 + Strength(t, card) * 0.6 + (Card.Suit(card) == Trumps(t) ? 10 : 0);

    // ── Words ───────────────────────────────────────────────────────

    private static string ContractWord(int contract) => contract switch { Obenabe => "Obenabe", Undenufe => "Undenufe", _ => $"{Card.SuitWords[contract]} as trumps" };

    protected override string Label(CardTable t, int code) => code == Push ? "Push to your partner"
        : code - NameGame <= 3 ? $"{Card.Suits[code - NameGame]} {Capital(Card.SuitWords[code - NameGame])} (×{Times(t, code - NameGame)})"
        : $"{ContractWord(code - NameGame)} (×{Times(t, code - NameGame)})";

    protected override string TellCall(CardTable before, CardTable after, int code)
    {
        if (code == Push) return "pushes the choice to their partner";
        string weis = after.Numbers[WeisAt] > 0 ? $"; {Seat(after.Numbers[WeisSeatAt] - 1)}'s side shows Weis for {after.Numbers[WeisAt]}" : "";
        return $"names {ContractWord(code - NameGame)}{weis}";
    }

    protected override string HandText(CardTable t, Func<int, string> name)
    {
        string text = $"{Capital(ContractWord(Contract(t)))}: {name(0)} and {name(2)} took {SidePoints(t, 0)} points, {name(1)} and {name(3)} {SidePoints(t, 1)}{(Times(t, Contract(t)) > 1 ? $", counted {Times(t, Contract(t))} times" : "")}.";
        if (t.Numbers[WeisAt] > 0) text += $" Weis: {t.Numbers[WeisAt]} for {name(t.Numbers[WeisSeatAt] - 1)}'s side.";
        if (t.Numbers[StockAt] > 0) text += $" Stöck for {name(t.Numbers[StockAt] - 1)}.";
        if (SideTricks(t, 0) is 0 or 9) text += " Every trick: a match, 100 more.";
        return text;
    }

    protected override string ScoreText(CardTable t, Func<int, string> name) => $"{name(0)} and {name(2)} {t.Score(0)}, {name(1)} and {name(3)} {t.Score(1)}, to {Target(t)}.";

    protected override string Prompt(CardTable t, Func<int, string> name)
    {
        if (t.Stage == NameStage) return t.Numbers[PushedAt] == 1 ? "Your partner pushed the choice to you. Name the contract." : "Name the contract, or push the choice to your partner.";
        string text = $"{name(t.Numbers[NamedByAt])} named {ContractWord(Contract(t))}. Points: yours {SidePoints(t, t.Turn)}, theirs {SidePoints(t, t.Next(t.Turn))}. ";
        if (t.TrickCount == 0 || t.TrickFull) return text + "Your lead.";
        int led = Card.Suit(t.Table[t.Leader]);
        return text + (t.Hands[t.Turn].Any(c => Card.Suit(c) == led) ? $"Follow with {Card.SuitWords[led]}{(led != Trumps(t) && Trumps(t) >= 0 ? ", or trump" : "")}." : "You can't follow: play any card, but no lower trump.");
    }
}
