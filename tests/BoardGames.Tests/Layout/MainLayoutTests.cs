using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using BoardGames.App.Components.Layout;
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

namespace BoardGames.Tests.Layout;

public class MainLayoutTests : BunitContext
{
    private void SetupServices()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var engineMock = new Mock<IGameEngine>();
        engineMock.Setup(e => e.Board).Returns(new Board());
        engineMock.Setup(e => e.CurrentConfiguration).Returns(BoardConfiguration.Default);
        engineMock.Setup(e => e.Rules).Returns(new TicTacToeRules());

        var statsMock = new Mock<IStatsService>();
        var aiPlayerMock = new Mock<IAiPlayer>();
        
        Services.AddSingleton(engineMock.Object);
        Services.AddSingleton(statsMock.Object);
        Services.AddSingleton(aiPlayerMock.Object);
        Services.AddSingleton(Mock.Of<ILogger<HomeViewModel>>());
        Services.AddSingleton(Mock.Of<ILogger<CvcScheduler>>());
        Services.AddSingleton(Mock.Of<ILogger<CameraOverlayManager>>());
        
        Services.AddScoped<HomeViewModel>();

        JSInterop.Setup<string>("localStorage.getItem", "ttt_accent").SetResult("#1976d2");
    }

    [Fact]
    public void Renders_GameTypeSelect_WithEveryGame()
    {
        SetupServices();
        var cut = Render<MainLayout>();

        var options = cut.FindAll(".header-game-controls select:first-child option");
        Assert.Equal(Enum.GetValues<GameType>().Length, options.Count);
    }

    [Fact]
    public void DifficultySelect_IsDisabled_InPvPMode()
    {
        SetupServices();
        var cut = Render<MainLayout>();
        
        // Default is PvP
        // select 0: GameType, select 1: Mode, select 2: Difficulty
        var diffSelect = cut.FindAll(".header-game-controls select")[2];
        Assert.True(diffSelect.HasAttribute("disabled"));
    }

    [Fact]
    public void BoardSizeSelect_HasSixOptions()
    {
        SetupServices();
        var cut = Render<MainLayout>();

        // select 3: BoardSize
        var boardSizeSelect = cut.FindAll(".header-game-controls select")[3];
        var options = boardSizeSelect.QuerySelectorAll("option");

        Assert.Equal(6, options.Count);
    }

    [Fact]
    public void NewGameButton_ResetsGame()
    {
        SetupServices();
        var engineMock = Mock.Get(Services.GetRequiredService<IGameEngine>());
        var cut = Render<MainLayout>();

        var newGameBtn = cut.FindAll(".header-actions button")[0];
        Assert.Equal("New Game", newGameBtn.TextContent.Trim());
        newGameBtn.Click();

        cut.WaitForAssertion(() => engineMock.Verify(e => e.StartGame(It.IsAny<GameType>(), It.IsAny<GameMode>(), It.IsAny<Difficulty>(), It.IsAny<BoardConfiguration>()), Times.AtLeastOnce()), TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void HelpButton_TogglesHelpDialog()
    {
        SetupServices();
        var cut = Render<MainLayout>();
        var viewModel = Services.GetRequiredService<HomeViewModel>();

        // Find help button (last button in header-actions)
        var helpBtn = cut.FindAll(".header-actions .btn-icon").Last();
        Assert.Equal("❓", helpBtn.TextContent.Trim());

        // Initially help dialog is not visible
        Assert.False(viewModel.ShowHelp);

        // Click help button
        helpBtn.Click();

        // Check if ShowHelp is true
        Assert.True(viewModel.ShowHelp);
    }
}
