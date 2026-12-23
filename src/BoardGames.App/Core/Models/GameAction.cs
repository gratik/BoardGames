namespace BoardGames.App.Core.Models;

/// <summary>
/// A move offered as a button rather than a click on a piece, e.g. "Pass" or "Roll dice".
/// Pressing it plays the move (<paramref name="From"/>, <paramref name="To"/>) for the player to move.
/// </summary>
/// <param name="Label">Button text.</param>
/// <param name="From">Encoded "from" of the move (often a special code such as a pass or a roll).</param>
/// <param name="To">Destination of the move.</param>
/// <param name="Primary">Show as the main call to action.</param>
/// <param name="Cell">A board cell that also triggers the action when clicked (Backgammon's dice).</param>
/// <param name="Steady">
/// A skill move (Timberstack's pull): before it is played, the steady-hand control runs for a block this
/// tight (0–1), and the three pushes it returns, as digits, are added to <paramref name="From"/>.
/// </param>
public sealed record GameAction(string Label, int From, int To, bool Primary = false, int? Cell = null, double? Steady = null);
