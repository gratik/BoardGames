using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Gomoku: five in a row on 15×15. The second variant, <see cref="Captures"/>, is Ninuki-renju's
/// capture rule: placing a stone so that it and another of yours flank exactly two enemy stones in a
/// line takes that pair, and taking five pairs wins as well as five in a row. Placing a stone between
/// two enemies is safe. The pairs each side has taken are kept as counts on cells 0 (Black's) and 1
/// (White's), which stay ordinary points (Go keeps its ko and passes the same way).
/// </summary>
public sealed class GomokuRules : IGameRules, IPhaseDescriber
{
    public GameType Type => GameType.Gomoku;

    public const int Size = 15;
    public const int Captures = 1, PairsToWin = 5;
    public static IReadOnlyList<string> Variants { get; } = ["Five in a row", "With captures"];

    private static readonly (int dr, int dc)[] Directions = [(-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (-1, 1), (1, -1), (1, 1)];

    /// <summary>How many pairs <paramref name="player"/> has taken (always 0 without captures).</summary>
    public static int Pairs(Board board, Player player) => board.GetCount(player == Player.X ? 0 : 1);

    private int[][]? _winningLines;

    public void InitializeBoard(Board board)
    {
        // Standard Gomoku is 15x15
        _winningLines = GenerateWinningLines(board.Size, 5);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (_winningLines == null) _winningLines = GenerateWinningLines(board.Size, 5);
        if (Pairs(board, Player.X) >= PairsToWin) return GameResult.XWins;
        if (Pairs(board, Player.O) >= PairsToWin) return GameResult.OWins;

        foreach (var line in _winningLines)
        {
            var first = board[line[0]];
            if (first == Player.None)
                continue;

            bool winner = true;
            foreach (var index in line)
            {
                if (board[index] != first)
                {
                    winner = false;
                    break;
                }
            }

            if (winner)
                return first == Player.X ? GameResult.XWins : GameResult.OWins;
        }

        return board.GetAvailableMoves().Count > 0 ? GameResult.InProgress : GameResult.Draw;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => new[] { -1 };

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        return from == -1 ? board.GetAvailableMoves() : Array.Empty<int>();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (from != -1) throw new ArgumentException("Gomoku only supports placement moves (from == -1).");
        board.MakeMove(to, player, PieceType.Mark);
        if (board.Variant == Captures) TakePairs(board, to, player);
    }

    /// <summary>Takes every enemy pair the stone just placed at <paramref name="at"/> flanks.</summary>
    private static void TakePairs(Board board, int at, Player player)
    {
        int n = board.Size, r = at / n, c = at % n;
        var enemy = player == Player.X ? Player.O : Player.X;
        int Cell(int k, (int dr, int dc) d) => r + d.dr * k is var rr && c + d.dc * k is var cc && rr >= 0 && rr < n && cc >= 0 && cc < n ? rr * n + cc : -1;
        foreach (var d in Directions)
        {
            int a = Cell(1, d), b = Cell(2, d), end = Cell(3, d);
            if (end < 0 || board[a] != enemy || board[b] != enemy || board[end] != player) continue;
            board.UndoMove(a);
            board.UndoMove(b);
            int store = player == Player.X ? 0 : 1;
            board.SetCount(store, board.GetCount(store) + 1);
        }
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (board.Variant != Captures || CheckResult(board) != GameResult.InProgress) return null;
        return $"Five in a row, or flank and take {PairsToWin} pairs, wins. Pairs taken: Black {Pairs(board, Player.X)}, White {Pairs(board, Player.O)}.";
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (_winningLines == null) _winningLines = GenerateWinningLines(board.Size, 5);

        var result = CheckResult(board);
        if (result == (maximizer == Player.X ? GameResult.XWins : GameResult.OWins)) return 100000;
        if (result == (maximizer == Player.X ? GameResult.OWins : GameResult.XWins)) return -100000;
        if (result == GameResult.Draw) return 0;

        var opponent = maximizer == Player.X ? Player.O : Player.X;
        // Each pair taken is worth about an open three, and more as the fifth draws near.
        int Taken(Player p) { int k = Pairs(board, p); return k * 400 + k * k * 150; }
        int score = Taken(maximizer) - Taken(opponent);

        foreach (var line in _winningLines)
        {
            int maxCount = 0;
            int oppCount = 0;

            foreach (var index in line)
            {
                if (board[index] == maximizer) maxCount++;
                else if (board[index] == opponent) oppCount++;
            }

            if (maxCount > 0 && oppCount == 0)
                score += (int)Math.Pow(10, maxCount);
            else if (oppCount > 0 && maxCount == 0)
                score -= (int)Math.Pow(10, oppCount);
        }

        return score;
    }

    private int[][] GenerateWinningLines(int size, int winLength)
    {
        var lines = new List<int[]>();
        var directions = new (int dx, int dy)[]
        {
            (1, 0), (0, 1), (1, 1), (1, -1)
        };

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                foreach (var (dx, dy) in directions)
                {
                    int endX = x + (winLength - 1) * dx;
                    int endY = y + (winLength - 1) * dy;

                    if (endX >= 0 && endX < size && endY >= 0 && endY < size)
                    {
                        var line = new int[winLength];
                        for (int i = 0; i < winLength; i++)
                        {
                            line[i] = (y + i * dy) * size + (x + i * dx);
                        }
                        lines.Add(line);
                    }
                }
            }
        }
        return lines.ToArray();
    }

    public int[]? GetWinningLine(Board board)
    {
        if (_winningLines == null) _winningLines = GenerateWinningLines(board.Size, 5);

        foreach (var line in _winningLines)
        {
            var first = board[line[0]];
            if (first == Player.None) continue;

            bool winner = true;
            foreach (var index in line)
            {
                if (board[index] != first)
                {
                    winner = false;
                    break;
                }
            }

            if (winner) return line;
        }

        return null;
    }

    public int GetPointers(int index) => 0;
}
