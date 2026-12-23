using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Interfaces;

/// <summary>A round against the clock: whose it is, how long it lasts, and the move that ends it when time is up.</summary>
/// <param name="Key">Tells this round from any other, so its clock can be found again after the page is reloaded.</param>
public readonly record struct TimedRound(string Key, Player Player, int Seconds, int From, int To);

/// <summary>
/// Rules where a player has a stretch of time to make as many moves as they like (Letter Maze against the
/// sand timer). The page of the player whose round it is keeps the time, and plays the round's last move
/// when it runs out, so replays are exact.
/// </summary>
public interface ITimedRounds
{
    /// <summary>The round now running, or null when nobody is being timed.</summary>
    TimedRound? RoundNow(Board board);
}
