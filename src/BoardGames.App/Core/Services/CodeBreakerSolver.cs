using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Code-cracking logic for Code Breaker (4 pegs, 6 colours, repeats allowed = 1296 codes).
/// A code is an int 0..1295 whose base-6 digits are the peg colours, left to right.
/// The solver only ever sees past guesses and their black/white feedback, never the secret.
/// </summary>
public static class CodeBreakerSolver
{
    public const int Colours = 6;
    public const int Pegs = 4;
    public const int CodeCount = 1296; // 6^4

    /// <summary>Knuth's opening guess (two colours, paired: e.g. red red blue blue).</summary>
    public static readonly int KnuthOpening = Encode([0, 0, 1, 1]);

    public static int Encode(IReadOnlyList<int> pegs)
    {
        int code = 0;
        for (int i = 0; i < Pegs; i++) code = code * Colours + pegs[i];
        return code;
    }

    public static int[] Decode(int code)
    {
        var pegs = new int[Pegs];
        for (int i = Pegs - 1; i >= 0; i--)
        {
            pegs[i] = code % Colours;
            code /= Colours;
        }
        return pegs;
    }

    /// <summary>Black = right colour, right place. White = right colour, wrong place.</summary>
    public static (int Black, int White) Score(int guess, int secret)
    {
        Span<int> g = stackalloc int[Pegs];
        Span<int> s = stackalloc int[Pegs];
        for (int i = Pegs - 1; i >= 0; i--)
        {
            g[i] = guess % Colours; guess /= Colours;
            s[i] = secret % Colours; secret /= Colours;
        }

        int black = 0;
        Span<int> gCount = stackalloc int[Colours];
        Span<int> sCount = stackalloc int[Colours];
        for (int i = 0; i < Pegs; i++)
        {
            if (g[i] == s[i]) black++;
            else { gCount[g[i]]++; sCount[s[i]]++; }
        }

        int white = 0;
        for (int c = 0; c < Colours; c++) white += Math.Min(gCount[c], sCount[c]);
        return (black, white);
    }

    /// <summary>All codes that would have produced exactly the feedback seen so far.</summary>
    public static List<int> Candidates(IReadOnlyList<(int Guess, int Black, int White)> history)
    {
        var result = new List<int>();
        for (int code = 0; code < CodeCount; code++)
        {
            bool fits = true;
            foreach (var (guess, black, white) in history)
            {
                var (b, w) = Score(guess, code);
                if (b != black || w != white) { fits = false; break; }
            }
            if (fits) result.Add(code);
        }
        return result;
    }

    /// <summary>
    /// Picks the next guess. Easy only uses the most recent feedback, Medium plays any code
    /// consistent with all feedback, Hard uses Knuth's minimax (solves any code in ≤ 5 guesses).
    /// </summary>
    public static int NextGuess(IReadOnlyList<(int Guess, int Black, int White)> history, Difficulty difficulty, Random random)
    {
        if (history.Count == 0)
            return difficulty == Difficulty.Hard ? KnuthOpening : random.Next(CodeCount);

        if (difficulty == Difficulty.Easy)
        {
            var loose = Candidates([history[^1]]);
            return loose[random.Next(loose.Count)];
        }

        var candidates = Candidates(history);
        if (candidates.Count == 0) return random.Next(CodeCount); // inconsistent feedback; shouldn't happen
        if (candidates.Count == 1 || difficulty == Difficulty.Medium)
            return candidates[random.Next(candidates.Count)];

        return KnuthMinimax(candidates);
    }

    /// <summary>
    /// Chooses the guess whose worst-case feedback leaves the fewest candidates,
    /// preferring guesses that could themselves be the answer, then the lowest code.
    /// </summary>
    private static int KnuthMinimax(List<int> candidates)
    {
        var isCandidate = new bool[CodeCount];
        foreach (var c in candidates) isCandidate[c] = true;

        int best = -1, bestWorst = int.MaxValue;
        bool bestIsCandidate = false;
        Span<int> buckets = stackalloc int[(Pegs + 1) * (Pegs + 1)];
        for (int guess = 0; guess < CodeCount; guess++)
        {
            buckets.Clear();
            int worst = 0;
            foreach (var secret in candidates)
            {
                var (b, w) = Score(guess, secret);
                int n = ++buckets[b * (Pegs + 1) + w];
                if (n > worst) worst = n;
            }

            bool better = worst < bestWorst || (worst == bestWorst && isCandidate[guess] && !bestIsCandidate);
            if (better)
            {
                best = guess;
                bestWorst = worst;
                bestIsCandidate = isCandidate[guess];
            }
        }
        return best;
    }
}
