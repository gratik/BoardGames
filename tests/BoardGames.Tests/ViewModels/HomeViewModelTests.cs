using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Moq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Services.Strategies;
using BoardGames.App.ViewModels;
using BoardGames.Tests.Infrastructure;
using Xunit;

namespace BoardGames.Tests.ViewModels;

public class HomeViewModelTests
{
    private readonly Mock<IStatsService> _statsServiceMock = new();
    private readonly Mock<IJSRuntime> _jsMock = new();
    private readonly FakeBrowser _browser = new(); // storage
    private readonly Mock<ILogger<HomeViewModel>> _loggerMock = new();
    private readonly Mock<ILogger<CvcScheduler>> _cvcLoggerMock = new();
    private readonly Mock<ILogger<CameraOverlayManager>> _cameraLoggerMock = new();

    private GameEngine CreateEngine()
    {
        var strategies = new IAiStrategy[]
        {
            new RandomStrategy(new Random(42)),
            new WeightedStrategy(),
            new MinimaxStrategy()
        };
        var rulesets = new IGameRules[]
        {
            new TicTacToeRules(),
            new BoardGames.App.Core.Services.Cards.MusRules(new Random(1)),
            new BoardGames.App.Core.Services.Cards.TrucoRules(new Random(1)),
            new FirebreakRules(new Random(1)),
            new DraughtsRules(),
            new TakeTheBrainRules(),
            new ConnectFourRules(),
            new OthelloRules(),
            new ChessRules(),
            new GomokuRules(),
            new BreakthroughRules(),
            new BattleshipRules(),
            new CodeBreakerRules(),
            new FreeCellRules(new Random(1)),
            new BackgammonRules(new Random(1))
        };
        var ai = new AiPlayer(strategies);
        var logger = Mock.Of<ILogger<GameEngine>>();
        return new GameEngine(ai, rulesets, logger);
    }

