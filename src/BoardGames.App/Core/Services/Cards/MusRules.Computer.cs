using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

public sealed partial class MusRules
{
    protected override int Easy(CardTable t, IReadOnlyList<int> moves) => Decide(t, Difficulty.Easy, Random);
    protected override int Policy(CardTable t, IReadOnlyList<int> moves, Random rng) => Decide(t, Difficulty.Medium, rng);

    // Return one candidate to bypass the shared perfect-information rollout.
    protected override IReadOnlyList<int> Candidates(CardTable t, IReadOnlyList<int> moves, Random rng) =>
        [Decide(t, Difficulty.Hard, rng)];

    internal static int Decide(CardTable t, Difficulty level, Random rng, bool allowSignal = true)
    {
        if (Encaje(t)) return DecideEncaje(t, level, rng);
        if (t.Stage == Choose) return BestReading(t);
        int me = t.Turn;
        var own = Holding(t, me);
        bool hard = level == Difficulty.Hard, easy = level == Difficulty.Easy;
        if (allowSignal && CanSignal(t) && ShouldSignal(t, Fact(own)))
            return Signal;
        if (t.Stage == Declare) return own.Key(Round(t)) > 0 ? Yes : No;
        if (t.Stage == Ask)
        {
            if (Signals(t))
            {
                int support = Support(t);
                if (support > 0) return Cut;
                if (support < 0 && own.Pair < 512 && own.Total != 31) return Mus;
            }
            if (own.Pair >= 512 || own.Total >= 31 || own.Pair is 269 or 257) return Cut;
            return rng.Next(100) < (easy ? 50 : hard ? 92 : 80) ? Mus : Cut;
        }
        if (t.Stage == Discard)
        {
            int mask = 0;
            int support = Signals(t) ? Support(t) : 0;
            for (int i = 0; i < 4; i++)
            {
                int rank = Rank(t.Hands[me][i], Four(t));
                if (Ten(t) && Joker(t.Hands[me][i])) continue;
                if (rank is 13 or 1 || !easy && rank == own.Pair % 256) continue;
                if (rank >= 11 && (support > 0 || hard && support == 0 && own.Total >= 24)) continue;
                mask |= 1 << i;
            }
            if (mask == 0) mask = 1 << t.Hands[me].FindIndex(card => !Ten(t) || !Joker(card));
            return Draw + mask;
        }

        double p = Chance(t, own, rng, hard ? 48 : easy ? 6 : 16);
        int stake = t.Numbers[Stake], us = t.Score(me % 2), them = t.Score(1 - me % 2);
        // A partner has already covered the stake. Raise only for extra value.
        if (PendingSee(t))
        {
            if (hard && p > .94 && them >= 30 && us + stake < 40) return Ordago;
            if (!easy && stake < 14 && us + stake < 40 && p > (hard ? .68 : .86))
                return hard && p > .8 ? Five : Two;
            return See;
        }
        // Let a partner with a reply left judge a close bet from their exact cards.
        bool informed = Signals(t) && PartnerSignal(t, t.Players / 2 - 1);
        if (!hard && informed && stake != 0 && p < .75 && PartnerSignal(t, t.Players / 2 - 1 - t.Numbers[Second]))
            return Fold;
        if (stake < 0) return p >= (hard && them >= 37 ? .32 : easy ? .68 : .53) ? See : Fold;
        if (hard && ((them >= 36 && us + 6 < them && p > .52) || p > .94 && us < 32 && rng.Next(4) == 0))
            return Ordago;
        if (stake == 0)
        {
            if (hard && (p > .77 || p < .35 && rng.Next(14) == 0)) return Five;
            if (hard && us == 39) return Two;
            return p >= (easy ? .84 : hard ? .55 : .64) ? Two : Pass;
        }
        if (!easy && stake < 14 && p > (hard ? .71 : .84)) return hard && p > .86 ? Five : Two;
        // Refusing costs the previous stake for certain. A second responder
        // must also defend a match point that the first responder declined.
        int cost = Math.Max(1, t.Numbers[Previous]);
        if (hard && them + cost >= 40) return See;
        double threshold = easy ? .62 : hard ? Math.Max(.20, .5 - .5 * cost / stake) : .46;
        if (t.Numbers[Second] < t.Players / 2 - 1 && p < .5) return Fold;
        return p >= threshold ? See : Fold;
    }

    // Only expose strength while teammates still have a decision it can change.
    private static bool ShouldSignal(CardTable t, Sign sign)
    {
        // In 5,000 paired hands per rule set, telling a partner about duples lost
        // more to a catch than it won. A pair or three alike leaves too much
        // uncertainty about the other ranks, so save it for a game point.
        if (sign is Sign.Bad or Sign.Duples) return false;
        if (sign is Sign.Kings or Sign.Aces or Sign.Medias)
            return t.Score(t.Turn % 2) >= 37 && Round(t) <= Lance.Pares;
        return Round(t) <= (sign == Sign.ThirtyOne ? Lance.Juego : Lance.Pares);
    }

