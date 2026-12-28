using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

public sealed partial class TrucoRules
{
    protected override int Easy(CardTable t, IReadOnlyList<int> moves) => Decide(t, Difficulty.Easy, Random);
    protected override int Policy(CardTable t, IReadOnlyList<int> moves, Random rng) => Decide(t, Difficulty.Medium, rng);
    protected override IReadOnlyList<int> Candidates(CardTable t, IReadOnlyList<int> moves, Random rng) =>
        [Decide(t, Difficulty.Hard, rng)];

    internal int Decide(CardTable t, Difficulty level, Random rng)
    {
        var moves = Moves(t);
        int me = t.Turn, side = me % 2;
        int[] n = t.Numbers;
        var h = t.Hands[me];
        bool hard = level == Difficulty.Hard, easy = level == Difficulty.Easy;
        if (t.Stage == FlorStage) return DecideFlor(t, moves, easy, rng);
        if (moves.Contains(Signal) && ShouldComputerSignal(t, me)) return Signal;
        int need = Target(t) - t.Score(side), danger = Target(t) - t.Score(1 - side);
        if (moves.Contains(Envido) && t.Stage != Compare)
        {
            int value = Points(h[0], h[1], h[2]);
            if (hard && value >= 32 && (danger < 9 || need < 9)) return Falta;
            if (value >= (easy ? 30 : hard ? 25 : 27)) return hard && value >= 30 ? Real : Envido;
            if (hard && danger > 2 && value < 8 && rng.Next(22) == 0) return Envido;
        }
        bool compare = t.Stage == Compare;
        if (t.Stage != PlayCard || moves.Contains(Raise))
        {
            double p = Estimate(t, rng, hard ? 32 : easy ? 4 : 10, compare);
            int cost = compare ? Math.Max(1, n[Previous]) : n[Worth];
            int stake = compare ? n[Offer] : cost + 1;
            if (t.Stage != PlayCard)
            {
                // Refusal loses cost for certain. Compare with the capped gain/loss of seeing.
                double gain = Math.Min(need, stake), loss = Math.Min(danger, stake);
                double margin = easy ? .28 : hard ? .02 : .14;
                if (!(hard && danger <= cost) && (p - margin) * (gain + loss) < loss - cost) return Refuse;
                if (compare)
                {
                    if (hard && p > .91 && moves.Contains(Falta) && Amount(t, Falta) > stake) return Falta;
                    if (!easy && p > (hard ? .68 : .84) && moves.Contains(Real) && need > stake) return Real;
                    if (!easy && p > .6 && moves.Contains(Envido) && need > stake) return Envido;
                    return Accept;
                }
            }
            if (moves.Contains(Raise) && need > (t.Stage == Answer ? stake : cost) &&
                (p > (easy ? .88 : hard ? .59 : .73) ||
                 hard && danger > stake && p < .32 && rng.Next(15) == 0)) return Raise;
            if (t.Stage == Answer) return Accept;
        }
        if (easy) return h[rng.Next(h.Count)];
        int high = 0, bestSide = -1;
        if (!t.TrickFull)
            foreach (var (s, c) in t.Trick())
            {
                if (Rank(c) > high) { high = Rank(c); bestSide = s % 2; }
                else if (Rank(c) == high && bestSide != s % 2) bestSide = -1;
            }
        if (high == 0) return h.MaxBy(Rank);
        if (hard && bestSide == side) return h.MinBy(Rank);
        int win = -1;
        foreach (int c in h)
            if (Rank(c) > high && (win < 0 || Rank(c) < Rank(win))) win = c;
        if (win >= 0) return hard ? win : h.MaxBy(Rank);
        if (hard && n[Results] == side + 1)
            foreach (int c in h) if (Rank(c) == high) return c;
        return h.MinBy(Rank);
    }

