using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Services.Strategies;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Routes move selection to the correct <see cref="IAiStrategy"/> based on difficulty.
/// </summary>
public sealed class AiPlayer : IAiPlayer
{
    private readonly IReadOnlyDictionary<Difficulty, IAiStrategy> _strategies;
    private readonly Random _random;

    /// <summary>
    /// Initialises a new <see cref="AiPlayer"/> with the provided strategies.
    /// </summary>
    /// <param name="strategies">All registered <see cref="IAiStrategy"/> implementations.</param>
    public AiPlayer(IEnumerable<IAiStrategy> strategies, Random? random = null)
    {
        _random = random ?? Random.Shared;
        _strategies = strategies.ToDictionary(s => s.Difficulty);
        foreach (Difficulty d in Enum.GetValues<Difficulty>())
        {
            if (!_strategies.ContainsKey(d))
                throw new ArgumentException($"No strategy registered for difficulty '{d}'.");
        }
    }

    /// <inheritdoc/>
    public int ChooseMove(Board board, Player player, Difficulty difficulty, IGameRules rules)
    {
        if (!_strategies.TryGetValue(difficulty, out var strategy))
            throw new ArgumentOutOfRangeException(nameof(difficulty), difficulty, "Unknown difficulty.");

        // Some games (e.g. Code Breaker) know how to play themselves better than a generic search.
        if (rules is IAiMoveProvider provider && provider.ChooseAiMove(board, player, difficulty) is int move)
            return move;

        return strategy.ChooseMove(board, player, rules);
    }

    /// <inheritdoc/>
    public int ChooseMove(Board board, Player player, Difficulty difficulty, IGameRules rules, IReadOnlyList<Board> positions) =>
        rules is IHistoryAiMoveProvider provider && provider.ChooseAiMove(board, player, difficulty, positions) is int move
            ? move : ChooseMove(board, player, difficulty, rules);

    /// <inheritdoc/>
    public int ChooseStyledMove(Board board, Player player, IGameRules rules, AiStyle style, int? lastMove)
    {
        if (style == AiStyle.None) return ChooseMove(board, player, Difficulty.Medium, rules);
        // A game with its own computer: its Medium move, swapped for a move in the personality's style
        // only where the game's own judgement says that's no worse.
        if (rules is IAiMoveProvider provider && provider.ChooseAiMove(board, player, Difficulty.Medium) is int move)
            return StyledMoves.Nudge(board, player, rules, style, lastMove, move, _random);
        return StyledMoves.Choose(board, player, rules, style, lastMove, _random);
    }

    /// <inheritdoc/>
    public IReadOnlyList<AiMoveEvaluation> GetMoveEvaluations(Board board, Player player, Difficulty difficulty, IGameRules rules)
    {
        if (!_strategies.TryGetValue(difficulty, out var strategy))
            throw new ArgumentOutOfRangeException(nameof(difficulty), difficulty, "Unknown difficulty.");

        return strategy.GetMoveEvaluations(board, player, rules);
    }
}
