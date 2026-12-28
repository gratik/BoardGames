using BoardGames.App.Core.Challenges;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Personalities;
using BoardGames.App.Core.Progress;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.App.Infrastructure;

/// <summary>
/// Keeps <see cref="PlayerProgress"/> in <c>localStorage</c> under <c>bg_progress_v1</c>. Solved puzzles
/// saved before this service existed (<c>bg_puzzles_solved</c>) are folded in on first load. While the
/// browser can't be reached, progress is kept in memory.
/// </summary>
public sealed class LocalStorageProgressService(IBrowserStorage storage) : IProgressService
{
    public const string Key = "bg_progress_v1";
    private const string LegacyPuzzlesKey = "bg_puzzles_solved";

    private sealed class Stored
    {
        public Dictionary<GameType, GameRecord> Records { get; set; } = [];
        public HashSet<GameType> Tutorials { get; set; } = [];
        public HashSet<string> Puzzles { get; set; } = [];
        public Dictionary<string, DateTime> Unlocked { get; set; } = [];
        public HashSet<DateOnly> Dailies { get; set; } = [];
        public int GauntletsFinished { get; set; }
        public int? GauntletBest { get; set; }
        public Dictionary<string, RivalRecord> Rivals { get; set; } = [];
        public Dictionary<DateOnly, ChallengeScore> Challenges { get; set; } = [];
        public HashSet<string> Rewards { get; set; } = [];
    }

    private Stored? _data;

    public async Task<PlayerProgress> GetAsync() => Snapshot(await LoadAsync());

    public Task<IReadOnlyList<Achievement>> RecordGameAsync(GameType game, Outcome outcome, int moves, Difficulty difficulty, GameMode mode) =>
        RecordAsync(game, outcome, moves, difficulty, mode, GameCatalog.Cooperative(game));

    public Task<IReadOnlyList<Achievement>> RecordSharedGameAsync(GameType game, Outcome outcome, int moves, GameMode mode) =>
        RecordAsync(game, outcome, moves, Difficulty.Medium, mode, true);

    private Task<IReadOnlyList<Achievement>> RecordAsync(GameType game, Outcome outcome, int moves, Difficulty difficulty, GameMode mode, bool shared) =>
        UpdateAsync(d =>
        {
            var record = d.Records.GetValueOrDefault(game, GameRecord.Empty).With(outcome, moves, shared ? Difficulty.Medium : difficulty, mode);
            // Rated only against the computer: not online, and not patience, which has no one to beat.
            if (mode == GameMode.PvC && !shared && !GameCatalog.IsSolo(game)) record = record.Rated(outcome, difficulty);
            d.Records[game] = record;
        });

    public Task<IReadOnlyList<Achievement>> CompleteTutorialAsync(GameType game) => UpdateAsync(d => d.Tutorials.Add(game));

    public Task<IReadOnlyList<Achievement>> SolvePuzzleAsync(string puzzleId) => UpdateAsync(d => d.Puzzles.Add(puzzleId));

    public Task<IReadOnlyList<Achievement>> SolveDailyAsync(DateOnly day, string puzzleId) => UpdateAsync(d =>
    {
        d.Puzzles.Add(puzzleId);
        d.Dailies.Add(day);
    });

    public Task<IReadOnlyList<Achievement>> FinishGauntletAsync(int score) => UpdateAsync(d =>
    {
        d.GauntletsFinished++;
        d.GauntletBest = Math.Max(d.GauntletBest ?? 0, score);
    });

    public Task<IReadOnlyList<Achievement>> RecordRivalAsync(string rival, GameType game, Outcome outcome) =>
        UpdateAsync(d => d.Rivals[rival] = d.Rivals.GetValueOrDefault(rival, RivalRecord.Empty).With(game, outcome));

    public Task<IReadOnlyList<Achievement>> RecordChallengeAsync(DateOnly day, ChallengeScore score) =>
        UpdateAsync(d => d.Challenges.TryAdd(day, score));

    public async Task ResetRecordsAsync()
    {
        var data = await LoadAsync();
        data.Rewards.UnionWith(RewardCatalog.Earned(Snapshot(data)).Select(r => r.Id)); // what was earned stays earned
        data.Records.Clear();
        await SaveAsync(data);
    }

    private async Task<IReadOnlyList<Achievement>> UpdateAsync(Action<Stored> change)
    {
        var data = await LoadAsync();
        change(data);
        var earned = AchievementCatalog.NewlyEarned(Snapshot(data));
        foreach (var a in earned) data.Unlocked[a.Id] = DateTime.UtcNow;
        data.Rewards.UnionWith(RewardCatalog.Earned(Snapshot(data)).Select(r => r.Id));
        await SaveAsync(data);
        return earned;
    }

    private static PlayerProgress Snapshot(Stored d) =>
        new(new Dictionary<GameType, GameRecord>(d.Records), new HashSet<GameType>(d.Tutorials), new HashSet<string>(d.Puzzles),
            new Dictionary<string, DateTime>(d.Unlocked)) { DailiesSolved = new HashSet<DateOnly>(d.Dailies), GauntletsFinished = d.GauntletsFinished, GauntletBest = d.GauntletBest,
                Rivals = new Dictionary<string, RivalRecord>(d.Rivals),
                Challenges = new Dictionary<DateOnly, ChallengeScore>(d.Challenges), Rewards = new HashSet<string>(d.Rewards) };

    private async Task<Stored> LoadAsync()
    {
        if (_data is not null) return _data;
        var read = await storage.ReadJsonAsync<Stored>(Key); // a corrupt value reads as nothing: start afresh
        if (!read.Available) return new Stored(); // don't cache: try again once the browser is there
        var data = read.Value ?? new Stored();
        if (await storage.GetJsonAsync<HashSet<string>>(LegacyPuzzlesKey) is { } solved)
            data.Puzzles.UnionWith(solved);
        return _data = data;
    }

    private async Task SaveAsync(Stored data)
    {
        _data = data;
        await storage.WriteJsonAsync(Key, data);
    }
}
