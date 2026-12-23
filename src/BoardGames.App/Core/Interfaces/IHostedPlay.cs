using System;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Interfaces;

/// <summary>A move the show makes by itself: after this long in the same position, unless someone acts first.</summary>
public readonly record struct HostMove(int DelayMs, int From, int To);

/// <summary>
/// Rules for a game run by a host against the clock, where anyone may act at any moment (a quiz show's
/// buzzers). Everything is still a move, so replays are exact: time running out, the next question, and a
/// buzz, which carries its seat and how long it took. Whoever runs the game (the page, or the online room)
/// keeps the time: it plays <see cref="NextHostMove"/> when it falls due, computers' buzzes included, so
/// the ordinary computer turn is never used.
///
/// The engine's current player means little here. While the buzzers are open it is just the first player.
/// </summary>
public interface IHostedPlay : IGameRules
{
    /// <summary>Who runs the show: the name on the moves nobody at the table made.</summary>
    string HostName { get; }

    /// <summary>Whose move <paramref name="from"/> is in this position, or <see cref="Player.None"/> for the host's own.</summary>
    Player SeatOf(Board board, int from);

    /// <summary>The next thing to happen if no person acts, or null to wait for them.</summary>
    /// <param name="computer">Each seat's level if a computer plays it, else null.</param>
    HostMove? NextHostMove(Board board, Func<Player, Difficulty?> computer);

    /// <summary>
    /// <paramref name="from"/> with the time it took written in, by the clock of whoever runs the game and
    /// never the player's own.
    /// </summary>
    int Stamp(Board board, int from, TimeSpan sinceLastMove);
}
