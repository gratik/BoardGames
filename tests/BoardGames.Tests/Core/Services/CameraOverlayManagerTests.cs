using System;
using System.Threading.Tasks;
using BoardGames.App.Core.Services;
using Xunit;

public class CameraOverlayManagerTests
{
    /// <summary>
    /// Waits for a timer-driven change, up to 5 s. A fixed short delay failed now and then when the
    /// computer-player tests running alongside kept the thread pool busy.
    /// </summary>
    private static async Task WaitUntil(Func<bool> condition)
    {
        for (int waited = 0; waited < 5000 && !condition(); waited += 20) await Task.Delay(20);
    }

    [Fact]
    public async Task TriggerFlash_SetsAndClearsState()
    {
        var overlay = new CameraOverlayManager();
        overlay.TriggerFlash("flash!", "cue", 50, () => { });
        Assert.True(overlay.ShowCameraFlash);
        Assert.Equal("flash!", overlay.OverlayText);
        Assert.Equal("cue", overlay.CueMessage);
        await WaitUntil(() => !overlay.ShowCameraFlash);
        Assert.False(overlay.ShowCameraFlash);
        Assert.Null(overlay.OverlayText);
    }

    [Fact]
    public async Task ShowVictory_SetsAndClearsState()
    {
        var overlay = new CameraOverlayManager();
        overlay.ShowVictory("victory!", "cue", 50, () => { });
        Assert.True(overlay.ShowVictoryHold);
        Assert.Equal("victory!", overlay.OverlayText);
        Assert.Equal("cue", overlay.CueMessage);
        await WaitUntil(() => !overlay.ShowVictoryHold);
        Assert.False(overlay.ShowVictoryHold);
        Assert.Null(overlay.OverlayText);
    }

    [Fact]
    public void SetCueMessage_UpdatesCue()
    {
        var overlay = new CameraOverlayManager();
        bool stateChanged = false;
        overlay.SetCueMessage("new cue", () => stateChanged = true);
        Assert.Equal("new cue", overlay.CueMessage);
        Assert.True(stateChanged);
    }

    [Fact]
    public void Cancel_ResetsState()
    {
        var overlay = new CameraOverlayManager();
        overlay.TriggerFlash("flash", "cue", 100, () => { });
        overlay.Cancel();
        Assert.False(overlay.ShowCameraFlash);
        Assert.False(overlay.ShowVictoryHold);
        Assert.Null(overlay.OverlayText);
    }
}
