using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using BoardGames.App.Components.Pages;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.Tests.Components;

/// <summary>Print and play: a game's board, pieces and rules, laid out to print.</summary>
public class PrintAndPlayTests : BunitContext
{
    public PrintAndPlayTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose; // no 3D picture here: the page falls back to the flat grid
        Services.AddSingleton(Mock.Of<IAiPlayer>());
        Services.AddSingleton(Mock.Of<ILogger<GameEngine>>());
    }

    [Fact]
    public void Chess_ShowsTheBoardOriginPiecesAndRules()
    {
        var cut = Render<PrintAndPlay>(p => p.Add(x => x.Game, "chess"));

        cut.WaitForAssertion(() => Assert.Equal(64, cut.FindAll(".print-board [role=gridcell]").Count));
        Assert.Contains("Chess", cut.Find("h1").TextContent);
        Assert.Contains("India", cut.Find(".print-origin").TextContent);
        Assert.Equal(32, cut.FindAll(".print-board .cell-dark").Count);
        Assert.Contains("8 pawns", cut.Find(".print-pieces").TextContent);
        Assert.Equal(32, cut.FindAll(".counter").Count);
        Assert.NotEmpty(cut.FindAll(".print-rules h4"));
    }

    [Fact]
    public void AnEmptyStart_SuggestsCounters()
    {
        var cut = Render<PrintAndPlay>(p => p.Add(x => x.Game, "TicTacToe"));

        Assert.Contains("starts empty", cut.Find(".print-pieces").TextContent);
        Assert.Equal(10, cut.FindAll(".counter").Count); // about 5 each
    }

    [Fact]
    public void ManyPlayers_AllGetTheirPieces_AndNoMarkerIsCountedAsOne()
    {
        var cut = Render<PrintAndPlay>(p => p.Add(x => x.Game, "ludo"));

        var pieces = cut.Find(".print-pieces").TextContent;
        Assert.Contains("Player 4", pieces);
        Assert.DoesNotContain("counter", pieces);
        Assert.Equal(16, cut.FindAll(".counter").Count);
    }

    [Fact]
    public void AnUnknownGame_SaysSo() =>
        Assert.Contains("no game called", Render<PrintAndPlay>(p => p.Add(x => x.Game, "tiddlywinks")).Markup);

    [Fact]
    public void EveryGame_Prints()
    {
        foreach (var game in GameCatalog.All)
        {
            var cut = Render<PrintAndPlay>(p => p.Add(x => x.Game, game.Type.ToString()));
            Assert.Contains(game.Name, cut.Find("h1").TextContent);
        }
    }
}
