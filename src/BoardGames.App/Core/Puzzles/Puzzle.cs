using BoardGames.App.Core.Models;
using BoardGames.App.Core.Tutorials;

namespace BoardGames.App.Core.Puzzles;

/// <summary>
/// A set position with a goal: win within <see cref="Moves"/> of your own moves against the computer's
/// best defence. The position is reached by playing <see cref="Setup"/> from the opening, so replays,
/// saving and the move list all work as in a normal game.
/// </summary>
/// <param name="Id">Stable id, used to remember which puzzles are solved.</param>
/// <param name="Title">Short name, e.g. "Mate in 1".</param>
/// <param name="Goal">What to do, shown above the board.</param>
/// <param name="Setup">Moves from the opening position that lead to the puzzle.</param>
/// <param name="Learner">The side the player takes (the side to move after the setup).</param>
/// <param name="Moves">How many of the player's own moves the win must take at most.</param>
/// <param name="Key">The first move of the solution (hint and "show solution").</param>
/// <param name="Explanation">Why the solution works, shown once the puzzle is over.</param>
public sealed record Puzzle(
    string Id,
    GameType Game,
    string Title,
    string Goal,
    IReadOnlyList<TutorialMove> Setup,
    Player Learner,
    int Moves,
    TutorialMove Key,
    string Explanation)
{
    /// <summary>The setup in the engine's history encoding ((from + 1) * 10000 + to).</summary>
    public IReadOnlyList<int> SetupHistory => [.. Setup.Select(m => (m.From + 1) * 10000 + m.To)];
}
