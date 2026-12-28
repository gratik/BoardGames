using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Strategies;

/// <summary>
/// Easy AI strategy — selects a random available move.
/// </summary>
public sealed class RandomStrategy : IAiStrategy
{
    private readonly Random _random;

    /// <summary>Initialises a new instance with an optional <see cref="Random"/> source.</summary>
    public RandomStrategy(Random? random = null) => _random = random ?? Random.Shared;

    /// <inheritdoc/>
    public Difficulty Difficulty => Difficulty.Easy;

    /// <inheritdoc/>
    public int ChooseMove(Board board, Player player, IGameRules rules)
    {
        if (GameCatalog.Cooperative(rules.Type, board.Variant) && rules is IAiMoveProvider crew && crew.ChooseAiMove(board, player, Difficulty) is int teamMove) return teamMove;
        var sources = rules.GetAvailableMoves(board, player)
            .Where(s => rules.GetValidDestinations(board, s, player).Count > 0)
            .ToList();

        if (sources.Count == 0)
            throw new InvalidOperationException("No available moves.");

        int from = sources[_random.Next(sources.Count)];
        var dests = rules.GetValidDestinations(board, from, player);
        int to = dests[_random.Next(dests.Count)];
        return (from + 1) * 10000 + to;
    }

    /// <inheritdoc/>
    public IReadOnlyList<AiMoveEvaluation> GetMoveEvaluations(Board board, Player player, IGameRules rules)
    {
        if (GameCatalog.Cooperative(rules.Type, board.Variant)) return [];
        var evaluations = new List<AiMoveEvaluation>();
        var sources = rules.GetAvailableMoves(board, player);
        foreach (var from in sources)
        {
            var dests = rules.GetValidDestinations(board, from, player);
            foreach (var to in dests)
            {
                evaluations.Add(new AiMoveEvaluation(to, null, null));
            }
        }
        return evaluations;
    }
}
