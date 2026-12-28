using BoardGames.App.Infrastructure;
using BoardGames.App.Core.Models;

namespace BoardGames.App.ViewModels;

/// <summary>One finished (or abandoned) game on CvC TV, for the scoreboard.</summary>
/// <param name="Game">The game played.</param>
/// <param name="Outcome">"Ada wins", "A draw" or "Too long: moved on".</param>
public sealed record TvResult(GameType Game, string Outcome);

public sealed partial class HomeViewModel
{
    // ── CvC TV: computer-vs-computer games one after another, across every game ──

    /// <summary>The pause between moves on TV, the same for every game so it stays watchable (tests shorten it).</summary>
    internal int TvMoveDelayMs { get; set; } = 450;

    /// <summary>How long a finished game stays on screen before the next one (tests shorten it).</summary>
    internal int TvBetweenGamesMs { get; set; } = 4000;

    /// <summary>Moves after which a game is left unfinished, so no channel gets stuck on a long one.</summary>
    internal int TvMoveCap { get; set; } = 300;

    /// <summary>How many recent results the scoreboard keeps.</summary>
    private const int TvResultsKept = 6;

    private readonly List<TvResult> _tvResults = [];
    private readonly Queue<GameType> _tvLineup = new();
    private Random _tvRandom = new();
    private (GameMode Mode, GameType Game, int Size, int Variant, bool Is3D, int Players, Difficulty Difficulty) _beforeTv;

    /// <summary>True while CvC TV is playing.</summary>
    public bool IsWatchingTv { get; private set; }

    /// <summary>How many games have been on since TV was switched on (counting the one playing).</summary>
    public int TvGameNumber { get; private set; }

    /// <summary>The latest results, newest first.</summary>
    public IReadOnlyList<TvResult> TvResults => _tvResults;

    /// <summary>For tests: a seeded shuffle, so the order of games is known.</summary>
    internal void SeedTv(int seed) => _tvRandom = new Random(seed);

    /// <summary>For tests: the only games TV may put on (null: every game).</summary>
    internal IReadOnlyList<GameType>? TvGames { get; set; }

    /// <summary>Switches TV on: computer against computer, a different game each time, until stopped.</summary>
    public async Task StartTvAsync()
    {
        if (IsWatchingTv || IsOnline) return;
        EndTutorial();
        EndPuzzle();
        CancelReview();
        ExitReplay();
        _beforeTv = (Mode, SelectedGame, BoardSize, Variant, Is3D, PlayerCount, Difficulty);
        LocalSeries = null;
        IsWatchingTv = true;
        TvGameNumber = 0;
        _tvResults.Clear();
        _tvLineup.Clear();
        ShowLobby = false;
        Mode = GameMode.CvC;
        Difficulty = Difficulty.Medium; // quick to move, and fairly even
        await NextTvGameAsync();
        await _js.TryInvokeVoidAsync("scrollTo", 0, 0); // the start screen may have been scrolled down
    }

    /// <summary>Switches TV off and brings back your own saved game (or the start screen).</summary>
    public async Task StopTvAsync()
    {
        if (!IsWatchingTv) return;
        EndTv();
        await StopConfettiAsync();
        (Mode, SelectedGame, BoardSize, Variant, Is3D, PlayerCount, Difficulty) = _beforeTv;
        await LoadGameStateAsync();
        AssignAiNamesIfNeeded();
        if (_engine.MoveHistory.Count == 0) await _engine.StartGame(SelectedGame, Mode, Difficulty, BoardConfig);
        ShowLobby = true;
        NotifyStateChanged();
    }

    /// <summary>
    /// Leaves TV without putting anything back: the player chose something else (another game, mode or
    /// a new game), which takes over from here.
    /// </summary>
    private void EndTv()
    {
        if (!IsWatchingTv) return;
        IsWatchingTv = false;
        _cvcScheduler.Cancel();
        _cvcScheduler.ClearPause();
        _cameraOverlay.Reset();
    }

    /// <summary>The next game in a shuffled lineup of every game; each comes round once before any repeats.</summary>
    private GameType NextTvGameType()
    {
        if (_tvLineup.Count == 0)
        {
            var all = (TvGames ?? GameCatalog.All.Select(g => g.Type)).Where(t => t != SelectedGame || TvGameNumber == 0).ToArray();
            _tvRandom.Shuffle(all);
            foreach (var t in all) _tvLineup.Enqueue(t);
        }
        return _tvLineup.Dequeue();
    }

    private async Task NextTvGameAsync()
    {
        if (!IsWatchingTv) return;
        CancelReview();
        var type = NextTvGameType();
        var game = GameCatalog.Get(type);
        SelectedGame = type;
        Variant = 0;
        BoardSize = game.BoardSize;
        Is3D = false;
        PlayerCount = game.SupportedPlayerCounts.Where(n => n <= 4).DefaultIfEmpty(2).Max(); // a full table is livelier
        TvGameNumber++;
        _resultPersisted = true; // TV games are nobody's: never in the stats or records
        _cvcMoveDelay = TvMoveDelayMs;
        _cameraOverlay.Reset();
        await StopConfettiAsync();
        AssignAiNamesIfNeeded();
        await _engine.StartGame(SelectedGame, GameMode.CvC, Difficulty, BoardConfig);
        Announcement = $"Now playing: {game.Name}.";
        NotifyStateChanged();
        ScheduleComputer(_cvcMoveDelay);
    }

    /// <summary>A TV game is over (or too long to watch): note it on the scoreboard and line up the next.</summary>
    private void ScheduleNextTvGame(string outcome)
    {
        _tvResults.Insert(0, new TvResult(SelectedGame, outcome));
        if (_tvResults.Count > TvResultsKept) _tvResults.RemoveAt(_tvResults.Count - 1);
        _cvcScheduler.Cancel();
        _cameraOverlay.SetCueMessage($"{outcome}. Next game shortly", NotifyStateChanged);
        _cvcScheduler.Schedule(TvBetweenGamesMs, NextTvGameAsync);
        NotifyStateChanged();
    }
}
