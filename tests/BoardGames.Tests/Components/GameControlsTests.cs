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
}