    private HomeViewModel CreateViewModel(IGameEngine engine)
    {
        var aiPlayer = new AiPlayer(new IAiStrategy[]
        {
            new RandomStrategy(new Random(42)),
            new WeightedStrategy(),
            new MinimaxStrategy()
        });

        _statsServiceMock.Setup(s => s.IncrementWinAsync(It.IsAny<GameMode>())).Returns(Task.CompletedTask);
        _statsServiceMock.Setup(s => s.IncrementLossAsync(It.IsAny<GameMode>())).Returns(Task.CompletedTask);
        _statsServiceMock.Setup(s => s.IncrementDrawAsync(It.IsAny<GameMode>())).Returns(Task.CompletedTask);

        return new HomeViewModel(
            engine,
            aiPlayer,
            _statsServiceMock.Object,
            _browser.Storage,
            _jsMock.Object,
            _loggerMock.Object,
            _cvcLoggerMock.Object,
            _cameraLoggerMock.Object);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FirebreakCountsSharedResultsAndRestoresTheDeal(bool win)
    {
        var engine = CreateEngine();
        var vm = CreateViewModel(engine);
        await vm.InitializeAsync();
        await vm.HandleGameTypeChangedAsync(GameType.Firebreak);
        await engine.HumanMove(100007, 323);
        Assert.False(vm.HandOff);
        Assert.Contains(engine.MoveHistory[0].ToString(), _browser.Local["ttt_game_state"]);
        var restored = CreateEngine();
        await CreateViewModel(restored).InitializeAsync();
        Assert.Equal(engine.MoveHistory, restored.MoveHistory);
        if (win)
        {
            for (int i = 108; i < 161; i++) engine.Board.UndoMove(i);
            engine.Board.SetCount(163, 3);
            engine.Board.SetCount(173, 14);
            foreach (int i in new[] { 0, 1, 2, 3, 8 }) engine.Board.MakeMove(108 + i, Player.X, PieceType.None);
            await engine.HumanMove(531, 0);
        }
        else
        {
            engine.Board.SetCount(174, 0);
            await engine.HumanMove(405, 0);
            await engine.HumanMove(406, 0);
        }
        Assert.Equal(win ? GameResult.SharedWin : GameResult.SharedLoss, engine.Result);
        Assert.False(vm.CanSwap);
        _statsServiceMock.Verify(s => s.IncrementWinAsync(GameMode.PvP), win ? Times.Once() : Times.Never());
        _statsServiceMock.Verify(s => s.IncrementLossAsync(GameMode.PvP), win ? Times.Never() : Times.Once());
        _statsServiceMock.Verify(s => s.IncrementDrawAsync(It.IsAny<GameMode>()), Times.Never);
    }

    [Fact]
    public async Task MusPassesTheScreenAndKeepsTheSeedOutOfSharing()
    {
        var engine = CreateEngine();
        var vm = CreateViewModel(engine);
        await vm.InitializeAsync();
        await vm.HandleGameTypeChangedAsync(GameType.Mus);
        await vm.HandleModeChangedAsync(GameMode.PvP);
        await engine.HumanMove(1007, 12);
        Assert.True(vm.HandOff);
        Assert.False(vm.CanShareGame);
        Assert.Empty(vm.Actions);
        Assert.Contains(engine.MoveHistory[0].ToString(), _browser.Local["ttt_game_state"]);
        var restored = CreateEngine();
        var resumed = CreateViewModel(restored);
        await resumed.InitializeAsync();
        Assert.Equal(engine.MoveHistory, restored.MoveHistory);
        Assert.True(resumed.HandOff);
        resumed.RevealTurn();
        Assert.Equal(2, resumed.Actions.Count);
        Assert.False(resumed.CanShareGame);
        Assert.DoesNotContain("1007", resumed.Commentary ?? "");
        resumed.HandleHintRequested();
        Assert.Null(resumed.HintMove);
    }

    [Fact]
    public async Task TrucoPassesTheScreenAndKeepsTheSeedOutOfSharing()
    {
        var engine = CreateEngine();
        var vm = CreateViewModel(engine);
        await vm.InitializeAsync();
        await vm.HandleGameTypeChangedAsync(GameType.Truco);
        await vm.HandleModeChangedAsync(GameMode.PvP);
        await engine.HumanMove(1007, 12);
        Assert.True(vm.HandOff);
        Assert.False(vm.CanShareGame);
        Assert.Empty(vm.Actions);
        Assert.Contains(engine.MoveHistory[0].ToString(), _browser.Local["ttt_game_state"]);
        var restored = CreateEngine();
        var resumed = CreateViewModel(restored);
        await resumed.InitializeAsync();
        Assert.Equal(engine.MoveHistory, restored.MoveHistory);
        Assert.True(resumed.HandOff);
        resumed.RevealTurn();
        Assert.Equal(4, resumed.Actions.Count);
        Assert.False(resumed.CanShareGame);
        Assert.DoesNotContain("1007", resumed.Commentary ?? "");
        resumed.HandleHintRequested();
        Assert.Null(resumed.HintMove);
        await resumed.HandleHumanMoveAsync(BoardGames.App.Core.Services.Cards.CardTable.HandCell(1,0));
        Assert.Equal(2, restored.MoveHistory.Count);
    }

    [Fact]
    public async Task AiVisuals_ShowAndClearAtOnce_WithoutWaitingForAMove()
    {
        // Found 2026-12-17: turning AI visuals on showed nothing until the next move.
        var vm = CreateViewModel(CreateEngine());
        await vm.InitializeAsync();

        vm.SetShowAiVisualization(true);
        Assert.NotNull(vm.AiMoveEvaluations);
        Assert.NotEmpty(vm.AiMoveEvaluations!);

        vm.SetShowAiVisualization(false);
        Assert.Null(vm.AiMoveEvaluations);
    }

    [Fact]
    public async Task PlayTourStop_PlaysThatGameAgainstTheComputer()
    {
        var vm = CreateViewModel(CreateEngine());
        await vm.InitializeAsync();
        await vm.OpenLobbyAsync();
        Assert.Equal(GameMode.PvP, vm.Mode);

        await vm.PlayTourStopAsync(GameType.Chess);

        Assert.Equal(GameMode.PvC, vm.Mode);
        Assert.Equal(GameType.Chess, vm.SelectedGame);
        Assert.False(vm.ShowLobby);
    }

    [Fact]
    public async Task CvC_ContinuesPlayingMultipleMoves()
    {
        Timing.LeaveTheTestQueue();
        var engine = CreateEngine();
        var vm = CreateViewModel(engine);
        var stateChanges = 0;
        engine.GameStateChanged += async () =>
        {
            stateChanges++;
            await Task.CompletedTask;
        };

        await vm.HandleModeChangedAsync(GameMode.CvC);
        Assert.True(stateChanges >= 1, $"Game should have started. State changes: {stateChanges}");

        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (engine.MoveHistory.Count < 2 && DateTime.UtcNow < deadline)
            await Task.Delay(50);

        Assert.True(stateChanges >= 2, $"Expected multiple state changes, got {stateChanges}.");
        Assert.True(engine.MoveHistory.Count >= 2, $"Expected at least 2 moves, but got {engine.MoveHistory.Count}.");
    }

    [Fact]
    public async Task CvC_CanBePaused_AndResumed()
    {
        Timing.LeaveTheTestQueue();
        var engine = CreateEngine();
        var vm = CreateViewModel(engine);
        await vm.HandleModeChangedAsync(GameMode.CvC);
        Assert.True(vm.CanPauseCvc);

        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (engine.MoveHistory.Count < 1 && DateTime.UtcNow < deadline) await Task.Delay(20);
        vm.ToggleCvcPause();
        Assert.True(vm.CvcPaused);
        await Task.Delay(300); // a move already being played may finish
        var frozen = engine.MoveHistory.Count;
        await Task.Delay(1500); // well past the move delay: nothing more is played
        Assert.Equal(frozen, engine.MoveHistory.Count);

        vm.ToggleCvcPause();
        Assert.False(vm.CvcPaused);
        deadline = DateTime.UtcNow.AddSeconds(30);
        while (engine.MoveHistory.Count <= frozen && engine.Result == GameResult.InProgress && DateTime.UtcNow < deadline) await Task.Delay(20);
        Assert.True(engine.MoveHistory.Count > frozen || engine.Result != GameResult.InProgress, "Play should carry on after resuming.");
    }

    [Fact]
    public async Task CvC_ANewGame_PlaysEvenIfTheLastOneWasPaused_AndOtherModesCantPause()
    {
        var engine = CreateEngine();
        var vm = CreateViewModel(engine);
        await vm.HandleModeChangedAsync(GameMode.CvC);
        vm.ToggleCvcPause();
        await vm.StartNewGameAsync();
        Assert.False(vm.CvcPaused);

        await vm.HandleModeChangedAsync(GameMode.PvP);
        Assert.False(vm.CanPauseCvc);
        vm.ToggleCvcPause();
        Assert.False(vm.CvcPaused);
    }

    [Fact]
    public async Task CvC_TheNextGame_ClearsTheResultNote_AndStopsTheConfetti()
    {
        Timing.LeaveTheTestQueue();
        var engine = CreateEngine();
        var vm = CreateViewModel(engine);
        await vm.HandleModeChangedAsync(GameMode.CvC);

        // Play until a game ends and its note shows, then until the next game is under way.
        bool sawResult = false;
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < deadline)
        {
            if (vm.CameraCueMessage?.EndsWith("Next game shortly") == true) sawResult = true;
            else if (sawResult && engine.Result == GameResult.InProgress) break;
            await Task.Delay(10);
        }

        Assert.True(sawResult, "A finished game should say so, and that the next game is coming.");
        Assert.Equal(GameResult.InProgress, engine.Result);
        Assert.DoesNotContain("Next game", vm.CameraCueMessage ?? "");
        Assert.DoesNotContain("Camera hold", vm.CameraCueMessage ?? "");
        Assert.Contains(_jsMock.Invocations, i => i.Arguments.FirstOrDefault() as string == "tttEffects.stopConfetti");
    }

