using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Sharing;
using BoardGames.App.ViewModels;
using BoardGames.Tests.Infrastructure;

namespace BoardGames.Tests.ViewModels;

public class HomeViewModelSharingTests
{
    private static HomeViewModel Create(FakeBrowser browser, IStatsService stats, out IGameEngine engine)
    {
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        IGameRules[] rules = [new TicTacToeRules(), new ChessRules(), new BattleshipRules(new Random(3))];
        engine = new GameEngine(ai, rules, Mock.Of<ILogger<GameEngine>>());
        return new HomeViewModel(engine, ai, stats, browser.Storage, browser,
            Mock.Of<ILogger<HomeViewModel>>(), Mock.Of<ILogger<CvcScheduler>>(), Mock.Of<ILogger<CameraOverlayManager>>());
    }

    [Fact]
    public async Task ASharedGame_OpensViewOnly_WithoutTouchingYourOwnGame_OrYourRecord()
    {
        var browser = new FakeBrowser();
        var stats = new Mock<IStatsService>();
        var vm = Create(browser, stats.Object, out var engine);
        await vm.InitializeAsync();
        await vm.HandleGameTypeChangedAsync(GameType.Chess);
        await engine.HumanMove(52, 36); // your own game: 1. e4
        var saved = browser.Local["ttt_game_state"];

        // A friend's finished Tic-Tac-Toe: X wins along the top.
        var shared = new SharedGame { Game = GameType.TicTacToe, Size = 3, WinLength = 3, Moves = [0, 3, 1, 4, 2], Names = ["Ann", "Bo"], Date = "2026-12-01" };
        await vm.OpenGameLinkAsync(shared.ToLinkCode());

        Assert.NotNull(vm.SharedView);
        Assert.Equal(GameType.TicTacToe, engine.GameType);
        Assert.Equal(GameResult.XWins, engine.Result);
        Assert.Equal(("Ann", "Bo"), (vm.PlayerXName, vm.PlayerOName));
        Assert.True(vm.InputLocked);
        Assert.Equal(saved, browser.Local["ttt_game_state"]);
        stats.Verify(s => s.IncrementWinAsync(It.IsAny<GameMode>()), Times.Never);
        Assert.Contains(browser.Calls, c => c.Identifier == "bgShare.clearParam");

        // Stepping through it works as for any game.
        vm.ReplayGoTo(2);
        Assert.Equal(2, vm.ReplayIndex);

        await vm.CloseSharedGameAsync();
        Assert.Null(vm.SharedView);
        Assert.Equal(GameType.Chess, engine.GameType);
        Assert.Single(engine.MoveHistory); // your e4 is back
        Assert.False(vm.InputLocked);
    }

    [Fact]
    public async Task ABrokenLink_SaysSo_AndAGameIsSharedAsItWasPlayed()
    {
        var browser = new FakeBrowser();
        var vm = Create(browser, Mock.Of<IStatsService>(), out var engine);
        await vm.InitializeAsync();

        await vm.OpenGameLinkAsync("cut-short");
        Assert.Null(vm.SharedView);
        Assert.Contains("cut short", vm.ShareError);

        await vm.HandleModeChangedAsync(GameMode.PvP);
        foreach (int cell in new[] { 4, 0, 8 }) await engine.HumanMove(-1, cell);
        Assert.Null(vm.ShareError); // a new game of your own clears it
        Assert.True(vm.CanShareGame);
        var link = vm.GameLink("https://example.test/");
        Assert.StartsWith("https://example.test/?game=", link);

        var back = SharedGame.TryRead(link[(link.IndexOf('=') + 1)..], out _)!;
        Assert.Equal(GameType.TicTacToe, back.Game);
        Assert.Equal([4, 0, 8], back.Moves);
        Assert.Equal([vm.PlayerXName, vm.PlayerOName], back.Names);
    }

    [Fact]
    public async Task APgnFile_OpensAsASharedChessGame_AndOtherTextSaysWhatItAccepts()
    {
        var browser = new FakeBrowser();
        var vm = Create(browser, Mock.Of<IStatsService>(), out var engine);
        await vm.InitializeAsync();

        await vm.OpenGameFileAsync("[White \"Ann\"]\n[Black \"Bo\"]\n\n1. f3 e5 2. g4 Qh4# 0-1\n");
        Assert.NotNull(vm.SharedView);
        Assert.Equal(GameType.Chess, engine.GameType);
        Assert.Equal(GameResult.OWins, engine.Result);
        Assert.Equal(("Ann", "Bo"), (vm.PlayerXName, vm.PlayerOName));
        Assert.DoesNotContain(browser.Calls, c => c.Identifier == "tttEffects.triggerConfetti"); // not your win
        Assert.Contains(browser.Calls, c => c.Identifier == "tttEffects.stopConfetti"); // nor anyone else's still falling

        await vm.CloseSharedGameAsync();
        await vm.OpenGameFileAsync("1. e4 e5 2. Ke3 *");
        Assert.Null(vm.SharedView);
        Assert.Contains("Ke3 isn't legal", vm.ShareError);

        await vm.OpenGameFileAsync("a shopping list");
        Assert.Contains("PGN", vm.ShareError);
    }

    [Fact]
    public async Task StartingANewGame_LeavesTheSharedGame()
    {
        var browser = new FakeBrowser();
        var vm = Create(browser, Mock.Of<IStatsService>(), out var engine);
        await vm.InitializeAsync();
        var shared = new SharedGame { Game = GameType.TicTacToe, Size = 3, WinLength = 3, Moves = [0, 3], Names = ["Ann", "Bo"] };
        await vm.OpenGameFileAsync(shared.ToFile());
        Assert.NotNull(vm.SharedView);

        await vm.StartNewGameAsync();
        Assert.Null(vm.SharedView);
        Assert.Empty(engine.MoveHistory);
        Assert.NotEqual("Ann", vm.PlayerXName);
        Assert.False(vm.InputLocked);
    }

    [Fact]
    public async Task AGameWithHiddenPieces_CantBeSharedOrSaved_UntilItsOver()
    {
        var browser = new FakeBrowser();
        var vm = Create(browser, Mock.Of<IStatsService>(), out var engine);
        await vm.InitializeAsync();
        await vm.HandleGameTypeChangedAsync(GameType.Battleship);
        var fleet = ((IGameActions)engine.Rules).GetActions(engine.Board, engine.CurrentPlayer)[0];
        await engine.HumanMove(fleet.From, fleet.To); // your fleet is placed: its squares are in the moves
        Assert.NotEmpty(engine.MoveHistory);
        Assert.False(vm.CanShareGame);
        await vm.SaveGameFileAsync();
        Assert.DoesNotContain(browser.Calls, c => c.Identifier == "bgShare.download");

        await vm.HandleGameTypeChangedAsync(GameType.Chess);
        await engine.HumanMove(52, 36);
        Assert.True(vm.CanShareGame); // nothing hidden in chess
    }
}
