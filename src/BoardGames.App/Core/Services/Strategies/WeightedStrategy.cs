using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Strategies;

/// <summary>
/// Medium AI strategy — wins immediately if possible, blocks opponent wins,
/// otherwise falls back to a random move.
/// </summary>
public sealed class WeightedStrategy : IAiStrategy
{
    private readonly Random _random;

    /// <summary>Initialises a new instance with an optional <see cref="Random"/> source.</summary>
    public WeightedStrategy(Random? random = null) => _random = random ?? Random.Shared;

    /// <inheritdoc/>
    public Difficulty Difficulty => Difficulty.Medium;

    /// <inheritdoc/>
    public int ChooseMove(Board board, Player player, IGameRules rules)
    {
        if (GameCatalog.Cooperative(rules.Type, board.Variant) && rules is IAiMoveProvider crew && crew.ChooseAiMove(board, player, Difficulty) is int teamMove) return teamMove;
        // 1–2. Win, or block
        if (WinOrBlock(board, player, rules) is int forced) return forced;

        // 3. Random fallback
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

    /// <summary>A move that wins now, or else a legal reply removing every immediate loss; null if neither.</summary>
    public static int? WinOrBlock(Board board, Player player, IGameRules rules)
    {
        if (GameCatalog.Cooperative(rules.Type, board.Variant)) return null;
        var opponent = player == Player.X ? Player.O : Player.X;

        // 1. Win immediately
        var win = FindWinningMove(board, player, rules);
        if (win.HasValue) return win.Value;

        if (board.Players != 2 || FindWinningMove(board, opponent, rules) is not int threat) return null;

        // Try the threatened square first on large placement boards. A capture, interposition
        // or move to safety can also work, even if the winning square itself is inaccessible.
        var replies = from source in rules.GetAvailableMoves(board, player)
                      from target in rules.GetValidDestinations(board, source, player)
                      orderby target == threat % 10000 descending
                      select (source, target);
        foreach (var (source, target) in replies)
        {
            var after = board.Clone();
            rules.ExecuteMove(after, source, target, player);
            if (Safe(after, opponent, rules))
                return (source + 1) * 10000 + target;
        }
        return null;
    }

    private static bool Safe(Board after, Player opponent, IGameRules rules) =>
        rules.CheckResult(after, opponent) switch
        {
            GameResult.InProgress => FindWinningMove(after, opponent, rules) is null,
            var result => result != opponent.WinFor()
        };

    /// <inheritdoc/>
    public IReadOnlyList<AiMoveEvaluation> GetMoveEvaluations(Board board, Player player, IGameRules rules)
    {
        if (GameCatalog.Cooperative(rules.Type, board.Variant)) return [];
        var evaluations = new List<AiMoveEvaluation>();
        var opponent = player == Player.X ? Player.O : Player.X;
        bool threatened = board.Players == 2 && FindWinningMove(board, opponent, rules) != null;
        var sources = rules.GetAvailableMoves(board, player);

        foreach (var from in sources)
        {
            var dests = rules.GetValidDestinations(board, from, player);
            foreach (var to in dests)
            {
                var cloneWin = board.Clone();
                rules.ExecuteMove(cloneWin, from, to, player);
                var win = rules.CheckResult(cloneWin, player.Next(board.Players));
                if (win == player.WinFor())
                {
                    evaluations.Add(new AiMoveEvaluation(to, 2, "Win"));
                    continue;
                }

                if (threatened && Safe(cloneWin, opponent, rules))
                {
                    evaluations.Add(new AiMoveEvaluation(to, 1, "Block"));
                    continue;
                }

                evaluations.Add(new AiMoveEvaluation(to, 0, null));
            }
        }
        return evaluations;
    }

    /// <summary>A move that wins for <paramref name="player"/> straight away, if there is one.</summary>
    public static int? FindWinningMove(Board board, Player player, IGameRules rules)
    {
        if (GameCatalog.Cooperative(rules.Type, board.Variant)) return null;
        var sources = rules.GetAvailableMoves(board, player);
        foreach (var from in sources)
        {
            var dests = rules.GetValidDestinations(board, from, player);
            foreach (var to in dests)
            {
                var clone = board.Clone();
                rules.ExecuteMove(clone, from, to, player);
                var result = rules.CheckResult(clone, player.Next(board.Players));
                if (result == player.WinFor())
                    return (from + 1) * 10000 + to;
            }
        }
        return null;
    }
}
