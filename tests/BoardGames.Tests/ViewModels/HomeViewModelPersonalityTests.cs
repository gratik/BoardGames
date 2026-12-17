using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Services.Strategies;
using BoardGames.App.ViewModels;
using BoardGames.Tests.Infrastructure;

namespace BoardGames.Tests.ViewModels;

/// <summary>Computer personalities: picking one, its name and banter, and keeping it across a reload.</summary>
public class HomeViewModelPersonalityTests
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

    [Fact]
    public async Task APersonality_PlaysAtMedium_UnderItsOwnName_AndSaysHello()
    {
        var vm = Create(out var engine);
        await vm.InitializeAsync();
        await vm.HandleModeChangedAsync(GameMode.PvC);

        await vm.SetPersonalityAsync("echo");

        Assert.Equal("Echo", vm.PlayerOName);
        Assert.Equal(Difficulty.Medium, vm.Difficulty);
        Assert.Equal(AiStyle.Copycat, engine.Style);
        Assert.Contains(vm.Banter, vm.Personality!.Hello);
    }

    [Fact]
    public async Task TheCopycat_CopiesYou_AndSaysSo()
    {
        var vm = Create(out var engine);
        await vm.InitializeAsync();
        await vm.HandleModeChangedAsync(GameMode.PvC);
        await vm.SetPersonalityAsync("echo");

        await vm.HandleHumanMoveAsync(1); // top middle
        await engine.TriggerAiMove();

        Assert.Equal(7, engine.MoveHistory[^1]); // bottom middle
        Assert.Contains(vm.Banter, vm.Personality!.Taunt);
    }

    [Fact]
    public async Task ChoosingALevel_GoesBackToThePlainComputer()
    {
        var vm = Create(out var engine);
        await vm.InitializeAsync();
        await vm.HandleModeChangedAsync(GameMode.PvC);
        await vm.SetPersonalityAsync("blaze");

        await vm.HandleDifficultyChangedAsync(Difficulty.Hard);

        Assert.Null(vm.Personality);
        Assert.Equal(AiStyle.None, engine.Style);
        Assert.NotEqual("Blaze", vm.PlayerOName);
        Assert.Null(vm.Banter);
    }

    [Fact]
    public async Task APersonality_ComesBackAfterAReload()
    {
        var vm = Create(out _);
        await vm.InitializeAsync();
        await vm.HandleModeChangedAsync(GameMode.PvC);
        await vm.SetPersonalityAsync("magpie");

        var reloaded = Create(out var engine);
        await reloaded.InitializeAsync();

        Assert.Equal("magpie", reloaded.Personality?.Id);
        Assert.Equal(AiStyle.Hoarder, engine.Style);
        Assert.Equal("Magpie", reloaded.PlayerOName);
    }

    [Fact]
    public async Task OnlyAgainstYou_NotInComputerVsComputer()
    {
        var vm = Create(out _);
        await vm.InitializeAsync();
        await vm.HandleModeChangedAsync(GameMode.PvC);
        await vm.SetPersonalityAsync("blaze");

        await vm.HandleModeChangedAsync(GameMode.CvC);

        Assert.Null(vm.ActivePersonality);
        Assert.Null(vm.Banter);
        Assert.NotEqual("Blaze", vm.PlayerXName);
        Assert.NotEqual("Blaze", vm.PlayerOName);
    }

    [Fact]
    public async Task MatchMe_IsSaved_AndTheLevelsAndPersonalitiesTurnItOff()
    {
        var vm = Create(out var engine);
        await vm.InitializeAsync();
        await vm.HandleModeChangedAsync(GameMode.PvC);

        await vm.SetMatchLevelAsync();
        Assert.True(engine.MatchLevel);
        Assert.Equal(Difficulty.Medium, vm.Difficulty);

        var reloaded = Create(out var reloadedEngine);
        await reloaded.InitializeAsync();
        Assert.True(reloaded.IsMatchingLevel);
        Assert.True(reloadedEngine.MatchLevel);

        await reloaded.SetPersonalityAsync("blaze");
        Assert.False(reloadedEngine.MatchLevel);
        await reloaded.SetMatchLevelAsync();
        Assert.Null(reloaded.Personality);
        await reloaded.HandleDifficultyChangedAsync(Difficulty.Easy);
        Assert.False(reloadedEngine.MatchLevel);
    }
}
