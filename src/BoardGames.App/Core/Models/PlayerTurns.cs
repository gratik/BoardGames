using System;
using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Models;

/// <summary>
/// Turn order and results for any number of players. Most games have two (X and O); games for
/// more (Chinese Checkers) add <see cref="Player.P3"/> to <see cref="Player.P6"/>, and turns go
/// X, O, P3… round the table.
/// </summary>
public static class PlayerTurns
{
    public const int Max = 6;

    /// <summary>The players taking part, in turn order.</summary>
    public static IReadOnlyList<Player> InPlay(int count) =>
        Enumerable.Range(1, Math.Clamp(count, 2, Max)).Select(i => (Player)i).ToList();

    /// <summary>Whose turn comes after <paramref name="player"/> in a game of <paramref name="count"/>.</summary>
    public static Player Next(this Player player, int count = 2)
    {
        count = Math.Clamp(count, 2, Max);
        int n = (int)player;
        return n < 1 || n >= count ? Player.X : (Player)(n + 1);
    }

    /// <summary>The result for a win by <paramref name="player"/>.</summary>
    public static GameResult WinFor(this Player player) => player switch
    {
        Player.X => GameResult.XWins,
        Player.O => GameResult.OWins,
        Player.P3 => GameResult.P3Wins,
        Player.P4 => GameResult.P4Wins,
        Player.P5 => GameResult.P5Wins,
        Player.P6 => GameResult.P6Wins,
        _ => GameResult.Draw,
    };

    /// <summary>Who won, or <see cref="Player.None"/> for a draw or a game still going.</summary>
    public static Player Winner(this GameResult result) => result switch
    {
        GameResult.XWins => Player.X,
        GameResult.OWins => Player.O,
        GameResult.P3Wins => Player.P3,
        GameResult.P4Wins => Player.P4,
        GameResult.P5Wins => Player.P5,
        GameResult.P6Wins => Player.P6,
        _ => Player.None,
    };

    /// <summary>True when somebody won (not a draw, not in progress).</summary>
    public static bool IsWin(this GameResult result) => result == GameResult.SharedWin || result.Winner() != Player.None;

    public static bool IsShared(this GameResult result) => result is GameResult.SharedWin or GameResult.SharedLoss;

    public static bool WonBy(this GameResult result, Player side) =>
        side != Player.None && (result == GameResult.SharedWin || result.Winner() == side);

    /// <summary>Default name for a player ("Player X", "Player 3"…).</summary>
    public static string DefaultName(Player player) => player switch
    {
        Player.X => "Player X",
        Player.O => "Player O",
        _ => $"Player {(int)player}",
    };

    /// <summary>"Play 1st", "Play 2nd"… for the seat picker in games for more than two.</summary>
    public static string SeatLabel(Player player) => (int)player switch
    {
        1 => "Play 1st",
        2 => "Play 2nd",
        3 => "Play 3rd",
        var n => $"Play {n}th",
    };

    /// <summary>Default colours for players 3–6 (X and O have their own, chosen by palette).</summary>
    public static string DefaultColour(Player player) => player switch
    {
        Player.P3 => "#2e9d4f", // green
        Player.P4 => "#e0a800", // amber
        Player.P5 => "#8e44ad", // purple
        Player.P6 => "#17a2b8", // teal
        _ => "#888888",
    };
}