    [Fact]
    public async Task InitializeAsync_StartsGameWithCurrentSettings()
    {
        // Arrange
        var engine = CreateEngine();
        var vm = CreateViewModel(engine);
        
        // Act
        await vm.InitializeAsync();

        // Assert
        Assert.Equal(GameMode.PvP, vm.Mode);
        Assert.True(engine.MoveHistory.Count == 0 || engine.Board.GetAvailableMoves().Count < engine.Board.CellCount);
    }

    [Fact]
    public async Task StartNewGameAsync_TriggersResetAnimationAndStartsGame()
    {
        // Arrange
        var engine = CreateEngine();
        var vm = CreateViewModel(engine);
        bool stateChangedRaised = false;
        vm.StateChanged += () => stateChangedRaised = true;

        // Act
        await vm.StartNewGameAsync();

        // Assert
        Assert.True(stateChangedRaised);
        Assert.Equal(GameResult.InProgress, engine.Result);
    }

    [Fact]
    public async Task HandleHumanMoveAsync_CallsEngineMoveAndPlaysSound()
    {
        // Arrange
        var engine = CreateEngine();
        await engine.StartGame(GameType.TicTacToe, GameMode.PvP, Difficulty.Medium, BoardConfiguration.Default);
        var vm = CreateViewModel(engine);

        // Act
        await vm.HandleHumanMoveAsync(4);

        // Assert
        Assert.Single(engine.MoveHistory);
        _jsMock.Verify(j => j.InvokeAsync<Microsoft.JSInterop.Infrastructure.IJSVoidResult>("tttSound.play", It.Is<object[]>(a => a.Contains("move"))), Times.Once);
    }

