using Bunit;
using BoardGames.App.Components.Stats;
using BoardGames.App.Core.Progress;

namespace BoardGames.Tests.Components;

public class ProgressPanelTests : BunitContext
{
    private static PlayerProgress Progress(GameRecord chess, params string[] unlocked) =>
        new(new Dictionary<GameType, GameRecord> { [GameType.Chess] = chess }, new HashSet<GameType>(), new HashSet<string>(),
            unlocked.ToDictionary(id => id, _ => DateTime.UtcNow));

    [Fact]
    public void ShowsTheSelectedGamesRecord()
    {
        var record = GameRecord.Empty.With(Outcome.Win, 31, Difficulty.Easy, GameMode.PvC).With(Outcome.Loss, 20, Difficulty.Easy, GameMode.PvC);
        var cut = Render<ProgressPanel>(p => p.Add(x => x.Progress, Progress(record)).Add(x => x.Game, GameType.Chess));

        Assert.Equal("2", cut.Find(".record-played").TextContent);
        Assert.Equal("50%", cut.Find(".record-rate").TextContent);
        Assert.Equal("31 moves", cut.Find(".record-fastest").TextContent);
    }

    [Fact]
    public void NoGamesYet_SaysSo()
    {
        var cut = Render<ProgressPanel>(p => p.Add(x => x.Progress, PlayerProgress.Empty).Add(x => x.Game, GameType.Go));
        Assert.NotEmpty(cut.FindAll(".progress-empty"));
    }

    [Fact]
    public void Expanded_ListsEveryAchievement_EarnedOnesUnlocked()
    {
        var cut = Render<ProgressPanel>(p => p
            .Add(x => x.Progress, Progress(GameRecord.Empty, "first-win"))
            .Add(x => x.Game, GameType.Chess)
            .Add(x => x.Expanded, true));

        Assert.Contains($"1 / {AchievementCatalog.All.Count}", cut.Find(".achievements-count").TextContent);
        Assert.Equal(AchievementCatalog.All.Count, cut.FindAll(".achievement").Count);
        Assert.Single(cut.FindAll(".achievement.is-earned"));
    }
}
