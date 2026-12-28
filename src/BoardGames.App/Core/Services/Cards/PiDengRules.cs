using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Pi deng, "turning up reds", from Laos, for two:
/// <list type="bullet">
/// <item>Ten cards each, twelve on the table, twenty in the pile. Play a card, then turn one from the pile: each takes
/// one card it matches, or stays. Two numbers match when they make ten; tens and court cards take their own kind.</item>
/// <item>Three tens, jacks, queens or kings among the first twelve go to the player who starts.</item>
/// <item>Only red cards score: numbers their number, court cards 10, an ace 20, or 30 with a red nine to lift it.</item>
/// </list>
/// The turned card is a choice of its own (<see cref="TurnStage"/>) only when it matches more than one card.
/// </summary>
public sealed class PiDengRules(Random random) : FishingRules(random)
{
    public PiDengRules() : this(new Random()) { }

    public const int TurnStage = 2;
    private static readonly int[] AllCards = [.. Enumerable.Range(0, Card.Count)];

    public override GameType Type => GameType.PiDeng;
    protected override bool PlaysWith(int players) => players == 2;
    protected override IReadOnlyList<int> PackCards => AllCards;
    protected override int HandSize => 10;
    protected override int TableSize(CardTable t) => 12;
    protected override bool SweepCounts(CardTable t) => false;
    protected override double SweepWorth => 0;

    private static bool Match(int a, int b) => Card.Rank(a) is var x && Card.Rank(b) is var y && (x < 10 && y < 10 ? x + y == 10 : x == y);

    public override List<List<int>> Takes(CardTable t, int card) => [.. OnTable(t).Where(c => Match(card, c)).Select(c => new List<int> { c })];

    protected override void DealHand(CardTable t, Random rng)
    {
        base.DealHand(t, rng);
        TakeSets(t);
    }

    /// <summary>Three of a kind that only take each other could not all be taken: they go to the player who starts, a fourth with them.</summary>
    public static void TakeSets(CardTable t)
    {
        foreach (var set in OnTable(t).Where(c => Card.Rank(c) >= 10).GroupBy(Card.Rank).Where(g => g.Count() >= 3).ToList()) Win(t, t.Turn, set);
    }

    private static void Win(CardTable t, int seat, IEnumerable<int> cards)
    {
        foreach (int c in cards)
        {
            if (Array.IndexOf(t.Table, c) is >= 0 and var at) t.Table[at] = -1;
            t.Where[c] = seat + 1;
            t.Piles[seat]++;
        }
        t.SetScore(seat, Points(t, seat));
    }

    /// <summary>What a player's red cards are worth. Each red nine lifts one red ace.</summary>
    public static int Points(CardTable t, int seat)
    {
        var red = AllCards.Where(c => Card.IsRed(c) && t.Where[c] == seat + 1).Select(Card.Rank).ToList();
        return red.Sum(r => r == 1 ? 20 : Math.Min(r, 10)) + 10 * Math.Min(red.Count(r => r == 1), red.Count(r => r == 9));
    }

    // ── A turn ──────────────────────────────────────────────────────

    public override IReadOnlyList<int> Moves(CardTable t) => t.Stage == TurnStage
        ? [.. Enumerable.Range(1, Takes(t, t.Turned).Count).Select(k => k * 100 + t.Turned)] : base.Moves(t);

    public override void Play(CardTable t, int code)
    {
        int card = code % 100;
        bool turned = t.Stage == TurnStage;
        if (turned) t.Turned = -1; else t.Hands[t.Turn].Remove(card);
        Settle(t, card, code / 100 - 1);
        if (!turned)
        {
            int next = CardRules.Take(t.Stock, 1)[0];
            if (Takes(t, next).Count > 1) { t.Turned = next; t.Stage = TurnStage; return; }
            Settle(t, next, 0);
        }
        t.Stage = PlayStage;
        t.Turn = t.Next(t.Turn);
        if (t.Stock.Count > 0) return;
        Win(t, t.Dealer, OnTable(t));
        t.Stage = DealStage;
    }

    /// <summary>A card takes the k-th card it matches, or stays when there is none.</summary>
    private void Settle(CardTable t, int card, int k)
    {
        if (Takes(t, card) is { Count: > 0 } takes) { Win(t, t.Turn, [card, .. takes[k]]); return; }
        t.Table[Array.IndexOf(t.Table, -1)] = card;
        t.Where[card] = CardTable.Gone;
    }

    protected override void EndDeal(CardTable t) { } // Play ends it
    protected override int Winner(CardTable t) => t.HandNo == 0 ? -1 : t.Score(0) == t.Score(1) ? -2 : t.Score(0) > t.Score(1) ? 0 : 1;

    // ── The computer ────────────────────────────────────────────────

    protected override double Worth(CardTable t, int card)
    {
        if (!Card.IsRed(card)) return 0;
        int other = Card.Rank(card) == 1 ? 9 : 1;
        double points = Card.Rank(card) == 1 ? 20 : Math.Min(10, Card.Rank(card));
        // An ace and a nine are worth ten more together: all of it with the other one won, some while it is about.
        if (Card.Rank(card) is 1 or 9)
            points += new[] { Card.Of(1, other), Card.Of(3, other) }.Max(c => t.Where[c] == t.Turn + 1 ? 10 : t.Where[c] is 0 or CardTable.Gone ? 3 : 0);
        return points / 10;
    }

    protected override int Easy(CardTable t, IReadOnlyList<int> moves)
    {
        var takes = moves.Where(m => m >= 100).ToList();
        return base.Easy(t, takes.Count > 0 ? takes : moves);
    }

    // ── Words ───────────────────────────────────────────────────────

    protected override (int Card, int Cell)? PlayedTo(CardTable t, int code) => t.Stage == TurnStage ? null : base.PlayedTo(t, code);
    protected override int? ButtonCell(CardTable t, int code) => t.Stage == TurnStage ? CardTable.TableCell(Array.IndexOf(t.Table, Takes(t, code % 100)[code / 100 - 1][0])) : null;

    /// <summary>"takes 7♦ with 3♠, turns K♥, stays": both halves of a turn, or the second when it was a choice.</summary>
    protected override string Tell(CardTable before, CardTable after, int code)
    {
        int card = code % 100;
        if (before.Stage == TurnStage) return $"takes {Name(Takes(before, card)[code / 100 - 1][0])} with the turned {Name(card)}";
        string first = code < 100 ? $"lays down the {Name(card)}" : $"takes {Name(Takes(before, card)[code / 100 - 1][0])} with the {Name(card)}";
        int turned = before.Stock[^1];
        if (after.Stage == TurnStage) return $"{first}, turns {Name(turned)}";
        var mid = before.Clone();
        mid.Hands[mid.Turn].Remove(card);
        Settle(mid, card, code / 100 - 1);
        return $"{first}, turns {Name(turned)}, {(Takes(mid, turned) is { Count: > 0 } takes ? $"takes {Name(takes[0][0])}" : "stays")}";
    }

    protected override string Prompt(CardTable t, Func<int, string> name) =>
        t.Stage == TurnStage ? $"The pile turned up {Name(t.Turned)}. Choose the card it takes." : "Play a card.";

    protected override string HandText(CardTable t, Func<int, string> name) => t.Stage == DealStage && Winner(t) == -2 ? "Equal totals." : "";
}
