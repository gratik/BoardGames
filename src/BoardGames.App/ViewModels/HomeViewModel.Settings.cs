using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Tutorials;
using BoardGames.App.Core.Puzzles;
using BoardGames.App.Core.Progress;
using System.Text.Json;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── Sound, help, perspective and graphics settings ──────────────

    public bool IsPerspective { get; private set; }
    public int PerspectiveRotationX { get; private set; } = 45;
    public int PerspectiveRotationZ { get; private set; } = -35;
    public int PerspectiveSpacing { get; private set; } = -140;
    public bool Muted { get; private set; }
    public bool ShowHelp { get; private set; }

    public async Task InitializeMuteAsync()
    {
        try
        {
            var mutedStr = await _js.InvokeAsync<string>("localStorage.getItem", "ttt_muted");
            Muted = mutedStr?.ToLowerInvariant() == "true";
        }
        catch { }
    }

    public async Task ToggleMuteAsync()
    {
        Muted = !Muted;
        try
        {
            await _js.InvokeVoidAsync("localStorage.setItem", "ttt_muted", Muted.ToString().ToLowerInvariant());
            await _js.InvokeVoidAsync("bgAmbience.refresh");
            await _js.InvokeVoidAsync("bgMusic.refresh");
        }
        catch { }
        NotifyStateChanged();
    }

    public void ToggleHelp()
    {
        ShowHelp = !ShowHelp;
        NotifyStateChanged();
    }

    public void HandlePerspectiveToggled(bool value)
    {
        IsPerspective = value;
        NotifyStateChanged();
    }

    public void HandlePerspectiveRotationXChanged(int value)
    {
        PerspectiveRotationX = value;
        NotifyStateChanged();
    }

    public void HandlePerspectiveRotationZChanged(int value)
    {
        PerspectiveRotationZ = value;
        NotifyStateChanged();
    }

    public void HandlePerspectiveSpacingChanged(int value)
    {
        PerspectiveSpacing = value;
        NotifyStateChanged();
    }

    public void HandlePerspectiveReset()
    {
        PerspectiveRotationX = 45;
        PerspectiveRotationZ = -35;
        PerspectiveSpacing = -140;
        NotifyStateChanged();
    }

    /// <summary>3D quality switches (saved in the browser).</summary>
    public GraphicsSettings Graphics { get; private set; } = new();

    public async Task SetGraphicsAsync(GraphicsSettings graphics)
    {
        // A new palette brings its own player colours (they can still be changed afterwards).
        if (graphics.Palette != Graphics.Palette)
        {
            (PlayerXColor, PlayerOColor) = Palettes.PlayerColours(graphics.Palette);
            await SavePlayerPrefsAsync();
        }
        Graphics = graphics;
        await ApplyMotionAndPaletteAsync();
        NotifyStateChanged();
        try { await _js.InvokeVoidAsync("localStorage.setItem", "ttt_graphics", JsonSerializer.Serialize(graphics)); }
        catch { }
    }

    /// <summary>Shown for a few seconds after automatic quality turned something off.</summary>
    public string? QualityNotice { get; private set; }

    /// <summary>
    /// The renderer measured a low frame rate and turned <paramref name="step"/> off
    /// (<c>highQuality</c>, <c>effects</c> or <c>shadows</c>): save it and say so.
    /// </summary>
    public async Task LowerGraphicsAsync(string step)
    {
        if (!Graphics.AutoQuality) return;
        var (next, what) = step switch
        {
            "highQuality" when Graphics.HighQuality => (Graphics with { HighQuality = false }, "high quality"),
            "effects" when Graphics.Effects => (Graphics with { Effects = false }, "particles and effects"),
            "shadows" when Graphics.Shadows => (Graphics with { Shadows = false }, "shadows"),
            _ => ((GraphicsSettings?)null, ""),
        };
        if (next is null) return;
        await SetGraphicsAsync(next);
        var notice = QualityNotice = $"The board was running slowly, so {what} turned off. You can change this under 3D graphics.";
        NotifyStateChanged();
        _ = HideQualityNoticeAsync(notice);
    }

    public void DismissQualityNotice()
    {
        QualityNotice = null;
        NotifyStateChanged();
    }

    private async Task HideQualityNoticeAsync(string notice)
    {
        await Task.Delay(7000);
        if (QualityNotice != notice) return;
        QualityNotice = null;
        NotifyStateChanged();
    }

    private async Task LoadGraphicsAsync()
    {
        try
        {
            var json = await _js.InvokeAsync<string>("localStorage.getItem", "ttt_graphics");
            if (!string.IsNullOrWhiteSpace(json) && JsonSerializer.Deserialize<GraphicsSettings>(json) is { } saved)
                Graphics = saved;
            else if (await _js.InvokeAsync<bool>("tttEffects.prefersReducedMotion"))
                Graphics = Graphics with { ReduceMotion = true }; // first visit: follow the system setting
        }
        catch { }
        await ApplyMotionAndPaletteAsync();
    }

    /// <summary>Page-wide classes for the palette and reduced motion (CSS animations, focus rings).</summary>
    private async Task ApplyMotionAndPaletteAsync()
    {
        try { await _js.InvokeVoidAsync("tttEffects.setPageMode", Graphics.Palette, Graphics.ReduceMotion); }
        catch (Exception ex) when (ex is JSException or InvalidOperationException or TaskCanceledException) { }
    }
}
