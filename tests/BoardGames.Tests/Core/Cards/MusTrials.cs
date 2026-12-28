using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Cards;
using static BoardGames.App.Core.Services.Cards.MusRules;

namespace BoardGames.Tests.Core.Cards;

public class MusTrials(Xunit.Abstractions.ITestOutputHelper output)
{
    [Fact]
    public void Length()
    {
        if (Environment.GetEnvironmentVariable("MUS_TRIALS") != "length") return;
        var rules = new MusRules();
        foreach (int players in new[] { 3, 5 })
        foreach (int variant in new[] { 12, 13 })
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
        {
            int[] hands = new int[1000], actions = new int[1000], losses = new int[players];
            for (int seed = 0; seed < hands.Length; seed++)
            {
                var deals = new Random(287000 + seed);
                var choices = new Random(321000 + seed);
                var t = new CardTable(players, variant) { Turn = seed % players };
                do
                {
                    rules.DealFromSeed(t, deals.Next(CardRules.Seeds));
                    actions[seed]++;
                    while (t.Stage != 0)
                    {
                        if (++actions[seed] > 50000) throw new InvalidOperationException();
                        int code = Decide(t, level, choices);
                        rules.Play(t, code);
                        if (code > Draw) rules.Sort(t);
                    }
                } while (Enumerable.Range(0, players).Count(s => t.Score(s) > 0) > 1);
                hands[seed] = t.HandNo;
                losses[Enumerable.Range(0, players).Single(s => t.Score(s) > 0)]++;
            }
            Array.Sort(hands);
            Array.Sort(actions);
            output.WriteLine($"{players}/{variant} {level} median {hands[500]} {actions[500]} longest {hands[^1]} {actions[^1]} losses {string.Join(',', losses)}");
        }
    }

    [Fact]
    public void Compare()
    {
        if (Environment.GetEnvironmentVariable("MUS_TRIALS") is not { } mode || mode == "length") return;
        var rules = new MusRules();
        bool solo = mode == "solo";
        foreach (int players in solo ? new[] { 3, 5 } : new[] { 4, 6 })
        foreach (int variant in Enumerable.Range(solo ? 12 : 0, solo ? 2 : 12))
        foreach (var (high, low) in new[] { (Difficulty.Hard, Difficulty.Hard), (Difficulty.Hard, Difficulty.Medium),
            (Difficulty.Medium, Difficulty.Easy), (Difficulty.Hard, Difficulty.Easy) })
        {
            bool restricted = high == low;
            if (restricted && !solo && (variant != 0 || mode != "raise") || mode == "raise" && !restricted) continue;
            int rotations = solo ? players : 2;
            int groups = restricted ? solo ? 500 : 10000 : 400 / rotations + 1;
            int losses = 0, hands = 0, actions = 0;
            double squares = 0;
            for (int seed = 0; seed < groups; seed++)
            {
                int before = losses;
                for (int side = 0; side < rotations; side++)
                {
                    var deals = new Random(seed + 513900);
                    var choices = new Random(seed);
                    var t = new CardTable(players, variant);
                    do
                    {
                        int deal = deals.Next(t.HandNo == 0 && !solo && players == 4 && variant < 8 ? 14000 : 99000);
                        if (!solo && t.HandNo == 0) deal += players == 4 && variant < 8 ? 199000 : 100000;
                        rules.DealFromSeed(t, deal);
                        hands++;
                        actions++;
                        for (int step = 0; t.Stage != 0; step++)
                        {
                            if (step > 500 || t.HandNo > 500) throw new InvalidOperationException();
                            bool challenger = t.Turn % rotations == side;
                            int code = Decide(t, challenger ? high : low, choices);
                            if (restricted && !challenger)
                            {
                                if (!solo && t.Numbers[29] == 2) code = See;
                                if (solo && t.Stage == Betting && CurrentBet(t) > 0 && code != Fold) code = See;
                            }
                            rules.Play(t, code);
                            if (code > Draw) rules.Sort(t);
                            actions++;
                        }
                    } while (solo ? Enumerable.Range(0, players).Count(s => t.Score(s) > 0) > 1 :
                        variant % 2 == 0 ? Math.Max(t.Score(0), t.Score(1)) < 40 : Math.Max(t.Score(2), t.Score(3)) < 2);
                    if (solo ? t.Score(side) > 0 : t.Score((variant % 2) * 2 + side) < (variant % 2 == 0 ? 40 : 2)) losses++;
                }
                squares += Math.Pow((losses - before) / (double)rotations, 2);
            }
            int games = groups * rotations;
            double rate = (double)losses / games;
            output.WriteLine($"{players}/{variant} {high}-{low} {games} survival {1-rate:P2} SE {Math.Sqrt((squares/groups-rate*rate)/(groups-1)):P2} hands {hands/(double)games:F1} actions {actions/(double)games:F1}");
        }
    }
}
