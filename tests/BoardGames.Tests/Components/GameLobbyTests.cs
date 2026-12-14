using Bunit;
using BoardGames.App.Components.Game;
using BoardGames.App.Core.Puzzles;

namespace BoardGames.Tests.Components;

public class GameLobbyTests : BunitContext
{
    public GameLobbyTests() => JSInterop.Mode = JSRuntimeMode.Loose; // the board previews

    private static readonly Puzzle Daily = PuzzleCatalog.Everything[0];

    [Fact]
    public void DailyCard_NamesTheGameAndPuzzle_AndOpensIt()
    {
        var opened = 0;
        var cut = Render<GameLobby>(p => p.Add(l => l.Daily, Daily).Add(l => l.OnDaily, () => opened++));

        var card = cut.Find(".lobby-daily");
        Assert.Contains(GameCatalog.Get(Daily.Game).Name, card.TextContent);
        Assert.Contains(Daily.Title, card.TextContent);
        Assert.Empty(cut.FindAll(".lobby-daily-streak"));
        card.Click();
        Assert.Equal(1, opened);
    }

    [Fact]
    public void DailyCard_ShowsSolvedAndTheStreak()
    {
        var cut = Render<GameLobby>(p => p.Add(l => l.Daily, Daily).Add(l => l.DailySolved, true).Add(l => l.DailyStreak, 3));

        var card = cut.Find(".lobby-daily");
        Assert.Contains("is-solved", card.ClassList);
        Assert.Contains("Solved today", card.TextContent);
        Assert.Contains("3", cut.Find(".lobby-daily-streak").TextContent);
        Assert.EndsWith("3 days in a row", card.GetAttribute("aria-label"));
    }

    [Fact]
    public void NoDailyPuzzle_NoCard() => Assert.Empty(Render<GameLobby>().FindAll(".lobby-daily"));
}
