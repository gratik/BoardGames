using System.Collections.Generic;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Interfaces;

/// <summary>
/// Optional interface for a computer player that needs the game so far as well as the board, so as not to
/// let a won game go round in circles or run past a limit on moves (see <see cref="IPositionHistoryRules"/>).
/// </summary>
public interface IHistoryAiMoveProvider : IAiMoveProvider
{
    /// <param name="board">The current position.</param>
    /// <param name="player">The side to move.</param>
    /// <param name="difficulty">How well to play.</param>
    /// <param name="positions">The board at the start and after every move since; the last is the current position. Empty when it isn't known.</param>
    int? ChooseAiMove(Board board, Player player, Difficulty difficulty, IReadOnlyList<Board> positions);
}
