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

    internal int Decide(CardTable t, Difficulty level, Random rng, bool signals = true)
    {
        var moves = Moves(t);
        int me = t.Turn, side = SideOf(t, me);
        int[] n = t.Numbers;
        var h = t.Hands[me];
        bool hard = level == Difficulty.Hard, easy = level == Difficulty.Easy;
        // Each raise costs two to four points in Brazil, and in Uruguay strong cards are common, so there Hard is choosier.
        bool uruguay = Uruguay(t), careful = Brazil(t) || uruguay;
        // With three, whoever plays alone does best to call Truco sooner and Envido later, and bluffs don't pay.
        bool trio = Trio(t), alone = trio && side == 0;
        if (t.Stage == FlorStage) return DecideFlor(t, moves, easy, rng);
        if (t.Stage == AskStage) return DecideAsk(t, moves, easy, rng);
        if (t.Stage == ElevenStage) return DecideEleven(t, easy, hard, rng);
        if (Iron(t)) return moves[0];
        if (t.Stage == DiscardStage) return DecideDiscard(t, easy);
        if (t.Stage == RejectStage) return DecideReject(t, moves, level, rng);
        // Always tell: signs for some hands only would give those hands away.
        if (signals && moves.Contains(Signal)) return Signal;
        int need = Math.Max(1, Target(t) - t.Score(Trio(t) ? me : side)), danger = Math.Max(1, Target(t) - SideScore(t, 1 - side));
        if (moves.Contains(Envido) && t.Stage != Compare)
        {
            int value = Points(t, h[0], h[1], h[2]) - Extra(t);
            foreach (int s in Seats(t))
                if (Heard(t, s, me) == Sign.StrongEnvido) value = s % 2 == side ? Math.Max(value, 30) : value > 30 ? value : 8;
            if (hard && value >= 32 && (danger < 9 || need < 9)) return Falta;
            if (value >= (easy ? 30 : hard ? alone ? 27 : uruguay ? 22 : 25 : 27)) return hard && value >= 30 ? Real : Envido;
            if (hard && !uruguay && danger > 2 && value < 8 && rng.Next(22) == 0) return Envido;
        }
        bool compare = t.Stage == Compare;
        if (t.Stage != PlayCard || moves.Contains(Raise))
        {
            double p = Estimate(t, rng, hard ? 32 : easy ? 4 : 10, compare);
            int cost = compare ? Math.Max(1, n[Previous]) : Stake(t, n[Worth]);
            int stake = compare ? n[Offer] : Stake(t, n[Worth] + 1);
            if (t.Stage != PlayCard)
            {
                // Refusal loses cost for certain. Compare with the capped gain/loss of seeing.
                double gain = Math.Min(need, stake), loss = Math.Min(danger, stake);
                double margin = easy ? .28 : hard ? trio ? .14 : careful ? .08 : .02 : .14;
                if (!(hard && danger <= cost) && (p - margin) * (gain + loss) < loss - cost) return Refuse;
                if (compare)
                {
                    if (hard && p > .91 && moves.Contains(Falta) && Amount(t, Falta) > stake) return Falta;
                    if (!easy && p > (hard ? alone ? .84 : uruguay ? .75 : .68 : .84) && moves.Contains(Real) && need > stake) return Real;
                    if (!easy && p > .6 && moves.Contains(Envido) && need > stake) return Envido;
                    return Accept;
                }
            }
            if (moves.Contains(Raise) && need > (t.Stage == Answer ? stake : cost) &&
                (p > (easy ? .88 : hard ? alone ? .65 : careful ? .8 : .59 : .73) ||
                 hard && danger > stake && p < .32 && !trio && rng.Next(careful ? 60 : 15) == 0)) return Raise;
            if (t.Stage == Answer) return Accept;
        }
        if (easy) return h[rng.Next(h.Count)];
        int high = 0, bestSide = -1;
        if (!t.TrickFull)
            foreach (var (s, c) in t.Trick())
            {
                if (Value(c) > high) { high = Value(c); bestSide = SideOf(t, s); }
                else if (Value(c) == high && bestSide != SideOf(t, s)) bestSide = -1;
            }
        if (high == 0) return h.MaxBy(Value);
        bool bet = BetOn(t);
        if (bet && !easy && h.Max(Value) is var top && top > high && bestSide != side)
            return t.TrickCount == t.TrickSize - 1 ? h.Where(c => Value(c) > high).MinBy(Value) : h.MaxBy(Value); // this trick is all that counts
        if (hard && bestSide == side) return Throw();
        int win = -1;
        foreach (int c in h)
            if (Value(c) > high && (win < 0 || Value(c) < Value(win))) win = c;
        if (win >= 0) return hard ? win : h.MaxBy(Value);
        // A tie keeps the lead of who won the first trick. With a bet on, it is better than losing unless it costs the hand.
        if (hard && (bet ? !TiesWithEarlier(t, high) || n[Right] == side : n[Results] == side + 1))
            foreach (int c in h) if (Value(c) == high) return c;
        return Throw();

        int Throw()
        {
            int card = h.MinBy(Value);
            return hard && h.Count > 1 && moves.Contains(FaceDownFrom + card) ? FaceDownFrom + card : card;
        }
        int Value(int c) => Rank(t, c);
    }

    /// <summary>How much more a good Envido counts where there are piezas.</summary>
    private static int Extra(CardTable t) => Uruguay(t) ? 4 : 0;

    // Each seat's three slots hold public plays first, then the unknown remainder.
    // Draw without replacement, rejecting contradictions and weighting voluntary calls.
    private static double Estimate(CardTable t, Random rng, int samples, bool compare)
    {
        Span<int> cards = stackalloc int[3 * CardTable.MaxSeats], used = stackalloc int[CardTable.MaxSeats], pool = stackalloc int[40];
        used.Clear();
        int me = t.Turn, size = 0;
        int[] n = t.Numbers;
        int[] seats = [.. Seats(t)];
        int partner = KnowsPartner(t, me) ? (me + 2) % 4 : -1;
        foreach (int c in Deck)
        {
            if (c == t.Turned || t.Where[c] == CardTable.Gone) continue;
            int s = t.Where[c] - 1;
            if (s >= 0) { if (t.TrickFull || t.Table[s] != c) cards[3 * s + used[s]++] = c; }
            else if (!t.Hands[me].Contains(c) && (partner < 0 || !t.Hands[partner].Contains(c))) pool[size++] = c;
        }
        // Cards played face down fill the places that are left.
        if (OldMineiro(t))
            foreach (int s in seats) while (used[s] < n[Tricks]) cards[3 * s + used[s]++] = CardTable.FaceDown;
        // A card of the trick being played comes after those of the tricks before it.
        if (!t.TrickFull) foreach (var (s, c) in t.Trick()) cards[3 * s + used[s]++] = c;
        foreach (int s in seats)
            if (s == me || s == partner)
                for (int k = 0; k < t.Hands[s].Count; k++) cards[3 * s + used[s] + k] = t.Hands[s][k];
        double wins = 0, total = 0, doubt = Brazil(t) && samples >= 32 ? .1 : .3; // that a caller holds little
        for (int attempt = 0, count = 0; attempt < samples * 4 && count < samples; attempt++)
        {
            int left = size, best = -1, winner = -1, spoken = -1, leadingSide = -1;
            double weight = 1;
            foreach (int s in seats)
            {
                var hand = cards.Slice(3 * s, 3);
                int value, said = Told(t, Said, s), tries = 0;
                var sign = s == me ? Sign.None : Heard(t, s, me);
                bool holds = NeedsCard(sign, hand[..used[s]]);
                while (true)
                {
                    int end = left;
                    if (s != me && s != partner)
                        for (int j = used[s]; j < 3; j++)
                        {
                            int k = holds && j == used[s] ? PickSign(pool[..end], sign, rng) : rng.Next(end);
                            hand[j] = pool[k];
                            pool[k] = pool[--end];
                            pool[end] = hand[j];
                        }
                    value = Points(t, hand[0], hand[1], hand[2]);
                    bool fits = said > 0 ? value == said - 1 : leadingSide == SideOf(t, s) || value <= spoken;
                    if (Fits(sign, hand, used[s], value) && (s == me || FitsFlor(t, s, hand)) &&
                        (said == 0 || fits && (s + 1 == n[Best] ? value == n[WinningValue] : value <= n[WinningValue])))
                    {
                        left = end;
                        break;
                    }
                    if (++tries == 80) { weight = 0; break; }
                }
                if (weight == 0) break;
                if (said > 0) { spoken = value; leadingSide = SideOf(t, s); }
                if (value > best) { best = value; winner = s; }
                if (s == me) continue;
                if ((n[Bidders] & (1 << s)) != 0 && value < 25 + Extra(t)) weight *= .18;
                if ((n[Passed] & (1 << s)) != 0 && value >= 27 + Extra(t)) weight *= .25;
                if ((n[Challengers] & (1 << s)) != 0 && Rank(t, hand[0]) + Rank(t, hand[1]) + Rank(t, hand[2]) < 20) weight *= doubt;
            }
            if (weight == 0 || n[Best] != 0 && winner + 1 != n[Best]) continue;
            count++;
            total += weight;
            int side = compare ? SideOf(t, winner) : Forecast(t, cards, used);
            if (side == SideOf(t, me)) wins += weight;
            else if (side < 0) wins += weight / 2;
        }
        return total == 0 ? .5 : wins / total;
    }

    // Play the remaining tricks with a high lead and the cheapest winning response.
    private static int Forecast(CardTable t, Span<int> cards, ReadOnlySpan<int> used)
    {
        bool bet = OldMineiro(t) && MayRaise(t) && (t.Stage is Answer or PlayCard); // the question is always who wins one trick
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
                        int a = Rank(t, h[pick]), b = Rank(t, h[j]);
                        bool change = high == 0 ? b > a : winner == SideOf(t, s) ? b < a :
                            (a > high) != (b > high) ? b > high : b < a;
                        if (change) pick = j;
                    }
                (h[k], h[pick]) = (h[pick], h[k]);
                int rank = Rank(t, h[k]);
                if (rank > high) { high = rank; winner = SideOf(t, s); next = s; }
                else if (rank == high && winner != SideOf(t, s)) winner = -1;
            }
            if (bet)
            {
                if (winner >= 0) return winner;
                if (k == t.Numbers[Tricks] && TiesWithEarlier(t, high)) return t.Stage == Answer ? t.Turn % 2 : 1 - t.Turn % 2;
                continue;
            }
            if (winner >= 0) lead = next;
            if (k == 0) first = winner;
            else if (k == 2 || first == winner || first < 0 || winner < 0)
            {
                if (winner >= 0) return winner;
                if (first >= 0) return first;
            }
        }
        return Brazil(t) ? -1 : SideOf(t, Mano(t));
    }
}
