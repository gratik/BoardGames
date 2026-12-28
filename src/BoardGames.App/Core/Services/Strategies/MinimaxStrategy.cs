using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Strategies;

/// <summary>
/// Hard AI strategy — plays optimally using minimax with alpha-beta pruning.
/// </summary>
public sealed class MinimaxStrategy : IAiStrategy
{
    private int GetMaxDepth(Board board, GameType type)
    {
        if (type == GameType.TicTacToe)
        {
            if (board.CellCount <= 9) return 9; // Perfect play for 3x3
            if (board.CellCount <= 16) return 5; // Good play for 4x4
            return 3;
        }
        
        if (type == GameType.Gomoku) return 2; // Very high branching factor
        if (board.CellCount > 64) return 2; // Large boards like Chess or Breakthrough can be slow at depth 3
        
        return 3;
    }

    /// <inheritdoc/>
    public Difficulty Difficulty => Difficulty.Hard;

    /// <inheritdoc/>
    public int ChooseMove(Board board, Player player, IGameRules rules)
    {
        if (GameCatalog.Cooperative(rules.Type, board.Variant) && rules is IAiMoveProvider crew && crew.ChooseAiMove(board, player, Difficulty) is int teamMove) return teamMove;
        var sources = rules.GetAvailableMoves(board, player);
        if (sources.Count == 0)
            throw new InvalidOperationException("No available moves.");

        int bestScore = int.MinValue;
        int bestFrom = -1;
        int bestTo = -1;
        bool foundMove = false;

        int maxDepth = GetMaxDepth(board, rules.Type);

        foreach (var from in sources)
        {
            var dests = rules.GetValidDestinations(board, from, player);
            foreach (var to in dests)
            {
                var clone = board.Clone();
                rules.ExecuteMove(clone, from, to, player);
                int score = Minimax(clone, player, false, int.MinValue, int.MaxValue, 1, maxDepth, rules);
                if (!foundMove || score > bestScore)
                {
                    bestScore = score;
                    bestFrom = from;
                    bestTo = to;
                    foundMove = true;
                }
            }
        }

        if (!foundMove)
            throw new InvalidOperationException("No valid destinations for any source.");

        return (bestFrom + 1) * 10000 + bestTo;
    }

    /// <inheritdoc/>
    public IReadOnlyList<AiMoveEvaluation> GetMoveEvaluations(Board board, Player player, IGameRules rules)
    {
        if (GameCatalog.Cooperative(rules.Type, board.Variant)) return [];
        var evaluations = new List<AiMoveEvaluation>();
        var sources = rules.GetAvailableMoves(board, player);
        int maxDepth = GetMaxDepth(board, rules.Type);

        foreach (var from in sources)
        {
            var dests = rules.GetValidDestinations(board, from, player);
            foreach (var to in dests)
            {
                var clone = board.Clone();
                rules.ExecuteMove(clone, from, to, player);
                int score = Minimax(clone, player, false, int.MinValue, int.MaxValue, 1, maxDepth, rules);
                evaluations.Add(new AiMoveEvaluation(to, score, null));
            }
        }
        return evaluations;
    }

    private int Minimax(Board board, Player maximiser, bool isMaximising,
                        int alpha, int beta, int depth, int maxDepth, IGameRules rules)
    {
        var currentPlayer = isMaximising ? maximiser : (maximiser == Player.X ? Player.O : Player.X);

        // Pass the side to move so rules like chess can tell checkmate from stalemate.
        var result = rules.CheckResult(board, currentPlayer);

        if (result != GameResult.InProgress)
            return Evaluate(result, maximiser, depth);

        if (depth >= maxDepth)
            return rules.HeuristicEvaluate(board, maximiser);

        var sources = rules.GetAvailableMoves(board, currentPlayer);
        // A non-terminal Reversi position can require a pass. Only placements consume search depth.
        if (rules.Type == GameType.Othello && rules.GetValidDestinations(board, -1, currentPlayer).Count == 0)
            return Minimax(board, maximiser, !isMaximising, alpha, beta, depth, maxDepth, rules);

        if (isMaximising)
        {
            int max = int.MinValue;
            foreach (var from in sources)
            {
                var dests = rules.GetValidDestinations(board, from, currentPlayer);
                foreach (var to in dests)
                {
                    var clone = board.Clone();
                    rules.ExecuteMove(clone, from, to, currentPlayer);
                    int score = Minimax(clone, maximiser, false, alpha, beta, depth + 1, maxDepth, rules);
                    max = Math.Max(max, score);
                    alpha = Math.Max(alpha, score);
                    if (beta <= alpha) break;
                }
                if (beta <= alpha) break;
            }
            return max;
        }
        else
        {
            int min = int.MaxValue;
            foreach (var from in sources)
            {
                var dests = rules.GetValidDestinations(board, from, currentPlayer);
                foreach (var to in dests)
                {
                    var clone = board.Clone();
                    rules.ExecuteMove(clone, from, to, currentPlayer);
                    int score = Minimax(clone, maximiser, true, alpha, beta, depth + 1, maxDepth, rules);
                    min = Math.Min(min, score);
                    beta = Math.Min(beta, score);
                    if (beta <= alpha) break;
                }
                if (beta <= alpha) break;
            }
            return min;
        }
    }

    private static int Evaluate(GameResult result, Player maximiser, int depth)
    {
        if (result == GameResult.Draw) return 0;

        bool maximiserWon = (result == GameResult.XWins && maximiser == Player.X)
                         || (result == GameResult.OWins && maximiser == Player.O);

        return maximiserWon ? 1000000 - depth : depth - 1000000;
    }
}
