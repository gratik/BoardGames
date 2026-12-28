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
    private static Task<(HomeViewModel Vm, IGameEngine Engine)> TicTacToeAsync(params int[] cells) =>
        TicTacToeAsync(Mock.Of<IStatsService>(), cells);

    private static async Task<(HomeViewModel Vm, IGameEngine Engine)> TicTacToeAsync(IStatsService stats, params int[] cells)
    {
        var browser = new FakeBrowser();
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules()], Mock.Of<ILogger<GameEngine>>());
        var vm = new HomeViewModel(engine, ai, stats, browser.Storage, browser,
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

        // O's corner is the classic mistake against two opposite corners: an edge would have held.
        var letSlip = vm.Review!.Single(r => r.MoveIndex == 3);
        Assert.Equal(ReviewVerdict.LetWinSlip, letSlip.Verdict);
        Assert.Contains("force a win", vm.ReviewMarks![3].Note);

        var review = Assert.Single(vm.Review!, r => r.Decisive);
        Assert.Equal(4, review.MoveIndex);
        Assert.Equal(ReviewVerdict.MissedWin, review.Verdict);
        Assert.Equal(2, review.WinIn);
        Assert.Equal("?!", vm.ReviewMarks![4].Symbol);
        Assert.Contains("forced a win in two moves", vm.ReviewMarks[4].Note);
    }

    [Fact]
    public async Task Review_NamesADroppedPiece_AndStartsAtTheMoveThatDecidedIt()
    {
        static int Sq(string s) => (8 - (s[1] - '0')) * 8 + (s[0] - 'a');
        var browser = new FakeBrowser();
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new ChessRules()], Mock.Of<ILogger<GameEngine>>());
        var vm = new HomeViewModel(engine, ai, Mock.Of<IStatsService>(), browser.Storage, browser,
            Mock.Of<ILogger<HomeViewModel>>(), Mock.Of<ILogger<CvcScheduler>>(), Mock.Of<ILogger<CameraOverlayManager>>());
        await vm.InitializeAsync();
        await vm.HandleGameTypeChangedAsync(GameType.Chess);
        await vm.HandleModeChangedAsync(GameMode.PvP);
        // Black leaves a bishop where it can be taken, then lets White mate on f7.
        foreach (var move in "e2e4 e7e5 f1c4 f8a3 d1h5 g8f6 h5f7".Split(' ')) await engine.HumanMove(Sq(move[..2]), Sq(move[2..]));
        Assert.Equal(GameResult.XWins, engine.Result);

        await vm.StartReviewAsync();

        Assert.Equal("?", vm.ReviewMarks![3].Symbol);
        Assert.Equal("mistake", vm.ReviewMarks[3].Kind);
        Assert.Contains("lost a knight or bishop after", vm.ReviewMarks[3].Note);
        Assert.Equal("??", vm.ReviewMarks[5].Symbol);
        Assert.Equal(5, vm.FirstReviewedMove);
        Assert.Contains("1 blunder", vm.ReviewSummary);
        Assert.Contains("1 mistake", vm.ReviewSummary);
        Assert.Null(vm.ReviewingMove);

        await vm.TryAgainFromAsync(3);
        Assert.Contains("lost a knight or bishop", vm.RetryNote);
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
    public async Task TryAgain_GoesBackToBeforeTheBlunder_WithoutGivingAwayTheAnswer()
    {
        var (vm, engine) = await TicTacToeAsync(0, 4, 1, 2, 8, 6);
        await vm.StartReviewAsync();
        Assert.True(vm.CanTryAgainFrom(4));
        Assert.False(vm.CanTryAgainFrom(3)); // not a flagged move

        await vm.TryAgainFromAsync(4);

        Assert.Equal(4, engine.MoveHistory.Count);
        Assert.Equal(GameResult.InProgress, engine.Result);
        Assert.Equal(Player.X, engine.CurrentPlayer);
        Assert.Contains("Find a move that stops it", vm.RetryNote);
        Assert.Null(vm.Review); // the review was of the game as it ended
        Assert.False(vm.CanTryAgainFrom(4));
    }

    [Fact]
    public async Task TryAgain_TheReplayedEndingDoesNotCount()
    {
        var stats = new Mock<IStatsService>();
        var (vm, engine) = await TicTacToeAsync(stats.Object, 0, 4, 1, 2, 8, 6);
        stats.Verify(s => s.IncrementLossAsync(GameMode.PvP), Times.Once); // O won: a loss from X's side
        await vm.StartReviewAsync();
        await vm.TryAgainFromAsync(4);

        // Block this time, and play it out to a draw.
        foreach (int cell in new[] { 6, 3, 5, 7, 8 }) await engine.HumanMove(-1, cell);

        Assert.Equal(GameResult.Draw, engine.Result);
        stats.Verify(s => s.IncrementDrawAsync(It.IsAny<GameMode>()), Times.Never);
        stats.Verify(s => s.IncrementLossAsync(GameMode.PvP), Times.Once);
    }

    [Fact]
    public async Task TryAgain_NoteGoesWithANewGame()
    {
        var (vm, _) = await TicTacToeAsync(0, 4, 1, 2, 8, 6);
        await vm.StartReviewAsync();
        await vm.TryAgainFromAsync(4);
        Assert.NotNull(vm.RetryNote);

        await vm.StartNewGameAsync();

        Assert.Null(vm.RetryNote);
    }

    [Fact]
    public async Task ChineseCheckers_BetweenThree_IsReviewed()
    {
        var browser = new FakeBrowser();
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        var checkers = new ChineseCheckersRules(new Random(1));
        var engine = new GameEngine(ai, [new TicTacToeRules(), checkers], Mock.Of<ILogger<GameEngine>>());
        var vm = new HomeViewModel(engine, ai, Mock.Of<IStatsService>(), browser.Storage, browser,
            Mock.Of<ILogger<HomeViewModel>>(), Mock.Of<ILogger<CvcScheduler>>(), Mock.Of<ILogger<CameraOverlayManager>>());
        await vm.InitializeAsync();
        await vm.HandleModeChangedAsync(GameMode.PvP);
        await vm.HandleGameTypeChangedAsync(GameType.ChineseCheckers);
        await vm.HandlePlayerCountChangedAsync(3);
        for (int k = 0; k < 400 && engine.Result == GameResult.InProgress; k++)
        {
            var mover = engine.CurrentPlayer;
            int move = checkers.ChooseAiMove(engine.Board, mover, Difficulty.Easy)!.Value;
            await engine.HumanMove(move / 10000 - 1, move % 10000);
        }
        Assert.NotEqual(GameResult.InProgress, engine.Result);
        Assert.True(vm.CanReview);
        await vm.StartReviewAsync();
        Assert.NotNull(vm.Review);
        Assert.NotNull(vm.ReviewSummary);
        // A game against easy computers has a mistake or two: going back to one keeps the table of three.
        var slip = vm.Review![0];
        await vm.TryAgainFromAsync(slip.MoveIndex);
        Assert.Equal((3, slip.MoveIndex, slip.Mover), (vm.PlayerCount, engine.MoveHistory.Count, engine.CurrentPlayer));
    }

    /// <summary>Highstead is reviewed for two only, and claims no more than it looked for.</summary>
    [Theory, InlineData(2, true), InlineData(3, false)]
    public async Task Highstead_IsReviewedForTwoPlayers(int players, bool offered)
    {
        var browser = new FakeBrowser();
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        var rules = new HighsteadRules(new Random(1));
        var engine = new GameEngine(ai, [new TicTacToeRules(), rules], Mock.Of<ILogger<GameEngine>>());
        var vm = new HomeViewModel(engine, ai, Mock.Of<IStatsService>(), browser.Storage, browser,
            Mock.Of<ILogger<HomeViewModel>>(), Mock.Of<ILogger<CvcScheduler>>(), Mock.Of<ILogger<CameraOverlayManager>>());
        await vm.InitializeAsync();
        await vm.HandleModeChangedAsync(GameMode.PvP);
        await vm.HandleGameTypeChangedAsync(GameType.Highstead);
        await vm.HandlePlayerCountChangedAsync(players);
        for (int k = 0; k < 400 && engine.Result == GameResult.InProgress; k++)
        {
            int move = rules.ChooseAiMove(engine.Board, engine.Board[HighsteadRules.TurnCell], Difficulty.Easy)!.Value;
            await engine.HumanMove(move / 10000 - 1, move % 10000);
        }
        Assert.NotEqual(GameResult.InProgress, engine.Result);
        Assert.Equal(offered, vm.CanReview);
        await vm.StartReviewAsync();
        Assert.Equal(offered, vm.Review is not null);
        if (vm.Review is { Count: 0 }) Assert.Equal("No missed wins or blunders found.", vm.ReviewSummary);
    }

    /// <summary>
    /// Watching computers, the next game starts by itself. It used to sweep a review away, and show it later
    /// on another game that came to have as many moves (seen in the browser, 2026-12-28).
    /// </summary>
    [Fact]
    public async Task WatchingComputers_AReviewHoldsTheNextGame_WhichStartsWithoutIt()
    {
        Timing.LeaveTheTestQueue();
        var (vm, engine) = await TicTacToeAsync();
        await vm.HandleModeChangedAsync(GameMode.CvC);
        async Task Until(Func<bool> done) { for (int k = 0; k < 1500 && !done(); k++) await Task.Delay(20); Assert.True(done()); }
        await Until(() => vm.CanReview);

        await vm.StartReviewAsync();

        Assert.True(vm.CvcPaused);
        var history = engine.MoveHistory.ToArray();
        await Task.Delay(1500);
        Assert.Equal(history, engine.MoveHistory);
        Assert.NotNull(vm.Review);

        vm.ToggleCvcPause();
        await Until(() => engine.Result == GameResult.InProgress);
        await Until(() => engine.Result != GameResult.InProgress);
        Assert.Null(vm.Review);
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
    public async Task TryingAgain_StillDoesNotCount_AfterAReload()
    {
        var browser = new FakeBrowser();
        var first = Create(browser, Mock.Of<IStatsService>(), out var engine);
        await first.InitializeAsync();
        await first.HandleModeChangedAsync(GameMode.PvP);
        foreach (int cell in new[] { 0, 4, 1, 2, 8, 6 }) await engine.HumanMove(-1, cell); // O wins after X's blunder
        await first.StartReviewAsync();
        await first.TryAgainFromAsync(4);

        var reloadStats = new Mock<IStatsService>();
        var reloaded = Create(browser, reloadStats.Object, out var reloadedEngine);
        await reloaded.InitializeAsync();
        Assert.Equal(4, reloadedEngine.MoveHistory.Count);
        Assert.Contains("Find a move that stops it", reloaded.RetryNote);

        foreach (int cell in new[] { 6, 3, 5, 7, 8 }) await reloadedEngine.HumanMove(-1, cell);

        Assert.Equal(GameResult.Draw, reloadedEngine.Result);
        reloadStats.Verify(s => s.IncrementDrawAsync(It.IsAny<GameMode>()), Times.Never);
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
