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
        
        Services.AddScoped<IBrowserStorage>(_ => new BoardGames.Tests.Infrastructure.FakeBrowser().Storage);
        Services.AddScoped<HomeViewModel>();

        // Reduced motion: starting a game skips the 350 ms clearing animation, so it finishes before the
        // next click instead of re-rendering in the background mid-test (which made a click land on a
        // replaced element and do nothing, on slower CI machines).
        Services.GetRequiredService<HomeViewModel>().SetGraphicsAsync(new GraphicsSettings { ReduceMotion = true }).GetAwaiter().GetResult();

    }

    [Fact]
    public void GamePicker_ListsEveryGame_WhenOpened()
    {
        SetupServices();
        var cut = Render<MainLayout>();

        Assert.Empty(cut.FindAll(".game-picker-menu"));
        cut.Find(".game-picker-button").Click();

        var items = cut.FindAll(".game-picker-menu [role=menuitemradio]");
        Assert.Equal(Enum.GetValues<GameType>().Length, items.Count);
        Assert.Single(cut.FindAll(".game-picker-menu [aria-checked=true]"));
    }

    [Fact]
    public async Task DifficultySelect_IsHidden_InPvPMode_AndShown_AgainstTheComputer()
    {
        SetupServices();
        var viewModel = Services.GetRequiredService<HomeViewModel>();
        var cut = Render<MainLayout>();

        // Default is PvP; open the Settings drawer to inspect game options.
        cut.Find(".header-settings-toggle").Click();
        // Found by its title: the selects shown depend on the game and mode (clock, players, rules…).
        Assert.Empty(cut.FindAll("#settings-drawer select[title^=Difficulty]"));

        await cut.InvokeAsync(() => viewModel.HandleModeChangedAsync(GameMode.PvC));
        Assert.Single(cut.FindAll("#settings-drawer select[title^=Difficulty]"));
    }

    [Fact]
    public async Task Personalities_AreOffered_OnlyAgainstTheComputer()
    {
        SetupServices();
        var viewModel = Services.GetRequiredService<HomeViewModel>();
        var cut = Render<MainLayout>();
        cut.Find(".header-settings-toggle").Click();
        Assert.Empty(cut.FindAll("#settings-drawer select[title^=Difficulty] optgroup")); // PvP

        await cut.InvokeAsync(() => viewModel.HandleModeChangedAsync(GameMode.PvC));

        var names = cut.FindAll("#settings-drawer select[title^=Difficulty] optgroup option").Select(o => o.TextContent).ToList();
        Assert.Equal(BoardGames.App.Core.Personalities.PersonalityCatalog.All.Select(p => $"{p.Icon} {p.Name}"), names);
    }

    [Fact]
    public void BoardSizeSelect_HasSixOptions()
    {
        SetupServices();
        var cut = Render<MainLayout>();

        cut.Find(".header-settings-toggle").Click();
        var boardSizeSelect = cut.Find("#settings-drawer select[title='Board Size']");
        var options = boardSizeSelect.QuerySelectorAll("option");

        Assert.Equal(6, options.Count);
    }

    [Fact]
    public void NewGameButton_ResetsGame()
    {
        SetupServices();
        var engineMock = Mock.Get(Services.GetRequiredService<IGameEngine>());
        var cut = Render<MainLayout>();

        var newGameBtn = cut.Find(".header-actions .btn-primary");
        Assert.Equal("New", newGameBtn.TextContent.Trim());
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
        Assert.Equal("Help", helpBtn.GetAttribute("aria-label"));

        // Initially help dialog is not visible
        Assert.False(viewModel.ShowHelp);

        // Click help button
        helpBtn.Click();

        // Check if ShowHelp is true
        Assert.True(viewModel.ShowHelp);
    }

    [Fact]
    public void StartScreen_HidesTheGameSettings_UntilAGameIsOpen()
    {
        SetupServices();
        var cut = Render<MainLayout>();
        var viewModel = Services.GetRequiredService<HomeViewModel>();
        cut.InvokeAsync(viewModel.OpenLobbyAsync);
        Assert.True(viewModel.ShowLobby);

        // The start screen is the list of games: no picker, settings toggle, New or Undo.
        Assert.Empty(cut.FindAll(".game-picker-button"));
        Assert.Empty(cut.FindAll(".header-settings-toggle"));
        Assert.Empty(cut.FindAll(".header-actions .btn-primary"));
        Assert.NotEmpty(cut.FindAll(".header-actions .btn-icon")); // sound and help stay

        cut.InvokeAsync(() => viewModel.PlayFromLobbyAsync(viewModel.SelectedGame));
        Assert.False(viewModel.ShowLobby);
        Assert.NotNull(cut.Find(".header-left .game-picker-button"));
        Assert.NotNull(cut.Find(".header-settings-toggle"));
    }

    [Fact]
    public void HelpDialog_OpensOnTheGameBeingPlayed_EachTime()
    {
        SetupServices();
        var cut = Render<MainLayout>();
        var viewModel = Services.GetRequiredService<HomeViewModel>();

        // Found and clicked in one go: a game that is starting can redraw the page in between.
        void Click(Func<AngleSharp.Dom.IElement> find) => cut.InvokeAsync(() => find().Click()).GetAwaiter().GetResult();
        void PickGame(string name)
        {
            Click(() => cut.Find(".game-picker-button"));
            Click(() => cut.FindAll(".game-picker-menu [role=menuitemradio]").First(i => i.TextContent.Contains(name)));
            Click(() => cut.Find(".start-choice[data-choice=Computer]")); // asked the first time each game is opened
        }
        string OpenHelp()
        {
            Click(() => cut.FindAll(".header-actions .btn-icon").Last());
            return cut.WaitForElement(".game-list li.active .game-list-name").TextContent.Trim();
        }

        PickGame("Chess");
        Assert.Equal("Chess", OpenHelp());

        // Browsing another game's rules, closing, then switching game: Help follows the new game.
        Click(() => cut.FindAll(".game-list li").First(li => li.QuerySelector(".game-list-name")?.TextContent.Trim() == "Backgammon"));
        Click(() => cut.Find(".btn-close"));
        Assert.False(viewModel.ShowHelp);
        PickGame("Reversi");
        Assert.Equal("Reversi", OpenHelp());
    }

    [Fact]
    public void HelpDialog_HasRulesAndHistoryTabs_AndATourStopOpensItsHistory()
    {
        SetupServices();
        var cut = Render<MainLayout>();
        var viewModel = Services.GetRequiredService<HomeViewModel>();

        cut.FindAll(".header-actions .btn-icon").Last().Click();
        Assert.Contains("active", cut.Find("#help-tab-rules").ClassName);
        Assert.NotNull(cut.Find(".help-print")); // print and play sits with the rules

        cut.Find("#help-tab-history").Click();
        Assert.Equal("true", cut.Find("#help-tab-history").GetAttribute("aria-selected"));
        Assert.NotNull(cut.Find("#help-panel .history .history-sources"));
        Assert.Empty(cut.FindAll(".help-print"));
        cut.Find(".btn-close").Click();

        // From a tour stop: Help opens on that game's history, whatever is being played; Help itself opens on the rules again.
        cut.InvokeAsync(() => viewModel.OpenHistory(GameType.Ur));
        Assert.Equal("The Royal Game of Ur", cut.WaitForElement("#help-panel .history h4").TextContent);
        Assert.Contains("active", cut.Find("#help-tab-history").ClassName);
        cut.Find(".btn-close").Click();
        cut.FindAll(".header-actions .btn-icon").Last().Click();
        Assert.Contains("active", cut.Find("#help-tab-rules").ClassName);
        Assert.NotEqual("Royal Game of Ur", cut.Find(".game-list li.active .game-list-name").TextContent.Trim());
    }
}
