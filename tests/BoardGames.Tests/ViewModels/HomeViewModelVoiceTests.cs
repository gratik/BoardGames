using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.ViewModels;
using BoardGames.Tests.Infrastructure;

namespace BoardGames.Tests.ViewModels;

/// <summary>Voice moves, on real games: what was heard becomes a played move.</summary>
public class HomeViewModelVoiceTests
{
    private readonly FakeBrowser _browser = new();

    private async Task<(HomeViewModel Vm, GameEngine Engine)> CreateAsync(GameType game)
    {
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        var rules = GameCatalog.All.Select(g => (IGameRules)Activator.CreateInstance(g.RulesType)!).ToArray();
        var engine = new GameEngine(ai, rules, Mock.Of<ILogger<GameEngine>>());
        var vm = new HomeViewModel(engine, ai, Mock.Of<IStatsService>(), _browser.Storage, _browser,
            Mock.Of<ILogger<HomeViewModel>>(), Mock.Of<ILogger<CvcScheduler>>(), Mock.Of<ILogger<CameraOverlayManager>>());
        await vm.InitializeAsync();
        await vm.HandleGameTypeChangedAsync(game);
        return (vm, engine);
    }

    [Fact]
    public async Task Chess_ByPieceAndSquare()
    {
        var (vm, engine) = await CreateAsync(GameType.Chess);

        await vm.HandleSpokenAsync(["knight to f3"]);
        await vm.HandleSpokenAsync(["e five"]);
        await vm.HandleSpokenAsync(["e2 e4"]);

        Assert.Equal(3, engine.MoveHistory.Count);
        Assert.Contains("f3", engine.MoveNotations[0]);
        Assert.Contains("e5", engine.MoveNotations[1]);
        Assert.Contains("e4", engine.MoveNotations[2]);
    }

    [Fact]
    public async Task TriesEachGuess_UntilOneFits()
    {
        var (vm, engine) = await CreateAsync(GameType.TicTacToe);

        await vm.HandleSpokenAsync(["bee too", "b2"]);

        Assert.Equal([4], engine.MoveHistory);
        Assert.Contains("b2", vm.VoiceFeedback);
    }

    [Fact]
    public async Task ConnectFour_ByColumn()
    {
        var (vm, engine) = await CreateAsync(GameType.ConnectFour);

        await vm.HandleSpokenAsync(["column four"]);

        Assert.Single(engine.MoveHistory);
        Assert.Equal(3, engine.MoveHistory[0] % engine.Board.Size); // the fourth column
    }

    [Fact]
    public async Task NoMove_SaysSo_AndPlaysNothing()
    {
        var (vm, engine) = await CreateAsync(GameType.TicTacToe);

        await vm.HandleSpokenAsync(["make me a sandwich"]);
        Assert.Empty(engine.MoveHistory);
        Assert.Contains("isn't a move", vm.VoiceFeedback);

        await vm.HandleSpokenAsync([]);
        Assert.Contains("Didn't catch", vm.VoiceFeedback);
    }
}
