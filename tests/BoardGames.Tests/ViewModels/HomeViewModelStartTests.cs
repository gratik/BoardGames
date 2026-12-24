using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Services.Strategies;
using BoardGames.App.ViewModels;
using BoardGames.Tests.Infrastructure;

namespace BoardGames.Tests.ViewModels;

/// <summary>The question asked the first time a game is opened, and "Surprise me".</summary>
public class HomeViewModelStartTests
{
    private readonly FakeBrowser _browser = new();

    private async Task<HomeViewModel> CreateAsync()
    {
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        var rules = GameCatalog.All.Select(g => (IGameRules)Activator.CreateInstance(g.RulesType)!).ToArray();
        var engine = new GameEngine(ai, rules, Mock.Of<ILogger<GameEngine>>());
        var vm = new HomeViewModel(engine, ai, Mock.Of<IStatsService>(), _browser.Storage, _browser,
            Mock.Of<ILogger<HomeViewModel>>(), Mock.Of<ILogger<CvcScheduler>>(), Mock.Of<ILogger<CameraOverlayManager>>());
        await vm.InitializeAsync();
        return vm;
    }

    [Fact]
    public async Task ANewGame_AsksBeforeAnythingStarts_AndCancelLeavesYouWhereYouWere()
    {
        var vm = await CreateAsync();
        var before = vm.SelectedGame;

        await vm.OpenGameAsync(GameType.Chess);
        Assert.Equal(GameType.Chess, vm.Starting);
        Assert.True(vm.ShowLobby);
        Assert.Equal(before, vm.SelectedGame);

        vm.CancelStart();
        Assert.Null(vm.Starting);
        Assert.True(vm.ShowLobby);
        await vm.OpenGameAsync(GameType.Chess);
        Assert.Equal(GameType.Chess, vm.Starting); // closing it isn't an answer
    }

    [Theory]
    [InlineData(StartChoice.Computer, GameMode.PvC)]
    [InlineData(StartChoice.Friend, GameMode.PvP)]
    [InlineData(StartChoice.Online, GameMode.PvC)] // no online rooms here: the computer instead
    public async Task TheAnswer_StartsTheGameThatWay_AndIsntAskedAgain(StartChoice choice, GameMode mode)
    {
        var vm = await CreateAsync();
        await vm.OpenGameAsync(GameType.Chess);
        await vm.StartAsync(choice);

        Assert.Null(vm.Starting);
        Assert.False(vm.ShowLobby);
        Assert.Equal(GameType.Chess, vm.Engine.GameType);
        Assert.Equal(mode, vm.Mode);

        var next = await CreateAsync();
        await next.OpenGameAsync(GameType.Chess);
        Assert.Null(next.Starting);
        Assert.Equal(GameType.Chess, next.SelectedGame);
    }

    [Fact]
    public async Task TeachMe_StartsTheLesson_AndLeavesYouPlayingTheComputer()
    {
        var vm = await CreateAsync();
        await vm.OpenGameAsync(GameType.ConnectFour);
        await vm.StartAsync(StartChoice.Learn);
        Assert.Equal(GameType.ConnectFour, vm.Tutorial?.Tutorial.Game);

        await vm.ExitTutorialAsync();
        Assert.Null(vm.Tutorial);
        Assert.Equal(GameMode.PvC, vm.Mode);
    }

    [Fact]
    public async Task Patience_PlaysOnYourOwn()
    {
        var vm = await CreateAsync();
        await vm.OpenGameAsync(GameType.Klondike);
        await vm.StartAsync(StartChoice.Friend); // not offered, but harmless
        Assert.Equal(GameMode.PvC, vm.Mode);
        Assert.Equal(GameType.Klondike, vm.Engine.GameType);
    }

    [Fact]
    public async Task WatchingTheComputers_IsntInterrupted()
    {
        var vm = await CreateAsync();
        await vm.HandleModeChangedAsync(GameMode.CvC);
        await vm.OpenGameAsync(GameType.Chess);
        Assert.Null(vm.Starting);
        Assert.Equal(GameType.Chess, vm.SelectedGame);
        vm.Dispose();
    }

    [Fact]
    public async Task Surprise_StaysInThePool_AndAnotherIsDifferent()
    {
        var vm = await CreateAsync();
        GameType[] pool = [GameType.Chess, GameType.Go, GameType.Hex];
        vm.Surprise(pool);
        Assert.True(vm.CanSurpriseAgain);
        for (int i = 0; i < 20; i++)
        {
            var last = vm.Starting;
            Assert.Contains(last!.Value, pool);
            vm.SurpriseAgain();
            Assert.NotEqual(last, vm.Starting);
        }
    }

    [Fact]
    public async Task Surprise_PrefersGamesYouHaventJustPlayed_AndCopesWithOneOrNone()
    {
        var vm = await CreateAsync();
        await vm.PlayFromLobbyAsync(GameType.Chess);
        for (int i = 0; i < 10; i++)
        {
            vm.Surprise([GameType.Chess, GameType.Go]);
            Assert.Equal(GameType.Go, vm.Starting);
            vm.CancelStart();
        }
        vm.Surprise([GameType.Chess]);
        Assert.Equal(GameType.Chess, vm.Starting);
        Assert.False(vm.CanSurpriseAgain);
        vm.CancelStart();
        vm.Surprise([]);
        Assert.Null(vm.Starting);
    }
}
