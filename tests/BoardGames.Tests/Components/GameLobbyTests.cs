using Bunit;
using BoardGames.App.Components.Game;
using BoardGames.App.Core.Handhelds;
using BoardGames.App.Core.Progress;
using BoardGames.App.Core.Puzzles;
using BoardGames.App.Core.Tour;

namespace BoardGames.Tests.Components;

public class GameLobbyTests : BunitContext
{
    public GameLobbyTests() => JSInterop.Mode = JSRuntimeMode.Loose; // the board previews

    private static readonly Puzzle Daily = PuzzleCatalog.Everything[0];

    [Fact]
    public void TheFoot_ShowsTheVersion_AndOpensWhatsNew()
    {
        Assert.Empty(Render<GameLobby>().FindAll(".lobby-foot"));

        var opened = 0;
        var cut = Render<GameLobby>(p => p.Add(l => l.OnWhatsNew, () => opened++));
        Assert.Contains(BoardGames.App.Core.Changelogs.Changelog.Version, cut.Find(".lobby-foot").TextContent);
        cut.Find(".lobby-whats-new").Click();
        Assert.Equal(1, opened);
    }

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

    [Fact]
    public void NoTourProgress_NoTabs() => Assert.Empty(Render<GameLobby>().FindAll(".lobby-tab"));

    [Fact]
    public void HandheldsTab_ShowsTheirCards_AsLinksOutOfTheApp()
    {
        var cut = Render<GameLobby>(p => p.Add(l => l.TourProgress, PlayerProgress.Empty));
        Assert.Empty(cut.FindAll(".shelf-card"));

        cut.Find("#lobby-tab-handhelds").Click();
        var cards = cut.FindAll(".shelf-card");
        Assert.Equal(HandheldCatalog.All.Count + HandheldCatalog.Tabletops.Count + HandheldCatalog.Vectrex.Count, cards.Count);
        Assert.All(cards, c => Assert.Equal("_top", c.GetAttribute("target"))); // or Blazor's router would take the click
        Assert.True(cut.Find(".lobby-grid").HasAttribute("hidden"));

        cut.Find("#lobby-tab-all").Click();
        Assert.Empty(cut.FindAll(".shelf-card"));
        Assert.False(cut.Find(".lobby-grid").HasAttribute("hidden"));
    }

    [Fact]
    public void TourTab_ShowsTheTour_AndKeepsTheGridHidden()
    {
        bool? asked = null;
        var cut = Render<GameLobby>(p => p.Add(l => l.TourProgress, PlayerProgress.Empty).Add(l => l.OnShowTour, (bool b) => asked = b));
        Assert.Empty(cut.FindAll(".tour"));
        Assert.False(cut.Find(".lobby-grid").HasAttribute("hidden"));

        cut.Find("#lobby-tab-tour").Click();
        Assert.True(asked);

        cut.Render(p => p.Add(l => l.ShowTour, true));
        Assert.Single(cut.FindAll(".tour"));
        Assert.True(cut.Find(".lobby-grid").HasAttribute("hidden")); // kept, so the board stills survive
        Assert.Equal(GameCatalog.All.Count, cut.FindAll(".tour-stop").Count);
    }

    [Fact]
    public void Tour_LocksLaterRegions_AndPlaysAnOpenStop()
    {
        GameType? played = null;
        var cut = Render<GameLobby>(p => p.Add(l => l.TourProgress, PlayerProgress.Empty).Add(l => l.ShowTour, true)
            .Add(l => l.OnTourPlay, (GameType g) => played = g));

        var regions = cut.FindAll(".tour-region");
        Assert.DoesNotContain("is-locked", regions[0].ClassList);
        Assert.Contains("is-locked", regions[1].ClassList);
        Assert.All(regions[1].QuerySelectorAll(".tour-stop"), b => Assert.True(b.HasAttribute("disabled")));

        cut.Find(".tour-next").Click();
        Assert.Equal(WorldTour.Regions[0].Stops[0].Game, played);
    }

    [Fact]
    public void Tour_EveryStopHasAHistoryButton_EvenWhenLocked()
    {
        GameType? opened = null;
        var cut = Render<GameLobby>(p => p.Add(l => l.TourProgress, PlayerProgress.Empty).Add(l => l.ShowTour, true)
            .Add(l => l.OnHistory, (GameType g) => opened = g));

        var buttons = cut.FindAll(".tour-stop-history");
        Assert.Equal(WorldTour.AllStops.Count(), buttons.Count);
        var lastRegion = cut.FindAll(".tour-region").Last();
        Assert.Contains("is-locked", lastRegion.ClassList);
        lastRegion.QuerySelector(".tour-stop-history")!.Click();
        Assert.Equal(WorldTour.Regions[^1].Stops[0].Game, opened);
    }

