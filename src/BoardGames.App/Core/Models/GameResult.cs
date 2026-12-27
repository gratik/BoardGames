namespace BoardGames.App.Core.Models;

/// <summary>Represents the outcome of a completed or in-progress game.</summary>
public enum GameResult
{
    /// <summary>The game is still in progress.</summary>
    InProgress,
    /// <summary>Player X has won.</summary>
    XWins,
    /// <summary>Player O has won.</summary>
    OWins,
    /// <summary>The game ended in a draw.</summary>
    Draw,
    /// <summary>The third player has won (games for more than two).</summary>
    P3Wins,
    /// <summary>The fourth player has won.</summary>
    P4Wins,
    /// <summary>The fifth player has won.</summary>
    P5Wins,
    /// <summary>The sixth player has won.</summary>
    P6Wins,
    SharedWin,
    SharedLoss
}