    [Fact]
    public async Task HandleHintRequested_SetsHintIndexAndExplanation()
    {
        // Arrange
        var engine = CreateEngine();
        var vm = CreateViewModel(engine);
        await vm.HandleModeChangedAsync(GameMode.PvC);

        // Act
        vm.HandleHintRequested();

        // Assert
        Assert.NotNull(vm.HintIndex);
        Assert.NotNull(vm.HintExplanation);
    }

    [Fact]
    public async Task AButtonTakesTheHintAway()
    {
        var vm = CreateViewModel(CreateEngine());
        await vm.HandleModeChangedAsync(GameMode.PvC);
        await vm.HandleGameTypeChangedAsync(GameType.FreeCell);
        vm.HandleHintRequested();
        Assert.NotNull(vm.HintIndex);
        await vm.PerformActionAsync(vm.Actions.First(a => a.Primary));
        Assert.Null(vm.HintIndex);
        Assert.Null(vm.HintExplanation);
    }

    [Fact]
    public async Task HandleHoverStart_SetsHoveredValidDestinations()
    {
        // Arrange
        var engine = CreateEngine();
        await engine.StartGame(GameType.TicTacToe, GameMode.PvP, Difficulty.Medium, BoardConfiguration.Default);
        var vm = CreateViewModel(engine);

        // Act
        vm.HandleHoverStart(4);

        // Assert
        Assert.Equal(4, vm.HoveredIndex);
        Assert.NotNull(vm.HoveredValidDestinations);
        Assert.Contains(4, vm.HoveredValidDestinations);
    }

    [Fact]
    public async Task HandleHoverEnd_ClearsHoveredState()
    {
        // Arrange
        var engine = CreateEngine();
        await engine.StartGame(GameType.TicTacToe, GameMode.PvP, Difficulty.Medium, BoardConfiguration.Default);
        var vm = CreateViewModel(engine);
        vm.HandleHoverStart(4);

        // Act
        vm.HandleHoverEnd();

        // Assert
        Assert.Null(vm.HoveredIndex);
        Assert.Null(vm.HoveredValidDestinations);
    }

    [Fact]
    public async Task LowerGraphics_TurnsTheStepOff_AndSaysSo()
    {
        var vm = CreateViewModel(CreateEngine());
        await vm.SetGraphicsAsync(new GraphicsSettings(HighQuality: true));

        await vm.LowerGraphicsAsync("highQuality");
        Assert.False(vm.Graphics.HighQuality);
        Assert.True(vm.Graphics.Effects);
        Assert.Contains("high quality", vm.QualityNotice);

        await vm.LowerGraphicsAsync("effects");
        await vm.LowerGraphicsAsync("shadows");
        Assert.False(vm.Graphics.Effects);
        Assert.False(vm.Graphics.Shadows);
        Assert.Contains("shadows", vm.QualityNotice);

        vm.DismissQualityNotice();
        Assert.Null(vm.QualityNotice);
    }

