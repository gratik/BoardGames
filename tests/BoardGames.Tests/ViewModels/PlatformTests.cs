using Microsoft.Extensions.Logging;
using BoardGames.App.Core.GamesNight;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Progress;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Services.Cards;
using BoardGames.App.Core.Services.Strategies;
using BoardGames.App.ViewModels;
using BoardGames.Tests.Infrastructure;

namespace BoardGames.Tests.ViewModels;

/// <summary>Local sessions, discovery and practice across the catalogue.</summary>
public class PlatformTests
{
    private readonly FakeBrowser _browser = new();

    private HomeViewModel Create(IStatsService? stats = null, IProgressService? progress = null)
    {
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        var rules = GameCatalog.All.Select(g => (IGameRules)Activator.CreateInstance(g.RulesType)!).ToArray();
        var engine = new GameEngine(ai, rules, Mock.Of<ILogger<GameEngine>>());
        return new HomeViewModel(engine, ai, stats ?? Mock.Of<IStatsService>(), _browser.Storage, _browser,
            Mock.Of<ILogger<HomeViewModel>>(), Mock.Of<ILogger<CvcScheduler>>(), Mock.Of<ILogger<CameraOverlayManager>>(), progress: progress);
    }

    [Fact]
    public async Task EncajeCreditsAnotherSurvivorAndSelectsTheRightLocalTable()
    {
        var stats = new Mock<IStatsService>();
        using var vm = Create(stats.Object);
        await vm.InitializeAsync();
        await vm.StartLocalSeriesAsync(["Ana", "Bo", "Carla"], [GameType.Mus, GameType.Mus, GameType.Mus]);
        Assert.Equal(12, vm.Variant);
        Assert.Equal(3, vm.Engine.Board.Players);
        var rules = new MusRules(new Random(813));
        var board = new Board(vm.Engine.CurrentConfiguration);
        List<int> moves = [];
        while (rules.CheckResult(board) == GameResult.InProgress)
        {
            Assert.True(moves.Count < 2000);
            var player = (Player)(CardTable.Load(board).Turn + 1);
            int move = rules.ChooseAiMove(board, player, Difficulty.Hard)!.Value;
            moves.Add(move);
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, player);
        }
        var loser = MusRules.EncajeLoser(board);
        var survivor = PlayerTurns.InPlay(3).Single(p => p != loser && p != rules.CheckResult(board).Winner());
        await vm.PickTableAsync(GameType.Mus, 3, 12, againstComputer: true);
        await vm.HandleHumanSideChangedAsync(survivor);
        await vm.Engine.RestoreGame(GameType.Mus, GameMode.PvC, Difficulty.Hard, vm.Engine.CurrentConfiguration, moves);
        Assert.Equal($"{vm.NameOf(loser)} loses", vm.ResultTitle);
        stats.Verify(x => x.IncrementWinAsync(GameMode.PvC), Times.Once);
    }

    [Fact]
    public async Task HomeworldsCreditsTheSecondGoodWinnerInStatsAndAchievements()
    {
        var stats = new Mock<IStatsService>();
        var progress = new Mock<IProgressService>();
        progress.Setup(x => x.GetAsync()).ReturnsAsync(PlayerProgress.Empty);
        progress.Setup(x => x.RecordGameAsync(GameType.Homeworlds, Outcome.Win, 13, It.IsAny<Difficulty>(), GameMode.PvC))
            .ReturnsAsync(Array.Empty<Achievement>());
        using var vm = Create(stats.Object, progress.Object);
        await vm.InitializeAsync();
        await vm.PickTableAsync(GameType.Homeworlds, 3, HomeworldsRules.Secret, againstComputer: true);
        await vm.HandleHumanSideChangedAsync(Player.P3);
        // Evil South sacrifices its only ship. North is the representative winner.
        await vm.Engine.RestoreGame(GameType.Homeworlds, GameMode.PvC, Difficulty.Medium, vm.Engine.CurrentConfiguration,
            [1000010000, 430, 422, 428, 429, 422, 428, 430, 422, 428, 2000050000, 10, 2000110000]);
        Assert.Equal(GameResult.OWins, vm.Engine.Result);
        Assert.Contains(vm.NameOf(Player.P3), vm.ResultTitle);
        stats.Verify(x => x.IncrementWinAsync(GameMode.PvC), Times.Once);
        progress.Verify(x => x.RecordGameAsync(GameType.Homeworlds, Outcome.Win, 13, It.IsAny<Difficulty>(), GameMode.PvC), Times.Once);
    }

    [Fact]
    public async Task HomeworldsKeepsTheDealInSavesAndSharesOnlyFinishedGames()
    {
        using var vm = Create();
        await vm.InitializeAsync();
        await vm.PickTableAsync(GameType.Homeworlds, 3, HomeworldsRules.Secret);
        var action = Assert.Single(vm.Actions);
        await vm.PerformActionAsync(action);
        var move = Assert.Single(vm.Engine.MoveHistory);
        Assert.False(vm.CanShareGame);
        Assert.False(vm.HintsOffered);
        using var resumed = Create();
        await resumed.InitializeAsync();
        Assert.Equal(move, Assert.Single(resumed.Engine.MoveHistory));
        foreach (int kind in new[] { 10, 2, 8, 9, 2, 8, 10, 2, 8 })
            await resumed.Engine.HumanMove(-1, HomeworldsRules.BankCell(kind));
        for (int i = 0; i < 6; i++) await resumed.Engine.HumanMove(HomeworldsRules.EndFrom, 0);
        Assert.Equal(GameResult.Draw, resumed.Engine.Result);
        Assert.True(resumed.CanShareGame);
        var shared = resumed.CurrentGameForSharing();
        using var replay = Create();
        await replay.InitializeAsync();
        await replay.OpenSharedGameAsync(BoardGames.App.Core.Sharing.SharedGame.TryRead(shared.ToLinkCode(), out _)!);
        Assert.Null(replay.ShareError);
        Assert.Equal(move, replay.Engine.MoveHistory[0]);
        Assert.Equal(GameResult.Draw, replay.Engine.Result);
    }

    [Fact]
    public void FiltersRespectRealSeatsAndVariantOptions()
    {
        for (int n = 2; n <= 6; n++) Assert.True(GameCatalog.All.Count(g => PlayOptions.NightGame(g, n)) >= 3);
        foreach (var g in GameCatalog.All)
        {
            Assert.Equal(g.Solo, PlayOptions.Fits(g, 1));
            foreach (int t in new[] { 5, 15, 30 })
            {
                var v = PlayOptions.VariantFor(g, t);
                if (v < 0) continue;
                Assert.InRange(v, 0, (g.Variants?.Count ?? 1) - 1);
                Assert.True(PlayOptions.Minutes(g.Type, v) <= t);
            }
        }
        Assert.Equal(1, PlayOptions.VariantFor(GameCatalog.Get(GameType.Shires), 30));
        Assert.False(PlayOptions.NightGame(GameCatalog.Get(GameType.Spades), 4));
    }

    [Fact]
    public async Task IndependentTabsDoNotOverwriteEachOthersTables()
    {
        using var a = Create();
        using var b = Create();
        await a.InitializeAsync();
        await b.InitializeAsync();
        await a.Engine.HumanMove(-1, 4);
        await b.PickTableAsync(GameType.ConnectFour, 2, 0);
        await b.Engine.HumanMove(-1, 42);
        await a.Engine.HumanMove(-1, 0);
        await b.OpenLobbyAsync();
        Assert.Equal(2, b.Tables.Count());
        await b.ResumeTableAsync(b.Tables.Single(t => t.Title == "Tic-Tac-Toe").Id);
        Assert.Equal(2, b.Engine.MoveHistory.Count);
    }

    [Fact]
    public async Task TimedGameDoesNotDisableSoloUndo()
    {
        using var vm = Create();
        await vm.InitializeAsync();
        await vm.HandleClockChangedAsync(TimeControl.Presets.First().Name);
        Assert.NotNull(vm.Engine.Clock);
        foreach (var game in GameCatalog.All.Where(g => g.Solo))
        {
            await vm.PickTableAsync(game.Type, 1, 0);
            Assert.Null(vm.Engine.Clock);
            Assert.NotNull(vm.Clock);
        }
        await vm.HandleGameTypeChangedAsync(GameType.Golf);
        await vm.PlayDealAsync(10);
        Assert.Null(vm.Engine.Clock);
        Assert.True(vm.Engine.CanUndo);
        using var restored = Create();
        await restored.InitializeAsync();
        Assert.Null(restored.Engine.Clock);
        await restored.PickTableAsync(GameType.Chess, 2, 0);
        Assert.Equal(TimeControl.Presets.First().Name, restored.Engine.Clock?.Control.Name);
    }

    [Fact]
    public async Task ReturnFromTvPracticeRestoresTheOriginalPosition()
    {
        using var vm = Create();
        await vm.InitializeAsync();
        await vm.Engine.HumanMove(-1, 4);
        vm.TvMoveDelayMs = 30000;
        vm.SeedTv(Enumerable.Range(0, 5000).First(seed =>
        {
            var games = GameCatalog.All.Select(g => g.Type).ToArray();
            new Random(seed).Shuffle(games);
            return games[0] == GameType.Chess;
        }));
        await vm.StartTvAsync();
        vm.ToggleCvcPause();
        Assert.True(vm.CanJumpIn);
        await vm.PlayPositionAsync(Player.X);
        Assert.True(vm.Practice);
        Assert.False(vm.IsWatchingTv);
        await vm.Engine.HumanMove(52, 36);
        await vm.LeavePracticeAsync();
        Assert.True(vm.IsWatchingTv);
        await vm.StopTvAsync();
        Assert.Equal(GameType.TicTacToe, vm.SelectedGame);
        Assert.Equal(Player.X, vm.Engine.Board[4]);
    }

    [Fact]
    public async Task SideSwapKeepsTheScoreAttachedToThePlayer()
    {
        using var vm = Create();
        await vm.InitializeAsync();
        foreach (int i in new[] { 0, 3, 1, 4, 2 }) await vm.Engine.HumanMove(-1, i);
        string winner = vm.PlayerXName;
        await vm.SwapSidesAsync();
        Assert.Equal(winner, vm.PlayerOName);
        Assert.True(vm.LocalSeries!.Last);
        foreach (int i in new[] { 0, 3, 1, 4, 2 }) await vm.Engine.HumanMove(-1, i);
        Assert.Equal(new decimal[] { 1, 1 }, vm.LocalSeries.Standings(vm.Engine.Result));
        Assert.Empty(vm.Tables);
    }

    [Fact]
    public async Task ShelfKeepsTwoPositionsAndDiscardIsExplicit()
    {
        using var vm = Create();
        await vm.InitializeAsync();
        await vm.Engine.HumanMove(-1, 4);
        var first = Assert.Single(vm.Tables);
        await vm.PickTableAsync(GameType.ConnectFour, 2, 0);
        await vm.Engine.HumanMove(-1, 42);
        using var restored = Create();
        await restored.InitializeAsync();
        Assert.Equal(2, restored.Tables.Count());
        await restored.ResumeTableAsync(first.Id);
        Assert.Equal(Player.X, restored.Engine.Board[4]);
        Assert.Equal(Player.O, restored.Engine.CurrentPlayer);
        await restored.DiscardTableAsync(first.Id);
        Assert.Equal("Connect Four", Assert.Single(restored.Tables).Title);
    }

    [Fact]
    public async Task NightSurvivesReloadScoresOnlyOnceAndRotates()
    {
        using var vm = Create();
        await vm.InitializeAsync();
        await vm.StartLocalSeriesAsync(["Ada", "Ben"], [GameType.TicTacToe, GameType.ConnectFour, GameType.Chess]);
        foreach (int i in new[] { 0, 3, 1, 4, 2 }) await vm.Engine.HumanMove(-1, i);
        using var next = Create();
        await next.InitializeAsync();
        Assert.Equal(1m, next.LocalSeries!.Standings(next.Engine.Result)[0]);
        await next.NextRoundAsync();
        Assert.Equal("Ben", next.PlayerXName);
        Assert.Equal(GameType.ConnectFour, next.SelectedGame);
        Assert.Equal(1m, next.LocalSeries!.Scores[0]);
        Assert.Single(next.Tables);
        Assert.Equal(1m, next.LocalSeries.Standings(GameResult.XWins)[1]);
        Assert.Equal(1.5m, next.LocalSeries.Standings(GameResult.Draw)[0]);
    }

    [Fact]
    public async Task FourPlayerNightCanResumeBetweenRounds()
    {
        using var vm = Create();
        await vm.InitializeAsync();
        await vm.StartLocalSeriesAsync(["Ada", "Ben", "Carol", "Dan"], [GameType.Ludo, GameType.Yacht, GameType.Concentration]);
        var ai = new AiPlayer([new RandomStrategy(new Random(7)), new WeightedStrategy(), new MinimaxStrategy()]);
        for (int round = 0; round < 2; round++)
        {
            if (round > 0) await vm.NextRoundAsync();
            var engine = vm.Engine;
            while (engine.Result == GameResult.InProgress && engine.MoveHistory.Count < 3000)
            {
                int m = ai.ChooseMove(engine.Board, engine.CurrentPlayer, Difficulty.Easy, engine.Rules);
                int count = engine.MoveHistory.Count;
                await engine.HumanMove(m / 10000 - 1, m % 10000);
                Assert.Equal(count + 1, engine.MoveHistory.Count);
            }
            Assert.NotEqual(GameResult.InProgress, engine.Result);
        }
        using var restored = Create();
        await restored.InitializeAsync();
        await restored.NextRoundAsync();
        Assert.Equal(GameType.Concentration, restored.SelectedGame);
        Assert.Equal("Carol", restored.PlayerXName);
        Assert.Equal(2m, restored.LocalSeries!.Scores.Sum());
        Assert.Single(restored.Tables);
    }

    [Fact]
    public async Task LessonAndPracticeKeepThePreviousGameAndUseCorrectVariant()
    {
        using var vm = Create();
        await vm.InitializeAsync();
        await vm.Engine.HumanMove(-1, 4);
        await vm.PickTableAsync(GameType.Draughts, 2, 1, true);
        Assert.Equal(0, vm.Engine.Board.Variant);
        await vm.PracticeLessonAsync();
        Assert.Equal(1, vm.Engine.Board.Variant);
        Assert.True(vm.Practice);
        await vm.LeavePracticeAsync();
        Assert.Equal(GameType.TicTacToe, vm.SelectedGame);
        Assert.Equal(Player.X, vm.Engine.Board[4]);
    }

    [Theory]
    [InlineData(GameType.Hearts, 4)]
    [InlineData(GameType.Battleship, 2)]
    public async Task HiddenHandsStayCoveredOnReload(GameType game, int players)
    {
        using var vm = Create();
        await vm.InitializeAsync();
        await vm.PickTableAsync(game, players, 0);
        await vm.PerformActionAsync(vm.Actions.First());
        if (game == GameType.Battleship) Assert.True(vm.HandOff);
        using var restored = Create();
        await restored.InitializeAsync();
        Assert.True(restored.HandOff);
        Assert.Empty(restored.Actions);
        Assert.Null(restored.PhaseHint);
        restored.RevealTurn();
        Assert.False(restored.InputLocked);
    }

    [Fact]
    public async Task HandOffBlocksLocalPrivateTurnsUntilReady()
    {
        using var vm = Create();
        await vm.InitializeAsync();
        await vm.PickTableAsync(GameType.Goofspiel, 2, 0);
        await vm.PerformActionAsync(vm.Actions.First());
        Assert.False(vm.HandOff);
        await vm.HandleHumanMoveAsync(GoofspielRules.HandCell(Player.X, 1));
        Assert.True(vm.HandOff);
        int count = vm.Engine.MoveHistory.Count;
        await vm.HandleHumanMoveAsync(GoofspielRules.HandCell(Player.O, 1));
        Assert.Equal(count, vm.Engine.MoveHistory.Count);
        vm.RevealTurn();
        await vm.HandleHumanMoveAsync(GoofspielRules.HandCell(Player.O, 1));
        Assert.Equal(count + 1, vm.Engine.MoveHistory.Count);
        Assert.True(vm.HandOff);
    }

    [Theory]
    [InlineData(GameType.Nonogram, 1)]
    [InlineData(GameType.FreeCell, 0)]
    public async Task ChallengeRestoresOnlyTheDealAndLeavesTheOriginalGameAlone(GameType game, int variant)
    {
        using var vm = Create();
        await vm.InitializeAsync();
        await vm.Engine.HumanMove(-1, 4);
        var c = new HomeViewModel.DealChallenge(game, variant, 121, 49, true, true);
        Assert.Equal(c, HomeViewModel.DealChallenge.Parse(c.Code));
        Assert.Null(HomeViewModel.DealChallenge.Parse("9-" + c.Code));
        await vm.AcceptChallengeAsync(c.Code);
        Assert.True(vm.Practice);
        Assert.Equal(variant, vm.Engine.Board.Variant);
        Assert.Equal(121, vm.DealId);
        Assert.Single(vm.Engine.MoveHistory);
        await vm.LeavePracticeAsync();
        Assert.Equal(GameType.TicTacToe, vm.SelectedGame);
        Assert.Equal(Player.X, vm.Engine.Board[4]);
    }

    [Fact]
    public async Task ReplayPracticeAcceptsAWinningMoveAndLeavesHistoryUntouched()
    {
        using var vm = Create();
        await vm.InitializeAsync();
        foreach (int i in new[] { 0, 3, 1, 4, 2 }) await vm.Engine.HumanMove(-1, i);
        vm.ReplayGoTo(4);
        Assert.True(vm.CanBranch);
        await vm.PlayPositionAsync(Player.X);
        Assert.Null(vm.BranchFeedback);
        await vm.Engine.HumanMove(-1, 2);
        Assert.Contains("win", vm.BranchFeedback);
        await vm.LeavePracticeAsync();
        Assert.Equal(5, vm.Engine.MoveHistory.Count);
        Assert.Equal(GameResult.XWins, vm.Engine.Result);
    }

    [Fact]
    public void PassingTheDeviceIsOnlyForGamesWithSomethingPrivate()
    {
        foreach (var g in new[] { GameType.KnowYourOnions, GameType.Tilewright, GameType.Smallholding, GameType.LastMarble, GameType.TrenteEtQuarante })
            Assert.False(PieceVisibility.HasPrivateInformation(g), g.ToString());
        foreach (var g in new[] { GameType.Battleship, GameType.Hearts, GameType.Lapidary, GameType.Continents, GameType.FaceFacts })
            Assert.True(PieceVisibility.HasPrivateInformation(g), g.ToString());

        // A new table game that hides something, but nothing private, belongs in the list of games left out.
        foreach (var g in GameCatalog.All.Where(g => g.RulesType.IsSubclassOf(typeof(TableGame)) && PieceVisibility.HidesInformation(g.Type)))
        {
            bool hidesFromOthers = g.RulesType.GetMethod(nameof(TableGame.IsPrivate))!.DeclaringType != typeof(TableGame)
                || g.Type == GameType.OrchardEcho; // its guides' key is hidden by SeenBy, not cell by cell
            Assert.True(hidesFromOthers == PieceVisibility.HasPrivateInformation(g.Type), g.Type.ToString());
        }
    }

    [Fact]
    public async Task ResumingAnotherTableEndsTheGamesNight_ButItsOwnGameKeepsIt()
    {
        using var vm = Create();
        await vm.InitializeAsync();
        await vm.PickTableAsync(GameType.TicTacToe, 2, 0);
        foreach (int i in new[] { 0, 3, 1, 4 }) await vm.Engine.HumanMove(-1, i);
        var old = Assert.Single(vm.Tables).Id;

        // A night that opens with Tic-Tac-Toe, so that its game can be played here.
        vm.SeedNight(Enumerable.Range(0, 10_000).First(s => NightCatalog.Pick(2, 3, new Random(s))[0] == GameType.TicTacToe));
        await vm.StartNightAsync(["Ann", "Bo"], 3);
        await vm.Engine.HumanMove(-1, 4);
        var own = vm.Tables.Single(t => t.Id != old).Id;
        await vm.OpenLobbyAsync();
        await vm.ResumeTableAsync(own);
        Assert.True(vm.NightPlaying);
        Assert.Equal("Ann", vm.PlayerXName);

        await vm.OpenLobbyAsync();
        await vm.ResumeTableAsync(old);
        Assert.Null(vm.Night);
        await vm.Engine.HumanMove(-1, 2);
        Assert.Equal(GameResult.XWins, vm.Engine.Result);
        Assert.Null(vm.Night);
    }
}
