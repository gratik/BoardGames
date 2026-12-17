using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Gauntlet;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Progress;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Services.Strategies;
using BoardGames.App.Infrastructure;
using BoardGames.App.ViewModels;
using BoardGames.Tests.Infrastructure;

namespace BoardGames.Tests.ViewModels;

/// <summary>The gauntlet: five different games against the computer, one score.</summary>
public class HomeViewModelGauntletTests
{
    private readonly FakeBrowser _browser = new();

    private HomeViewModel Create(out GameEngine engine)
    {
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        var rules = GameCatalog.All.Select(g => (IGameRules)Activator.CreateInstance(g.RulesType)!).ToArray();
        engine = new GameEngine(ai, rules, Mock.Of<ILogger<GameEngine>>());
        return new HomeViewModel(engine, ai, Mock.Of<IStatsService>(), _browser.Storage, _browser,
            Mock.Of<ILogger<HomeViewModel>>(), Mock.Of<ILogger<CvcScheduler>>(), Mock.Of<ILogger<CameraOverlayManager>>(),
            progress: new LocalStorageProgressService(_browser.Storage));
    }

    /// <summary>A seed whose gauntlet starts with Tic-Tac-Toe, so the test can win the first game quickly.</summary>
    private static int SeedStartingWithTicTacToe() =>
        Enumerable.Range(0, 10_000).First(s => GauntletCatalog.Pick(new Random(s))[0] == GameType.TicTacToe);

    /// <summary>X takes the top row. The engine takes either side's move, so this needn't wait for the computer.</summary>
    private static async Task WinTicTacToeAsync(GameEngine engine)
    {
        foreach (int cell in new[] { 0, 3, 1, 4, 2 }) await engine.HumanMove(-1, cell);
    }

    [Fact]
    public async Task Gauntlet_PlaysItsGamesAgainstTheComputer_OneAfterAnother()
    {
        var vm = Create(out var engine);
        await vm.InitializeAsync();
        vm.SeedGauntlet(SeedStartingWithTicTacToe());

        await vm.StartGauntletAsync();

        var run = vm.Gauntlet!;
        Assert.Equal(GameMode.PvC, vm.Mode);
        Assert.Equal(GameType.TicTacToe, vm.SelectedGame);
        Assert.True(vm.GauntletPlaying);
        Assert.False(vm.ShowLobby);

        await WinTicTacToeAsync(engine);

        Assert.Equal([Outcome.Win], vm.Gauntlet!.Results);
        Assert.Equal(3, vm.Gauntlet.Score);
        Assert.True(vm.GauntletWaiting);

        await vm.NextGauntletGameAsync();

        Assert.Equal(run.Games[1], vm.SelectedGame);
        Assert.Equal(0, engine.MoveHistory.Count);
        Assert.True(vm.GauntletPlaying);
        Assert.NotNull(vm.Gauntlet); // starting its own next game doesn't end the gauntlet
    }

    [Fact]
    public async Task GauntletMoves_CannotBeUndone()
    {
        var vm = Create(out var engine);
        await vm.InitializeAsync();
        vm.SeedGauntlet(SeedStartingWithTicTacToe());
        await vm.StartGauntletAsync();
        await engine.HumanMove(-1, 4);

        await vm.HandleUndoMoveAsync();

        Assert.NotEmpty(engine.MoveHistory);
    }

    [Fact]
    public async Task Gauntlet_SurvivesAReload()
    {
        var vm = Create(out _);
        await vm.InitializeAsync();
        await vm.StartGauntletAsync();
        var run = vm.Gauntlet!;

        var reloaded = Create(out _);
        await reloaded.InitializeAsync();

        Assert.Equal(run.Games, reloaded.Gauntlet!.Games);
        Assert.True(reloaded.GauntletPlaying);
        Assert.Equal(run.Current, reloaded.SelectedGame);
    }

    [Fact]
    public async Task ANewGame_EndsTheGauntlet_ForGood()
    {
        var vm = Create(out _);
        await vm.InitializeAsync();
        await vm.StartGauntletAsync();

        await vm.StartNewGameAsync();
        Assert.Null(vm.Gauntlet);

        var reloaded = Create(out _);
        await reloaded.InitializeAsync();
        Assert.Null(reloaded.Gauntlet); // and a reload doesn't bring it back
    }

    [Fact]
    public async Task TheLastGame_RecordsTheScore_AndEarnsTheBadge()
    {
        // Four games played (two wins, a draw, a loss), with Tic-Tac-Toe to come.
        var first = Create(out _);
        await first.InitializeAsync();
        await first.HandleModeChangedAsync(GameMode.PvC);
        var games = new List<GameType> { GameType.ConnectFour, GameType.Ur, GameType.Konane, GameType.Mancala, GameType.TicTacToe };
        await _browser.Storage.WriteJsonAsync("bg_gauntlet_v1",
            new { Games = games, Results = new List<Outcome> { Outcome.Win, Outcome.Win, Outcome.Draw, Outcome.Loss }, Difficulty = Difficulty.Medium, Playing = false });

        var vm = Create(out var engine);
        await vm.InitializeAsync();
        Assert.True(vm.GauntletWaiting);
        await vm.NextGauntletGameAsync();
        await WinTicTacToeAsync(engine);

        Assert.True(vm.Gauntlet!.IsOver);
        Assert.Equal(10, vm.Gauntlet.Score); // 3 + 3 + 1 + 0 + 3
        Assert.Equal(10, vm.Progress.GauntletBest);
        Assert.Equal(1, vm.Progress.GauntletsFinished);
        Assert.True(vm.Progress.Unlocked.ContainsKey("gauntlet"));
        Assert.False(vm.Progress.Unlocked.ContainsKey("clean-sweep"));
    }
}
