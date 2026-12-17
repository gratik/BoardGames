using BoardGames.App.Core.Gauntlet;
using BoardGames.App.Core.Progress;

namespace BoardGames.Tests.Core;

public class GauntletTests
{
    [Fact]
    public void Pick_FiveDifferentGames_OneOfEachKind()
    {
        for (int seed = 0; seed < 200; seed++)
        {
            var games = GauntletCatalog.Pick(new Random(seed));
            Assert.Equal(GauntletCatalog.Length, games.Count);
            Assert.Equal(games.Count, games.Distinct().Count());
            Assert.All(GauntletCatalog.Pools, pool => Assert.Contains(games, pool.Games.Contains));
        }
    }

    [Fact]
    public void Pools_AreTwoPlayerGames_InTheCatalog() =>
        Assert.All(GauntletCatalog.Pools.SelectMany(p => p.Games), g => Assert.Contains(2, GameCatalog.Get(g).SupportedPlayerCounts));

    [Fact]
    public void Run_ScoresThreeAWinAndOneADraw_AndEndsAfterFive()
    {
        var run = GauntletRun.Start([GameType.TicTacToe, GameType.Ur, GameType.Hex, GameType.Konane, GameType.Mancala], Difficulty.Medium);
        Assert.Equal(GameType.TicTacToe, run.Current);

        run = run.With(Outcome.Win).With(Outcome.Draw).With(Outcome.Loss).With(Outcome.Win);
        Assert.Equal(GameType.Mancala, run.Current);
        Assert.False(run.IsOver);
        Assert.Equal(7, run.Score);

        run = run.With(Outcome.Win);
        Assert.True(run.IsOver);
        Assert.Null(run.Current);
        Assert.Equal(10, run.Score);
        Assert.Same(run, run.With(Outcome.Win)); // nothing after the fifth
    }

    [Fact]
    public void CleanSweep_IsAllFiveWon()
    {
        var progress = PlayerProgress.Empty with { GauntletsFinished = 1, GauntletBest = GauntletCatalog.MaxScore };
        var earned = AchievementCatalog.NewlyEarned(progress).Select(a => a.Id).ToList();
        Assert.Contains("gauntlet", earned);
        Assert.Contains("clean-sweep", earned);
    }
}
