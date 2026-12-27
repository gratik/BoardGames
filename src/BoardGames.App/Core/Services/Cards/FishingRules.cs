using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// The shared part of the fishing games: cards from the hand take cards of the same worth from the table, or lie down
/// among them; hands are dealt a few cards at a time until the pack is used up, and whoever took last gets the rest.
/// <para>A card under 100 is laid down; <c>100 × (k + 1) + card</c> takes the k-th of the things it can (<see cref="Takes"/>).</para>
/// </summary>
public abstract class FishingRules(Random random) : CardRules(random)
{
    public const int PlayStage = 1;
    /// <summary>The cards lying loose keep to these places.</summary>
    protected const int Loose = 25;
    private const int SweepAt = CardTable.Free, LastAt = CardTable.Free + 6;

    protected abstract IReadOnlyList<int> PackCards { get; }
    protected abstract int HandSize { get; }
    /// <summary>How many cards each player gets at a time, and how many lie on the table to begin with, where the rule set decides.</summary>
    protected virtual int Dealt(CardTable t) => HandSize;
    protected virtual int TableSize(CardTable t) => 4;
    protected override bool Partners(int players) => players == 4;
    protected static int Sides(CardTable t) => t.Players == 4 ? 2 : t.Players;
    protected static int Side(CardTable t, int seat) => seat % Sides(t);

    /// <summary>The sweeps a side has made this deal.</summary>
    public static int Sweeps(CardTable t, int side) => t.Numbers[SweepAt + side];
    protected static void AddSweep(CardTable t, int side) => t.Numbers[SweepAt + side]++;
    /// <summary>The seat that took last, or −1.</summary>
    protected static int LastTaker(CardTable t) => t.Numbers[LastAt] - 1;
    protected static void SetLastTaker(CardTable t, int seat) => t.Numbers[LastAt] = seat + 1;

    protected static List<int> OnTable(CardTable t) => t.Table.Where(c => c >= 0).ToList();
    protected static int Taken(CardTable t, int side, Func<int, bool> which) =>
        Enumerable.Range(0, CardTable.Cards).Count(c => t.Where[c] is >= 1 and <= CardTable.MaxSeats && Side(t, t.Where[c] - 1) == side && which(c));

    /// <summary>The sets of table cards a card may take.</summary>
    public abstract List<List<int>> Takes(CardTable t, int card);
    /// <summary>Whether a card that can take something may be laid down instead.</summary>
    protected virtual bool MayDecline => false;
    /// <summary>Whether clearing the table counts now.</summary>
    protected virtual bool SweepCounts(CardTable t) => t.Stock.Count > 0 || t.Hands.Any(h => h.Count > 0);
    /// <summary>Scores a finished deal.</summary>
    protected abstract void EndDeal(CardTable t);
    /// <summary>What a card is worth to have taken, in points.</summary>
    protected abstract double Worth(CardTable t, int card);

    /// <summary>All sets of cards adding up to a sum, each card worth <paramref name="value"/>.</summary>
    protected static List<List<int>> Sums(IReadOnlyList<int> cards, int sum, Func<int, int> value)
    {
        var found = new List<List<int>>();
        void Search(int from, int left, List<int> chosen)
        {
            if (left == 0) { found.Add([.. chosen]); return; }
            for (int k = from; k < cards.Count && found.Count < 60; k++)
            {
                int v = value(cards[k]);
                if (v == 0 || v > left) continue;
                chosen.Add(cards[k]);
                Search(k + 1, left - v, chosen);
                chosen.RemoveAt(chosen.Count - 1);
            }
        }
        Search(0, sum, []);
        return found;
    }

    protected static void LayDown(CardTable t, int card)
    {
        for (int k = 0; k < Loose; k++) if (t.Table[k] < 0) { t.Table[k] = card; break; }
        t.Where[card] = CardTable.Gone;
    }

    public override IReadOnlyList<int> Moves(CardTable t)
    {
        var moves = new List<int>();
        foreach (int card in t.Hands[t.Turn])
        {
            int takes = Takes(t, card).Count;
            for (int k = 0; k < takes; k++) moves.Add((k + 1) * 100 + card);
            if (takes == 0 || MayDecline) moves.Add(card);
        }
        return moves;
    }

    public override void Play(CardTable t, int code)
    {
        int seat = t.Turn, card = code % 100;
        t.Hands[seat].Remove(card);
        if (code < 100) LayDown(t, card);
        else Take(t, seat, card, Takes(t, card)[code / 100 - 1]);
        Next(t);
    }

    /// <summary>Puts the cards taken, and the one that took them, on a seat's pile.</summary>
    protected void Take(CardTable t, int seat, int card, IEnumerable<int> cards)
    {
        foreach (int c in cards.Append(card))
        {
            int at = Array.IndexOf(t.Table, c);
            if (at >= 0) t.Table[at] = -1;
            t.Where[c] = seat + 1;
            t.Piles[seat]++;
        }
        SetLastTaker(t, seat);
        if (t.Table.All(c => c < 0) && SweepCounts(t)) AddSweep(t, Side(t, seat));
    }

    /// <summary>Passes the turn on; deals again when the hands are empty, and ends the deal with the pack.</summary>
    protected void Next(CardTable t)
    {
        t.Turn = t.Next(t.Turn);
        if (t.Hands.Any(h => h.Count > 0)) return;
        if (t.Stock.Count > 0) { DealRound(t); return; }
        if (LastTaker(t) >= 0)
            for (int k = 0; k < t.Table.Length; k++)
                if (t.Table[k] >= 0) { t.Where[t.Table[k]] = LastTaker(t) + 1; t.Piles[LastTaker(t)]++; t.Table[k] = -1; }
        EndDeal(t);
        t.Stage = DealStage;
        t.Turn = NextDealer(t);
    }

