using BoardGames.App.Core.Models;
using BoardGames.App.Core.Progress;

namespace BoardGames.App.Core.Services.Interfaces;

/// <summary>Stores per-game records, finished tutorials, solved puzzles and unlocked achievements.</summary>
public interface IProgressService
{
    /// <summary>The stored progress (loaded on first use).</summary>
    Task<PlayerProgress> GetAsync();

    /// <summary>Adds a finished game to its record and returns any achievements it unlocked.</summary>
    Task<IReadOnlyList<Achievement>> RecordGameAsync(GameType game, Outcome outcome, int moves, Difficulty difficulty, GameMode mode);

    /// <summary>Marks a tutorial finished and returns any achievements it unlocked.</summary>
    Task<IReadOnlyList<Achievement>> CompleteTutorialAsync(GameType game);

    /// <summary>Marks a puzzle solved and returns any achievements it unlocked.</summary>
    Task<IReadOnlyList<Achievement>> SolvePuzzleAsync(string puzzleId);

    /// <summary>Records the daily puzzle for <paramref name="day"/> solved (and the puzzle itself).</summary>
    Task<IReadOnlyList<Achievement>> SolveDailyAsync(DateOnly day, string puzzleId);

    /// <summary>Records a finished gauntlet's score and returns any achievements it unlocked.</summary>
    Task<IReadOnlyList<Achievement>> FinishGauntletAsync(int score);

    /// <summary>Clears the per-game records (tutorials, puzzles and achievements are kept).</summary>
    Task ResetRecordsAsync();
}
