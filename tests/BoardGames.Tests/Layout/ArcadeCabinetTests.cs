using Bunit;
using BoardGames.App.Components.Layout;
using BoardGames.App.Core.Handhelds;

namespace BoardGames.Tests.Layout;

public class ArcadeCabinetTests : BunitContext
{
    public ArcadeCabinetTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void EmbedUrl_AppendsEmbedFlagSafely()
    {
        Assert.Equal("/handhelds/index.html?game=pie-noon&embed=1", ArcadeCabinet.BuildEmbedUrl("/handhelds/index.html?game=pie-noon"));
        Assert.Equal("/vectrex/index.html?embed=1", ArcadeCabinet.BuildEmbedUrl("/vectrex/index.html"));
        Assert.Equal("/vectrex/index.html?embed=1", ArcadeCabinet.BuildEmbedUrl("/vectrex/index.html?embed=1"));
    }

    [Fact]
    public void RendersHardenedIframe_AndShelfCounter()
    {
        var game = HandheldCatalog.Vectrex[0];
        var cut = Render<ArcadeCabinet>(p => p.Add(c => c.Game, game));

        var frame = cut.Find("iframe.cabinet-frame");
        Assert.Contains("allow-scripts", frame.GetAttribute("sandbox"));
        Assert.Equal("no-referrer", frame.GetAttribute("referrerpolicy"));
        Assert.Equal($"1 / {HandheldCatalog.Vectrex.Count}", cut.Find(".cabinet-index").TextContent.Trim());
    }

    [Fact]
    public void PrevAndNext_WrapAroundShelf()
    {
        Handheld? switched = null;
        var first = HandheldCatalog.Tabletops[0];
        var cut = Render<ArcadeCabinet>(p => p
            .Add(c => c.Game, first)
            .Add(c => c.OnSwitch, h => switched = h));

        cut.Find("button[aria-label='Previous game']").Click();
        Assert.Equal(HandheldCatalog.Tabletops[^1].Id, switched?.Id);

        cut.Find("button[aria-label='Next game']").Click();
        Assert.Equal(HandheldCatalog.Tabletops[1].Id, switched?.Id);
    }

    [Fact]
    public void Random_SwitchesToAnotherArcadeGame()
    {
        Handheld? switched = null;
        var game = HandheldCatalog.All[0];
        var cut = Render<ArcadeCabinet>(p => p
            .Add(c => c.Game, game)
            .Add(c => c.OnSwitch, h => switched = h));

        cut.Find("button[aria-label='Random game']").Click();
        Assert.NotNull(switched);
        Assert.NotEqual(game.Id, switched!.Id);
    }

    [Fact]
    public void BackButton_CallsOnClose()
    {
        bool closed = false;
        var cut = Render<ArcadeCabinet>(p => p
            .Add(c => c.Game, HandheldCatalog.All[0])
            .Add(c => c.OnClose, () => closed = true));

        cut.Find(".cab-back").Click();
        Assert.True(closed);
    }
}
