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

    public CvcScheduler(ILogger<CvcScheduler>? logger = null)
    {
        _logger = logger;
    }

    public void Schedule(int delayMs, Func<Task> action)
    {
        Cancel();
        _cts = new CancellationTokenSource();
        // Fire-and-forget: we now handle potential exceptions via the logger in ExecuteAfterDelayAsync.
        _ = ExecuteAfterDelayAsync(delayMs, _cts.Token, action);
    }

    public void Cancel()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    private async Task ExecuteAfterDelayAsync(int delayMs, CancellationToken token, Func<Task> action)
    {
        try
        {
            await Task.Delay(delayMs, token);
            if (!token.IsCancellationRequested)
            {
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
