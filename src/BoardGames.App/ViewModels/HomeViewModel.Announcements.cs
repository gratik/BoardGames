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
    // ── Screen-reader announcements ─────────────────────────────────

    /// <summary>The latest move, selection or result, read out by a polite live region.</summary>
    public string? Announcement { get; private set; }

    /// <summary>Escape on the board: drop the selected piece.</summary>
    public void ClearSelection()
    {
        if (SelectedSourceIndex is null && PendingPromotion is null) return;
        SelectedSourceIndex = null;
        ValidDestinations = null;
        PendingPromotion = null;
        Announcement = "Selection cleared.";
        NotifyStateChanged();
    }

    private void AnnounceSelection(int index)
    {
        var board = _engine.Board;
        var what = CellDescription.Describe(_engine.GameType, index, board.Size, board[index], board.GetPiece(index), board.GetCount(index));
        int n = ValidDestinations?.Count ?? 0;
        Announcement = $"Selected {what}. {(n == 1 ? "1 move" : $"{n} moves")}.";
    }

    private void AnnounceLastMove()
    {
        var notations = _engine.MoveNotations;
        if (notations.Count == 0)
        {
            Announcement = _engine.Result == GameResult.InProgress ? $"New game of {GameCatalog.DisplayName(SelectedGame)}." : null;
            return;
        }
        var mover = NameOf(_engine.MoveMovers[^1]);
        var text = $"{mover}: {notations[^1]}.";
        text += _engine.Result switch
        {
            var r when r.IsWin() => $" {NameOf(r.Winner())} wins{(_engine.ResultReason is { } why ? $" ({why})" : "")}.",
            GameResult.Draw => " It's a draw.",
            _ when Mode == GameMode.PvP => $" {NameOf(_engine.CurrentPlayer)} to move.",
            _ => _engine.CurrentPlayer == ViewerSide && Mode != GameMode.CvC ? " Your turn." : "",
        };
        Announcement = text;
    }

    public void ClearHint()
    {
        HintIndex = null;
        HintExplanation = null;
        NotifyStateChanged();
    }

    public void HandleVisualizationModeChanged(string mode)
    {
        VisualizationMode = mode;
        StepIndex = 0;
        StepPlay = false;
        NotifyStateChanged();
    }

    public void HandleStepIndexChanged(int index)
    {
        if (AiMoveEvaluations is null || AiMoveEvaluations.Count == 0) return;
        StepIndex = Math.Max(0, Math.Min(index, AiMoveEvaluations.Count - 1));
        NotifyStateChanged();
    }

    public void HandleStepPlayChanged(bool play)
    {
        StepPlay = play;
        if (play) StartStepPlayLoop();
        NotifyStateChanged();
    }

    private async void StartStepPlayLoop()
    {
        while (StepPlay && AiMoveEvaluations != null && StepIndex < AiMoveEvaluations.Count - 1)
        {
            await Task.Delay(700);
            if (!StepPlay) break;
            StepIndex++;
            NotifyStateChanged();
        }
        StepPlay = false;
        NotifyStateChanged();
    }

    // Only names typed in PvP are saved; in PvC/CvC the change lasts for this game only.
    public async Task SetPlayerXNameAsync(string name) { PlayerXName = name; if (Mode == GameMode.PvP) _customNames[Player.X] = name; await SavePlayerPrefsAsync(); NotifyStateChanged(); }
    public async Task SetPlayerONameAsync(string name) { PlayerOName = name; if (Mode == GameMode.PvP) _customNames[Player.O] = name; await SavePlayerPrefsAsync(); NotifyStateChanged(); }
    public async Task SetPlayerXColorAsync(string color) { PlayerXColor = color; await SavePlayerPrefsAsync(); NotifyStateChanged(); }
    public async Task SetPlayerOColorAsync(string color) { PlayerOColor = color; await SavePlayerPrefsAsync(); NotifyStateChanged(); }
    public void SetShowAiVisualization(bool value) { ShowAiVisualization = value; NotifyStateChanged(); }
}
