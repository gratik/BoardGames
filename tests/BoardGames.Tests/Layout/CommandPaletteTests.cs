using Bunit;
using BoardGames.App.Components.Layout;
using BoardGames.App.Core.Handhelds;
using BoardGames.App.Core.Models;

namespace BoardGames.Tests.Layout;

public class CommandPaletteTests : BunitContext
{
    public CommandPaletteTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void ClosedPalette_RendersNothing()
    {
        var cut = Render<CommandPalette>(p => p.Add(c => c.IsOpen, false));
        Assert.Empty(cut.FindAll(".cmd-modal"));
    }

    [Fact]
    public void Search_FindsBoardGames_ArcadeGames_AndShowsLiveCount()
    {
        var cut = Render<CommandPalette>(p => p.Add(c => c.IsOpen, true));
        cut.Find("#cmd-palette-input").Input("chess");

        Assert.Contains(cut.FindAll(".cmd-title"), el => el.TextContent.Trim() == "Chess");
        Assert.Contains("found", cut.Find(".cmd-count").TextContent);

        cut.Find("#cmd-palette-input").Input("pie noon");
        Assert.Contains(cut.FindAll(".cmd-title"), el => el.TextContent.Contains("Pie Noon"));
    }

    [Fact]
    public void Search_NoMatches_DisplaysEmptyState()
    {
        var cut = Render<CommandPalette>(p => p.Add(c => c.IsOpen, true));
        cut.Find("#cmd-palette-input").Input("zzzz-no-such-game-9999");

        Assert.NotNull(cut.Find(".cmd-empty"));
        Assert.Equal("0 found", cut.Find(".cmd-count").TextContent.Trim());
    }

    [Fact]
    public void InGameActions_AppearOnlyWhenInGame()
    {
        var lobby = Render<CommandPalette>(p => p.Add(c => c.IsOpen, true).Add(c => c.InGame, false));
        Assert.DoesNotContain(lobby.FindAll(".cmd-title"), el => el.TextContent.Trim() == "New Game");

        var inGame = Render<CommandPalette>(p => p.Add(c => c.IsOpen, true).Add(c => c.InGame, true).Add(c => c.CanUndo, true));
        Assert.Contains(inGame.FindAll(".cmd-title"), el => el.TextContent.Trim() == "New Game");
        Assert.Contains(inGame.FindAll(".cmd-title"), el => el.TextContent.Trim() == "Undo Move");
        Assert.Contains(inGame.FindAll(".cmd-title"), el => el.TextContent.Trim() == "Print and Play");
    }

    [Fact]
    public void ClickingResult_InvokesCallbackAndClosesPalette()
    {
        bool open = true;
        GameType? pickedBoard = null;
        var cut = Render<CommandPalette>(p => p
            .Add(c => c.IsOpen, true)
            .Add(c => c.IsOpenChanged, v => open = v)
            .Add(c => c.OnPickBoard, g => pickedBoard = g));

        cut.Find("#cmd-palette-input").Input("chess");
        cut.FindAll(".cmd-item").First(b => b.QuerySelector(".cmd-title")?.TextContent.Trim() == "Chess").Click();

        Assert.Equal(GameType.Chess, pickedBoard);
        Assert.False(open);
    }

    [Fact]
    public void EscapeKey_ClosesPaletteFromModal()
    {
        bool open = true;
        var cut = Render<CommandPalette>(p => p
            .Add(c => c.IsOpen, true)
            .Add(c => c.IsOpenChanged, v => open = v));

        cut.Find(".cmd-backdrop").KeyDown("Escape");
        Assert.False(open);
    }
}
