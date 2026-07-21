using System;
using System.Threading.Tasks;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Interfaces;

/// <summary>Manages the lifecycle and state of a single Tic-Tac-Toe game.</summary>
public interface IGameEngine
{
    /// <summary>The current board state.</summary>
    Board Board { get; }

    /// <summary>The player whose turn it currently is.</summary>
    Player CurrentPlayer { get; }

    /// <summary>The result of the game (or <see cref="GameResult.InProgress"/>).</summary>
    GameResult Result { get; }

    /// <summary>The active game mode.</summary>
    GameMode Mode { get; }

    /// <summary>The active game type.</summary>
    GameType GameType { get; }

    /// <summary>The active AI difficulty.</summary>
    Difficulty Difficulty { get; }

    /// <summary>The current board configuration.</summary>
    BoardConfiguration CurrentConfiguration { get; }

    /// <summary>Raised whenever game state changes (move made, game over, new game).</summary>
    event Func<Task>? GameStateChanged;

    /// <summary>Starts a fresh game with the specified type, mode and difficulty.</summary>
    Task StartGame(GameType type, GameMode mode, Difficulty difficulty, BoardConfiguration configuration);

    /// <summary>Restores a game state from history.</summary>
    Task RestoreGame(GameType type, GameMode mode, Difficulty difficulty, BoardConfiguration configuration, IEnumerable<int> history);

    /// <summary>The sequence of moves made in the current game.</summary>
    IReadOnlyList<int> MoveHistory { get; }

    /// <summary>The rules for the current game.</summary>
    IGameRules Rules { get; }

    /// <summary>Undoes the last move (or last two moves if in PvC mode).</summary>
    Task UndoMove();

    /// <summary>Whether a move can be undone.</summary>
    bool CanUndo { get; }

    /// <summary>
    /// Applies a human move from <paramref name="from"/> to <paramref name="to"/>.
    /// For placement games, <paramref name="from"/> is -1.
    /// </summary>
    Task HumanMove(int from, int to);

    /// <summary>
    /// Triggers the AI to make its move for the current player.
    /// No-ops if the game is over.
    /// </summary>
    Task TriggerAiMove();

    /// <summary>Gets valid destination indices for the current player from the given source.</summary>
    IReadOnlyList<int> GetValidDestinations(int from);

    /// <summary>Gets valid source indices for the current player.</summary>
    IReadOnlyList<int> GetAvailableMoves();
}
