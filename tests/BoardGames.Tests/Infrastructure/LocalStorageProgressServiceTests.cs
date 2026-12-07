using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using BoardGames.App.Core.Progress;
using BoardGames.App.Infrastructure;

namespace BoardGames.Tests.Infrastructure;

public class LocalStorageProgressServiceTests
{
    private static (LocalStorageProgressService service, Dictionary<string, string> store) Create(Dictionary<string, string>? seed = null)
    {
        var store = seed ?? [];
        var js = new Mock<IJSRuntime>();
        js.Setup(j => j.InvokeAsync<string?>("tttStorage.getItem", It.IsAny<object?[]>()))
            .ReturnsAsync((string _, object?[] args) => store.TryGetValue((string)args[0]!, out var v) ? v : null);
        js.Setup(j => j.InvokeAsync<Microsoft.JSInterop.Infrastructure.IJSVoidResult>("tttStorage.setItem", It.IsAny<object?[]>()))
            .Callback((string _, object?[] args) => store[(string)args[0]!] = (string)args[1]!)
            .ReturnsAsync(Mock.Of<Microsoft.JSInterop.Infrastructure.IJSVoidResult>());
        return (new LocalStorageProgressService(js.Object, Mock.Of<ILogger<LocalStorageProgressService>>()), store);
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
}
