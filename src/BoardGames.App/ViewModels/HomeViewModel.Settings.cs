using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Tutorials;
using BoardGames.App.Core.Puzzles;
using BoardGames.App.Core.Progress;
using BoardGames.App.Infrastructure;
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
        var muted = await _storage.GetAsync("ttt_muted");
        Muted = muted?.ToLowerInvariant() == "true";
    }

    public async Task ToggleMuteAsync()
    {
        Muted = !Muted;
        await _storage.WriteAsync("ttt_muted", Muted.ToString().ToLowerInvariant());
        await _js.TryInvokeVoidAsync("bgAmbience.refresh");
        await _js.TryInvokeVoidAsync("bgMusic.refresh");
        NotifyStateChanged();
    }

    public void ToggleHelp()
    {
        ShowHelp = !ShowHelp;
        HelpTab = HelpTab.Rules;
        HelpGame = null;
        NotifyStateChanged();
    }

    /// <summary>Which page the help dialog opens on: a game's rules or its history.</summary>
    public HelpTab HelpTab { get; private set; }

    /// <summary>The game the help dialog opens on, when not the one being played (a tour stop's history).</summary>
    public GameType? HelpGame { get; private set; }

    /// <summary>Opens the help dialog on <paramref name="game"/>'s history page.</summary>
    public void OpenHistory(GameType game)
    {
        ShowHelp = true;
        HelpTab = HelpTab.History;
        HelpGame = game;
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
        bool commentaryChanged = graphics.Commentary != Graphics.Commentary;
        Graphics = graphics;
        if (commentaryChanged)
        {
            _commentedMoves = _engine.MoveNotations.Count - 1; // on: describe the last move now (nothing taken: it's old news)
            UpdateCommentary();
        }
        await ApplyMotionAndPaletteAsync();
        NotifyStateChanged();
        await _storage.WriteJsonAsync("ttt_graphics", graphics);
    }

    /// <summary>Shown for a few seconds after automatic quality turned something off.</summary>
    public string? QualityNotice { get; private set; }

    /// <summary>The 3D quality tier currently active in the renderer (photo, standard, or simple).</summary>
    public string ActiveQualityTier { get; private set; } = "";

    /// <summary>Why automatic detection picked <see cref="ActiveQualityTier"/>, when applicable.</summary>
    public string ActiveQualityReason { get; private set; } = "";

    public void SetActiveQualityTier(string tier, string reason)
    {
        if (ActiveQualityTier == tier && ActiveQualityReason == reason) return;
        ActiveQualityTier = tier;
        ActiveQualityReason = reason;
        NotifyStateChanged();
    }

    /// <summary>
    /// The renderer measured a low frame rate and turned <paramref name="step"/> off
    /// (<c>highQuality</c>, <c>effects</c>, <c>shadows</c>, <c>quality:standard</c> or <c>quality:simple</c>): save it and say so.
    /// </summary>
    public async Task LowerGraphicsAsync(string step)
    {
        if (!Graphics.AutoQuality) return;
        var (next, what) = step switch
        {
            "highQuality" when Graphics.HighQuality => (Graphics with { HighQuality = false }, "high quality"),
            "quality:standard" when Graphics.Quality != GraphicsQuality.Standard => (Graphics with { Quality = GraphicsQuality.Standard }, "photorealistic 3D"),
            "effects" when Graphics.Effects => (Graphics with { Effects = false }, "particles and effects"),
            "shadows" when Graphics.Shadows => (Graphics with { Shadows = false }, "shadows"),
            "quality:simple" when Graphics.Quality != GraphicsQuality.Simple => (Graphics with { Quality = GraphicsQuality.Simple }, "standard 3D"),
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
        if (!await DelayAsync(7000) || QualityNotice != notice) return;
        QualityNotice = null;
        NotifyStateChanged();
    }

    private async Task LoadGraphicsAsync()
    {
        if (await _storage.GetJsonAsync<GraphicsSettings>("ttt_graphics") is { } saved)
            Graphics = saved;
        else if ((await _js.TryInvokeAsync<bool>("tttEffects.prefersReducedMotion")).Value)
            Graphics = Graphics with { ReduceMotion = true }; // first visit: follow the system setting
        await ApplyMotionAndPaletteAsync();
    }

    /// <summary>Page-wide classes for the palette and reduced motion (CSS animations, focus rings).</summary>
    private async Task ApplyMotionAndPaletteAsync()
    {
        await _js.TryInvokeVoidAsync("tttEffects.setPageMode", Graphics.Palette, Graphics.ReduceMotion);
    }
}
