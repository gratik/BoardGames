using System;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>How steady a computer player's hand is in the games of skill, and how a player's result is read.</summary>
public static class SteadyHand
{
    /// <summary>The spread of a level's pushes about the centre (Timberstack's, so a level feels the same everywhere).</summary>
    public static double Spread(Difficulty difficulty) => TimberstackRules.HandSpread(difficulty);

    /// <summary>One try, 0 (perfect) to 9, by a hand of this level at something this hard (0–1).</summary>
    public static int Try(Random random, Difficulty difficulty, double hard)
    {
        double gauss = Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
        return Math.Clamp((int)(Math.Abs(gauss) * Spread(difficulty) * (1 + 0.6 * hard) * 10), 0, 9);
    }

    /// <summary>Many tries by such a hand, turned into a cost by <paramref name="cost"/> and sorted: the same every run.</summary>
    public static double[] Samples(int many, Func<Random, double> cost)
    {
        var rng = new Random(1975);
        var list = new double[many];
        for (int k = 0; k < many; k++) list[k] = cost(rng);
        Array.Sort(list);
        return list;
    }

    /// <summary>How often a sorted sample comes out above <paramref name="limit"/>.</summary>
    public static double Above(double[] samples, double limit)
    {
        int lo = 0, hi = samples.Length;
        while (lo < hi) { int mid = (lo + hi) / 2; if (samples[mid] > limit) hi = mid; else lo = mid + 1; }
        return (samples.Length - lo) / (double)samples.Length;
    }
}
