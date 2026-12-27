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
    // ── Progress and achievements ───────────────────────────────────

    private readonly IProgressService? _progress;
    private readonly Queue<Achievement> _toasts = new();
    private bool _showingToasts;
    private const int ToastMs = 4500;

    /// <summary>Per-game records, tutorials, puzzles and achievements (empty until loaded).</summary>
    public PlayerProgress Progress { get; private set; } = PlayerProgress.Empty;

    /// <summary>The achievement being announced right now, if any.</summary>
    public Achievement? AchievementToast { get; private set; }

    /// <summary>Whether the achievements list is open.</summary>
    public bool ShowAchievements { get; private set; }

    public void ToggleAchievements()
    {
        ShowAchievements = !ShowAchievements;
        NotifyStateChanged();
    }

    public void DismissAchievementToast()
    {
        AchievementToast = null;
        NotifyStateChanged();
    }

    /// <summary>Clears this browser's per-game records.</summary>
    public async Task ResetRecordsAsync()
    {
        if (_progress is null) return;
        await _progress.ResetRecordsAsync();
        await RefreshProgressAsync();
        NotifyStateChanged();
    }

    private async Task RefreshProgressAsync()
    {
        if (_progress is null) return;
        try { Progress = await _progress.GetAsync(); }
        catch (Exception ex) { _logger.LogWarning(ex, "Unable to load progress."); }
    }

    /// <summary>Refreshes the progress and shows each newly unlocked achievement in turn.</summary>
    private async Task AnnounceAsync(IReadOnlyList<Achievement> earned)
    {
        await RefreshProgressAsync();
        foreach (var a in earned.Concat(NewRewards())) _toasts.Enqueue(a);
        if (_showingToasts || _toasts.Count == 0 || ResultHeld) return;
        _ = ShowToastsAsync(); // runs on after this move has been handled
    }

    private async Task ShowToastsAsync()
    {
        _showingToasts = true;
        try
        {
            while (_toasts.TryDequeue(out var next))
            {
                AchievementToast = next;
                NotifyStateChanged();
                await _js.TryInvokeVoidAsync("tttSound.play", "achievement", SelectedGame.ToString());
                if (!await DelayAsync(ToastMs)) return; // the page went away
                AchievementToast = null;
                NotifyStateChanged();
                if (!await DelayAsync(250)) return;
            }
        }
        finally { _showingToasts = false; }
    }
}
