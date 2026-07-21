using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

public sealed class TicTacToeRules : IGameRules
{
    public GameType Type => GameType.TicTacToe;

    private int[][]? _winningLines;

    public void InitializeBoard(Board board)
    {
        _winningLines = GenerateWinningLines(board.Size, board.Depth, board.WinLength);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (_winningLines == null) _winningLines = GenerateWinningLines(board.Size, board.Depth, board.WinLength);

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
        if (from != -1) throw new ArgumentException("Tic-Tac-Toe only supports placement moves (from == -1).");
        board.MakeMove(to, player, PieceType.Mark);
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (_winningLines == null) _winningLines = GenerateWinningLines(board.Size, board.Depth, board.WinLength);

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

        return score;
    }

    private int[][] GenerateWinningLines(int size, int depth, int winLength)
    {
        var lines = new List<int[]>();
        var directions = new (int dx, int dy, int dz)[]
        {
            (1, 0, 0), (0, 1, 0), (0, 0, 1),
            (1, 1, 0), (1, -1, 0),
            (1, 0, 1), (1, 0, -1),
            (0, 1, 1), (0, 1, -1),
            (1, 1, 1), (1, 1, -1), (1, -1, 1), (1, -1, -1)
        };

        for (int z = 0; z < depth; z++)
        {
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    foreach (var (dx, dy, dz) in directions)
                    {
                        int endX = x + (winLength - 1) * dx;
                        int endY = y + (winLength - 1) * dy;
                        int endZ = z + (winLength - 1) * dz;

                        if (endX >= 0 && endX < size && endY >= 0 && endY < size && endZ >= 0 && endZ < depth)
                        {
                            var line = new int[winLength];
                            for (int i = 0; i < winLength; i++)
                            {
                                int curX = x + i * dx;
                                int curY = y + i * dy;
                                int curZ = z + i * dz;
                                line[i] = curZ * size * size + curY * size + curX;
                            }
                            lines.Add(line);
                        }
                    }
                }
            }
        }
        return lines.ToArray();
    }
    public int[]? GetWinningLine(Board board)
    {
        if (_winningLines == null) _winningLines = GenerateWinningLines(board.Size, board.Depth, board.WinLength);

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
