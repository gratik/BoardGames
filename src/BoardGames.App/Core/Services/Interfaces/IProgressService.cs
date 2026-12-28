using BoardGames.App.Core.Challenges;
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

    Task<IReadOnlyList<Achievement>> RecordSharedGameAsync(GameType game, Outcome outcome, int moves, GameMode mode);

    /// <summary>Marks a tutorial finished and returns any achievements it unlocked.</summary>
    Task<IReadOnlyList<Achievement>> CompleteTutorialAsync(GameType game);

    /// <summary>Marks a puzzle solved and returns any achievements it unlocked.</summary>
    Task<IReadOnlyList<Achievement>> SolvePuzzleAsync(string puzzleId);

    /// <summary>Records the daily puzzle for <paramref name="day"/> solved (and the puzzle itself).</summary>
    Task<IReadOnlyList<Achievement>> SolveDailyAsync(DateOnly day, string puzzleId);

    /// <summary>Records a finished gauntlet's score and returns any achievements it unlocked.</summary>
    Task<IReadOnlyList<Achievement>> FinishGauntletAsync(int score);

    /// <summary>Adds a finished game against a computer personality to the tally between you.</summary>
    Task<IReadOnlyList<Achievement>> RecordRivalAsync(string rival, GameType game, Outcome outcome);

    /// <summary>Records the score in <paramref name="day"/>'s challenge; the first one stands.</summary>
    Task<IReadOnlyList<Achievement>> RecordChallengeAsync(DateOnly day, ChallengeScore score);

    /// <summary>Clears the per-game records (tutorials, puzzles, rivals and achievements are kept).</summary>
    Task ResetRecordsAsync();
}
