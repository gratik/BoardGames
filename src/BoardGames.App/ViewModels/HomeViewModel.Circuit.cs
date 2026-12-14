using Microsoft.Extensions.Logging;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── The circuit: its dispatcher and lifetime ────────────────────
    //
    // The view model belongs to one Blazor circuit (one browser tab) and its state must only change on
    // that circuit's dispatcher. Work started here (clicks, awaited delays) already runs there: an await
    // resumes on the circuit's synchronisation context. Work that starts elsewhere (an online room's
    // events, raised on whichever circuit caused them) is handed over with DispatchAsync. Loops and
    // timers stop when the circuit goes away (_lifetime).

    private Func<Func<Task>, Task> _dispatch = work => work(); // inline until a page provides its dispatcher (tests, prerendering)
    private readonly CancellationTokenSource _lifetime = new();

    /// <summary>
    /// Gives the view model its circuit's dispatcher (a component's <c>InvokeAsync</c>), for work that
    /// arrives from outside the circuit.
    /// </summary>
    public void UseDispatcher(Func<Func<Task>, Task> dispatch) => _dispatch = dispatch;

    /// <summary>Runs <paramref name="work"/> on the circuit's dispatcher; failures are logged, never thrown.</summary>
    private async Task DispatchAsync(Func<Task> work)
    {
        if (_lifetime.IsCancellationRequested) return;
        try { await _dispatch(work); }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException) { } // the circuit has gone
        catch (Exception ex) { _logger.LogError(ex, "Work dispatched to the circuit failed."); }
    }

    private Task DispatchAsync(Action work) => DispatchAsync(() => { work(); return Task.CompletedTask; });

    /// <summary>A token for a loop: cancelled when its owner stops it or when the circuit goes away.</summary>
    private CancellationTokenSource NewLoopToken() => CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);

    /// <summary>Waits, unless the circuit goes away first (then returns false).</summary>
    private async Task<bool> DelayAsync(int ms)
    {
        try
        {
            await Task.Delay(ms, _lifetime.Token);
            return true;
        }
        catch (OperationCanceledException) { return false; }
    }
}
