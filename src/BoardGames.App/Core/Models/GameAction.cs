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
/// <param name="Hand">Any other skill move: the control to run first, whose result is added to <paramref name="From"/> in the same way.</param>
/// <param name="AtOnce">Begin it as soon as its <paramref name="Cell"/> has been picked, without a second click. Letting go of the control leaves the pick, so another can be tried.</param>
public sealed record GameAction(string Label, int From, int To, bool Primary = false, int? Cell = null, double? Steady = null, HandControl? Hand = null, bool AtOnce = false);

/// <summary>
/// A steady-hand control (wwwroot/js/steady.js) that a skill move asks for before it is played.
/// </summary>
/// <param name="Kind">"steady": three pushes timed against a swaying marker, returned as three digits, each 0 (dead centre) to 9.
/// "drop": a marble swinging to and fro over a mark, let go once; returns 0 to 20, how far to the left (0) or right (20) of the mark, 10 being dead on.
/// "lower": something lowered on a rope, stopped once; returns one digit, 0 (just touching) to 9 (dropped from high up, or let down with a bump).</param>
/// <param name="Title">What to do, in a few words.</param>
/// <param name="Feel">How it feels, shown beside the title.</param>
/// <param name="Zone">The half-width of the green zone, as a share of the whole (0–1).</param>
/// <param name="Speed">How fast the marker goes: radians a second for "steady", lengths of the rope a second for "lower".</param>
/// <param name="Plain">The result to use where the control can't run: middling.</param>
/// <param name="Good">What it says after a good push.</param>
/// <param name="Bad">What it says after a bad one.</param>
public sealed record HandControl(string Kind, string Title, string Feel, double Zone, double Speed, int Plain, string Good = "Steady!", string Bad = "A wobble…");
