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

    /// <summary>A move that wins now, or else one that takes the square the opponent would win on; null if neither.</summary>
    public static int? WinOrBlock(Board board, Player player, IGameRules rules)
    {
        var opponent = player == Player.X ? Player.O : Player.X;

        // 1. Win immediately
        var win = FindWinningMove(board, player, rules);
        if (win.HasValue) return win.Value;

        // 2. Block opponent win, by playing there first: only where that move is legal for us too. In
        //    placement games like Tic-Tac-Toe taking the square blocks it; in Reversi the square may not
        //    be ours to take, and in movement games the opponent's winning move moves their own piece.
        var block = FindWinningMove(board, opponent, rules);
        if (block is int b && rules.GetValidDestinations(board, b / 10000 - 1, player).Contains(b % 10000)
            && rules.GetAvailableMoves(board, player).Contains(b / 10000 - 1))
            return b;

        return null;
    }

    /// <inheritdoc/>
    public IReadOnlyList<AiMoveEvaluation> GetMoveEvaluations(Board board, Player player, IGameRules rules)
    {
        var evaluations = new List<AiMoveEvaluation>();
        var opponent = player == Player.X ? Player.O : Player.X;
        var sources = rules.GetAvailableMoves(board, player);

        foreach (var from in sources)
        {
            var dests = rules.GetValidDestinations(board, from, player);
            foreach (var to in dests)
            {
                var cloneWin = board.Clone();
                rules.ExecuteMove(cloneWin, from, to, player);
                var win = rules.CheckResult(cloneWin);
                if ((win == GameResult.XWins && player == Player.X) || (win == GameResult.OWins && player == Player.O))
                {
                    evaluations.Add(new AiMoveEvaluation(to, 2, "Win"));
                    continue;
                }

                var cloneBlock = board.Clone();
                rules.ExecuteMove(cloneBlock, from, to, opponent); // This is simplified block logic
                var block = rules.CheckResult(cloneBlock);
                if ((block == GameResult.XWins && opponent == Player.X) || (block == GameResult.OWins && opponent == Player.O))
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
        var sources = rules.GetAvailableMoves(board, player);
        foreach (var from in sources)
        {
            var dests = rules.GetValidDestinations(board, from, player);
            foreach (var to in dests)
            {
                var clone = board.Clone();
                rules.ExecuteMove(clone, from, to, player);
                var result = rules.CheckResult(clone);
                if ((result == GameResult.XWins && player == Player.X) || (result == GameResult.OWins && player == Player.O))
                    return (from + 1) * 10000 + to;
            }
        }
        return null;
    }
}
