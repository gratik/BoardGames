using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

public sealed partial class MusRules
{
    // Fraction of qualifying hands beaten, with ties kept separate for mano.
    private static readonly Lazy<Dictionary<(Lance, int), (double Below, double Equal)>> Percentiles = new(() =>
    {
        var ranks = new Dictionary<(Lance, int), (double, double)>();
        foreach (var round in Enum.GetValues<Lance>())
        {
            var keys = Holdings().Select(x => x.Hand.Key(round))
                .Where(k => k > 0 && (round != Lance.Punto || k < 31)).ToArray();
            int below = 0;
            foreach (var group in keys.GroupBy(k => k).OrderBy(g => g.Key))
            {
                ranks[(round, group.Key)] = ((double)below / keys.Length, (double)group.Count() / keys.Length);
                below += group.Count();
            }
        }
        return ranks;
    });

    private static double Strength(Hand hand, Lance round, double tie = .5)
    {
        var (below, equal) = Percentiles.Value.GetValueOrDefault((round, hand.Key(round)));
        return below + tie * equal;
    }

    private static double Keep(Hand hand) =>
        Math.Pow(Strength(hand, Lance.Grande), 3) + Math.Pow(Strength(hand, Lance.Chica), 3)
        + (hand.Pair == 0 ? 0 : .35 + Strength(hand, Lance.Pares))
        + (hand.Total < 31 ? .2 * Strength(hand, Lance.Punto) : .6 + Strength(hand, Lance.Juego));

    private static int DecideEncaje(CardTable t, Difficulty level, Random rng)
    {
        bool hard = level == Difficulty.Hard, easy = level == Difficulty.Easy;
        var cards = t.Hands[t.Turn];
        if (cards.Count == 5)
        {
            if (easy) return Draw + (1 << rng.Next(5));
            int drop = Enumerable.Range(0, 5).MaxBy(i =>
            {
                var h = cards.Where((_, k) => k != i).ToArray();
                var hand = Evaluate(h[0], h[1], h[2], h[3]);
                return hard ? Keep(hand) : hand.Total + hand.Bonus(Lance.Pares) * 6;
            });
            return Draw + (1 << drop);
        }
        var own = Holding(t, t.Turn);
        if (t.Stage == Declare) return own.Key(Round(t)) > 0 ? Yes : No;
        if (t.Stage == Ask) return easy ? rng.Next(2) == 0 ? Mus : Cut : Keep(own) < 1.25 ? Mus : Cut;
        if (t.Stage == Discard)
        {
            if (easy) return Draw + rng.Next(1, 16);
            int mask = 0;
            for (int i = 0; i < 4; i++)
                if (Rank(cards[i]) is not (1 or 13) && Rank(cards[i]) != own.Pair % 256) mask |= 1 << i;
            return Draw + Math.Max(1, mask);
        }

        bool open = CurrentBet(t) == 0;
        double p = Strength(own, Round(t), hard && t.Turn == Mano(t) ? 1 : .5);
        if (easy) p += (rng.NextDouble() - .5) * .55;
        int max = Maximum(t);
        if (max >= 2 && p >= (open ? hard ? .56 : .72 : hard ? .9 : .95))
        {
            if (hard && p > .93 && max > 5) return Custom + max * CodeStride;
            return max >= 5 && p > .84 ? Five : Two;
        }
        if (open) return Pass;
        // Against a strong bettor the worst hand takes back both stakes.
        // With more callers, surviving just one of them can be enough.
        int callers = System.Numerics.BitOperations.PopCount((uint)(t.Numbers[Entrants + (int)Round(t)] & ~t.Numbers[Waiting]));
        return p >= (hard ? callers > 1 ? .69 : .81 : easy ? .34 : .57) ? See : Fold;
    }
}
