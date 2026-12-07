using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Progress;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.App.Infrastructure;

/// <summary>
/// Keeps <see cref="PlayerProgress"/> in <c>localStorage</c> under <c>bg_progress_v1</c>. Solved puzzles
/// saved before this service existed (<c>bg_puzzles_solved</c>) are folded in on first load.
/// </summary>
public sealed class LocalStorageProgressService(IJSRuntime js, ILogger<LocalStorageProgressService> logger) : IProgressService
{
    public const string Key = "bg_progress_v1";
    private const string LegacyPuzzlesKey = "bg_puzzles_solved";

    private sealed class Stored
    {
        public Dictionary<GameType, GameRecord> Records { get; set; } = [];
        public HashSet<GameType> Tutorials { get; set; } = [];
        public HashSet<string> Puzzles { get; set; } = [];
        public Dictionary<string, DateTime> Unlocked { get; set; } = [];
    }

    private Stored? _data;

    public async Task<PlayerProgress> GetAsync() => Snapshot(await LoadAsync());

    public Task<IReadOnlyList<Achievement>> RecordGameAsync(GameType game, Outcome outcome, int moves, Difficulty difficulty, GameMode mode) =>
        UpdateAsync(d => d.Records[game] = d.Records.GetValueOrDefault(game, GameRecord.Empty).With(outcome, moves, difficulty, mode));

    public Task<IReadOnlyList<Achievement>> CompleteTutorialAsync(GameType game) => UpdateAsync(d => d.Tutorials.Add(game));

    public Task<IReadOnlyList<Achievement>> SolvePuzzleAsync(string puzzleId) => UpdateAsync(d => d.Puzzles.Add(puzzleId));

    public async Task ResetRecordsAsync()
    {
        var data = await LoadAsync();
        data.Records.Clear();
        await SaveAsync(data);
    }

    private async Task<IReadOnlyList<Achievement>> UpdateAsync(Action<Stored> change)
    {
        var data = await LoadAsync();
        change(data);
        var earned = AchievementCatalog.NewlyEarned(Snapshot(data));
        foreach (var a in earned) data.Unlocked[a.Id] = DateTime.UtcNow;
        await SaveAsync(data);
        return earned;
    }

    private static PlayerProgress Snapshot(Stored d) =>
        new(new Dictionary<GameType, GameRecord>(d.Records), new HashSet<GameType>(d.Tutorials), new HashSet<string>(d.Puzzles),
            new Dictionary<string, DateTime>(d.Unlocked));

    private async Task<Stored> LoadAsync()
    {
        if (_data is not null) return _data;
        var data = new Stored();
        try
        {
            var json = await js.InvokeAsync<string?>("tttStorage.getItem", Key);
            if (!string.IsNullOrEmpty(json)) data = JsonSerializer.Deserialize<Stored>(json) ?? new Stored();
            var legacy = await js.InvokeAsync<string?>("tttStorage.getItem", LegacyPuzzlesKey);
            if (!string.IsNullOrEmpty(legacy) && JsonSerializer.Deserialize<HashSet<string>>(legacy) is { } solved)
                data.Puzzles.UnionWith(solved);
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Corrupted progress payload; starting afresh.");
        }
        catch (Exception ex) when (ex is JSException or InvalidOperationException)
        {
            logger.LogWarning(ex, "Unable to read progress from localStorage; keeping it in memory.");
            return data; // don't cache: try again once JS is available
        }
        return _data = data;
    }

    private async Task SaveAsync(Stored data)
    {
        _data = data;
        try { await js.InvokeVoidAsync("tttStorage.setItem", Key, JsonSerializer.Serialize(data)); }
        catch (Exception ex) when (ex is JSException or InvalidOperationException)
        {
            logger.LogWarning(ex, "Unable to save progress; keeping it in memory.");
        }
    }
}
