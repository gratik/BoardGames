using Bunit;
using BoardGames.App.Components.Game;

namespace BoardGames.Tests.Components;

public class SoundControlsTests : BunitContext
{
    public SoundControlsTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.Setup<int>("bgAudio.watch", _ => true).SetResult(1);
    }

    [Fact]
    public void ShowsAToggleAndVolumeForMusicEffectsAndAmbience()
    {
        var cut = Render<SoundControls>();
        Assert.Equal(3, cut.FindAll(".sound-toggle").Count);
        Assert.Equal(["Music volume", "Sound effects volume", "Ambience volume"],
            cut.FindAll(".sound-volume").Select(v => v.GetAttribute("aria-label") ?? "").ToArray());
        Assert.All(cut.FindAll(".sound-toggle"), t => Assert.Equal("true", t.GetAttribute("aria-pressed")));
    }

    [Fact]
    public void TogglingMusic_TellsTheBrowser_AndShowsItIsOff()
    {
        var cut = Render<SoundControls>();
        cut.FindAll(".sound-toggle")[0].Click();

        Assert.Equal("false", cut.FindAll(".sound-toggle")[0].GetAttribute("aria-pressed"));
        Assert.Contains("Music off", cut.Find(".now-playing").TextContent);
        Assert.True(cut.Find(".sound-skip").HasAttribute("disabled"));
        Assert.Equal(false, JSInterop.VerifyInvoke("bgAudio.setMusic").Arguments.Single());
    }

    [Fact]
    public void Volume_IsSentAsAFraction()
    {
        var cut = Render<SoundControls>();
        cut.FindAll(".sound-volume")[1].Input("40");
        Assert.Equal(0.4, (double)JSInterop.VerifyInvoke("bgAudio.setEffectsVolume").Arguments.Single()!, 3);
    }

    [Fact]
    public void ShowsTheTrackPlaying_AndMutedNote()
    {
        var cut = Render<SoundControls>(p => p.Add(c => c.Muted, true));
        cut.InvokeAsync(() => cut.Instance.OnMusicChanged("Prelude for the King", null));
        Assert.Equal("Prelude for the King", cut.Find(".now-playing").TextContent);
        Assert.NotNull(cut.Find(".sound-muted-note"));
    }
}
