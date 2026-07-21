using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Strategies;

/// <summary>
/// Defines a single AI move-selection strategy.
/// Implementations vary by difficulty level.
/// </summary>
public interface IAiStrategy
{
    /// <summary>Gets the difficulty level this strategy handles.</summary>
    Difficulty Difficulty { get; }

    /// <summary>
    /// Chooses and returns the best encoded move for <paramref name="player"/> given the current <paramref name="board"/>.
    /// </summary>
    /// <param name="board">Current board state (not mutated).</param>
    /// <param name="player">The AI player making the move.</param>
    /// <param name="rules">The rules for the current game.</param>
    /// <returns>An encoded move ( (from+1)*10000 + to ).</returns>
    int ChooseMove(Board board, Player player, IGameRules rules);

    /// <summary>
    /// Returns a list of all moves considered by the AI and their evaluation scores (if available).
    /// </summary>
    IReadOnlyList<AiMoveEvaluation> GetMoveEvaluations(Board board, Player player, IGameRules rules);
}
