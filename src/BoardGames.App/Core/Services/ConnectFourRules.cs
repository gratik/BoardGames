using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

public sealed class ConnectFourRules : IGameRules, IMoveNotation
{
    public GameType Type => GameType.ConnectFour;

    private int[][]? _winningLines;

    public void InitializeBoard(Board board)
    {
        // Connect Four is typically 7 columns x 6 rows
        // If we are using the generic Board, we should probably ensure it's configured correctly
        // but for now let's assume it's initialized with Size=7 (cols) and we'll use 6 as rows.
        // Wait, Board class has Size. If it's 7x6, how is it represented?
        // Usually Board.Size is for both width and height if square.
        // Let's check Board.cs
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (_winningLines == null) _winningLines = GenerateWinningLines(board.Size, 1, board.WinLength);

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

            if (winner)
                return first == Player.X ? GameResult.XWins : GameResult.OWins;
        }

        return board.GetAvailableMoves().Count > 0 ? GameResult.InProgress : GameResult.Draw;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => new[] { -1 };

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (from != -1) return Array.Empty<int>();

        var validDestinations = new List<int>();
        int cols = board.Size;
        int rows = board.Size; // Assuming square for now if not specified otherwise

        for (int col = 0; col < cols; col++)
        {
            int targetRow = GetLowestEmptyRow(board, col);
            if (targetRow != -1)
            {
                validDestinations.Add(targetRow * cols + col);
            }
        }

        return validDestinations;
    }

    private int GetLowestEmptyRow(Board board, int col)
    {
        int cols = board.Size;
        int rows = board.Size;
        for (int row = rows - 1; row >= 0; row--)
        {
            if (board[row * cols + col] == Player.None)
                return row;
        }
        return -1;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (from != -1) throw new ArgumentException("Connect Four only supports placement moves (from == -1).");
        board.MakeMove(to, player, PieceType.Mark);
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (_winningLines == null) _winningLines = GenerateWinningLines(board.Size, 1, board.WinLength);

        var result = CheckResult(board);
        if (result == (maximizer == Player.X ? GameResult.XWins : GameResult.OWins)) return 10000;
        if (result == (maximizer == Player.X ? GameResult.OWins : GameResult.XWins)) return -10000;
        if (result == GameResult.Draw) return 0;

        int score = 0;
        var opponent = maximizer == Player.X ? Player.O : Player.X;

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

        // Add small bias for center columns
        int center = board.Size / 2;
        for (int r = 0; r < board.Size; r++)
        {
            for (int c = 0; c < board.Size; c++)
            {
                if (board[r * board.Size + c] == maximizer)
                    score += (center - Math.Abs(c - center)) * 2;
                else if (board[r * board.Size + c] == opponent)
                    score -= (center - Math.Abs(c - center)) * 2;
            }
        }

        return score;
    }

    private int[][] GenerateWinningLines(int size, int depth, int winLength)
    {
        var lines = new List<int[]>();
        // Connect Four usually has depth 1 (2D)
        // dx, dy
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
                            int curX = x + i * dx;
                            int curY = y + i * dy;
                            line[i] = curY * size + curX;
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
        if (_winningLines == null) _winningLines = GenerateWinningLines(board.Size, 1, board.WinLength);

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

    // ── Notation ────────────────────────────────────────────────────

    /// <summary>Columns numbered 1–7 left to right.</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover) =>
        from == -1 ? $"Column {to % before.Size + 1}" : null;
}
