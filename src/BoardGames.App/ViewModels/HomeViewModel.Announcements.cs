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
        var notations = ShownNotations;
        if (notations.Count == 0)
        {
            Announcement = _engine.Result == GameResult.InProgress ? $"New game of {GameCatalog.DisplayName(SelectedGame)}." : null;
            return;
        }
        var mover = NameOf(_engine.MoveMovers[^1]);
        var text = $"{mover}: {notations[^1]}.";
        text += _engine.Result switch
        {
            _ when ResultHeld => "",
            var r when r.IsWin() => $" {ResultTitle}{(_engine.ResultReason is { } why ? $" ({why})" : "")}.",
            GameResult.SharedLoss => $" {ResultTitle}",
            GameResult.Draw => " It's a draw.",
            _ when Show is not null => "", // the show's own panel says who is to act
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
        StopStepPlay();
        StepPlay = false;
        NotifyStateChanged();
    }

    public void HandleStepIndexChanged(int index)
    {
        if (AiMoveEvaluations is null || AiMoveEvaluations.Count == 0) return;
        StepIndex = Math.Max(0, Math.Min(index, AiMoveEvaluations.Count - 1));
        NotifyStateChanged();
    }

    private CancellationTokenSource? _stepPlayCts;
    private const int StepPlayMs = 700;

    public void HandleStepPlayChanged(bool play)
    {
        StopStepPlay(); // Play pressed twice must not start a second loop
        StepPlay = play;
        if (play) _ = StepThroughAsync(_stepPlayCts = NewLoopToken());
        NotifyStateChanged();
    }

    private void StopStepPlay()
    {
        var cts = _stepPlayCts;
        _stepPlayCts = null;
        cts?.Cancel();
    }

    // Steps through the computer's candidate moves; runs on the circuit (started from a click).
    private async Task StepThroughAsync(CancellationTokenSource cts)
    {
        try
        {
            while (AiMoveEvaluations is { } moves && StepIndex < moves.Count - 1)
            {
                await Task.Delay(StepPlayMs, cts.Token);
                StepIndex++;
                NotifyStateChanged();
            }
        }
        catch (OperationCanceledException) { return; } // paused, restarted, or the page went away
        finally
        {
            if (ReferenceEquals(_stepPlayCts, cts)) _stepPlayCts = null;
            cts.Dispose();
        }
        StepPlay = false; // reached the last move
        NotifyStateChanged();
    }

    // Only names typed in PvP are saved; in PvC/CvC the change lasts for this game only.
    // A box left empty isn't a chosen name: the game's default (White, Blue, Player X…) comes back next game.
    public async Task SetPlayerXNameAsync(string name) => await SetPvpNameAsync(Player.X, name);
    public async Task SetPlayerONameAsync(string name) => await SetPvpNameAsync(Player.O, name);

    private async Task SetPvpNameAsync(Player side, string name)
    {
        if (side == Player.X) PlayerXName = name; else PlayerOName = name;
        if (Mode == GameMode.PvP)
        {
            if (string.IsNullOrWhiteSpace(name)) _customNames.Remove(side); else _customNames[side] = name;
        }
        await SavePlayerPrefsAsync();
        NotifyStateChanged();
    }

    public async Task SetPlayerXColorAsync(string color) { PlayerXColor = color; RefreshPvpNames(); await SavePlayerPrefsAsync(); NotifyStateChanged(); }
    public async Task SetPlayerOColorAsync(string color) { PlayerOColor = color; RefreshPvpNames(); await SavePlayerPrefsAsync(); NotifyStateChanged(); }
    /// <summary>Turns AI visuals on or off, showing (or clearing) the scores for the position at once.</summary>
    public void SetShowAiVisualization(bool value)
    {
        ShowAiVisualization = value;
        RefreshAiEvaluations();
        NotifyStateChanged();
    }
}
