using Bunit;
using Microsoft.AspNetCore.Components;
using BoardGames.App.Components.Game;

namespace BoardGames.Tests.Components;

public class GameControlsTests : BunitContext
{
    // Game button tests moved to MainLayoutTests.cs since they are now in the top bar.

    [Fact]
    public void PaletteSelect_OffersEveryPalette_AndReportsTheChoice()
    {
        GraphicsSettings? changed = null;
        var cut = Render<GameControls>(p => p
            .Add(c => c.Graphics, new GraphicsSettings())
            .Add(c => c.OnGraphicsChanged, (GraphicsSettings g) => changed = g));

        var select = cut.Find(".palette-select");
        Assert.Equal(Palettes.All.Count, select.QuerySelectorAll("option").Length);
        select.Change(Palettes.ColourBlind);

        Assert.Equal(Palettes.ColourBlind, changed?.Palette);
    }

    [Fact]
    public void ReduceMotion_Toggle_ReportsTheChoice()
    {
        GraphicsSettings? changed = null;
        var cut = Render<GameControls>(p => p
            .Add(c => c.Graphics, new GraphicsSettings())
            .Add(c => c.OnGraphicsChanged, (GraphicsSettings g) => changed = g));

        cut.Find(".reduce-motion-toggle").Change(true);

        Assert.True(changed?.ReduceMotion);
    }

    [Fact]
    public void EveryPalette_HasDistinctPlayerColours()
    {
        foreach (var (id, _) in Palettes.All)
        {
            var (x, o) = Palettes.PlayerColours(id);
            Assert.NotEqual(x, o);
        }
        Assert.Equal(("#1976d2", "#d32f2f"), Palettes.PlayerColours(Palettes.Standard));
    }

    [Fact]
    public void AutoQuality_Toggle_ReportsTheChoice()
    {
        GraphicsSettings? changed = null;
        var cut = Render<GameControls>(p => p
            .Add(c => c.Graphics, new GraphicsSettings())
            .Add(c => c.OnGraphicsChanged, (GraphicsSettings g) => changed = g));

        Assert.True(cut.Find(".auto-quality-toggle").HasAttribute("checked"));
        cut.Find(".auto-quality-toggle").Change(false);

        Assert.False(changed?.AutoQuality);
    }

    [Fact]
    public void QualitySelect_OffersEveryTier_AndReportsTheChoice()
    {
        GraphicsSettings? changed = null;
        var cut = Render<GameControls>(p => p
            .Add(c => c.Graphics, new GraphicsSettings())
            .Add(c => c.OnGraphicsChanged, (GraphicsSettings g) => changed = g));

        var select = cut.Find(".quality-tier-select");
        Assert.Equal(GraphicsQuality.All.Count, select.QuerySelectorAll("option").Length);
        select.Change(GraphicsQuality.Photo);

        Assert.Equal(GraphicsQuality.Photo, changed?.Quality);
    }

    [Fact]
    public void ExtraPlayers_HaveTheirOwnNameAndColourEditors()
    {
        PlayerInfo? changed = null;
        var cut = Render<GameControls>(p => p
            .Add(c => c.ExtraPlayers, [new PlayerInfo(Player.P3, "Player 3", "#2e9d4f"), new PlayerInfo(Player.P4, "Player 4", "#e0a800")])
            .Add(c => c.OnExtraPlayerChanged, (PlayerInfo info) => changed = info));

        Assert.Equal(2, cut.FindAll(".extra-player").Count);
        cut.Find("#player-3-name").Input("Cat");
        Assert.Equal(new PlayerInfo(Player.P3, "Cat", "#2e9d4f"), changed);
        cut.Find("#player-4-color").Input("#000000");
        Assert.Equal(new PlayerInfo(Player.P4, "Player 4", "#000000"), changed);
    }
}
