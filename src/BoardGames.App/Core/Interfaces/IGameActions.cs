using System.Collections.Generic;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Interfaces;

/// <summary>
/// Optional interface for rulesets with moves that aren't a click on the board — passing, rolling
/// dice, placing a whole random fleet. The app shows each as a button beside the phase hint while
/// a human is to move. Randomness (dice, fleets) is decided here, so the recorded move replays and
/// syncs online exactly.
/// </summary>
public interface IGameActions
{
    /// <summary>The actions open to <paramref name="player"/> right now; empty when there are none.</summary>
    IReadOnlyList<GameAction> GetActions(Board board, Player player);
}
