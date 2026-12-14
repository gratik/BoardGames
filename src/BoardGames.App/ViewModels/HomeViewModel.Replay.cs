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
    // ── Replay ──────────────────────────────────────────────────────

    /// <summary>Number of moves shown while replaying; null when showing the live game.</summary>
    public int? ReplayIndex { get; private set; }
    public bool IsReplaying => ReplayIndex.HasValue;
    public Board? ReplayBoard { get; private set; }
    public Player? ReplayToMove { get; private set; }
    public bool ReplayPlaying => _replayCts is not null;
    private CancellationTokenSource? _replayCts;
    private const int ReplayStepMs = 900;

    /// <summary>Show the position after <paramref name="moves"/> moves (the full count returns to live play).</summary>
    public void ReplayGoTo(int moves)
    {
        int total = _engine.MoveHistory.Count;
        moves = Math.Clamp(moves, 0, total);
        if (moves == total)
        {
            ExitReplay();
            return;
        }
        ReplayIndex = moves;
        (var board, var toMove) = _engine.GetPositionAfter(moves);
        ReplayBoard = board;
        ReplayToMove = toMove;
        HintIndex = null;
        SelectedSourceIndex = null;
        PendingPromotion = null;
        ValidDestinations = null;
        HoveredValidDestinations = null;
        NotifyStateChanged();
    }

    public void ReplayStep(int delta) => ReplayGoTo((ReplayIndex ?? _engine.MoveHistory.Count) + delta);

    public void ExitReplay()
    {
        StopReplayPlayback();
        if (ReplayIndex is null) return;
        ReplayIndex = null;
        ReplayBoard = null;
        ReplayToMove = null;
        NotifyStateChanged();
    }

    /// <summary>Plays the game back from the start (or from the current replay position).</summary>
    public void ToggleReplayPlayback()
    {
        if (_replayCts is not null)
        {
            StopReplayPlayback();
            NotifyStateChanged();
            return;
        }
        if (!IsReplaying) ReplayGoTo(0);
        var cts = _replayCts = NewLoopToken();
        NotifyStateChanged();
        _ = PlayBackAsync(cts);
    }

    // Runs on the circuit: started from a click, each await resumes on the circuit's dispatcher.
    private async Task PlayBackAsync(CancellationTokenSource cts)
    {
        try
        {
            while (IsReplaying)
            {
                await Task.Delay(ReplayStepMs, cts.Token);
                ReplayStep(+1);
            }
        }
        catch (OperationCanceledException) { } // paused, a new move, or the page went away
        catch (Exception ex) { _logger.LogError(ex, "Replay playback failed."); }
        finally
        {
            if (ReferenceEquals(_replayCts, cts)) { _replayCts = null; NotifyStateChanged(); }
            cts.Dispose();
        }
    }

    private void StopReplayPlayback()
    {
        var cts = _replayCts;
        _replayCts = null;
        cts?.Cancel();
    }
}
