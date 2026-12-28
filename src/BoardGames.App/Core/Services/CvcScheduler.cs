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
    // The page, a timer and a move just finished can all call at the same moment.
    private readonly Lock _gate = new();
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
        CancellationToken token;
        CancellationTokenSource? last;
        lock (_gate)
        {
            last = Take();
            _held = action;
            if (IsPaused) token = default;
            else token = (_cts = new CancellationTokenSource()).Token;
        }
        Stop(last);
        // Fire-and-forget: we now handle potential exceptions via the logger in ExecuteAfterDelayAsync.
        if (token.CanBeCanceled) _ = ExecuteAfterDelayAsync(delayMs, token, action);
    }

    public void Cancel()
    {
        CancellationTokenSource? last;
        lock (_gate) last = Take();
        Stop(last);
    }

    /// <summary>Forgets what was scheduled and hands over its token source, so that only one caller ever stops it.</summary>
    private CancellationTokenSource? Take()
    {
        var last = _cts;
        _cts = null;
        _held = null;
        return last;
    }

    // Outside the lock: cancelling can run whatever waits for the token at once.
    private static void Stop(CancellationTokenSource? last)
    {
        last?.Cancel();
        last?.Dispose();
    }

    /// <summary>Stops the clock: whatever was about to run is held until <see cref="Resume"/>.</summary>
    public void Pause()
    {
        CancellationTokenSource? last;
        lock (_gate)
        {
            if (IsPaused) return;
            var held = _held;
            last = Take();
            _held = held;
            IsPaused = true;
        }
        Stop(last);
    }

    /// <summary>Carries on: runs the held action after <paramref name="delayMs"/>. Returns false if nothing was waiting.</summary>
    public bool Resume(int delayMs = 300)
    {
        Func<Task>? held;
        lock (_gate)
        {
            IsPaused = false;
            held = _held;
        }
        if (held is null) return false;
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
                lock (_gate) if (ReferenceEquals(_held, action)) _held = null; // it's running now, not waiting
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
