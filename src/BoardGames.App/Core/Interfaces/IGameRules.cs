using System.Collections.Generic;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Interfaces;

/// <summary>Defines the logic and rules for a specific type of game.</summary>
public interface IGameRules
{
    /// <summary>The type of game this ruleset implements.</summary>
    GameType Type { get; }

    /// <summary>Initializes the board for a new game.</summary>
    void InitializeBoard(Board board);

    /// <summary>Checks the current result of the game.</summary>
    /// <param name="playerToMove">Side to move next; required for chess checkmate/stalemate. Other games ignore this.</param>
    GameResult CheckResult(Board board, Player playerToMove = Player.None);

    /// <summary>Gets all valid move indices for the current player.</summary>
    /// <remarks>For placement games, returns available cells. For movement games, returns source indices with valid destinations.</remarks>
    IReadOnlyList<int> GetAvailableMoves(Board board, Player player);

    /// <summary>Gets all valid destination indices for a piece at the given source.</summary>
    IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player);

    /// <summary>Executes a move from one cell to another.</summary>
    /// <param name="from">The source cell index (-1 for placement games).</param>
    /// <param name="to">The destination cell index.</param>
    void ExecuteMove(Board board, int from, int to, Player player);

    /// <summary>Evaluates the board state for AI decision making.</summary>
    int HeuristicEvaluate(Board board, Player maximizer);

    /// <summary>Returns the indices of the winning line, or null if none.</summary>
    int[]? GetWinningLine(Board board);

    /// <summary>Returns direction pointers for the given cell (for games like Take the Brain).</summary>
    int GetPointers(int index);
}
