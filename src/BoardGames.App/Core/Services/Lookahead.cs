using System;
using System.Diagnostics;
using System.Linq;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Chooses between plays by playing each on many times, for games so full of luck that averages alone mislead. Every
/// round puts all the plays through the same luck, and another is only taken over the first, which is the computer's
/// own first judgement, when it does better by more than chance would explain.
/// </summary>
public static class Lookahead
{
    /// <param name="options">How many plays there are to choose from.</param>
    /// <param name="round">Sets up a round (the unseen cards dealt anew, one lot of luck) and returns how well each play does in it.</param>
    /// <returns>The index of the play to make.</returns>
    public static int Best(int options, Func<Func<int, double>> round, int most = 60, int least = 8, int milliseconds = 600)
    {
        if (options < 2) return 0;
        double[] ahead = new double[options], squares = new double[options];
        int rounds = 0;
        var clock = Stopwatch.StartNew();
        for (; rounds < most && (rounds < least || clock.ElapsedMilliseconds < milliseconds); rounds++)
        {
            var value = round();
            double first = value(0);
            for (int i = 1; i < options; i++)
            {
                double better = value(i) - first;
                ahead[i] += better;
                squares[i] += better * better;
            }
        }
        double Sure(int i)
        {
            double mean = ahead[i] / rounds;
            return mean - Math.Sqrt(Math.Max(0, squares[i] / rounds - mean * mean) / rounds);
        }
        return Enumerable.Range(0, options).MaxBy(Sure);
    }
}
