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
}
