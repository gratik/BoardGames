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

    /// <summary>The player's turns since the puzzle position (the steps of one turn, such as a chain of jumps, count once).</summary>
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
        MovesUsed = Enumerable.Range(start, movers.Count - start)
            .Count(i => movers[i] == Puzzle.Learner && (i == start || movers[i - 1] != Puzzle.Learner));
        if (movers.Count == start) return Status;

        if (IsMet(engine, start)) Status = PuzzleStatus.Solved;
        else if (engine.Result != GameResult.InProgress) Status = PuzzleStatus.Failed;
        else if (Puzzle.Aim != PuzzleAim.WinTheCount && MovesUsed >= Puzzle.Moves && engine.CurrentPlayer != Puzzle.Learner) Status = PuzzleStatus.Failed;
        return Status;
    }

    /// <summary>Whether any move since the puzzle position reached the goal.</summary>
    private bool IsMet(IGameEngine engine, int start)
    {
        if (Puzzle.Aim is PuzzleAim.Win or PuzzleAim.WinTheCount) return Puzzle.IsMetBy(engine.Board, engine.Board, Puzzle.Learner, engine.Result);
        var before = engine.GetPositionAfter(start).Board;
        for (int i = start; i < engine.MoveMovers.Count; i++)
        {
            var after = engine.GetPositionAfter(i + 1).Board;
            if (Puzzle.IsMetBy(before, after, engine.MoveMovers[i], engine.Result)) return true;
            before = after;
        }
        return false;
    }

    /// <summary>The computer's best defence now, or null to let it play its own move (see <see cref="PuzzleSolver.Defend"/>).</summary>
    public (int From, int To)? Defend(IGameEngine engine) =>
        Status != PuzzleStatus.Playing || engine.CurrentPlayer == Puzzle.Learner ? null
            : new PuzzleSolver(engine.Rules, Puzzle).Defend(engine.Board, MovesUsed);

    /// <summary>
    /// Cells to ring: the key move once shown (only its piece for a hint), before the first move; until then,
    /// and while playing on, what the goal is about.
    /// </summary>
    public IReadOnlyList<int> Spotlight
    {
        get
        {
            if (Status == PuzzleStatus.Playing && (!HintShown || MovesUsed > 0)) return Puzzle.Target;
            if (!HintShown) return [];
            var key = Puzzle.Key;
            if (key.From < 0) return [key.To];
            return SolutionShown ? [key.From, key.To] : [key.From];
        }
    }
}