    [Fact]
    public async Task LowerGraphics_IsIgnored_WhenAutomaticQualityIsOff_OrTheStepIsUnknown()
    {
        var vm = CreateViewModel(CreateEngine());
        await vm.SetGraphicsAsync(new GraphicsSettings(AutoQuality: false));
        await vm.LowerGraphicsAsync("shadows");
        Assert.True(vm.Graphics.Shadows);

        await vm.SetGraphicsAsync(new GraphicsSettings());
        await vm.LowerGraphicsAsync("backgrounds");
        Assert.Equal(new GraphicsSettings(), vm.Graphics);
        Assert.Null(vm.QualityNotice);
    }

    [Fact]
    public void GraphicsSettings_SavedBeforeAutoQuality_LoadWithItOn()
    {
        var old = System.Text.Json.JsonSerializer.Deserialize<GraphicsSettings>("{\"Backgrounds\":true,\"Shadows\":false}");
        Assert.True(old!.AutoQuality);
        Assert.Equal(GraphicsQuality.Auto, old.Quality);
        Assert.False(old.Shadows);
    }

    [Fact]
    public async Task LowerGraphics_StepsQualityDown_ToStandardThenSimple()
    {
        var vm = CreateViewModel(CreateEngine());
        await vm.SetGraphicsAsync(new GraphicsSettings(Quality: GraphicsQuality.Photo));

        await vm.LowerGraphicsAsync("quality:standard");
        Assert.Equal(GraphicsQuality.Standard, vm.Graphics.Quality);
        Assert.Contains("photorealistic 3D", vm.QualityNotice);

        await vm.LowerGraphicsAsync("quality:simple");
        Assert.Equal(GraphicsQuality.Simple, vm.Graphics.Quality);
        Assert.Contains("standard 3D", vm.QualityNotice);
    }

    [Fact]
    public async Task OpenArcadeById_OpensValidCartridge_IgnoresUnknown_AndClearsOnBoardOpen()
    {
        var vm = CreateViewModel(CreateEngine());
        Assert.False(vm.OpenArcadeById("does-not-exist"));
        Assert.Null(vm.ActiveArcade);

        var target = BoardGames.App.Core.Handhelds.HandheldCatalog.Vectrex[0];
        Assert.True(vm.OpenArcadeById(target.Id.ToUpperInvariant()));
        Assert.Equal(target.Id, vm.ActiveArcade?.Id);
        Assert.False(vm.ShowLobby);

        await vm.OpenLobbyAsync();
        Assert.Null(vm.ActiveArcade);
        Assert.True(vm.ShowLobby);
    }

    private GameEngine CreateStarEngine()
    {
        var ai = new AiPlayer(new IAiStrategy[] { new RandomStrategy(new Random(42)), new WeightedStrategy(), new MinimaxStrategy() });
        return new GameEngine(ai, new IGameRules[] { new TicTacToeRules(), new ChineseCheckersRules(new Random(1)) }, Mock.Of<ILogger<GameEngine>>());
    }

    [Fact]
    public async Task PlayerCount_StartsAGameForThatMany_AndResetsForTwoPlayerGames()
    {
        var engine = CreateStarEngine();
        var vm = CreateViewModel(engine);
        await vm.HandleGameTypeChangedAsync(GameType.ChineseCheckers);
        Assert.True(vm.IsPlayerCountSupported);

        await vm.HandlePlayerCountChangedAsync(6);
        Assert.Equal(6, engine.Board.Players);
        Assert.Equal(6, vm.PlayersInPlay.Count);
        Assert.Equal("Player 3", vm.NameOf(Player.P3));
        Assert.Equal(6, vm.PlayersInPlay.Select(p => p.Colour).Distinct().Count());

        await vm.HandlePlayerCountChangedAsync(5); // not offered
        Assert.Equal(6, engine.Board.Players);

        await vm.HandleGameTypeChangedAsync(GameType.TicTacToe);
        Assert.Equal(2, vm.PlayerCount);
        Assert.False(vm.IsPlayerCountSupported);
    }

