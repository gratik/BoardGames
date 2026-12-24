using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Puzzles;

/// <summary>
/// Searches a puzzle exactly: every move of the player against every reply, to the puzzle's move limit. It
/// defends the puzzle in play (a wrong move meets the reply that spoils it, which the game's own computer
/// might not find, or not care about: it plays to win the game), and the tests use it to prove each puzzle.
/// </summary>
/// <param name="budget">Positions one question may look at before it is given up.</param>
public sealed class PuzzleSolver(IGameRules rules, Puzzle puzzle, int budget = PuzzleSolver.DefaultBudget)
{
    public const int DefaultBudget = 20_000;

    private sealed class OutOfBudget : Exception;

    private int _nodes;

    /// <summary>
    /// The best defence for the side to move (not the player), <paramref name="turnsUsed"/> turns in: a reply after
    /// which the goal is out of reach if there is one, otherwise the one that holds out longest. Null when the
    /// search ran out of budget, or when nothing helps in a puzzle about winning (the computer then plays its own move).
    /// </summary>
    public (int From, int To)? Defend(Board board, int turnsUsed)
    {
        var defender = puzzle.Learner == Player.X ? Player.O : Player.X;
        int left = puzzle.Moves - turnsUsed;
        try
        {
            (int From, int To)? longest = null;
            var best = (Turns: -1, Pieces: 0, Answers: 0);
            foreach (var move in Moves(board, defender))
            {
                _nodes = 0;
                if (!Forces(board, defender, move, left)) return move;
                if (puzzle.Aim is PuzzleAim.Win or PuzzleAim.WinTheCount) continue;
                int turns = 0;
                while (turns < left && !Forces(board, defender, move, turns)) turns++;
                var after = board.Clone();
                rules.ExecuteMove(after, move.From, move.To, defender);
                // Of equals, one that takes something, then one that leaves the player the fewest ways to go on.
                int answers = Moves(after, puzzle.Learner).Count(m => { _nodes = 0; return Forces(after, puzzle.Learner, m, turns); });
                var worth = (turns, -after.Cells.Count(c => c == puzzle.Learner), -answers);
                if (worth.CompareTo(best) > 0) (longest, best) = (move, worth);
            }
            return longest;
        }
        catch (OutOfBudget)
        {
            return null;
        }
    }

    /// <summary>
    /// The player's moves from which the goal can be forced within <paramref name="turns"/> turns, this one included.
    /// Null when the search ran out of budget.
    /// </summary>
    public IReadOnlyList<(int From, int To)>? Solutions(Board board, int turns)
    {
        try
        {
            return [.. Moves(board, puzzle.Learner).Where(m =>
            {
                _nodes = 0;
                return Forces(board, puzzle.Learner, m, turns);
            })];
        }
        catch (OutOfBudget)
        {
            return null;
        }
    }

    /// <summary>Whether the goal is still forced after <paramref name="move"/>, with <paramref name="left"/> turns left before it.</summary>
    private bool Forces(Board board, Player mover, (int From, int To) move, int left)
    {
        if (++_nodes > budget) throw new OutOfBudget();
        var after = board.Clone();
        rules.ExecuteMove(after, move.From, move.To, mover);

        // As the engine does: the result first, then the turn passes on unless the other side has no move.
        var next = mover == Player.X ? Player.O : Player.X;
        var result = rules.CheckResult(after, next);
        if (puzzle.IsMetBy(board, after, mover, result)) return true;
        if (result != GameResult.InProgress) return false;
        if (!CanMove(after, next)) next = mover;

        if (mover == puzzle.Learner && next != mover && puzzle.Aim != PuzzleAim.WinTheCount && --left <= 0) return false;
        return next == puzzle.Learner
            ? Moves(after, next).Any(m => Forces(after, next, m, left))
            : Moves(after, next).All(m => Forces(after, next, m, left));
    }

    private bool CanMove(Board board, Player player) =>
        rules.GetAvailableMoves(board, player).Any(f => f >= 0 || rules.GetValidDestinations(board, f, player).Count > 0);

    /// <summary>Moves on the board (inside the puzzle's region), then the ones made with a button: a pass, a promotion.</summary>
    private List<(int From, int To)> Moves(Board board, Player player)
    {
        var moves = new List<(int From, int To)>();
        foreach (int from in rules.GetAvailableMoves(board, player))
            foreach (int to in rules.GetValidDestinations(board, from, player))
                if (puzzle.Region is null || puzzle.Region.Contains(to)) moves.Add((from, to));
        if (rules is IGameActions actions)
            moves.AddRange(actions.GetActions(board, player).Select(a => (a.From, a.To)));
        return moves;
    }
}
