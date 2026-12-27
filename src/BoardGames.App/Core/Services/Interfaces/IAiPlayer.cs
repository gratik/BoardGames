using BoardGames.App.Core.Services.Strategies;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Interfaces;

/// <summary>Selects the best move for an AI player given a board state and difficulty.</summary>
public interface IAiPlayer
{
    /// <summary>
    /// Chooses the encoded move the AI should play.
    /// </summary>
    /// <param name="board">Current board state (not mutated).</param>
    /// <param name="player">The AI player making the move.</param>
    /// <param name="difficulty">Desired difficulty level.</param>
    /// <param name="rules">The rules for the current game.</param>
    /// <returns>An encoded move ( (from+1)*10000 + to ).</returns>
    int ChooseMove(Board board, Player player, Difficulty difficulty, IGameRules rules);

    /// <summary>
    /// The same, for rules whose computer also looks at the game so far (<see cref="IHistoryAiMoveProvider"/>).
    /// <paramref name="positions"/> are the board at the start and after every move since.
    /// </summary>
    int ChooseMove(Board board, Player player, Difficulty difficulty, IGameRules rules, IReadOnlyList<Board> positions) =>
        ChooseMove(board, player, difficulty, rules);

    /// <summary>
    /// Chooses a move in a personality's <paramref name="style"/>, on top of Medium play.
    /// <paramref name="lastMove"/> is the move just played, for the copycat.
    /// </summary>
    int ChooseStyledMove(Board board, Player player, IGameRules rules, AiStyle style, int? lastMove) =>
        ChooseMove(board, player, Difficulty.Medium, rules);

    /// <summary>
    /// Returns all moves considered by the AI and their scores/labels for visualization overlays.
    /// </summary>
    IReadOnlyList<AiMoveEvaluation> GetMoveEvaluations(Board board, Player player, Difficulty difficulty, IGameRules rules);
}
