using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.App.Infrastructure;

/// <summary>
/// Persists game statistics in the browser's <c>localStorage</c> (through <see cref="IBrowserStorage"/>).
/// Stats are stored per <see cref="GameMode"/> as JSON under keys prefixed with <c>ttt_stats_</c>; while
/// the browser can't be reached they are kept in memory.
/// </summary>
public sealed class LocalStorageStatsService : IStatsService
{
    private readonly IBrowserStorage _storage;
    private readonly Dictionary<GameMode, GameStats> _cache = new();

    /// <summary>Initialises a new instance backed by the browser's storage.</summary>
    public LocalStorageStatsService(IBrowserStorage storage)
    {
        _storage = storage;
        foreach (GameMode mode in Enum.GetValues<GameMode>())
            _cache[mode] = GameStats.Empty;
    }

    /// <inheritdoc/>
    public async Task<GameStats> GetStatsAsync(GameMode mode)
    {
        // Nothing stored (or a corrupt value, which storage removes): keep what this visit has counted.
        if (await _storage.GetJsonAsync<GameStats>(Key(mode)) is { } stats)
            _cache[mode] = stats;
        return _cache[mode];
    }

    /// <inheritdoc/>
    public async Task IncrementWinAsync(GameMode mode) => await SaveAsync(mode, (await GetStatsAsync(mode)).WithWin());

    /// <inheritdoc/>
    public async Task IncrementLossAsync(GameMode mode) => await SaveAsync(mode, (await GetStatsAsync(mode)).WithLoss());

    /// <inheritdoc/>
    public async Task IncrementDrawAsync(GameMode mode) => await SaveAsync(mode, (await GetStatsAsync(mode)).WithDraw());

    /// <inheritdoc/>
    public async Task ResetAllAsync()
    {
        foreach (GameMode mode in Enum.GetValues<GameMode>())
        {
            _cache[mode] = GameStats.Empty;
            await _storage.RemoveAsync(Key(mode));
        }
    }

    private async Task SaveAsync(GameMode mode, GameStats stats)
    {
        _cache[mode] = stats;
        await _storage.WriteJsonAsync(Key(mode), stats);
    }

    private static string Key(GameMode mode) => $"ttt_stats_{mode}";
}
