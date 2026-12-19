using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Interfaces;

/// <summary>
/// Optional interface for rulesets with distinct phases (e.g. placing a fleet, setting a code)
/// so the UI can tell the player what to do next.
/// </summary>
public interface IPhaseDescriber
{
    /// <summary>A short instruction for <paramref name="toMove"/>, or null when no prompt is needed.</summary>
    string? DescribePhase(Board board, Player toMove);

    /// <summary>As <see cref="DescribePhase(Board, Player)"/>, naming other players with <paramref name="name"/> where the prompt mentions them.</summary>
    string? DescribePhase(Board board, Player toMove, Func<Player, string> name) => DescribePhase(board, toMove);

    /// <summary>How a finished game was decided, when the winner alone doesn't say (a score), naming each side with <paramref name="name"/>; null for nothing to add.</summary>
    string? DescribeResult(Board board, Func<Player, string> name) => null;
}
