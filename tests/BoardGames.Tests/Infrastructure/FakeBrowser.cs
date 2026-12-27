using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Infrastructure;

namespace BoardGames.Tests.Infrastructure;

/// <summary>
/// A stand-in browser for tests: <c>tttStorage</c> calls read and write <see cref="Local"/> and
/// <see cref="Session"/>, every other call is recorded in <see cref="Calls"/> and returns the default,
/// and <see cref="Unavailable"/> makes every call fail as if the circuit had gone.
/// </summary>
public sealed class FakeBrowser : IJSRuntime
{
    public Dictionary<string, string> Local { get; } = [];
    public Dictionary<string, string> Session { get; } = [];
    public List<(string Identifier, object?[] Args)> Calls { get; } = [];
    public bool Unavailable { get; set; }

    /// <summary>The browser's date for <c>tttStorage.today</c> (yyyy-mm-dd); null answers nothing.</summary>
    public string? Today { get; set; }

    /// <summary>The real <see cref="BrowserStorage"/>, talking to this fake browser.</summary>
    public IBrowserStorage Storage { get; }

    public FakeBrowser() => Storage = new BrowserStorage(this, NullLogger<BrowserStorage>.Instance);

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
        InvokeAsync<TValue>(identifier, CancellationToken.None, args);

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
    {
        args ??= [];
        if (Unavailable) throw new JSDisconnectedException("The circuit has gone.");
        Calls.Add((identifier, args));
        var store = args.Length > 0 && args[^1] as string == "session" ? Session : Local;
        object? result = null;
        switch (identifier)
        {
            case "tttStorage.tableKeys": result = Local.Keys.Where(k => k.StartsWith("bg_table_v1_", StringComparison.Ordinal)).ToArray(); break;
            case "tttStorage.getItem": result = store.GetValueOrDefault((string)args[0]!); break;
            case "tttStorage.setItem": store[(string)args[0]!] = (string)args[1]!; break;
            case "tttStorage.removeItem": store.Remove((string)args[0]!); break;
            case "tttStorage.today": result = Today; break;
        }
        return ValueTask.FromResult(result is TValue value ? value : default!);
    }
}
