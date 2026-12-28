using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Infrastructure;
using BoardGames.App.Core.Tutorials;
using BoardGames.App.Core.Puzzles;
using BoardGames.App.Core.Progress;
using System.Text.Json;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── Computer moves and the CvC loop ─────────────────────────────

    /// <summary>True when the computer should make the next move.</summary>
    private bool IsAiTurn => _engine.Result == GameResult.InProgress && Show is null
        && (Mode == GameMode.CvC || (Mode == GameMode.PvC && _engine.CurrentPlayer != HumanSide
            && !SelectedGame.WaitingForDeal(_engine.Board)));

    public string CameraOverlayClass => _cameraOverlay.ShowCameraFlash ? "active flash" : _cameraOverlay.ShowVictoryHold ? "active hold" : string.Empty;
    public bool CameraOverlayActive => _cameraOverlay.ShowCameraFlash || _cameraOverlay.ShowVictoryHold;
    public string? CameraCueMessage => _cameraOverlay.CueMessage;
    public string? CameraOverlayText => _cameraOverlay.OverlayText;

    private int _cvcMoveDelay = 600;
    private bool _dramaticWinPending;

    /// <summary>The wait before a computer's move: the usual one, or longer where the rules ask for time to follow it.</summary>
    private int ComputerPause(int usual) =>
        _engine.Rules is BoardGames.App.Core.Interfaces.IPacedPlay paced ? Math.Max(usual, paced.PauseBeforeComputer(_engine.Board)) : usual;

    private const int CvcStartDelay = 600;
    private const int CvcMinDelay = 30;
    private const double CvcDecayFactor = 0.75;
    private const int CameraFlashDurationMs = 1400;
    private const int VictoryHoldDurationMs = 1000;
    private const int DramaticHoldBonusMs = 600;

    /// <summary>Sets the computer to move after this long; in a hosted game, the host keeps the time instead.</summary>
    private void ScheduleComputer(int delayMs)
    {
        if (Show is not null) ScheduleShow();
        else _cvcScheduler.Schedule(delayMs, TriggerAiMoveWithIndicatorAsync);
    }

    private async Task TriggerAiMoveWithIndicatorAsync()
    {
        if (!IsAiTurn) return;
        
        IsAiThinking = true;
        NotifyStateChanged();
        
        try
        {
            // In a puzzle the computer plays the reply that spoils a wrong move, when there is one.
            if (Puzzle?.Defend(_engine) is { } defence) await _engine.HumanMove(defence.From, defence.To);
            else if (!await _engine.TakeComputerTurn())
            {
                Announcement = MoveProblem;
                if (IsWatchingTv) ScheduleNextTvGame("The computer couldn't move: moved on");
            }
        }
        finally
        {
            IsAiThinking = false;
            NotifyStateChanged();
        }
    }

    /// <summary>Whether computer-vs-computer play (or CvC TV) is paused.</summary>
    public bool CvcPaused => _cvcScheduler.IsPaused;

    /// <summary>Computer-vs-computer play, or CvC TV, can be paused: moves and the next game wait until resumed.</summary>
    public bool CanPauseCvc => Mode == GameMode.CvC || IsWatchingTv;

    /// <summary>
    /// Pauses the computers, or sets them going again. While paused the board can be looked at, replayed
    /// and undone; on resuming, play carries on from whatever is on the board.
    /// </summary>
    public void ToggleCvcPause()
    {
        if (!CanPauseCvc) return;
        if (_cvcScheduler.IsPaused)
        {
            _sinceLastMove.Restart();
            if (!_cvcScheduler.Resume() && _engine.Result == GameResult.InProgress)
                ScheduleComputer(300);
            Announcement = "Resumed.";
        }
        else
        {
            _cvcScheduler.Pause();
            Announcement = "Paused. Press Resume to carry on.";
        }
        NotifyStateChanged();
    }

    /// <summary>Stops a finished game's confetti, so it doesn't fall on the next one.</summary>
    private Task StopConfettiAsync() => _js.TryInvokeVoidAsync("tttEffects.stopConfetti");

    private void ScheduleCvcRestart(bool dramaticHold = false)
    {
        int pauseMs = Math.Max(120, _cvcMoveDelay * 3);
        if (dramaticHold) pauseMs += DramaticHoldBonusMs;
        if (Show is not null) pauseMs = Math.Max(pauseMs, 9000); // time to read the scores and the good-night
        _cvcScheduler.Cancel();
        _cameraOverlay.Cancel();
        _cvcScheduler.Schedule(pauseMs, async () =>
        {
            if (Mode != GameMode.CvC) return;
            _resultPersisted = false;
            CancelReview();
            _cameraOverlay.Reset(); // the last game's result note goes with it
            await StopConfettiAsync();
            AssignAiNamesIfNeeded();
            await _engine.StartGame(SelectedGame, GameMode.CvC, Difficulty, BoardConfig);
            NotifyStateChanged();
            ScheduleComputer(_cvcMoveDelay);
        });
        _dramaticWinPending = false;
    }

    private bool TryTriggerForkHighlight(Player player)
    {
        if (!HasForkOpportunity(player)) return false;
        _dramaticWinPending = true;
        _cameraOverlay.TriggerFlash("Strategic fork", $"{GetPlayerLabel(player)} is creating a fork", CameraFlashDurationMs, NotifyStateChanged);
        return true;
    }
}
