using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Handles scheduling and cancellation of AI moves for CvC and PvC modes.
/// </summary>
public sealed class CvcScheduler : IDisposable
{
    private readonly ILogger<CvcScheduler>? _logger;
    private CancellationTokenSource? _cts;
    private Func<Task>? _held;

    /// <summary>
    /// While paused nothing runs: the next scheduled action is held, and <see cref="Resume"/> runs it.
    /// A move already being played finishes, and the one it schedules is held.
    /// </summary>
    public bool IsPaused { get; private set; }

    public CvcScheduler(ILogger<CvcScheduler>? logger = null)
    {
        _logger = logger;
    }

    public void Schedule(int delayMs, Func<Task> action)
    {
        Cancel();
        if (IsPaused)
        {
            _held = action;
            return;
        }
        _cts = new CancellationTokenSource();
        _held = action;
        // Fire-and-forget: we now handle potential exceptions via the logger in ExecuteAfterDelayAsync.
        _ = ExecuteAfterDelayAsync(delayMs, _cts.Token, action);
    }

    public void Cancel()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
        _held = null;
    }

    /// <summary>Stops the clock: whatever was about to run is held until <see cref="Resume"/>.</summary>
    public void Pause()
    {
        if (IsPaused) return;
        var held = _held;
        Cancel();
        _held = held;
        IsPaused = true;
    }

    /// <summary>Carries on: runs the held action after <paramref name="delayMs"/>. Returns false if nothing was waiting.</summary>
    public bool Resume(int delayMs = 300)
    {
        IsPaused = false;
        if (_held is not { } held) return false;
        Schedule(delayMs, held);
        return true;
    }

    /// <summary>Forgets a pause (a new game, another mode), without running anything.</summary>
    public void ClearPause() => IsPaused = false;

    private async Task ExecuteAfterDelayAsync(int delayMs, CancellationToken token, Func<Task> action)
    {
        try
        {
            await Task.Delay(delayMs, token);
            if (!token.IsCancellationRequested)
            {
                if (ReferenceEquals(_held, action)) _held = null; // it's running now, not waiting
                await action();
            }
        }
        catch (OperationCanceledException)
        {
            // Normal cancellation, no-op
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Scheduled CvC move failed with an exception.");
        }
    }

    public void Dispose() => Cancel();
}
