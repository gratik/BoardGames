using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using BoardGames.App.Components.Stats;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.Tests.Components;

public class StatsPanelTests : BunitContext
{
    private Mock<IStatsService> CreateStatsMock(
        GameStats? pvp = null,
        GameStats? pvc = null,
        GameStats? cvc = null)
    {
        var mock = new Mock<IStatsService>();
        mock.Setup(s => s.GetStatsAsync(GameMode.PvP)).ReturnsAsync(pvp ?? GameStats.Empty);
        mock.Setup(s => s.GetStatsAsync(GameMode.PvC)).ReturnsAsync(pvc ?? GameStats.Empty);
        mock.Setup(s => s.GetStatsAsync(GameMode.CvC)).ReturnsAsync(cvc ?? GameStats.Empty);
        mock.Setup(s => s.ResetAllAsync()).Returns(Task.CompletedTask);
        return mock;
    }

    [Fact]
    public void ShowsOnlyTheCurrentMode_UntilAllModesIsOpened()
    {
        var mock = CreateStatsMock();
        Services.AddSingleton(mock.Object);

        var cut = Render<StatsPanel>(p => p
            .Add(s => s.ActiveMode, GameMode.PvC));

        Assert.Single(cut.FindAll(".stats-mode-card"));
        Assert.Contains("Player vs Computer", cut.Find(".stats-title").TextContent);

        cut.Find("button.stats-toggle").Click();

        Assert.Equal(Enum.GetValues<GameMode>().Length, cut.FindAll(".stats-mode-card").Count);
    }

    [Fact]
    public void Displays_Correct_WinLossDraw_Numbers()
    {
        var pvpStats = new GameStats(5, 3, 2);
        var mock = CreateStatsMock(pvp: pvpStats);
        Services.AddSingleton(mock.Object);

        var cut = Render<StatsPanel>(p => p
            .Add(s => s.ActiveMode, GameMode.PvP));

        var winValue = cut.Find(".stat-win .stat-value").TextContent;
        var lossValue = cut.Find(".stat-loss .stat-value").TextContent;
        var drawValue = cut.Find(".stat-draw .stat-value").TextContent;

        Assert.Equal("5", winValue);
        Assert.Equal("3", lossValue);
        Assert.Equal("2", drawValue);
    }

    [Fact]
    public void ActiveMode_Row_HasActiveClass()
    {
        var mock = CreateStatsMock();
        Services.AddSingleton(mock.Object);

        var cut = Render<StatsPanel>(p => p
            .Add(s => s.ActiveMode, GameMode.PvC));

        cut.Find("button.stats-toggle").Click();
        var cards = cut.FindAll(".stats-mode-card");
        // PvP=0, PvC=1, CvC=2
        Assert.Contains("stats-mode-card-active", cards[1].ClassList);
        Assert.DoesNotContain("stats-mode-card-active", cards[0].ClassList);
        Assert.DoesNotContain("stats-mode-card-active", cards[2].ClassList);
    }

    [Fact]
    public async Task Reset_Button_Calls_ResetAllAsync_And_Refreshes()
    {
        var mock = CreateStatsMock(pvp: new GameStats(2, 1, 0));
        mock.Setup(s => s.ResetAllAsync())
            .Callback(() =>
            {
                mock.Setup(s => s.GetStatsAsync(GameMode.PvP)).ReturnsAsync(GameStats.Empty);
                mock.Setup(s => s.GetStatsAsync(GameMode.PvC)).ReturnsAsync(GameStats.Empty);
                mock.Setup(s => s.GetStatsAsync(GameMode.CvC)).ReturnsAsync(GameStats.Empty);
            })
            .Returns(Task.CompletedTask);
        Services.AddSingleton(mock.Object);

        var cut = Render<StatsPanel>(p => p
            .Add(s => s.ActiveMode, GameMode.PvP));

        await cut.Find("button.stats-reset").ClickAsync(new());

        mock.Verify(s => s.ResetAllAsync(), Times.Once);
        var winValue = cut.Find(".stat-win .stat-value").TextContent;
        Assert.Equal("0", winValue);
    }

    [Fact]
    public async Task Reset_Button_Invokes_OnReset_Callback()
    {
        var mock = CreateStatsMock();
        Services.AddSingleton(mock.Object);

        bool callbackFired = false;
        var cut = Render<StatsPanel>(p => p
            .Add(s => s.ActiveMode, GameMode.PvP)
            .Add(s => s.OnReset, EventCallback.Factory.Create(this, () => callbackFired = true)));

        await cut.Find("button.stats-reset").ClickAsync(new());

        Assert.True(callbackFired);
    }
}