    [Fact]
    public async Task PlayerCount_AgainstTheComputer_GivesTheExtraPlayersComputerNames()
    {
        var engine = CreateStarEngine();
        var vm = CreateViewModel(engine);
        await vm.HandleGameTypeChangedAsync(GameType.ChineseCheckers);
        await vm.HandleModeChangedAsync(GameMode.PvC);
        await vm.HandlePlayerCountChangedAsync(4);

        Assert.Equal(Player.X, vm.HumanSide);
        var names = vm.PlayersInPlay.Select(p => p.Name).ToList();
        Assert.Equal(4, names.Distinct().Count());
        Assert.DoesNotContain("Player 3", names);
    }

    [Fact]
    public async Task AgainstTheComputer_TheHumanCanTakeAnySeat()
    {
        var engine = CreateStarEngine();
        var vm = CreateViewModel(engine);
        await vm.HandleGameTypeChangedAsync(GameType.ChineseCheckers);
        await vm.HandleModeChangedAsync(GameMode.PvC);
        await vm.HandlePlayerCountChangedAsync(4);

        Assert.Equal([Player.X, Player.O, Player.P3, Player.P4], vm.Seats);
        Assert.Equal("Play 3rd", vm.SideLabel(Player.P3));
        await vm.HandleHumanSideChangedAsync(Player.P3);

        Assert.Equal(Player.P3, vm.HumanSide);
        Assert.Equal(Player.P3, engine.HumanSide);
        Assert.Equal("Player", vm.NameOf(Player.P3));
        Assert.NotEqual("Player", vm.NameOf(Player.X));

        // Fewer players: a seat that is no longer at the table falls back to X.
        await vm.HandleHumanSideChangedAsync(Player.P4);
        await vm.HandlePlayerCountChangedAsync(3);
        Assert.Equal(Player.X, vm.HumanSide);
    }

    [Fact]
    public async Task ExtraPlayers_CanBeRenamedAndRecoloured_AndKeepTheirNamesInPvP()
    {
        var engine = CreateStarEngine();
        var vm = CreateViewModel(engine);
        await vm.HandleGameTypeChangedAsync(GameType.ChineseCheckers);
        await vm.HandlePlayerCountChangedAsync(3);

        await vm.SetExtraPlayerAsync(new PlayerInfo(Player.P3, "Cat", "#123456"));
        Assert.Equal(new PlayerInfo(Player.P3, "Cat", "#123456"), vm.PlayersInPlay[2]);

        await vm.HandleModeChangedAsync(GameMode.CvC);
        Assert.NotEqual("Cat", vm.NameOf(Player.P3));        // computers get computer names…
        Assert.Equal("#123456", vm.ColourOf(Player.P3));      // …but keep the colour
        await vm.HandleModeChangedAsync(GameMode.PvP);
        Assert.Equal("Cat", vm.NameOf(Player.P3));

        await vm.SetExtraPlayerAsync(new PlayerInfo(Player.P3, "  ", "#123456"));
        Assert.Equal("Player 3", vm.NameOf(Player.P3));
        await vm.SetExtraPlayerAsync(new PlayerInfo(Player.O, "Nope", "#000000")); // X and O have their own setters
        Assert.NotEqual("Nope", vm.NameOf(Player.O));
    }

    [Fact]
    public async Task ComputerNames_AreNeverSavedAsThePvPNames()
    {
        var vm = CreateViewModel(CreateEngine());

        await vm.SetPlayerXNameAsync("Ann");
        await vm.HandleModeChangedAsync(GameMode.CvC);
        Assert.NotEqual("Ann", vm.PlayerXName);              // the computer plays under its own name…
        await vm.SetPlayerONameAsync("Bob");                  // …and a rename in CvC lasts for this game only
        await vm.SetPlayerXColorAsync("#112233");             // any save now still writes the PvP names

        var prefs = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(_browser.Local["ttt_player_prefs"])!;
        Assert.Equal("Ann", prefs["_playerXName"]);
        Assert.False(prefs.ContainsKey("_playerOName")); // O never chose a name, and the default depends on the game

        await vm.HandleModeChangedAsync(GameMode.PvP);
        Assert.Equal("Ann", vm.PlayerXName);
        Assert.Equal("Player O", vm.PlayerOName);
    }

