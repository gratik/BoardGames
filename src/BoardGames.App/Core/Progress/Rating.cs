using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Progress;

/// <summary>
/// A rating for each game against the computer, Elo-style: it rises when you win and falls when you lose,
/// by more when the result is a surprise. Each difficulty plays as a fixed rating, so beating Hard counts
/// for more than beating Easy, and a new player's first games move the number quickly.
/// </summary>
public static class Rating
{
    /// <summary>Where everyone starts.</summary>
    public const int Start = 1000;

    /// <summary>Games after which the rating settles down (bigger steps before then).</summary>
    public const int Provisional = 10;

    /// <summary>The rating the computer plays at on each difficulty.</summary>
    public static int Computer(Difficulty difficulty) => difficulty switch
    {
        Difficulty.Easy => 800,
        Difficulty.Medium => 1200,
        _ => 1600,
    };

    /// <summary>The chance of beating an opponent rated <paramref name="opponent"/>, as the ratings see it.</summary>
    public static double Expected(int rating, int opponent) => 1 / (1 + Math.Pow(10, (opponent - rating) / 400.0));

    /// <summary>The rating after one more game against the computer on <paramref name="difficulty"/>.</summary>
    public static int After(int rating, int gamesRated, Difficulty difficulty, Outcome outcome)
    {
        double score = outcome switch { Outcome.Win => 1, Outcome.Draw => 0.5, _ => 0 };
        int k = gamesRated < Provisional ? 40 : 24;
        return Math.Max(100, (int)Math.Round(rating + k * (score - Expected(rating, Computer(difficulty)))));
    }
}
