using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace BoardGames.App.Core.Services;

/// <summary>A position in a two-sided game that <see cref="TurnSearch"/> can look ahead from.</summary>
/// <typeparam name="TSelf">The position's own type.</typeparam>
/// <typeparam name="TMove">A move: a whole turn, or the part of one that the game counts as a step.</typeparam>
internal interface ITurnPosition<TSelf, TMove> where TSelf : ITurnPosition<TSelf, TMove>
{
    /// <summary>Whose move it is: the first side's, or the second's. A side may move several times running.</summary>
    bool FirstToMove { get; }

    /// <summary>The moves, the most promising first. Never empty unless <see cref="IsOver"/>.</summary>
    IReadOnlyList<TMove> Moves();

    TSelf Play(TMove move);

    bool IsOver { get; }

    /// <summary>How good the position is for the first side; beyond ±<see cref="TurnSearch.Won"/> it is decided.</summary>
    int Score();
}

/// <summary>
/// Looks ahead with alpha-beta, a step deeper each time, until the depth or the time runs out. For games
/// whose positions are small enough to copy.
/// </summary>
internal static class TurnSearch
{
    /// <summary>Scores at least this far from 0 are won or lost games.</summary>
    public const int Won = 100_000;
    private const int Infinity = 10_000_000;

    public static TMove Best<TPosition, TMove>(TPosition start, int depth, long limitMs, Random random, int? nodeLimit = null) where TPosition : ITurnPosition<TPosition, TMove>
    {
        var moves = new List<TMove>(start.Moves());
        if (moves.Count == 1) return moves[0];
        var after = new List<(TMove Move, TPosition Position, int Value)>(moves.Count);
        foreach (var m in moves) after.Add((m, start.Play(m), random.Next(1000)));
        after.Sort((a, b) => a.Value.CompareTo(b.Value)); // equal moves in any order

        int sign = start.FirstToMove ? 1 : -1;
        var search = new Run<TPosition, TMove>(limitMs, nodeLimit);
        var best = after[0].Move;
        for (int d = 1; d <= depth; d++)
        {
            int alpha = -Infinity;
            var scored = new List<(TMove Move, TPosition Position, int Value)>(after.Count);
            foreach (var (move, position, _) in after)
            {
                int value = sign > 0 ? search.Value(position, d - 1, alpha, Infinity) : -search.Value(position, d - 1, -Infinity, -alpha);
                if (search.OutOfTime) return best;
                scored.Add((move, position, value));
                if (value > alpha) { alpha = value; best = move; }
            }
            if (Math.Abs(alpha) >= Won / 2) break;
            // The best so far goes first next time; List.Sort isn't stable, so move it by hand.
            int at = scored.FindIndex(s => s.Value == alpha);
            var top = scored[at];
            scored.RemoveAt(at);
            scored.Insert(0, top);
            after = scored;
        }
        return best;
    }

    private sealed class Run<TPosition, TMove>(long limitMs, int? nodeLimit) where TPosition : ITurnPosition<TPosition, TMove>
    {
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private int _nodes;
        public bool OutOfTime { get; private set; }

        /// <summary>The position's value for the first side.</summary>
        public int Value(TPosition position, int depth, int alpha, int beta)
        {
            _nodes++;
            if (nodeLimit is int limit ? _nodes > limit : (_nodes & 127) == 0 && _clock.ElapsedMilliseconds > limitMs) OutOfTime = true;
            if (OutOfTime) return 0;
            if (depth <= 0 || position.IsOver)
            {
                int score = position.Score();
                return Math.Abs(score) >= Won ? score + Math.Sign(score) * Math.Max(depth, 0) : score; // sooner is better
            }
            bool first = position.FirstToMove;
            int best = first ? -Infinity : Infinity;
            foreach (var move in position.Moves())
            {
                int v = Value(position.Play(move), depth - 1, alpha, beta);
                if (OutOfTime) return 0;
                if (first) { best = Math.Max(best, v); alpha = Math.Max(alpha, v); }
                else { best = Math.Min(best, v); beta = Math.Min(beta, v); }
                if (alpha >= beta) break;
            }
            return best;
        }
    }
}