    protected void DealRound(CardTable t)
    {
        for (int k = 1; k <= t.Players; k++) t.Hands[(t.Dealer + k) % t.Players].AddRange(CardRules.Take(t.Stock, Dealt(t)));
    }

    protected override void DealHand(CardTable t, Random rng)
    {
        List<int> pack, table;
        do { pack = Shuffle(PackCards, rng); table = CardRules.Take(pack, TableSize(t)); } while (!GoodTable(t, table));
        t.Stock.AddRange(pack);
        foreach (int c in table) LayDown(t, c);
        DealRound(t);
        t.Stage = PlayStage;
        t.Turn = t.Next(t.Dealer);
    }

    /// <summary>Whether four cards will do to start with, or the cards are dealt again.</summary>
    protected virtual bool GoodTable(CardTable t, List<int> table) => true;

    /// <summary>A card is laid on an empty place, and takes by going to a card that only this choice includes; what is left over is a button.</summary>
    protected override (int Card, int Cell)? PlayedTo(CardTable t, int code)
    {
        int card = code % 100;
        if (code < 100) return (card, CardTable.TableCell(Array.IndexOf(t.Table, -1)));
        var takes = Takes(t, card);
        var mine = takes[code / 100 - 1];
        foreach (int c in mine) if (takes.Count(o => o.Contains(c)) == 1) return (card, CardTable.TableCell(Array.IndexOf(t.Table, c)));
        return null;
    }

    protected override string Label(CardTable t, int code) => code < 100 ? $"Lay down the {Name(code)}" : $"{Name(code % 100)} takes {Names(Takes(t, code % 100)[code / 100 - 1])}";

    /// <summary>What a sweep is called.</summary>
    protected virtual string SweepWord => "sweep";

    protected override string Tell(CardTable before, CardTable after, int code)
    {
        int side = Side(before, before.Turn);
        string text = code < 100 ? $"lays down the {Name(code)}" : $"takes {Names(Takes(before, code % 100)[code / 100 - 1])} with the {Name(code % 100)}";
        return after.Stage != DealStage && Sweeps(after, side) > Sweeps(before, side) ? $"{text}: {SweepWord}!" : text;
    }

    protected override string? TableWord(int slot) => "on the table";
    protected static string SideName(CardTable t, int side, Func<int, string> name) => t.Players == 4 ? $"{name(side)} and {name(side + 2)}" : name(side);

    protected override string ScoreText(CardTable t, Func<int, string> name) =>
        $"{string.Join(", ", Enumerable.Range(0, Sides(t)).Select(s => $"{SideName(t, s, name)} {t.Score(s)}"))}.";

    /// <summary>The side with the most of something, or −1 for a tie.</summary>
    protected static int Most(CardTable t, Func<int, double> amount)
    {
        var all = Enumerable.Range(0, Sides(t)).Select(amount).ToList();
        double best = all.Max();
        return all.Count(a => a == best) == 1 ? all.IndexOf(best) : -1;
    }

    /// <summary>The first side to reach the target, when one is ahead; −1 while nobody is.</summary>
    protected static int Reached(CardTable t, int target) => Enumerable.Range(0, Sides(t)).Max(t.Score) >= target ? Most(t, s => t.Score(s)) : -1;

    // ── Medium ──────────────────────────────────────────────────────

    protected override double Value(CardTable t, int seat)
    {
        int side = Side(t, seat);
        return t.Score(side) - Enumerable.Range(0, Sides(t)).Where(s => s != side).Max(s => t.Score(s));
    }

    /// <summary>Takes what is worth most, and leaves the next player as little as it can, going by the cards not yet seen.</summary>
    protected override int Policy(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        int best = moves[0];
        double most = double.NegativeInfinity;
        var unseen = PackCards.Where(c => t.Where[c] == 0 && !t.Hands[t.Turn].Contains(c)).ToList();
        foreach (int code in moves)
        {
            double gain = Gain(t, code, unseen);
            if (gain > most) { most = gain; best = code; }
        }
        return best;
    }

    private double Gain(CardTable t, int code, List<int> unseen)
    {
        int card = code % 100, seat = t.Turn;
        double gain = 0;
        var left = new CardTable(t.Players, t.Variant) { Turned = -1 };
        Array.Copy(t.Table, left.Table, t.Table.Length);
        if (code >= 100)
        {
            var taken = Takes(t, card)[code / 100 - 1];
            gain += taken.Append(card).Sum(c => Worth(t, c));
            foreach (int c in taken) left.Table[Array.IndexOf(left.Table, c)] = -1;
            if (left.Table.All(c => c < 0)) gain += SweepCounts(t) ? SweepWorth : 0;
        }
        else
        {
            for (int k = 0; k < Loose; k++) if (left.Table[k] < 0) { left.Table[k] = card; break; }
            gain -= 0.02;
        }
        // What the next player might take, over the cards they may hold.
        if (unseen.Count == 0 || left.Table.All(c => c < 0)) return gain;
        double risk = 0;
        int lying = left.Table.Count(c => c >= 0);
        foreach (int c in unseen)
        {
            double worst = 0;
            foreach (var take in Takes(left, c)) worst = Math.Max(worst, take.Sum(x => Worth(t, x)) + Worth(t, c) + (take.Count == lying ? SweepWorth : 0));
            risk += worst;
        }
        return gain - risk / unseen.Count * Math.Min(1.5, t.Hands[t.Next(seat)].Count * 0.7);
    }

    protected virtual double SweepWorth => 1;
}