    [Fact]
    public async Task TwoPlayersAtOneScreen_AreCalledByTheGamesOwnNamesForTheSides_UntilTheyChooseNames()
    {
        var vm = CreateViewModel(CreateEngine());
        await vm.HandleGameTypeChangedAsync(GameType.Chess);
        Assert.Equal(("White", "Black"), (vm.PlayerXName, vm.PlayerOName));
        await vm.HandleGameTypeChangedAsync(GameType.Backgammon); // the checkers are the players' colours
        Assert.Equal(("Blue", "Red"), (vm.PlayerXName, vm.PlayerOName));
        await vm.SetPlayerXColorAsync("#112233");
        Assert.Equal("Player X", vm.PlayerXName);                // a colour of their own has no name
        await vm.HandleGameTypeChangedAsync(GameType.TicTacToe);
        Assert.Equal(("Player X", "Player O"), (vm.PlayerXName, vm.PlayerOName));

        await vm.SetPlayerONameAsync("Bob");
        await vm.HandleGameTypeChangedAsync(GameType.Chess);
        Assert.Equal(("White", "Bob"), (vm.PlayerXName, vm.PlayerOName));
        await vm.SetPlayerONameAsync("");                         // an emptied box gives the default back
        await vm.HandleGameTypeChangedAsync(GameType.Chess);
        Assert.Equal(("White", "Black"), (vm.PlayerXName, vm.PlayerOName));
    }

    [Fact]
    public async Task OldSavedPrefs_WithTheDefaultNames_DontPinThemAsChosenNames()
    {
        _browser.Local["ttt_player_prefs"] = """{"_playerXName":"Player X","_playerOName":"Zoe"}""";
        var vm = CreateViewModel(CreateEngine());
        await vm.LoadPlayerPrefsAsync();
        await vm.HandleGameTypeChangedAsync(GameType.Chess);
        Assert.Equal(("White", "Zoe"), (vm.PlayerXName, vm.PlayerOName));
    }

    [Fact]
    public async Task Patience_TheFinishButton_PlaysEveryCardLeftHome()
    {
        var engine = CreateEngine();
        var vm = CreateViewModel(engine);
        await vm.HandleGameTypeChangedAsync(GameType.FreeCell);
        var deal = vm.Actions.First(a => a.Primary);
        await vm.PerformActionAsync(deal);
        Assert.False(vm.CanAutoFinish);

        // Clear the table to the four queens home and the kings in the columns.
        var board = engine.Board;
        for (int cell = 0; cell < board.CellCount; cell++)
            if (FreeCellRules.IsTableau(cell) || FreeCellRules.IsFreeCell(cell) || FreeCellRules.IsFoundation(cell)) { board.UndoMove(cell); board.SetCount(cell, 0); }
        for (int suit = 0; suit < 4; suit++)
        {
            board.MakeMove(FreeCellRules.Foundation(suit), Player.X, PieceType.Pawn);
            board.SetCount(FreeCellRules.Foundation(suit), Card.Of(suit, 12) + 1);
            board.MakeMove(FreeCellRules.Tableau(suit, 0), Player.X, PieceType.Pawn);
            board.SetCount(FreeCellRules.Tableau(suit, 0), Card.Of(suit, 13) + 1);
        }
        Assert.True(vm.CanAutoFinish);
        await vm.AutoFinishAsync();
        Assert.Equal(GameResult.XWins, engine.Result);
        Assert.False(vm.CanAutoFinish);
    }

    [Fact]
    public async Task Patience_ADealCanBePlayedAgain_ByItsNumber()
    {
        var engine = CreateEngine();
        var vm = CreateViewModel(engine);
        await vm.HandleGameTypeChangedAsync(GameType.FreeCell);
        Assert.True(vm.CanChooseDeal);
        await vm.PlayDealAsync(1);
        Assert.Equal(1, FreeCellRules.DealNumber(engine.Board));
        var first = Enumerable.Range(0, engine.Board.CellCount).Select(engine.Board.GetCount).ToArray();

        await vm.PlayDealAsync(1); // mid-deal: a new game with the same cards
        Assert.Equal(first, Enumerable.Range(0, engine.Board.CellCount).Select(engine.Board.GetCount).ToArray());
        Assert.Single(engine.MoveHistory); // a fresh game, not a second deal on top

        await vm.PlayDealAsync(0); // not a deal number
        Assert.Equal(1, FreeCellRules.DealNumber(engine.Board));
    }
}
