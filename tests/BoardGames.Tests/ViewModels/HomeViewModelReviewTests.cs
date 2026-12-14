using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Review;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Services.Strategies;
using BoardGames.App.ViewModels;
using BoardGames.Tests.Infrastructure;

namespace BoardGames.Tests.ViewModels;

public class HomeViewModelReviewTests
{
    private static async Task<(HomeViewModel Vm, IGameEngine Engine)> TicTacToeAsync(params int[] cells)
    {
        var browser = new FakeBrowser();
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules()], Mock.Of<ILogger<GameEngine>>());
        var vm = new HomeViewModel(engine, ai, Mock.Of<IStatsService>(), browser.Storage, browser,
            Mock.Of<ILogger<HomeViewModel>>(), Mock.Of<ILogger<CvcScheduler>>(), Mock.Of<ILogger<CameraOverlayManager>>());
        await vm.InitializeAsync();
        await vm.HandleModeChangedAsync(GameMode.PvP);
        foreach (int cell in cells) await engine.HumanMove(-1, cell);
        return (vm, engine);
    }

    [Fact]
    public async Task Review_FlagsTheMoveThatLetTheOtherSideWin()
    {
        // X top-left, O centre, X top-middle, O top-right (threatening bottom-left), X bottom-right?? (doesn't
        // block, and X had no win of its own), O bottom-left wins along the diagonal.
        var (vm, engine) = await TicTacToeAsync(0, 4, 1, 2, 8, 6);
        Assert.Equal(GameResult.OWins, engine.Result);
        Assert.True(vm.CanReview);
        Assert.Null(vm.Review);

        await vm.StartReviewAsync();

        var review = Assert.Single(vm.Review!);
        Assert.Equal(4, review.MoveIndex);
        Assert.Equal(ReviewVerdict.Blunder, review.Verdict);
        Assert.Equal("??", vm.ReviewMarks![4].Symbol);
        Assert.Contains("1 blunder", vm.ReviewSummary);
        Assert.False(vm.ReviewRunning);
    }

    [Fact]
    public async Task Review_FlagsAMissedWin_BeforeTheBlunderItAlsoWas()
    {
        // X top-left, O centre, X bottom-right, O top-right, then X top-middle: bottom-left would have blocked
        // O and made two X threats at once (a fork), a forced win. That missed win is what the review reports.
        var (vm, _) = await TicTacToeAsync(0, 4, 8, 2, 1, 6);
        await vm.StartReviewAsync();

        var review = Assert.Single(vm.Review!);
        Assert.Equal(4, review.MoveIndex);
        Assert.Equal(ReviewVerdict.MissedWin, review.Verdict);
        Assert.Equal(2, review.WinIn);
        Assert.Equal("?!", vm.ReviewMarks![4].Symbol);
        Assert.Contains("forced a win in two moves", vm.ReviewMarks[4].Note);
    }

    [Fact]
    public async Task Review_IsForgottenOnceTheGameMovesOn()
    {
        var (vm, _) = await TicTacToeAsync(0, 4, 8, 2, 1, 6);
        await vm.StartReviewAsync();
        Assert.NotNull(vm.Review);

        await vm.StartNewGameAsync();

        Assert.Null(vm.Review);
        Assert.False(vm.CanReview); // nothing played yet
    }

    [Fact]
    public async Task NoReview_WhileTheGameIsStillGoing()
    {
        var (vm, _) = await TicTacToeAsync(0, 4);
        Assert.False(vm.CanReview);
        await vm.StartReviewAsync();
        Assert.Null(vm.Review);
    }
}

/// <summary>What a reload brings back: found while checking the daily puzzle in the browser (2026-12-14).</summary>
public class HomeViewModelRestoreTests
{
    private static HomeViewModel Create(FakeBrowser browser, IStatsService stats, out IGameEngine engine)
    {
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        IGameRules[] rules = [new TicTacToeRules(), new ChessRules()];
        engine = new GameEngine(ai, rules, Mock.Of<ILogger<GameEngine>>());
        return new HomeViewModel(engine, ai, stats, browser.Storage, browser,
            Mock.Of<ILogger<HomeViewModel>>(), Mock.Of<ILogger<CvcScheduler>>(), Mock.Of<ILogger<CameraOverlayManager>>());
    }

    [Fact]
    public async Task AFinishedGame_RestoredOnReload_IsNotCountedAgain()
    {
        var browser = new FakeBrowser();
        var firstStats = new Mock<IStatsService>();
        var first = Create(browser, firstStats.Object, out var engine);
        await first.InitializeAsync();
        await first.HandleModeChangedAsync(GameMode.PvP);
        foreach (int cell in new[] { 0, 3, 1, 4, 2 }) await engine.HumanMove(-1, cell); // X wins along the top
        firstStats.Verify(s => s.IncrementWinAsync(GameMode.PvP), Times.Once);

        var reloadStats = new Mock<IStatsService>();
        var reloaded = Create(browser, reloadStats.Object, out var reloadedEngine);
        await reloaded.InitializeAsync();

        Assert.Equal(GameResult.XWins, reloadedEngine.Result); // the finished game is back
        reloadStats.Verify(s => s.IncrementWinAsync(It.IsAny<GameMode>()), Times.Never);
    }

    [Fact]
    public async Task APuzzle_IsNotSavedAsTheGameToComeBackTo()
    {
        var browser = new FakeBrowser();
        var vm = Create(browser, Mock.Of<IStatsService>(), out var engine);
        await vm.InitializeAsync();
        await vm.HandleGameTypeChangedAsync(GameType.Chess);
        await engine.HumanMove(52, 36); // e4: a real game, with a move to come back to
        var saved = browser.Local["ttt_game_state"];

        await vm.StartPuzzlesAsync();
        var puzzle = vm.Puzzle!.Puzzle;
        await engine.HumanMove(puzzle.Key.From, puzzle.Key.To);

        Assert.Equal(saved, browser.Local["ttt_game_state"]);
    }
}