    private static bool PartnerSignal(CardTable t, int partners)
    {
        for (int step = 2; step <= partners * 2; step += 2)
            if (Heard(t, (t.Turn + step) % t.Players, t.Turn) != Sign.None) return true;
        return false;
    }

    private static int Support(CardTable t)
    {
        int support = 0;
        for (int seat = 0; seat < t.Players; seat++)
        {
            if (seat == t.Turn) continue;
            var fact = Heard(t, seat, t.Turn);
            int strength = fact switch { Sign.None => 0, Sign.Bad => -1, Sign.Kings or Sign.Aces => 1, _ => 2 };
            support += seat % 2 == t.Turn % 2 ? strength : -strength;
        }
        return support;
    }

    // Index possible signals once. Even four kings is too rare to find
    // reliably by dealing a few dozen random hands and rejecting misses.
    private static readonly Lazy<Dictionary<Sign, (ulong Mask, Hand Hand)[]>> Possibilities =
        new(() => Holdings().GroupBy(x => Fact(x.Hand)).ToDictionary(g => g.Key, g => g.ToArray()));

    private static IEnumerable<(ulong Mask, Hand Hand)> Holdings()
    {
        for (int a = 0; a < Deck.Length; a++)
        for (int b = 0; b < a; b++)
        for (int c = 0; c < b; c++)
        for (int d = 0; d < c; d++)
            yield return ((1UL << Deck[a]) | (1UL << Deck[b]) | (1UL << Deck[c]) | (1UL << Deck[d]),
                Evaluate(Deck[a], Deck[b], Deck[c], Deck[d]));
    }

    private static double Chance(CardTable t, Hand own, Random rng, int samples)
    {
        var round = Round(t);
        int me = t.Turn, first = Mano(t);
        Span<int> pool = stackalloc int[36];
        int count = 0;
        foreach (int card in Deck)
            if (!t.Hands[me].Contains(card)) pool[count++] = card;
        ulong held = 0;
        var known = new (ulong Mask, Hand Hand)[t.Players][];
        if (Signals(t))
        {
            foreach (int card in t.Hands[me]) held |= 1UL << card;
            for (int s = 0; s < t.Players; s++)
            {
                var sign = Heard(t, s, me);
                if (s != me && sign != Sign.None)
                    known[s] = Possibilities.Value[sign];
            }
        }
        Span<Hand> fixedHands = stackalloc Hand[CardTable.MaxSeats];
        double wins = 0, weight = 0;
        // Draw without replacement. Reject a candidate hand contradicting a
        // declaration, restarting the sample if the remaining pool is too tight.
        for (int attempt = 0, done = 0; attempt < samples * 2 && done < samples; attempt++)
        {
            int left = count, best = -1, winner = -1;
            ulong used = held;
            for (int s = 0; s < t.Players; s++)
            {
                if (known[s] is not { Length: > 0 } options) continue;
                int tries = 0;
                (ulong Mask, Hand Hand) pick;
                do
                {
                    pick = options[rng.Next(options.Length)];
                } while (((pick.Mask & used) != 0 || !Fits(t, s, pick.Hand, round)) && ++tries < 128);
                if (tries == 128) { left = -1; break; }
                used |= pick.Mask;
                fixedHands[s] = pick.Hand;
            }
            if (left < 0) continue;
            if (used != held)
            {
                left = 0;
                foreach (int card in Deck)
                    if ((used & (1UL << card)) == 0) pool[left++] = card;
            }
            for (int i = 0; i < t.Players; i++)
            {
                int seat = (first + i) % t.Players;
                Hand hand = own;
                if (known[seat] is { Length: > 0 }) hand = fixedHands[seat];
                else if (seat != me)
                {
                    int tries = 0;
                    do
                    {
                        for (int j = left - 1; j >= left - 4; j--)
                        {
                            int k = rng.Next(j + 1);
                            (pool[j], pool[k]) = (pool[k], pool[j]);
                        }
                        hand = ReadAs(t, pool[left-1], pool[left-2], pool[left-3], pool[left-4]);
                    } while (!Fits(t, seat, hand, round) && ++tries < 32);
                    if (tries == 32) { winner = -1; break; }
                    left -= 4;
                }
                int key = hand.Key(round);
                if (key > best) { best = key; winner = seat; }
            }
            if (winner < 0) continue;
            done++;
            // A bettor is more likely to be strong, especially after a raise.
            // A bluff still has positive weight.
            double w = t.Numbers[Stake] != 0 && winner == t.Numbers[Bettor]
                ? t.Numbers[Previous] > 0 ? 3 : 2 : 1;
            weight += w;
            if (winner % 2 == me % 2) wins += w;
        }
        return weight == 0 ? .5 : wins / weight;
    }

    private static bool Fits(CardTable t, int s, Hand h, Lance round) =>
        (round < Lance.Pares || (h.Pair > 0) == ((t.Numbers[Pairs] & (1 << s)) != 0)) &&
        (round < Lance.Juego || (h.Total >= 31) == ((t.Numbers[Games] & (1 << s)) != 0));
}
