using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using BoardGames.App.Components.Pages;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace BoardGames.Tests.Components;

public class HomeTests : BunitContext
{
    private Func<Task>? _capturedHandler;
    private GameResult _engineResult = GameResult.InProgress;

    private (Mock<IGameEngine> engine, Mock<IStatsService> stats) SetupServices(
        Player currentPlayer = Player.X,
        GameMode mode = GameMode.PvP)
    {
        _engineResult = GameResult.InProgress;
        JSInterop.Mode = JSRuntimeMode.Loose;
        var board = new Board();
        var engineMock = new Mock<IGameEngine>();
        engineMock.Setup(e => e.Board).Returns(board);
        engineMock.Setup(e => e.Result).Returns(() => _engineResult);
        engineMock.Setup(e => e.CurrentPlayer).Returns(currentPlayer);
        engineMock.Setup(e => e.Mode).Returns(mode);
        engineMock.Setup(e => e.Difficulty).Returns(Difficulty.Medium);
        engineMock.Setup(e => e.CurrentConfiguration).Returns(BoardConfiguration.Default);
        engineMock.Setup(e => e.Rules).Returns(new TicTacToeRules());
        engineMock.Setup(e => e.GetAvailableMoves()).Returns(new[] { -1 });
        engineMock.Setup(e => e.GetValidDestinations(-1)).Returns(board.GetAvailableMoves());
        engineMock.Setup(e => e.MoveHistory).Returns([]);
        engineMock.SetupAdd(e => e.GameStateChanged += It.IsAny<Func<Task>>())
            .Callback<Func<Task>>(h => _capturedHandler = h);
        engineMock.SetupRemove(e => e.GameStateChanged -= It.IsAny<Func<Task>>());

        var statsMock = new Mock<IStatsService>();
        statsMock.Setup(s => s.GetStatsAsync(It.IsAny<GameMode>())).ReturnsAsync(GameStats.Empty);
        statsMock.Setup(s => s.ResetAllAsync()).Returns(Task.CompletedTask);
        statsMock.Setup(s => s.IncrementWinAsync(It.IsAny<GameMode>())).Returns(Task.CompletedTask);
        statsMock.Setup(s => s.IncrementLossAsync(It.IsAny<GameMode>())).Returns(Task.CompletedTask);
        statsMock.Setup(s => s.IncrementDrawAsync(It.IsAny<GameMode>())).Returns(Task.CompletedTask);

        var aiPlayerMock = new Mock<IAiPlayer>();
        aiPlayerMock.Setup(a => a.ChooseMove(It.IsAny<Board>(), It.IsAny<Player>(), It.IsAny<Difficulty>(), It.IsAny<IGameRules>()))
            .Returns(0);
        aiPlayerMock.Setup(a => a.GetMoveEvaluations(It.IsAny<Board>(), It.IsAny<Player>(), It.IsAny<Difficulty>(), It.IsAny<IGameRules>()))
            .Returns(new List<AiMoveEvaluation>());

        Services.AddSingleton(engineMock.Object);
        Services.AddSingleton(statsMock.Object);
        Services.AddSingleton(aiPlayerMock.Object);
        Services.AddSingleton(Mock.Of<ILogger<Home>>());
        Services.AddSingleton(Mock.Of<ILogger<HomeViewModel>>());
        Services.AddSingleton(Mock.Of<ILogger<CvcScheduler>>());
        Services.AddSingleton(Mock.Of<ILogger<CameraOverlayManager>>());
        
        Services.AddScoped<IBrowserStorage>(_ => new BoardGames.Tests.Infrastructure.FakeBrowser().Storage);
        Services.AddScoped<HomeViewModel>();

        return (engineMock, statsMock);
    }

    private Task InvokeCapturedHandlerAsync() =>
        _capturedHandler?.Invoke() ?? Task.CompletedTask;

    [Fact]
    public void OnInitialized_CallsStartGame_WithDefaultTypeModeAndDifficulty()
    {
        var (engine, _) = SetupServices();

        Render<Home>();

        engine.Verify(e => e.StartGame(GameType.TicTacToe, GameMode.PvP, Difficulty.Medium,
            It.Is<BoardConfiguration>(c => c.Size == 3 && c.WinLength == 3)), Times.Once);
    }

