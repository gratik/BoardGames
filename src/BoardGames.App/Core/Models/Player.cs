namespace BoardGames.App.Core.Models;

/// <summary>Identifies whose turn it is or who won.</summary>
public enum Player
{
    /// <summary>No player — empty cell.</summary>
    None = 0,
    /// <summary>Player X.</summary>
    X = 1,
    /// <summary>Player O.</summary>
    O = 2,
    /// <summary>Third player (games for more than two, e.g. Chinese Checkers).</summary>
    P3 = 3,
    /// <summary>Fourth player.</summary>
    P4 = 4,
    /// <summary>Fifth player.</summary>
    P5 = 5,
    /// <summary>Sixth player.</summary>
    P6 = 6
}
