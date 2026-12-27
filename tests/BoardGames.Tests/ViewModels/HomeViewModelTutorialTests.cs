using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Services.Strategies;
using BoardGames.App.Core.Tutorials;
using BoardGames.App.ViewModels;
using BoardGames.Tests.Infrastructure;

namespace BoardGames.Tests.ViewModels;

/// <summary>A lesson's scripted buttons, pressed as a learner presses them.</summary>
public class HomeViewModelTutorialTests
{
    /// <summary>Every lesson whose first move is a button, such as Deal, rather than a cell.</summary>
    public static TheoryData<GameType> StartWithAButton() => [.. GameCatalog.All.Select(g => g.Type).Where(g =>
        TutorialCatalog.For(g)?.Steps.FirstOrDefault(s => !s.IsInfo)?.Expect is { From: >= 90_000 })];

    [Theory, MemberData(nameof(StartWithAButton))]
    public async Task TheDealButton_PlaysTheLessonsOwnDeal(GameType game)
    {
        var browser = new FakeBrowser();
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        var rules = GameCatalog.All.Select(g => (IGameRules)Activator.CreateInstance(g.RulesType)!).ToArray();
        var vm = new HomeViewModel(new GameEngine(ai, rules, Mock.Of<ILogger<GameEngine>>()), ai, Mock.Of<IStatsService>(), browser.Storage, browser,
            Mock.Of<ILogger<HomeViewModel>>(), Mock.Of<ILogger<CvcScheduler>>(), Mock.Of<ILogger<CameraOverlayManager>>());
        await vm.InitializeAsync();
        await vm.HandleGameTypeChangedAsync(game);
        await vm.StartTutorialAsync();
        while (vm.Tutorial!.Step.IsInfo) await vm.TutorialNextAsync();
        var expected = vm.Tutorial.Step.Expect!.Value;

        await vm.PerformActionAsync(vm.Actions[0]);

        Assert.Null(vm.Tutorial.Nudge);
        Assert.Equal((expected.From + 1) * 10000 + expected.To, vm.Engine.MoveHistory[0]);
    }
}