    [Fact]
    public void EveryGameCard_HasAHistoryButton_ThatOpensItsHistory()
    {
        GameType? opened = null, played = null;
        var cut = Render<GameLobby>(p => p.Add(l => l.OnHistory, (GameType g) => opened = g).Add(l => l.OnPick, (GameType g) => played = g));

        var buttons = cut.FindAll(".lobby-grid .lobby-card-history");
        Assert.Equal(GameCatalog.All.Count, buttons.Count);
        Assert.Empty(cut.FindAll(".lobby-card .lobby-card-history")); // beside each card, never inside its button

        cut.Find(".lobby-card-history[aria-label='The history of Chess']").Click();
        Assert.Equal(GameType.Chess, opened);
        Assert.Null(played); // reading about a game doesn't start it
    }

    [Fact]
    public void NoHistoryHandler_NoHistoryButtons() => Assert.Empty(Render<GameLobby>().FindAll(".lobby-card-history"));

    [Fact]
    public void TvCard_StartsTv()
    {
        var started = 0;
        var cut = Render<GameLobby>(p => p.Add(l => l.OnWatch, () => started++));
        cut.Find(".lobby-tv").Click();
        Assert.Equal(1, started);
    }

    [Fact]
    public void NoWatchHandler_NoTvCard() => Assert.Empty(Render<GameLobby>().FindAll(".lobby-tv"));

    [Fact]
    public void HelpMeChoose_NarrowsTheCards_SurpriseUsesThem_AndClearBringsAllBack()
    {
        IReadOnlyList<GameType>? pool = null;
        var cut = Render<GameLobby>(p => p.Add(l => l.OnSurprise, (IReadOnlyList<GameType> g) => pool = g));
        int Showing() => cut.FindAll(".lobby-card-wrap").Count(c => !c.HasAttribute("hidden"));
        Assert.Empty(cut.FindAll(".lobby-clear"));

        cut.FindAll(".lobby-trait")[0].Change("4");
        cut.FindAll(".lobby-trait")[1].Change("30");
        cut.FindAll(".lobby-trait")[2].Change(nameof(GameEase.Easy));
        cut.Find(".lobby-surprise").Click();

        Assert.NotNull(pool);
        Assert.Contains(GameType.SnakesAndLadders, pool);
        Assert.All(pool, g => Assert.True(PlayOptions.Fits(GameCatalog.Get(g), 4)
            && PlayOptions.VariantFor(GameCatalog.Get(g), 30) >= 0 && GameTraits.Ease(g) == GameEase.Easy));
        Assert.Equal(pool.Count, Showing());

        cut.Find(".lobby-clear").Click();
        Assert.Equal(GameCatalog.All.Count + BoardGames.App.Core.Handhelds.HandheldCatalog.Every.Count, Showing());
    }

    [Fact]
    public void UnifiedSearchAndArcadeChips_FilterBoardAndElectronicGamesTogether()
    {
        var cut = Render<GameLobby>();
        int Showing() => cut.FindAll(".lobby-card-wrap").Count(c => !c.HasAttribute("hidden"));

        cut.FindAll(".lobby-chip").Single(c => c.TextContent.Trim().StartsWith("Vector console")).Click();
        Assert.Equal(BoardGames.App.Core.Handhelds.HandheldCatalog.Vectrex.Count, Showing());

        cut.FindAll(".lobby-chip").Single(c => c.TextContent.Trim().StartsWith("All ")).Click();
        cut.Find(".lobby-trait").Change("2");
        Assert.All(BoardGames.App.Core.Handhelds.HandheldCatalog.DuelIds, id =>
            Assert.Contains(cut.FindAll(".lobby-card-wrap-arcade").Where(c => !c.HasAttribute("hidden")),
                w => w.InnerHtml.Contains($"game={id}")));
        Assert.Equal(BoardGames.App.Core.Handhelds.HandheldCatalog.DuelIds.Count, cut.FindAll(".lobby-card-wrap-arcade").Count(c => !c.HasAttribute("hidden")));

        cut.Find(".lobby-search input").Input("apex highway");
        cut.Find(".lobby-trait").Change("0");
        Assert.Equal(1, Showing());
        Assert.Contains("Apex Vector", cut.Find(".lobby-card-wrap:not([hidden]) .lobby-card-name").TextContent);
    }

    [Fact]
    public void NoSurpriseHandler_NoSurpriseButton() => Assert.Empty(Render<GameLobby>().FindAll(".lobby-surprise"));
}
