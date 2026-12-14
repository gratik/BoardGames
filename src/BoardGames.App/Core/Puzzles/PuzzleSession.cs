using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.App.Core.Puzzles;

public enum PuzzleStatus { Playing, Solved, Failed }

/// <summary>
/// One attempt at a puzzle from a set: the player makes moves, the computer defends, and after each
/// move <see cref="Update"/> decides whether the puzzle is solved, failed or still going.
/// </summary>
public sealed class PuzzleSession(IReadOnlyList<Puzzle> set, int index, bool isDaily = false)
{
    /// <summary>True for the daily puzzle (a set of one), which counts towards the daily streak.</summary>
    public bool IsDaily { get; } = isDaily;

    public IReadOnlyList<Puzzle> Set { get; } = set;
    public int Index { get; } = index;
    public Puzzle Puzzle => Set[Index];
    public bool HasNext => Index < Set.Count - 1;

    public PuzzleStatus Status { get; private set; } = PuzzleStatus.Playing;

    /// <summary>True once the player asked for a hint (the key move's piece is spotlit).</summary>
    public bool HintShown { get; private set; }

    /// <summary>True once the player asked to see the answer (the whole key move is spotlit).</summary>
    public bool SolutionShown { get; private set; }

    /// <summary>The player's moves since the puzzle position.</summary>
    public int MovesUsed { get; private set; }

    public void ShowHint() => HintShown = true;

    public void ShowSolution()
    {
        HintShown = true;
        SolutionShown = true;
    }

    /// <summary>Re-reads the game after a move and settles the puzzle when it is over.</summary>
    public PuzzleStatus Update(IGameEngine engine)
    {
        if (Status != PuzzleStatus.Playing) return Status;
        var movers = engine.MoveMovers;
        int start = Math.Min(Puzzle.Setup.Count, movers.Count);
        MovesUsed = movers.Skip(start).Count(m => m == Puzzle.Learner);

        var win = Puzzle.Learner == Player.X ? GameResult.XWins : GameResult.OWins;
        if (engine.Result == win) Status = PuzzleStatus.Solved;
        else if (engine.Result != GameResult.InProgress) Status = PuzzleStatus.Failed;
        else if (MovesUsed >= Puzzle.Moves && engine.CurrentPlayer != Puzzle.Learner) Status = PuzzleStatus.Failed;
        return Status;
    }

    /// <summary>Cells to ring: the key move once shown (only its piece for a hint), before the first move.</summary>
    public IReadOnlyList<int> Spotlight
    {
        get
        {
            if (!HintShown || MovesUsed > 0 && Status == PuzzleStatus.Playing) return [];
            var key = Puzzle.Key;
            if (key.From < 0) return [key.To];
            return SolutionShown ? [key.From, key.To] : [key.From];
        }
    }
}
