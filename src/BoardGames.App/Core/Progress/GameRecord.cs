using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Progress;

/// <summary>How a game you played ended, from your side.</summary>
public enum Outcome { Win, Loss, Draw }

/// <summary>
/// Your record in one game (against the computer or online; hot-seat and computer-vs-computer games
/// aren't yours to win or lose).
/// </summary>
public sealed record GameRecord(
    int Wins = 0,
    int Losses = 0,
    int Draws = 0,
    int Streak = 0,
    int BestStreak = 0,
    int? FastestWin = null,
    int HardWins = 0)
{
    /// <summary>Your rating in this game against the computer (<see cref="Progress.Rating"/>), or null before your first rated game.</summary>
    public int? Rating { get; init; }

    /// <summary>The highest <see cref="Rating"/> reached.</summary>
    public int BestRating { get; init; }

    /// <summary>Games against the computer that counted towards the rating.</summary>
    public int RatedGames { get; init; }

    /// <summary>The record with its rating moved for one more game against the computer.</summary>
    public GameRecord Rated(Outcome outcome, Difficulty difficulty)
    {
        int next = Progress.Rating.After(Rating ?? Progress.Rating.Start, RatedGames, difficulty, outcome);
        return this with { Rating = next, BestRating = Math.Max(BestRating, next), RatedGames = RatedGames + 1 };
    }

    public int Played => Wins + Losses + Draws;

    /// <summary>Wins as a whole percentage of games played (0 when none).</summary>
    public int WinRate => Played == 0 ? 0 : (int)Math.Round(100.0 * Wins / Played);

    public static readonly GameRecord Empty = new();

    /// <summary>The record after one more game ending in <paramref name="outcome"/> after <paramref name="moves"/> moves.</summary>
    public GameRecord With(Outcome outcome, int moves, Difficulty difficulty, GameMode mode) => outcome switch
    {
        Outcome.Win => this with
        {
            Wins = Wins + 1,
            Streak = Streak + 1,
            BestStreak = Math.Max(BestStreak, Streak + 1),
            FastestWin = FastestWin is { } f ? Math.Min(f, moves) : moves,
            HardWins = HardWins + (mode == GameMode.PvC && difficulty == Difficulty.Hard ? 1 : 0),
        },
        Outcome.Loss => this with { Losses = Losses + 1, Streak = 0 },
        _ => this with { Draws = Draws + 1 }, // a draw doesn't break a winning streak
    };
}
