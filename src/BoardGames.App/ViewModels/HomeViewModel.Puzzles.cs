using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Tutorials;
using BoardGames.App.Core.Puzzles;
using BoardGames.App.Core.Progress;
using BoardGames.App.Infrastructure;
using System.Text.Json;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── Puzzles ─────────────────────────────────────────────────────

    private (GameMode Mode, Player Side, Difficulty Difficulty)? _beforePuzzle;
    private HashSet<string>? _solvedPuzzles;

    /// <summary>The puzzle being attempted, if any (against the Hard computer).</summary>
    public PuzzleSession? Puzzle { get; private set; }

    /// <summary>Whether the selected game has puzzles.</summary>
    public bool HasPuzzles => !IsOnline && PuzzleCatalog.For(SelectedGame).Count > 0;

    /// <summary>Ids of puzzles solved in this browser.</summary>
    public IReadOnlySet<string> SolvedPuzzles => _solvedPuzzles ?? [];

    /// <summary>Cells the hint or solution points at.</summary>
    public IReadOnlyList<int>? PuzzleSpotlight => Puzzle is { } p && !IsReplaying ? p.Spotlight : null;

    /// <summary>Opens the first unsolved puzzle of the selected game (the first one if all are solved).</summary>
    public async Task StartPuzzlesAsync()
    {
        await LoadSolvedPuzzlesAsync();
        var set = PuzzleCatalog.For(SelectedGame);
        int first = set.ToList().FindIndex(p => !SolvedPuzzles.Contains(p.Id));
        await StartPuzzleAsync(Math.Max(0, first));
    }

    /// <summary>Sets up puzzle <paramref name="index"/> of the selected game's set.</summary>
    public Task StartPuzzleAsync(int index) => StartPuzzleAsync(PuzzleCatalog.For(SelectedGame), index, isDaily: false);

    // ── Daily puzzle ─────────────────────────

    /// <summary>The player's date, from the browser (the server's clock may be in another time zone).</summary>
    public DateOnly Today { get; private set; } = DateOnly.FromDateTime(DateTime.Now);

    /// <summary>Today's puzzle: the same for everyone on the same date.</summary>
    public Puzzle DailyPuzzle => PuzzleCatalog.Daily(Today);

    public bool DailySolvedToday => Progress.DailiesSolved.Contains(Today);

    /// <summary>Days in a row the daily puzzle has been solved (today not solved yet doesn't break it).</summary>
    public int DailyStreak => Progress.DailyStreak(Today);

    private async Task LoadTodayAsync()
    {
        var read = await _js.TryInvokeAsync<string>("tttStorage.today");
        if (read.Value is { } text && DateOnly.TryParseExact(text, "yyyy-MM-dd", out var day)) Today = day;
    }

    /// <summary>Switches to today's puzzle's game and sets it up, as a set of one.</summary>
    public async Task StartDailyPuzzleAsync()
    {
        if (IsOnline) return;
        var daily = DailyPuzzle;
        if (SelectedGame != daily.Game) await HandleGameTypeChangedAsync(daily.Game);
        await StartPuzzleAsync([daily], 0, isDaily: true);
    }

    private async Task StartPuzzleAsync(IReadOnlyList<Puzzle> set, int index, bool isDaily)
    {
        if (IsOnline || index < 0 || index >= set.Count) return;
        await LoadSolvedPuzzlesAsync();
        EndTutorial();
        var puzzle = set[index];
        _beforePuzzle ??= (Mode, HumanSide, Difficulty);
        ShowLobby = false;
        Mode = GameMode.PvC;
        Difficulty = Difficulty.Hard;
        HumanSide = puzzle.Learner;
        _engine.HumanSide = puzzle.Learner;

        _cvcScheduler.Cancel();
        _cameraOverlay.Cancel();
        _resultPersisted = false;
        HintIndex = null;
        SelectedSourceIndex = null;
        PendingPromotion = null;
        ValidDestinations = null;
        HintExplanation = null;
        AiMoveEvaluations = null;
        ForkCells = null;
        BlockCells = null;
        DrawCells = null;

        Puzzle = new PuzzleSession(set, index, isDaily);
        await _engine.RestoreGame(puzzle.Game, Mode, Difficulty, BoardConfig, puzzle.SetupHistory);
        NotifyStateChanged();
    }

    public Task RetryPuzzleAsync() => Puzzle is { } p ? StartPuzzleAsync(p.Set, p.Index, p.IsDaily) : Task.CompletedTask;

    public Task NextPuzzleAsync() => Puzzle is { HasNext: true } p ? StartPuzzleAsync(p.Set, p.Index + 1, p.IsDaily) : Task.CompletedTask;

    public void ShowPuzzleHint()
    {
        Puzzle?.ShowHint();
        NotifyStateChanged();
    }

    public void ShowPuzzleSolution()
    {
        Puzzle?.ShowSolution();
        NotifyStateChanged();
    }

    /// <summary>Leaves the puzzles, puts the previous mode back and starts a normal game.</summary>
    public async Task ExitPuzzleAsync()
    {
        if (Puzzle is null) return;
        await StartNewGameAsync(); // ends the puzzle first
    }

    private void EndPuzzle()
    {
        if (Puzzle is null) return;
        Puzzle = null;
        if (_beforePuzzle is { } before)
        {
            Mode = before.Mode;
            HumanSide = before.Side;
            Difficulty = before.Difficulty;
            _engine.HumanSide = HumanSide;
        }
        _beforePuzzle = null;
    }

    private async Task LoadSolvedPuzzlesAsync()
    {
        if (_solvedPuzzles is not null) return;
        if (_progress is not null) await RefreshProgressAsync();
        _solvedPuzzles = [.. Progress.PuzzlesSolved];
    }

    private async Task MarkPuzzleSolvedAsync(PuzzleSession session)
    {
        var puzzle = session.Puzzle;
        _solvedPuzzles ??= [];
        if (session.IsDaily && !DailySolvedToday)
        {
            _solvedPuzzles.Add(puzzle.Id);
            if (_progress is not null) await AnnounceAsync(await _progress.SolveDailyAsync(Today, puzzle.Id)); // refreshes the streak
            return;
        }
        if (!_solvedPuzzles.Add(puzzle.Id)) return;
        if (_progress is not null) await AnnounceAsync(await _progress.SolvePuzzleAsync(puzzle.Id));
    }
}
