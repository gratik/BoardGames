using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Nim, the old take-away game with the best-known winning formula in mathematics. Matches lie in
/// heaps; on your turn take as many as you like, at least one, from a single heap. In the usual
/// (misère) game whoever takes the last match loses; in the normal game whoever takes it wins.
///
/// The heaps (the variant): 1, 3, 5 and 7, the Marienbad game (misère); 3, 4 and 5 (misère); and 3, 4
/// and 5 where the last match wins. The board is an 8×8 grid: heap h is row h, its matches in columns
/// 0 onwards (X's pawns, whoever's). Clicking a match takes it and every match to its right.
/// <see cref="LastCell"/> remembers who took last, so the result doesn't depend on whose turn it is.
///
/// The winning formula (Charles Bouton, 1901): XOR the heap sizes together. A position with a total of
/// 0 is lost for the player to move in the normal game; in misère play the same holds until every heap
/// is 0 or 1, when you must leave an odd number of single matches instead. Hard always plays it; Medium
/// plays it some of the time; Easy takes at random.
/// </summary>
public sealed class NimRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.Nim;

    public const int Size = 8;
    public static readonly int LastCell = Size * Size - 1;
    public static readonly IReadOnlyList<string> Variants = ["1-3-5-7 (last match loses)", "3-4-5 (last match loses)", "3-4-5 (last match wins)"];
    private static readonly int[][] Starts = [[1, 3, 5, 7], [3, 4, 5], [3, 4, 5]];

    private readonly Random _random;

    public NimRules() : this(new Random()) { }
    public NimRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    public static int[] StartFor(int variant) => Starts[Math.Clamp(variant, 0, Starts.Length - 1)];

    /// <summary>Whether the player who takes the last match loses (the misère game).</summary>
    public static bool Misere(Board board) => board.Variant != 2;

    public static int HeapCount(Board board) => StartFor(board.Variant).Length;

    public static int Heap(Board board, int h)
    {
        int n = 0;
        while (n < Size - 1 && board[h * Size + n] != Player.None) n++;
        return n;
    }

    public static int[] Heaps(Board board) => Enumerable.Range(0, HeapCount(board)).Select(h => Heap(board, h)).ToArray();

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        var start = StartFor(board.Variant);
        for (int h = 0; h < start.Length; h++)
            for (int k = 0; k < start[h]; k++) board.MakeMove(h * Size + k, Player.X, PieceType.Pawn);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || Heaps(board).Any(n => n > 0)) return GameResult.InProgress;
        var last = board[LastCell];
        if (last == Player.None) return GameResult.InProgress;
        var winner = Misere(board) ? (last == Player.X ? Player.O : Player.X) : last;
        return winner.WinFor();
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        IsValidBoard(board) && player is Player.X or Player.O && CheckResult(board) == GameResult.InProgress ? [-1] : [];

    /// <summary>Every match: clicking one takes it and those to its right.</summary>
    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (from != -1 || GetAvailableMoves(board, player).Count == 0) return [];
        var cells = new List<int>();
        for (int h = 0; h < HeapCount(board); h++)
            for (int k = 0; k < Heap(board, h); k++) cells.Add(h * Size + k);
        return cells;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("Take matches from one heap.");
        int h = to / Size, n = Heap(board, h);
        for (int k = to % Size; k < n; k++) board.UndoMove(h * Size + k);
        board.MakeMove(LastCell, player, PieceType.Mark);
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => 0;
    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── The formula ─────────────────────────────────────────────────

    public static int NimSum(IEnumerable<int> heaps) => heaps.Aggregate(0, (a, b) => a ^ b);

    /// <summary>A winning move (heap, how many to leave there), or null when every move loses against best play.</summary>
    public static (int Heap, int Leave)? WinningMove(int[] heaps, bool misere)
    {
        bool endgame = heaps.All(n => n <= 1);
        if (misere && endgame)
        {
            // Only single matches: leave an odd number of them.
            int ones = heaps.Count(n => n == 1);
            return ones % 2 == 0 && ones > 0 ? (Array.IndexOf(heaps, 1), 0) : null;
        }
        int sum = NimSum(heaps);
        if (misere && heaps.Count(n => n > 1) == 1)
        {
            // The last big heap: cut it to leave an odd number of single heaps.
            int big = Array.FindIndex(heaps, n => n > 1), ones = heaps.Count(n => n == 1);
            return (big, ones % 2 == 0 ? 1 : 0);
        }
        if (sum == 0) return null;
        for (int h = 0; h < heaps.Length; h++)
            if ((heaps[h] ^ sum) < heaps[h]) return (h, heaps[h] ^ sum);
        return null;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (GetAvailableMoves(board, player).Count == 0) return null;
        var heaps = Heaps(board);
        static int Encode(int h, int leave) => (-1 + 1) * 10000 + h * Size + leave;
        bool wise = difficulty switch { Difficulty.Hard => true, Difficulty.Medium => _random.Next(3) > 0, _ => false };
        if (wise && WinningMove(heaps, Misere(board)) is var (heap, leave)) return Encode(heap, leave);
        // A losing position, or not looking: take one or a few from a random heap, playing for time.
        var nonEmpty = Enumerable.Range(0, heaps.Length).Where(h => heaps[h] > 0).ToList();
        int pick = nonEmpty[_random.Next(nonEmpty.Count)];
        int take = difficulty == Difficulty.Easy ? _random.Next(1, heaps[pick] + 1) : 1;
        return Encode(pick, heaps[pick] - take);
    }

    // ── Prompts and notation ────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (GetAvailableMoves(board, toMove).Count == 0) return null;
        return $"Heaps of {string.Join(", ", Heaps(board))}. Click a match to take it and every match to its right, from one heap. " +
               (Misere(board) ? "Whoever takes the last match loses." : "Whoever takes the last match wins.");
    }

    /// <summary>"Took 3 from heap 2, leaving 1".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        int h = to / Size, taken = Heap(before, h) - Heap(after, h);
        return $"Took {taken} from heap {h + 1}, leaving {Heap(after, h)}";
    }
}
