using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Services.Strategies;
using BoardGames.App.ViewModels;
using BoardGames.Tests.Infrastructure;

namespace BoardGames.Tests.ViewModels;

/// <summary>CvC TV: computer-vs-computer games one after another, across every game.</summary>
public class HomeViewModelTvTests
{
    private readonly Mock<IStatsService> _stats = new();
    private readonly FakeBrowser _browser = new();

    /// <summary>A view model whose engine knows every game, since TV can put any of them on.</summary>
    private HomeViewModel Create(out GameEngine engine)
    {
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        var rules = GameCatalog.All.Select(g => (IGameRules)Activator.CreateInstance(g.RulesType)!).ToArray();
        engine = new GameEngine(ai, rules, Mock.Of<ILogger<GameEngine>>());
        return new HomeViewModel(engine, ai, _stats.Object, _browser.Storage, _browser,
            Mock.Of<ILogger<HomeViewModel>>(), Mock.Of<ILogger<CvcScheduler>>(), Mock.Of<ILogger<CameraOverlayManager>>());
    }

    private static async Task WaitUntilAsync(Func<bool> condition, int timeoutMs = 20_000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException("TV didn't get there in time.");
            await Task.Delay(20);
        }
    }

    [Fact]
    public async Task Tv_PlaysComputerAgainstComputer_AndStoppingPutsYourGameBack()
    {
        var vm = Create(out var engine);
        await vm.InitializeAsync();
        await vm.HandleModeChangedAsync(GameMode.PvP);
        await engine.HumanMove(-1, 0);
        await engine.HumanMove(-1, 4);

        await vm.StartTvAsync();

        Assert.True(vm.IsWatchingTv);
        Assert.Equal(GameMode.CvC, vm.Mode);
        Assert.Equal(1, vm.TvGameNumber);
        Assert.False(vm.ShowLobby);

        await vm.StopTvAsync();

        Assert.False(vm.IsWatchingTv);
        Assert.Equal(GameMode.PvP, vm.Mode);
        Assert.Equal(GameType.TicTacToe, vm.SelectedGame);
        Assert.Equal([0, 4], engine.MoveHistory); // your game, as you left it: TV never saved over it
        Assert.True(vm.ShowLobby);
    }

    [Fact]
    public async Task Tv_WaitsForAReview_AndCarriesOnAfterIt()
    {
        Timing.LeaveTheTestQueue();
        var vm = Create(out var engine);
        await vm.InitializeAsync();
        vm.TvMoveDelayMs = 1;
        vm.TvBetweenGamesMs = 400;
        vm.TvGames = [GameType.TicTacToe, GameType.ConnectFour]; // short, and both can be reviewed

        await vm.StartTvAsync();
        await WaitUntilAsync(() => vm.CanReview, 60_000);
        await vm.StartReviewAsync();

        Assert.True(vm.CvcPaused);
        Assert.NotNull(vm.Review);
        int number = vm.TvGameNumber;
        var history = engine.MoveHistory.ToArray();
        await Task.Delay(1000); // well past the time between games
        Assert.Equal(number, vm.TvGameNumber);
        Assert.Equal(history, engine.MoveHistory);

        vm.ToggleCvcPause();
        await WaitUntilAsync(() => vm.TvGameNumber >= number + 2, 60_000);
        Assert.False(vm.CvcPaused);
        Assert.Null(vm.Review);
        await vm.StopTvAsync();
        Assert.False(vm.IsWatchingTv);
    }

    [Fact]
    public async Task Tv_MovesOnToADifferentGame_AndKeepsTheScore_WithoutCountingAnything()
    {
        Timing.LeaveTheTestQueue();
        var vm = Create(out _);
        await vm.InitializeAsync();
        vm.TvMoveDelayMs = 1;
        vm.TvBetweenGamesMs = 1;
        vm.TvMoveCap = 4; // every game is cut short, so the test doesn't wait for whole games

        await vm.StartTvAsync();
        await WaitUntilAsync(() => vm.TvGameNumber >= 3);
        await vm.StopTvAsync();

        Assert.True(vm.TvResults.Count >= 2);
        Assert.Equal(vm.TvResults.Count, vm.TvResults.Select(r => r.Game).Distinct().Count()); // no repeats till every game has been on
        Assert.All(vm.TvResults, r => Assert.False(string.IsNullOrEmpty(r.Outcome))); // mostly "too long", but a lucky Code Breaker guess can end one sooner
        _stats.Verify(s => s.IncrementWinAsync(It.IsAny<GameMode>()), Times.Never);
        _stats.Verify(s => s.IncrementLossAsync(It.IsAny<GameMode>()), Times.Never);
        _stats.Verify(s => s.IncrementDrawAsync(It.IsAny<GameMode>()), Times.Never);
    }

    [Fact]
    public async Task ChoosingAMode_EndsTv()
    {
        Timing.LeaveTheTestQueue();
        var vm = Create(out _);
        await vm.InitializeAsync();
        await vm.StartTvAsync();

        await vm.HandleModeChangedAsync(GameMode.PvC);

        Assert.False(vm.IsWatchingTv);
        Assert.Equal(GameMode.PvC, vm.Mode);
    }

    [Fact]
    public async Task TheLogo_StopsTv_AndShowsTheStartScreen()
    {
        Timing.LeaveTheTestQueue();
        var vm = Create(out _);
        await vm.InitializeAsync();
        await vm.StartTvAsync();

        await vm.OpenLobbyAsync();

        Assert.False(vm.IsWatchingTv);
        Assert.True(vm.ShowLobby);
    }
}
