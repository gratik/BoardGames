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

    /// <summary>Why the game ended, when the rules say (e.g. "Checkmate", "Threefold repetition"); otherwise null.</summary>
    string? ResultReason { get; }

    /// <summary>The active game mode.</summary>
    GameMode Mode { get; }

    /// <summary>The active game type.</summary>
    GameType GameType { get; }

    /// <summary>
    /// Which side the human plays in <see cref="GameMode.PvC"/> (the computer plays the other).
    /// Ignored in PvP and CvC. Defaults to <see cref="Player.X"/>.
    /// </summary>
    Player HumanSide { get; set; }

    /// <summary>The active AI difficulty.</summary>
    Difficulty Difficulty { get; }

    /// <summary>The computer personality's style against a human (PvC only); None plays by difficulty.</summary>
    BoardGames.App.Core.Services.Strategies.AiStyle Style { get; set; }

    /// <summary>Against a human, the computer eases off while ahead and pushes while behind.</summary>
    bool MatchLevel { get; set; }

    /// <summary>The game clock when the game is played with one, else null. Undo is off while it is.</summary>
    GameClock? Clock { get; }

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

    /// <summary>Who made each move in <see cref="MoveHistory"/> (turns don't always alternate).</summary>
    IReadOnlyList<Player> MoveMovers { get; }

    /// <summary>Human-readable notation for each move in <see cref="MoveHistory"/> (e.g. "e2–e4").</summary>
    IReadOnlyList<string> MoveNotations { get; }

    /// <summary>Rebuilds the position after the first <paramref name="moveCount"/> moves (for replays).</summary>
    (Board Board, Player ToMove) GetPositionAfter(int moveCount);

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
    /// In a hosted game (<see cref="IHostedPlay"/>): applies the host's or a computer's move, whatever the
    /// mode. No-ops in other games, and if the move isn't open now.
    /// </summary>
    Task HostMove(int from, int to);

    /// <summary>
    /// Triggers the AI to make its move for the current player.
    /// No-ops if the game is over.
    /// </summary>
    Task TriggerAiMove();

    /// <summary>
    /// The computer's turn in a game people are playing: as <see cref="TriggerAiMove"/>, but if its move fails, that is
    /// logged as an error and it plays another one, so the game doesn't stop. False if nothing could be played.
    /// </summary>
    Task<bool> TakeComputerTurn();

    /// <summary>The computer is to move here, and none of its moves worked.</summary>
    bool ComputerStuck { get; }

    /// <summary>Gets valid destination indices for the current player from the given source.</summary>
    IReadOnlyList<int> GetValidDestinations(int from);

    /// <summary>Gets valid source indices for the current player.</summary>
    IReadOnlyList<int> GetAvailableMoves();
}
