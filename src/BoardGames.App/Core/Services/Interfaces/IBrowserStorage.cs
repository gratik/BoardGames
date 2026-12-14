namespace BoardGames.App.Core.Services.Interfaces;

/// <summary>Which of the browser's stores to use.</summary>
public enum StorageArea
{
    /// <summary><c>localStorage</c>: kept across visits, shared by every tab.</summary>
    Local,

    /// <summary><c>sessionStorage</c>: this tab only, kept across a refresh.</summary>
    Session,
}

/// <summary>
/// What a read from the browser found. <see cref="Available"/> is false when the browser couldn't be
/// asked (prerendering, the circuit has gone, storage is blocked); <see cref="Value"/> is then the default.
/// </summary>
public readonly record struct BrowserRead<T>(bool Available, T? Value);

/// <summary>
/// The browser's <c>localStorage</c> and <c>sessionStorage</c>, used through JS interop. Nothing here
/// throws: a browser that can't be reached reads as nothing and ignores writes (and says so in the log),
/// and a stored value that isn't valid JSON is logged and removed.
/// </summary>
public interface IBrowserStorage
{
    /// <summary>Reads a string; <c>Value</c> is null when nothing is stored under <paramref name="key"/>.</summary>
    Task<BrowserRead<string>> ReadAsync(string key, StorageArea area = StorageArea.Local);

    /// <summary>Reads and deserialises JSON; <c>Value</c> is the default when nothing (valid) is stored.</summary>
    Task<BrowserRead<T>> ReadJsonAsync<T>(string key, StorageArea area = StorageArea.Local);

    /// <summary>Stores a string. Returns false if the browser couldn't be reached.</summary>
    Task<bool> WriteAsync(string key, string value, StorageArea area = StorageArea.Local);

    /// <summary>Stores <paramref name="value"/> as JSON. Returns false if the browser couldn't be reached.</summary>
    Task<bool> WriteJsonAsync<T>(string key, T value, StorageArea area = StorageArea.Local);

    /// <summary>Removes a key. Returns false if the browser couldn't be reached.</summary>
    Task<bool> RemoveAsync(string key, StorageArea area = StorageArea.Local);
}

/// <summary>Shortcuts for callers that don't need to know whether the browser was reachable.</summary>
public static class BrowserStorageExtensions
{
    /// <summary>The stored string, or null when there is none or the browser couldn't be reached.</summary>
    public static async Task<string?> GetAsync(this IBrowserStorage storage, string key, StorageArea area = StorageArea.Local) =>
        (await storage.ReadAsync(key, area)).Value;

    /// <summary>The stored value, or the default when there is none, it is corrupt, or the browser couldn't be reached.</summary>
    public static async Task<T?> GetJsonAsync<T>(this IBrowserStorage storage, string key, StorageArea area = StorageArea.Local) =>
        (await storage.ReadJsonAsync<T>(key, area)).Value;
}