    [Fact]
    public void HandleHumanMove_CallsEngineHumanMove()
    {
        var (engine, _) = SetupServices();
        var cut = Render<Home>();
        cut.Find("button.lobby-card.is-current").Click(); // leave the start screen
        var viewModel = Services.GetRequiredService<HomeViewModel>();
        cut.InvokeAsync(() => viewModel.StartAsync(StartChoice.Friend)); // the layout's start dialog
        cut.WaitForAssertion(() => Assert.False(viewModel.InputLocked), TimeSpan.FromSeconds(5));

        cut.FindAll("button.cell")[4].Click();

        engine.Verify(e => e.HumanMove(-1, 4), Times.Once);
    }

    [Fact]
    public void AiVisuals_ColourTheCells_AsSoonAsTheyAreTurnedOn()
    {
        // Found 2026-12-17: the overlay never showed. Home and GameBoard passed the mode without @,
        // so the cells got the text "ViewModel.VisualizationMode" instead of "Heatmap".
        SetupServices();
        Mock.Get(Services.GetRequiredService<IAiPlayer>())
            .Setup(a => a.GetMoveEvaluations(It.IsAny<Board>(), It.IsAny<Player>(), It.IsAny<Difficulty>(), It.IsAny<IGameRules>()))
            .Returns([.. Enumerable.Range(0, 9).Select(i => new AiMoveEvaluation(i, i == 4 ? 2 : 0, null))]);
        var cut = Render<Home>();
        cut.Find("button.lobby-card.is-current").Click(); // leave the start screen
        cut.InvokeAsync(() => Services.GetRequiredService<HomeViewModel>().StartAsync(StartChoice.Friend)); // the layout's start dialog

        cut.Find("#ai-visualization-toggle").Change(true);

        var cells = cut.FindAll("button.cell");
        Assert.All(cells, c => Assert.Contains("linear-gradient", c.GetAttribute("style")));
        Assert.Equal(9, cut.FindAll(".cell-ai-score").Count);
    }

    [Fact]
    public void OpensOnTheStartScreen_WithACardForEveryGame_WhenNoGameIsInProgress()
    {
        SetupServices();
        var cut = Render<Home>();

        Assert.Equal(GameCatalog.All.Count + BoardGames.App.Core.Handhelds.HandheldCatalog.Every.Count, cut.FindAll(".lobby-card").Count);
        Assert.Empty(cut.FindAll("button.cell"));
        Assert.Empty(cut.FindAll(".lobby-badge"));
    }

    [Fact]
    public void PickingAnotherGame_FromTheStartScreen_StartsIt()
    {
        var (engine, _) = SetupServices();
        var cut = Render<Home>();

        cut.FindAll(".lobby-card").Single(c => c.GetAttribute("aria-label") == "Play Chess").Click();
        // The first time, the layout's start dialog asks how to play; answer it.
        var viewModel = Services.GetRequiredService<HomeViewModel>();
        Assert.Equal(GameType.Chess, viewModel.Starting);
        cut.InvokeAsync(() => viewModel.StartAsync(StartChoice.Computer));

        Assert.Empty(cut.FindAll(".lobby"));
        // StartNewGameAsync waits for the reset animation before starting the game.
        cut.WaitForAssertion(() => engine.Verify(e => e.StartGame(GameType.Chess, It.IsAny<GameMode>(), It.IsAny<Difficulty>(), It.IsAny<BoardConfiguration>()), Times.Once),
            TimeSpan.FromSeconds(15));
    }

    [Fact]
    public void GameInProgress_SkipsTheStartScreen()
    {
        var (engine, _) = SetupServices();
        engine.Setup(e => e.MoveHistory).Returns([4]);
        var cut = Render<Home>();

        Assert.Empty(cut.FindAll(".lobby"));
        Assert.NotEmpty(cut.FindAll("button.cell"));
    }
}