    // Each seat's three slots hold public plays first, then the unknown remainder.
    // Draw without replacement, rejecting contradictions and weighting voluntary calls.
    private static double Estimate(CardTable t, Random rng, int samples, bool compare)
    {
        Span<int> cards = stackalloc int[3 * CardTable.MaxSeats], used = stackalloc int[CardTable.MaxSeats], pool = stackalloc int[40];
        used.Clear();
        int me = t.Turn, size = 0;
        int[] n = t.Numbers;
        foreach (int c in Deck)
        {
            int s = t.Where[c] - 1;
            if (s >= 0) cards[3 * s + used[s]++] = c;
            else if (!t.Hands[me].Contains(c)) pool[size++] = c;
        }
        int at = 3 * me + used[me];
        foreach (int c in t.Hands[me]) cards[at++] = c;
        int[] seats = [.. Seats(t)];
        double wins = 0, total = 0;
        for (int attempt = 0, count = 0; attempt < samples * 4 && count < samples; attempt++)
        {
            int left = size, best = -1, winner = -1, spoken = -1, leadingSide = -1;
            double weight = 1;
            foreach (int s in seats)
            {
                var hand = cards.Slice(3 * s, 3);
                int value, said = Told(t, Said, s), tries = 0;
                while (true)
                {
                    int end = left;
                    if (s != me)
                        for (int j = used[s]; j < 3; j++)
                        {
                            int k = rng.Next(end);
                            if (j == used[s])
                            {
                                var sign = HeardForViewer(t, s, me);
                                if (sign != TrucoSignal.None)
                                    for (int p = 0; p < end; p++)
                                        if (SignForCard(pool[p]) == sign)
                                        {
                                            k = p;
                                            break;
                                        }
                            }
                            hand[j] = pool[k];
                            pool[k] = pool[--end];
                            pool[end] = hand[j];
                        }
                    value = Points(hand[0], hand[1], hand[2]);
                    var heard = HeardForViewer(t, s, me);
                    bool signalFits = heard == TrucoSignal.None || FitsSignal(t, s, hand, heard);
                    bool fits = said > 0 ? value == said - 1 : leadingSide == s % 2 || value <= spoken;
                    fits &= signalFits;
                    if (said == 0 || fits && (s + 1 == n[Best] ? value == n[WinningValue] : value <= n[WinningValue]))
                    {
                        left = end;
                        break;
                    }
                    if (++tries == 80) { weight = 0; break; }
                }
                if (weight == 0) break;
                if (said > 0) { spoken = value; leadingSide = s % 2; }
                if (value > best) { best = value; winner = s; }
                if (s == me) continue;
                if ((n[Bidders] & (1 << s)) != 0 && value < 25) weight *= .18;
                if ((n[Passed] & (1 << s)) != 0 && value >= 27) weight *= .25;
                if ((n[Challengers] & (1 << s)) != 0 && Rank(hand[0]) + Rank(hand[1]) + Rank(hand[2]) < 20) weight *= .3;
            }
            if (weight == 0 || n[Best] != 0 && winner + 1 != n[Best]) continue;
            count++;
            total += weight;
            int side = compare ? winner % 2 : Forecast(t, cards, used);
            if (side == me % 2) wins += weight;
        }
        return total == 0 ? .5 : wins / total;
    }

    // Play the remaining tricks with a high lead and the cheapest winning response.
    private static int Forecast(CardTable t, Span<int> cards, ReadOnlySpan<int> used)
    {
        int lead = t.Leader, first = t.Numbers[Results] - 1;
        for (int k = t.Numbers[Tricks]; k < 3; k++)
        {
            int high = 0, winner = -1, next = lead;
            for (int i = t.TrickSize, s = lead; i > 0; i--, s = t.Next(s))
            {
                var h = cards.Slice(3 * s, 3);
                int pick = k;
                if (used[s] <= k)
                    for (int j = k + 1; j < 3; j++)
                    {
                        int a = Rank(h[pick]), b = Rank(h[j]);
                        bool change = high == 0 ? b > a : winner == s % 2 ? b < a :
                            (a > high) != (b > high) ? b > high : b < a;
                        if (change) pick = j;
                    }
                (h[k], h[pick]) = (h[pick], h[k]);
                int rank = Rank(h[k]);
                if (rank > high) { high = rank; winner = s % 2; next = s; }
                else if (rank == high && winner != s % 2) winner = -1;
            }
            if (winner >= 0) lead = next;
            if (k == 0) first = winner;
            else if (k == 2 || first == winner || first < 0 || winner < 0)
            {
                if (winner >= 0) return winner;
                if (first >= 0) return first;
            }
        }
        return t.Next(t.Dealer) % 2;
    }
}
