using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Strategies;

/// <summary>
/// Medium AI strategy — wins immediately if possible, blocks opponent wins,
/// otherwise scores legal moves with the game's heuristic (skipping immediate
/// blunders where affordable) and picks from the strongest tier.
/// </summary>
public sealed class WeightedStrategy : IAiStrategy
{
    private const int HeuristicMoveBudget = 80;
    private const int SafetyCheckBudget = 40;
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

        var moves = (from source in rules.GetAvailableMoves(board, player)
                     from target in rules.GetValidDestinations(board, source, player)
                     select (source, target)).ToList();

        if (moves.Count == 0)
            throw new InvalidOperationException("No available moves.");

        if (moves.Count == 1)
            return Encode(moves[0].source, moves[0].target);

        // 3. Score candidate moves using the game's own heuristic (and avoid handing
        //    a two-player opponent an immediate win when another move is safe).
        if (moves.Count <= HeuristicMoveBudget && !rules.Type.KeepsHandsPrivate(board.Variant))
        {
            var opponent = player.Next(board.Players);
            bool checkSafety = board.Players == 2 && moves.Count <= SafetyCheckBudget;
            var scored = new List<(int Move, int Score, bool Safe)>(moves.Count);
            foreach (var (source, target) in moves)
            {
                var after = board.Clone();
                rules.ExecuteMove(after, source, target, player);
                var result = rules.CheckResult(after, opponent);
                int score = result == player.WinFor() ? int.MaxValue
                    : result == opponent.WinFor() ? int.MinValue
                    : rules.HeuristicEvaluate(after, player);
                bool safe = !checkSafety || result != opponent.WinFor()
                    && (result != GameResult.InProgress || FindWinningMove(after, opponent, rules) is null);
                scored.Add((Encode(source, target), score, safe));
            }

            // Avoid immediate blunders when at least one safe move exists.
            var candidates = checkSafety && scored.Any(s => s.Safe)
                ? scored.Where(s => s.Safe).ToList()
                : scored;

            // Prefer the strongest heuristic tier (top few moves within a small
            // margin of the best) so Medium plays purposefully without collapsing
            // into deterministic mirror/first-player loops in self-play.
            int bestScore = candidates.Max(s => s.Score);
            var distinct = candidates.Select(s => s.Score).Distinct().Count();
            if (distinct > 1)
            {
                var ordered = candidates.OrderByDescending(s => s.Score).ToList();
                var top = ordered.Where(s => s.Score == bestScore).ToList();
                if (top.Count == 1 && ordered.Count >= 3 && ordered[1].Score > int.MinValue)
                {
                    // Pick the best move most of the time, with occasional variety among the top 2.
                    if (_random.Next(4) == 0)
                        return ordered[1].Move;
                }
                return top[_random.Next(top.Count)].Move;
            }
            if (checkSafety && candidates.Count < scored.Count)
                return candidates[_random.Next(candidates.Count)].Move;
        }

        // 4. Random fallback (e.g. flat heuristic or very large branching factor)
        var pick = moves[_random.Next(moves.Count)];
        return Encode(pick.source, pick.target);
    }

    private static int Encode(int from, int to) => (from + 1) * 10000 + to;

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
