using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Puzzles;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Services.Strategies;
using BoardGames.App.Infrastructure;
using BoardGames.App.ViewModels;
using BoardGames.Tests.Infrastructure;

namespace BoardGames.Tests.ViewModels;

public class HomeViewModelDailyPuzzleTests
{
    /// <summary>The first day from 2026-12-14 whose puzzle is won in one move, so the test needs no defence.</summary>
    private static DateOnly OneMoveDay()
    {
        var day = new DateOnly(2026, 12, 14);
        while (PuzzleCatalog.Daily(day).Moves != 1) day = day.AddDays(1);
        return day;
    }

    private static (HomeViewModel Vm, IGameEngine Engine, LocalStorageProgressService Progress) Create(FakeBrowser browser)
    {
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        IGameRules[] rules = [.. PuzzleCatalog.Everything.Select(p => p.Game).Append(GameType.TicTacToe).Distinct()
            .Select(g => (IGameRules)Activator.CreateInstance(GameCatalog.Get(g).RulesType)!)];
        var engine = new GameEngine(ai, rules, Mock.Of<ILogger<GameEngine>>());
        var progress = new LocalStorageProgressService(browser.Storage);
        var vm = new HomeViewModel(engine, ai, Mock.Of<IStatsService>(), browser.Storage, browser,
            Mock.Of<ILogger<HomeViewModel>>(), Mock.Of<ILogger<CvcScheduler>>(), Mock.Of<ILogger<CameraOverlayManager>>(), progress: progress);
        return (vm, engine, progress);
    }

    [Fact]
    public async Task DailyPuzzle_FollowsTheBrowsersDate_AndSolvingItStartsAStreak()
    {
        var day = OneMoveDay();
        var browser = new FakeBrowser { Today = day.ToString("yyyy-MM-dd") };
        var (vm, engine, progress) = Create(browser);
        await vm.InitializeAsync();
        Assert.Equal(day, vm.Today);
        var daily = vm.DailyPuzzle;
        Assert.Same(PuzzleCatalog.Daily(day), daily);
        Assert.False(vm.DailySolvedToday);

        await vm.StartDailyPuzzleAsync();
        Assert.Equal(daily.Game, vm.SelectedGame);
        Assert.True(vm.Puzzle?.IsDaily);
        Assert.False(vm.Puzzle!.HasNext); // a set of one

        await engine.HumanMove(daily.Key.From, daily.Key.To);

        Assert.Equal(PuzzleStatus.Solved, vm.Puzzle.Status);
        Assert.True(vm.DailySolvedToday);
        Assert.Equal(1, vm.DailyStreak);
        Assert.Contains(day, (await progress.GetAsync()).DailiesSolved);
        Assert.Contains(daily.Id, vm.SolvedPuzzles);
    }

    [Fact]
    public async Task WithoutADateFromTheBrowser_TheServersDateIsUsed()
    {
        var (vm, _, _) = Create(new FakeBrowser());
        await vm.InitializeAsync();
        Assert.Equal(DateOnly.FromDateTime(DateTime.Now), vm.Today);
    }
}
