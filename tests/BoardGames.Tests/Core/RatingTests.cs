using BoardGames.App.Core.Progress;

namespace BoardGames.Tests.Core;

/// <summary>The per-game rating against the computer.</summary>
public class RatingTests
{
    [Fact]
    public void BeatingAHarderLevel_CountsForMore_AndLosingToAnEasierOne_CostsMore()
    {
        int start = Rating.Start;
        Assert.True(Rating.After(start, 20, Difficulty.Hard, Outcome.Win) - start > Rating.After(start, 20, Difficulty.Easy, Outcome.Win) - start);
        Assert.True(start - Rating.After(start, 20, Difficulty.Easy, Outcome.Loss) > start - Rating.After(start, 20, Difficulty.Hard, Outcome.Loss));
        Assert.True(Rating.After(start, 20, Difficulty.Medium, Outcome.Draw) > start); // a draw with a stronger side is a gain
    }

    [Fact]
    public void FirstGames_MoveTheRatingFurther()
    {
        int early = Rating.After(1000, 0, Difficulty.Medium, Outcome.Win) - 1000;
        int settled = Rating.After(1000, Rating.Provisional, Difficulty.Medium, Outcome.Win) - 1000;
        Assert.True(early > settled);
    }

    [Fact]
    public void TheRecord_KeepsItsRating_AndItsBest()
    {
        var record = GameRecord.Empty.Rated(Outcome.Win, Difficulty.Hard);
        int afterWin = record.Rating!.Value;
        record = record.Rated(Outcome.Loss, Difficulty.Easy);
        Assert.True(record.Rating < afterWin);
        Assert.Equal(afterWin, record.BestRating);
        Assert.Equal(2, record.RatedGames);
        Assert.Null(GameRecord.Empty.Rating);
    }

    [Fact]
    public async Task OnlyGamesAgainstTheComputer_AreRated()
    {
        var browser = new BoardGames.Tests.Infrastructure.FakeBrowser();
        var progress = new BoardGames.App.Infrastructure.LocalStorageProgressService(browser.Storage);
        await progress.RecordGameAsync(GameType.Chess, Outcome.Win, 30, Difficulty.Hard, GameMode.Online);
        await progress.RecordGameAsync(GameType.Klondike, Outcome.Win, 90, Difficulty.Medium, GameMode.PvC); // patience: no one to beat
        Assert.Null((await progress.GetAsync()).RecordFor(GameType.Chess).Rating);
        Assert.Null((await progress.GetAsync()).RecordFor(GameType.Klondike).Rating);

        await progress.RecordGameAsync(GameType.Chess, Outcome.Win, 30, Difficulty.Hard, GameMode.PvC);
        Assert.True((await progress.GetAsync()).RecordFor(GameType.Chess).Rating > Rating.Start);
    }
}
