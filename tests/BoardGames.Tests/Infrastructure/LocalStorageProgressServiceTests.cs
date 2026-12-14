using BoardGames.App.Core.Progress;
using BoardGames.App.Infrastructure;

namespace BoardGames.Tests.Infrastructure;

public class LocalStorageProgressServiceTests
{
    private static (LocalStorageProgressService service, Dictionary<string, string> store) Create(Dictionary<string, string>? seed = null)
    {
        var browser = new FakeBrowser();
        foreach (var (key, value) in seed ?? []) browser.Local[key] = value;
        return (new LocalStorageProgressService(browser.Storage), browser.Local);
    }

    [Fact]
    public async Task RecordGame_SavesTheRecord_AndReturnsNewAchievementsOnce()
    {
        var (service, store) = Create();

        var first = await service.RecordGameAsync(GameType.Othello, Outcome.Win, 60, Difficulty.Medium, GameMode.PvC);
        var second = await service.RecordGameAsync(GameType.Othello, Outcome.Win, 58, Difficulty.Medium, GameMode.PvC);

        Assert.Contains(first, a => a.Id == "first-win");
        Assert.DoesNotContain(second, a => a.Id == "first-win");
        Assert.True(store.ContainsKey(LocalStorageProgressService.Key));

        // A fresh service (a new visit) reads it back.
        var (reloaded, _) = Create(store);
        var progress = await reloaded.GetAsync();
        Assert.Equal(2, progress.RecordFor(GameType.Othello).Wins);
        Assert.Equal(58, progress.RecordFor(GameType.Othello).FastestWin);
        Assert.True(progress.Unlocked.ContainsKey("first-win"));
    }

    [Fact]
    public async Task SolveDaily_SavesTheDayAndThePuzzle()
    {
        var (service, store) = Create();
        var day = new DateOnly(2026, 12, 14);
        await service.SolveDailyAsync(day, "chess-scholar");

        var (reloaded, _) = Create(store);
        var progress = await reloaded.GetAsync();
        Assert.Contains(day, progress.DailiesSolved);
        Assert.Contains("chess-scholar", progress.PuzzlesSolved);
        Assert.Equal(1, progress.DailyStreak(day));
    }

    [Fact]
    public async Task OldSolvedPuzzles_AreFoldedIn()
    {
        var (service, _) = Create(new() { ["bg_puzzles_solved"] = "[\"chess-scholar\"]" });
        Assert.Contains("chess-scholar", (await service.GetAsync()).PuzzlesSolved);
    }

    [Fact]
    public async Task ResetRecords_KeepsAchievements()
    {
        var (service, _) = Create();
        await service.RecordGameAsync(GameType.Chess, Outcome.Win, 30, Difficulty.Easy, GameMode.PvC);
        await service.CompleteTutorialAsync(GameType.Chess);

        await service.ResetRecordsAsync();
        var progress = await service.GetAsync();

        Assert.Equal(0, progress.TotalPlayed);
        Assert.Contains(GameType.Chess, progress.TutorialsDone);
        Assert.True(progress.Unlocked.ContainsKey("first-win"));
    }

    [Fact]
    public async Task CorruptPayload_StartsAfresh()
    {
        var (service, _) = Create(new() { [LocalStorageProgressService.Key] = "{not json" });
        Assert.Equal(0, (await service.GetAsync()).TotalPlayed);
    }

    [Fact]
    public async Task UnreachableBrowser_KeepsProgressInMemory_AndReadsAgainLater()
    {
        var browser = new FakeBrowser { Unavailable = true };
        var service = new LocalStorageProgressService(browser.Storage);
        Assert.Equal(0, (await service.GetAsync()).TotalPlayed); // prerendering: nothing to read yet

        browser.Unavailable = false;
        browser.Local["bg_puzzles_solved"] = "[\"chess-scholar\"]";
        Assert.Contains("chess-scholar", (await service.GetAsync()).PuzzlesSolved); // the empty read wasn't cached
    }
}
