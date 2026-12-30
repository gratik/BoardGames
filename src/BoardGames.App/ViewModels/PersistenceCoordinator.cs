using BoardGames.App.Core.Models;
using BoardGames.App.Core.Progress;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Infrastructure;

namespace BoardGames.App.ViewModels;

/// <summary>
/// Owns browser persistence for player preferences, saved game snapshots, and result/rating tracking
/// for <see cref="HomeViewModel"/>.
/// </summary>
internal sealed class PersistenceCoordinator
{
    public const string PlayerPrefsKey = "ttt_player_prefs";
    public const string GameStateKey = "ttt_game_state";

    private readonly IBrowserStorage _storage;
    private readonly IStatsService _statsService;
    private readonly IProgressService? _progress;

    public PersistenceCoordinator(
        IBrowserStorage storage,
        IStatsService statsService,
        IProgressService? progress)
    {
        _storage = storage;
        _statsService = statsService;
        _progress = progress;
    }

    public bool ResultPersisted { get; set; }
    public HomeViewModel.RatingChange? LastRating { get; private set; }

    public Task SavePlayerPrefsAsync(Dictionary<string, string> prefs) =>
        _storage.WriteJsonAsync(PlayerPrefsKey, prefs);

    public Task<Dictionary<string, string>?> LoadPlayerPrefsAsync() =>
        _storage.GetJsonAsync<Dictionary<string, string>>(PlayerPrefsKey);

    public Task SaveGameStateAsync<TState>(TState state) =>
        _storage.WriteJsonAsync(GameStateKey, state);

    public Task<TState?> LoadGameStateAsync<TState>() =>
        _storage.GetJsonAsync<TState>(GameStateKey);

    public async Task PersistResultAsync(
        IGameEngine engine,
        GameType selectedGame,
        GameMode mode,
        Difficulty difficulty,
        Player humanSide,
        Player seat,
        bool isSolo,
        bool skipStatsAndRecords,
        PlayerProgress progressSnapshot,
        string? rivalId,
        Func<Task<PlayerProgress>> refreshProgressAsync,
        Func<IReadOnlyList<Achievement>, Task> announceAsync)
    {
        if (ResultPersisted || skipStatsAndRecords) return;
        ResultPersisted = true;
        if (mode == GameMode.Online && seat == Player.None) return; // spectators only watch

        // PvC stats are from the human's point of view; PvP/CvC keep X as the reference side.
        var reference = mode == GameMode.PvC ? humanSide : mode == GameMode.Online ? seat : Player.X;
        // Patience isn't played against anyone, so it stays out of the vs-computer tallies; its own record (below) keeps the deals solved.
        if (!isSolo && !(mode == GameMode.CvC && engine.Result.IsShared()))
        {
            switch (engine.Result)
            {
                case GameResult.Draw: await _statsService.IncrementDrawAsync(mode); break;
                case GameResult.SharedLoss: await _statsService.IncrementLossAsync(mode); break;
                case GameResult.SharedWin:
                case var _ when engine.WonBy(reference): await _statsService.IncrementWinAsync(mode); break;
                case var r when r.IsWin(): await _statsService.IncrementLossAsync(mode); break;
            }
        }

        // A local crew shares one browser record. Online, each seated person records the result.
        if (_progress is not null && (mode is GameMode.PvC or GameMode.Online || mode == GameMode.PvP && engine.Result.IsShared()))
        {
            var outcome = engine.Result == GameResult.Draw ? Outcome.Draw : engine.WonBy(reference) ? Outcome.Win : Outcome.Loss;
            // A solved deal is no win over the computer, whatever the hint level: no "beat it on Hard" credit.
            int? before = progressSnapshot.RecordFor(selectedGame).Rating;
            var earned = engine.Result.IsShared() && selectedGame == GameType.OrchardEcho
                ? await _progress.RecordSharedGameAsync(selectedGame, outcome, engine.MoveHistory.Count, mode)
                : await _progress.RecordGameAsync(selectedGame, outcome, engine.MoveHistory.Count, isSolo ? Difficulty.Medium : difficulty, mode);
            var updated = await refreshProgressAsync();
            var record = updated.RecordFor(selectedGame);
            // Only a game that was rated moves it (not online, not patience).
            LastRating = !engine.Result.IsShared() && record.Rating is int after && record.RatedGames > 0 && (before is null || mode == GameMode.PvC)
                ? new HomeViewModel.RatingChange(selectedGame, engine.MoveHistory.Count, after, after - (before ?? Rating.Start))
                : null;
            await announceAsync(earned);
            if (rivalId is not null) await announceAsync(await _progress.RecordRivalAsync(rivalId, selectedGame, outcome));
        }
    }
}
