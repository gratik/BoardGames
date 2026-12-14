using System.Text.Json;
using Microsoft.JSInterop;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.App.Infrastructure;

/// <summary>
/// JS interop calls that never throw because the browser is out of reach. Sound, effects, the 3D
/// renderer and storage are all best-effort: the game must carry on when a call fails.
/// </summary>
public static class SafeJs
{
    /// <summary>
    /// True for the failures that mean "the browser couldn't do it": a script error, a call made while
    /// prerendering, a circuit that has disconnected or been disposed, a timed-out or cancelled call,
    /// or a result that couldn't be read back.
    /// </summary>
    public static bool IsUnavailable(Exception ex) =>
        ex is JSException or JSDisconnectedException or InvalidOperationException
            or OperationCanceledException or ObjectDisposedException or JsonException;

    /// <summary>Calls a JS function and ignores its result. Returns false if the call failed.</summary>
    public static async Task<bool> TryInvokeVoidAsync(this IJSRuntime js, string identifier, params object?[]? args)
    {
        try
        {
            await js.InvokeVoidAsync(identifier, args);
            return true;
        }
        catch (Exception ex) when (IsUnavailable(ex)) { return false; }
    }

    /// <summary>Calls a JS function and reads its result; <c>Available</c> is false if the call failed.</summary>
    public static async Task<BrowserRead<T>> TryInvokeAsync<T>(this IJSRuntime js, string identifier, params object?[]? args)
    {
        try { return new(true, await js.InvokeAsync<T>(identifier, args)); }
        catch (Exception ex) when (IsUnavailable(ex)) { return new(false, default); }
    }

    /// <summary>Calls a function on a JS module or object and ignores its result. Returns false if the call failed.</summary>
    public static async Task<bool> TryInvokeVoidAsync(this IJSObjectReference target, string identifier, params object?[]? args)
    {
        try
        {
            await target.InvokeVoidAsync(identifier, args);
            return true;
        }
        catch (Exception ex) when (IsUnavailable(ex)) { return false; }
    }
}
