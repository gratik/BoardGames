using BoardGames.App.Core.Models;
using BoardGames.App.Core.Tutorials;

namespace BoardGames.App.Core.Puzzles;

/// <summary>What the player has to bring about in a <see cref="Puzzle"/>.</summary>
public enum PuzzleAim
{
    /// <summary>Win the game within the puzzle's moves.</summary>
    Win,

    /// <summary>Play the game out to its end and win on the count (Reversi); the number of moves doesn't matter.</summary>
    WinTheCount,

    /// <summary>Take one of the <see cref="Puzzle.Target"/> pieces, or any enemy piece when there is no target.</summary>
    Capture,

    /// <summary>Make the group on the first <see cref="Puzzle.Target"/> point safe for good: two eyes, however the other side plays (Go).</summary>
    MakeLife,

    /// <summary>Get a piece onto one of the <see cref="Puzzle.Target"/> squares (a corner in Reversi).</summary>
    Occupy,
}

/// <summary>
/// A set position with a goal: reach <see cref="Aim"/> within <see cref="Moves"/> of your own moves against
/// the best defence. The position is reached by playing <see cref="Setup"/> from the opening, so replays,
/// saving and the move list all work as in a normal game.
/// </summary>
/// <param name="Id">Stable id, used to remember which puzzles are solved.</param>
/// <param name="Title">Short name, e.g. "Mate in 1".</param>
/// <param name="Goal">What to do, shown above the board.</param>
/// <param name="Setup">Moves from the opening position that lead to the puzzle.</param>
/// <param name="Learner">The side the player takes (the side to move after the setup).</param>
/// <param name="Moves">
/// How many of the player's own turns it must take at most. A turn may be several steps: a chain of jumps, a
/// mill and the man it takes, a Shogi move and its promotion.
/// </param>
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
    /// <summary>What has to be reached; winning the game unless set.</summary>
    public PuzzleAim Aim { get; init; } = PuzzleAim.Win;

    /// <summary>The pieces or squares the <see cref="Aim"/> is about. Ringed on the board until the hint is asked for.</summary>
    public IReadOnlyList<int> Target { get; init; } = [];

    /// <summary>
    /// The points that matter, when the board is too big to search whole (Go): <see cref="PuzzleSolver"/> looks
    /// only at these. The player may still play anywhere. Null for the whole board.
    /// </summary>
    public IReadOnlyList<int>? Region { get; init; }

    /// <summary>The setup in the engine's history encoding ((from + 1) * 10000 + to).</summary>
    public IReadOnlyList<int> SetupHistory => [.. Setup.Select(m => (m.From + 1) * 10000 + m.To)];

    /// <summary>
    /// Whether the move that turned <paramref name="before"/> into <paramref name="after"/> reached the goal.
    /// </summary>
    /// <param name="mover">Who made the move.</param>
    /// <param name="result">The game's result after it.</param>
    public bool IsMetBy(Board before, Board after, Player mover, GameResult result) => Aim switch
    {
        PuzzleAim.Win or PuzzleAim.WinTheCount => result == (Learner == Player.X ? GameResult.XWins : GameResult.OWins),
        PuzzleAim.Capture => mover == Learner && (Target.Count > 0
            ? Target.Any(t => IsEnemy(before[t]) && !IsEnemy(after[t]))
            : before.Cells.Count(IsEnemy) > after.Cells.Count(IsEnemy)),
        PuzzleAim.MakeLife => GoLife.IsAlive(after, Target[0], Learner),
        PuzzleAim.Occupy => Target.Any(t => after[t] == Learner),
        _ => false,
    };

    private bool IsEnemy(Player p) => p != Player.None && p != Learner;
}
