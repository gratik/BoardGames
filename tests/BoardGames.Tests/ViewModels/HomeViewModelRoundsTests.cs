using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.ViewModels;
using BoardGames.Tests.Infrastructure;
using L = BoardGames.App.Core.Services.LetterMazeRules;

namespace BoardGames.Tests.ViewModels;

/// <summary>Rounds against the clock (Letter Maze's sand timer): the page keeps the time, through a reload too.</summary>
public class HomeViewModelRoundsTests
{
    private readonly FakeBrowser _browser = new();

    private HomeViewModel Create(out GameEngine engine)
    {
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        var rules = GameCatalog.All.Select(g => (IGameRules)Activator.CreateInstance(g.RulesType)!).ToArray();
        engine = new GameEngine(ai, rules, Mock.Of<ILogger<GameEngine>>());
        return new HomeViewModel(engine, ai, Mock.Of<IStatsService>(), _browser.Storage, _browser,
            Mock.Of<ILogger<HomeViewModel>>(), Mock.Of<ILogger<CvcScheduler>>(), Mock.Of<ILogger<CameraOverlayManager>>());
    }

    private async Task<(HomeViewModel Vm, GameEngine Engine)> StartRoundAsync()
    {
        var vm = Create(out var engine);
        await vm.InitializeAsync();
        await vm.HandleGameTypeChangedAsync(GameType.LetterMaze);
        await vm.HandleModeChangedAsync(GameMode.PvC);
        await vm.HandleVariantChangedAsync(2);
        Assert.Null(vm.RoundLeft);
        await vm.PerformActionAsync(vm.Actions.Single()); // shake
        await vm.PerformActionAsync(vm.Actions.Single()); // start
        return (vm, engine);
    }

    [Fact]
    public async Task TheClockRuns_AndFinishingEarlyHandsOverToTheComputer()
    {
        var (vm, engine) = await StartRoundAsync();
        Assert.InRange(vm.RoundLeft!.Value.TotalSeconds, L.RoundSeconds - 10, L.RoundSeconds);
        Assert.False(vm.HintsOffered);

        await vm.PerformActionAsync(vm.Actions.Single(a => a.From == L.StopFrom));
        Assert.Null(vm.RoundLeft);
        for (int i = 0; i < 100 && engine.Result == GameResult.InProgress; i++) await Task.Delay(50);
        Assert.Equal(GameResult.OWins, engine.Result);
    }

    [Fact]
    public async Task ReloadingThePage_DoesntStopTheClock()
    {
        await StartRoundAsync();
        await Task.Delay(1200);
        var vm = Create(out _);
        await vm.InitializeAsync();
        Assert.InRange(vm.RoundLeft!.Value.TotalSeconds, L.RoundSeconds - 10, L.RoundSeconds - 1);
    }
}
