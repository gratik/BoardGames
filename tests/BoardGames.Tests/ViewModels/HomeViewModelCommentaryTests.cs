using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.ViewModels;
using BoardGames.Tests.Infrastructure;

namespace BoardGames.Tests.ViewModels;

/// <summary>The commentator: off by default, and the facts it works out from each move.</summary>
public class HomeViewModelCommentaryTests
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

    private async Task<(HomeViewModel Vm, GameEngine Engine)> WithCommentaryAsync()
    {
        var vm = Create(out var engine);
        await vm.InitializeAsync();
        await vm.SetGraphicsAsync(vm.Graphics with { Commentary = true });
        await vm.StartNewGameAsync();
        return (vm, engine);
    }

    [Fact]
    public async Task Off_ByDefault()
    {
        var vm = Create(out var engine);
        await vm.InitializeAsync();
        await engine.HumanMove(-1, 4);
        Assert.Null(vm.Commentary);
    }

    [Fact]
    public async Task AThreatToWin_IsSpotted()
    {
        var (vm, engine) = await WithCommentaryAsync();
        Assert.Contains("Here we go", vm.Commentary);

        foreach (int cell in new[] { 0, 4, 1 }) await engine.HumanMove(-1, cell); // X has two in the top row

        Assert.True(vm.LastFacts!.Threatens);
        Assert.Equal(3, vm.LastFacts.MoveNumber);
        Assert.Contains(vm.LastFacts.Notation, vm.Commentary);
    }

    [Fact]
    public async Task NotBlocking_IsABlunder()
    {
        var (vm, engine) = await WithCommentaryAsync();
        foreach (int cell in new[] { 0, 4, 1, 8 }) await engine.HumanMove(-1, cell); // O doesn't block the top row

        Assert.True(vm.LastFacts!.LeavesWin);
        Assert.Equal("Player O", vm.LastFacts.Mover);
    }

    [Fact]
    public async Task AWin_IsCalled()
    {
        var (vm, engine) = await WithCommentaryAsync();
        foreach (int cell in new[] { 0, 4, 1, 8, 2 }) await engine.HumanMove(-1, cell);

        Assert.Equal(GameResult.XWins, vm.LastFacts!.Result);
        Assert.Equal("Player X", vm.LastFacts.Winner);
    }

    [Fact]
    public async Task Captures_AreCounted()
    {
        var (vm, engine) = await WithCommentaryAsync();
        await vm.HandleGameTypeChangedAsync(GameType.Othello);
        int from = engine.Rules.GetAvailableMoves(engine.Board, engine.CurrentPlayer)[0];
        int to = engine.Rules.GetValidDestinations(engine.Board, from, engine.CurrentPlayer)[0];

        await engine.HumanMove(from, to); // every opening move in Othello flips one disc

        Assert.Equal(1, vm.LastFacts!.Taken);
        Assert.Equal(1, vm.LastFacts.MoveNumber);
    }
}
