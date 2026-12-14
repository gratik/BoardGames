using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.App.Infrastructure;

/// <summary>
/// <see cref="IBrowserStorage"/> over <c>tttStorage</c> in <c>wwwroot/js/localStorage.js</c>. The only
/// place that talks to the browser's storage: failures are caught and logged here, once.
/// </summary>
public sealed class BrowserStorage(IJSRuntime js, ILogger<BrowserStorage> logger) : IBrowserStorage
{
    private static string AreaName(StorageArea area) => area == StorageArea.Session ? "session" : "local";

    public async Task<BrowserRead<string>> ReadAsync(string key, StorageArea area = StorageArea.Local)
    {
        try { return new(true, await js.InvokeAsync<string?>("tttStorage.getItem", key, AreaName(area))); }
        catch (Exception ex) when (SafeJs.IsUnavailable(ex))
        {
            LogUnavailable(ex, "read", key, area);
            return new(false, null);
        }
    }

    public async Task<BrowserRead<T>> ReadJsonAsync<T>(string key, StorageArea area = StorageArea.Local)
    {
        var read = await ReadAsync(key, area);
        if (string.IsNullOrWhiteSpace(read.Value)) return new(read.Available, default);
        try { return new(true, JsonSerializer.Deserialize<T>(read.Value)); }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            logger.LogWarning(ex, "Stored {Area} value {Key} isn't valid JSON for {Type}; removing it.", area, key, typeof(T).Name);
            await RemoveAsync(key, area);
            return new(true, default);
        }
    }

    public Task<bool> WriteAsync(string key, string value, StorageArea area = StorageArea.Local) =>
        CallAsync("tttStorage.setItem", "write", key, area, key, value, AreaName(area));

    public Task<bool> WriteJsonAsync<T>(string key, T value, StorageArea area = StorageArea.Local) =>
        WriteAsync(key, JsonSerializer.Serialize(value), area);

    public Task<bool> RemoveAsync(string key, StorageArea area = StorageArea.Local) =>
        CallAsync("tttStorage.removeItem", "remove", key, area, key, AreaName(area));

    private async Task<bool> CallAsync(string identifier, string action, string key, StorageArea area, params object?[] args)
    {
        try
        {
            await js.InvokeVoidAsync(identifier, args);
            return true;
        }
        catch (Exception ex) when (SafeJs.IsUnavailable(ex))
        {
            LogUnavailable(ex, action, key, area);
            return false;
        }
    }

    // A script error (storage full or blocked) is worth a warning; prerendering or a closed tab is routine.
    private void LogUnavailable(Exception ex, string action, string key, StorageArea area)
    {
        if (ex is JSException)
            logger.LogWarning(ex, "Couldn't {Action} {Area} storage key {Key}.", action, area, key);
        else
            logger.LogDebug("Couldn't {Action} {Area} storage key {Key}: {Reason}", action, area, key, ex.GetType().Name);
    }
}
