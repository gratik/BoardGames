using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Casino, by Pagat's rules, and Suipi, the Samoan game that came from it:
/// <list type="bullet">
/// <item>52 cards, four to each player at a time and four on the table. A card takes cards of its number, and sets that
/// add up to it, as many as there are; a court card takes one of its own kind.</item>
/// <item>A number card can also <em>build</em>: laid with others so that they add up to a card still in the hand, they are
/// taken together later, by whoever has that card.</item>
/// <item>Most cards 3, most spades 1, each ace 1, the ten of diamonds 2, the two of spades 1, and in Suipi a point a sweep.</item>
/// </list>
/// Builds lie in places 25 to 39 of the table, five cards each; up to three at a time.
/// </summary>
public sealed class CasinoRules(Random random) : FishingRules(random)
{
    public CasinoRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] Variants = ["Casino, to 21", "With sweeps, to 21", "Suipi, one deal each"];
    public const int Builds = 3, BuildSize = 5;
    private const int ValueAt = CardTable.Free + 10, OwnerAt = CardTable.Free + 13, MultipleAt = CardTable.Free + 16;
    private static readonly int[] AllCards = [.. Enumerable.Range(0, Card.Count)];

    public override GameType Type => GameType.Casino;
    protected override bool PlaysWith(int players) => players is >= 2 and <= 4;
    protected override IReadOnlyList<int> PackCards => AllCards;
    protected override int HandSize => 4;

    /// <summary>What a number card counts for; 0 for a court card.</summary>
    private static int Number(int card) => Card.Rank(card) is <= 10 and var r ? r : 0;

    /// <summary>What build b must be taken with, or 0 when there is none.</summary>
    public static int BuildValue(CardTable t, int b) => t.Numbers[ValueAt + b];
    private static int Owner(CardTable t, int b) => t.Numbers[OwnerAt + b];
    private static bool Multiple(CardTable t, int b) => t.Numbers[MultipleAt + b] == 1;
    private static IEnumerable<int> BuildCards(CardTable t, int b) => Enumerable.Range(Loose + b * BuildSize, BuildSize).Select(k => t.Table[k]).Where(c => c >= 0);
    private static List<int> LooseCards(CardTable t) => t.Table.Take(Loose).Where(c => c >= 0).ToList();
    private static int OwnedBy(CardTable t, int seat) => Enumerable.Range(0, Builds).FirstOrDefault(b => BuildValue(t, b) > 0 && Owner(t, b) == seat, -1);

    // ── What a card can do ──────────────────────────────────────────

    /// <summary>What a card does: takes cards, or goes into build <paramref name="Into"/> (−1 for taking) with loose cards, making it worth <paramref name="Value"/>.</summary>
    public sealed record Act(List<int> Cards, int Into = -1, int Value = 0, bool Multiple = false);

    /// <summary>The largest choices of sets, each worth the sum, that share no card.</summary>
    private static List<List<int>> Largest(List<int> loose, int sum)
    {
        var sets = Sums(loose, sum, Number);
        var found = new List<List<int>>();
        void Add(int from, List<int> chosen)
        {
            bool more = false;
            for (int k = 0; k < sets.Count; k++)
            {
                if (sets[k].Any(chosen.Contains)) continue;
                more = true;
                if (k >= from && found.Count < 20) Add(k + 1, [.. chosen, .. sets[k]]);
            }
            if (!more && chosen.Count > 0 && !found.Any(f => f.ToHashSet().SetEquals(chosen))) found.Add(chosen);
        }
        Add(0, []);
        return found;
    }

    public List<Act> Acts(CardTable t, int card)
    {
        var acts = new List<Act>();
        var loose = LooseCards(t);
        int n = Number(card), seat = t.Turn;
        if (n == 0) return [.. loose.Where(c => Card.Rank(c) == Card.Rank(card)).Select(c => new Act([c]))];

        // Taking: every build of its number, and as many loose cards as it can.
        var built = Enumerable.Range(0, Builds).Where(b => BuildValue(t, b) == n).SelectMany(b => BuildCards(t, b)).ToList();
        var largest = Largest(loose, n);
        if (largest.Count == 0 && built.Count > 0) acts.Add(new Act(built));
        else acts.AddRange(largest.Select(l => new Act([.. l, .. built])));

        // Building, towards a number still held.
        var rest = t.Hands[seat].Where(c => c != card).ToList();
        foreach (int v in rest.Select(Number).Where(v => v > 0).Distinct().Order())
        {
            int same = Enumerable.Range(0, Builds).FirstOrDefault(b => BuildValue(t, b) == v, -1);
            int free = Enumerable.Range(0, Builds).FirstOrDefault(b => BuildValue(t, b) == 0, -1);
            if (v == n)
            {
                if (same >= 0) acts.Add(new Act([], same, v, true));
                else if (free >= 0) foreach (var l in largest) acts.Add(new Act(l, free, v, true));
            }
            else if (v > n)
            {
                foreach (var l in Sums(loose, v - n, Number))
                    if (same >= 0) acts.Add(new Act(l, same, v, true));
                    else if (free >= 0) acts.Add(new Act(l, free, v));
                // Raising a build that is still a single sum.
                for (int b = 0; b < Builds; b++)
                    if (BuildValue(t, b) > 0 && !Multiple(t, b) && BuildValue(t, b) + n == v && same < 0) acts.Add(new Act([], b, v));
            }
        }
        acts.RemoveAll(a => a.Into >= 0 && BuildCards(t, a.Into).Count() + a.Cards.Count + 1 > BuildSize);
        // Whoever built last must keep a card to take it with.
        acts.RemoveAll(a => Enumerable.Range(0, Builds).Any(b => BuildValue(t, b) > 0 && Owner(t, b) == seat + 1 && b != a.Into
            && !(a.Into < 0 && BuildValue(t, b) == n) && rest.All(c => Number(c) != BuildValue(t, b))));
        return acts;
    }

    public override List<List<int>> Takes(CardTable t, int card) => Number(card) == 0
        ? [.. LooseCards(t).Where(c => Card.Rank(c) == Card.Rank(card)).Select(c => new List<int> { c })]
        : [.. Largest(LooseCards(t), Number(card))];

    public override IReadOnlyList<int> Moves(CardTable t)
    {
        var moves = new List<int>();
        bool builder = Enumerable.Range(0, Builds).Any(b => BuildValue(t, b) > 0 && Owner(t, b) == t.Turn + 1);
        foreach (int card in t.Hands[t.Turn])
        {
            for (int k = Math.Min(60, Acts(t, card).Count); k > 0; k--) moves.Add(k * 100 + card);
            if (!builder) moves.Add(card);
        }
        return moves.Count > 0 ? moves : [.. t.Hands[t.Turn]];
    }

    public override void Play(CardTable t, int code)
    {
        int card = code % 100, seat = t.Turn;
        if (code < 100) { base.Play(t, code); return; }
        var act = Acts(t, card)[code / 100 - 1];
        t.Hands[seat].Remove(card);
        if (act.Into < 0)
        {
            Take(t, seat, card, act.Cards);
            for (int b = 0; b < Builds; b++) if (!BuildCards(t, b).Any()) t.Numbers[ValueAt + b] = t.Numbers[OwnerAt + b] = t.Numbers[MultipleAt + b] = 0;
        }
        else
        {
            foreach (int c in act.Cards) t.Table[Array.IndexOf(t.Table, c)] = -1;
            var cards = BuildCards(t, act.Into).Concat(act.Cards).Append(card).ToList();
            for (int k = 0; k < cards.Count; k++) t.Table[Loose + act.Into * BuildSize + k] = cards[k];
            t.Where[card] = CardTable.Gone;
            t.Numbers[ValueAt + act.Into] = act.Value;
            t.Numbers[OwnerAt + act.Into] = seat + 1;
            if (act.Multiple) t.Numbers[MultipleAt + act.Into] = 1;
        }
        Next(t);
    }

    protected override bool SweepCounts(CardTable t) => t.Variant > 0;

    // ── Choosing a card, then what it does ──────────────────────────

    protected override bool Picks(CardTable t) => true;
    protected override bool PicksOne => true;
    protected override (int Card, int Cell)? PlayedTo(CardTable t, int code) => null;
    protected override IReadOnlyList<int>? CardsOf(CardTable t, int code) => [code % 100];

    protected override string Label(CardTable t, int code)
    {
        int card = code % 100;
        if (code < 100) return $"Lay down the {Name(card)}";
        var act = Acts(t, card)[code / 100 - 1];
        if (act.Into < 0) return $"Take {Names(act.Cards)}";
        string with = act.Cards.Count > 0 ? $" with {Names(act.Cards)}" : BuildCards(t, act.Into).Any() ? $" on {Names(BuildCards(t, act.Into))}" : "";
        return $"Build {act.Value}{(act.Multiple ? "s" : "")}{with}";
    }

    protected override string Tell(CardTable before, CardTable after, int code)
    {
        int card = code % 100, side = Side(before, before.Turn);
        if (code < 100) return $"lays down the {Name(card)}";
        var act = Acts(before, card)[code / 100 - 1];
        if (act.Into >= 0) return $"builds {act.Value} with the {Name(card)}{(act.Cards.Count > 0 ? $" and {Names(act.Cards)}" : "")}";
        return $"takes {Names(act.Cards)} with the {Name(card)}{(Sweeps(after, side) > Sweeps(before, side) ? $": {SweepWord}!" : "")}";
    }

    protected override string? TableWord(int slot) => slot < Loose ? "on the table" : "in a build";
    protected override string SweepWord => "sweep";

    // ── Scoring ─────────────────────────────────────────────────────

    private static readonly int BigCasino = Card.Of(2, 10), LittleCasino = Card.Of(0, 2);

    private static int Fixed(CardTable t, int side) =>
        Taken(t, side, c => Card.Rank(c) == 1) + Taken(t, side, c => c == BigCasino) * 2 + Taken(t, side, c => c == LittleCasino) + (t.Variant > 0 ? Sweeps(t, side) : 0);

    protected override void EndDeal(CardTable t)
    {
        int cards = Most(t, s => Taken(t, s, _ => true)), spades = Most(t, s => Taken(t, s, c => Card.Suit(c) == 0));
        if (cards >= 0) t.AddScore(cards, 3);
        if (spades >= 0) t.AddScore(spades, 1);
        for (int s = 0; s < Sides(t); s++) t.AddScore(s, Fixed(t, s));
    }

    protected override int Winner(CardTable t)
    {
        if (t.Variant != 2) return Reached(t, 21);
        return t.HandNo < t.Players ? -1 : Most(t, s => t.Score(s)) is >= 0 and var s ? s : -2;
    }

    protected override string HandText(CardTable t, Func<int, string> name) => string.Join(" ", Enumerable.Range(0, Sides(t)).Select(s =>
        $"{SideName(t, s, name)}: {Count(Taken(t, s, _ => true), "card")}, {Count(Taken(t, s, c => Card.Suit(c) == 0), "spade")}, {Count(Taken(t, s, c => Card.Rank(c) == 1), "ace")}{(t.Variant > 0 ? $", {Count(Sweeps(t, s), SweepWord)}" : "")}."));

    protected override string Prompt(CardTable t, Func<int, string> name)
    {
        var builds = Enumerable.Range(0, Builds).Where(b => BuildValue(t, b) > 0).Select(b => $"{Names(BuildCards(t, b))} (needs {(BuildValue(t, b) == 1 ? "an ace" : $"a {BuildValue(t, b)}")})").ToList();
        string text = builds.Count > 0 ? $"Built: {string.Join("; ", builds)}. " : "";
        bool mine = Enumerable.Range(0, Builds).Any(b => BuildValue(t, b) > 0 && Owner(t, b) == t.Turn + 1);
        return $"{(t.Stock.Count == 0 ? "Last cards. " : "")}{text}Pick a card, then choose what it does.{(mine ? " You have a build, so you must take or build." : "")}";
    }

    // ── Medium ──────────────────────────────────────────────────────

    protected override double Worth(CardTable t, int card) =>
        0.12 + (Card.Suit(card) == 0 ? 0.12 : 0) + (Card.Rank(card) == 1 ? 1 : 0) + (card == BigCasino ? 2 : card == LittleCasino ? 1 : 0);

    protected override double SweepWorth => 1;

    protected override double Value(CardTable t, int seat)
    {
        // Cards and spades count a little beside the score, so that a narrow miss still tells.
        int side = Side(t, seat);
        return base.Value(t, seat) + Taken(t, side, _ => true) * 0.05 + Taken(t, side, c => Card.Suit(c) == 0) * 0.05;
    }

    /// <summary>What a choice looks worth, by what it takes and how likely a build is to come back.</summary>
    private double Rate(CardTable t, int code)
    {
        var hand = t.Hands[t.Turn];
        int card = code % 100;
        if (code < 100) return -Worth(t, card) - (LooseCards(t).Any(c => Number(c) + Number(card) is <= 10) ? 0.1 : 0);
        var act = Acts(t, card)[code / 100 - 1];
        double cards = act.Cards.Append(card).Sum(c => Worth(t, c));
        if (act.Into < 0) return cards + (t.Variant > 0 && act.Cards.Count == t.Table.Count(c => c >= 0) ? 1 : 0);
        // A build pays only if nobody else has the card for it.
        int hidden = AllCards.Count(c => t.Where[c] == 0 && !hand.Contains(c));
        int others = AllCards.Count(c => Number(c) == act.Value && t.Where[c] == 0 && !hand.Contains(c));
        double danger = hidden == 0 ? 0 : Math.Min(1, others * 4.0 * (t.Players - 1) / Math.Max(4, hidden));
        int taker = hand.First(c => c != card && Number(c) == act.Value);
        return (cards + BuildCards(t, act.Into).Sum(c => Worth(t, c)) + Worth(t, taker)) * (1 - danger) * 0.85 - cards * danger * 0.5;
    }

    protected override int Policy(CardTable t, IReadOnlyList<int> moves, Random rng) => moves.MaxBy(m => Rate(t, m));
    protected override IReadOnlyList<int> Candidates(CardTable t, IReadOnlyList<int> moves, Random rng) => [.. moves.OrderByDescending(m => Rate(t, m)).Take(5)];
}
