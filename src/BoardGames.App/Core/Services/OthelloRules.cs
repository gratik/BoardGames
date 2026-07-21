using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

public sealed class OthelloRules : IGameRules
{
    public GameType Type => GameType.Othello;

    public void InitializeBoard(Board board)
    {
        int size = board.Size;
        if (size < 4) return; // Othello needs at least 4x4

        int mid = size / 2;
        // Standard Othello starting position
        board.MakeMove((mid - 1) * size + (mid - 1), Player.O, PieceType.Mark);
        board.MakeMove((mid - 1) * size + mid, Player.X, PieceType.Mark);
        board.MakeMove(mid * size + (mid - 1), Player.X, PieceType.Mark);
        board.MakeMove(mid * size + mid, Player.O, PieceType.Mark);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        var xMoves = GetValidDestinations(board, -1, Player.X);
        var oMoves = GetValidDestinations(board, -1, Player.O);

        if (xMoves.Count == 0 && oMoves.Count == 0)
        {
            int xCount = 0;
            int oCount = 0;
            for (int i = 0; i < board.CellCount; i++)
            {
                if (board[i] == Player.X) xCount++;
                else if (board[i] == Player.O) oCount++;
            }

            if (xCount > oCount) return GameResult.XWins;
            if (oCount > xCount) return GameResult.OWins;
            return GameResult.Draw;
        }

        return GameResult.InProgress;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => new[] { -1 };

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (from != -1) return Array.Empty<int>();

        var validMoves = new List<int>();
        int size = board.Size;

        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == Player.None && CanFlip(board, i, player))
            {
                validMoves.Add(i);
            }
        }

        return validMoves;
    }

    private bool CanFlip(Board board, int index, Player player)
    {
        int size = board.Size;
        int x = index % size;
        int y = index / size;
        Player opponent = player == Player.X ? Player.O : Player.X;

        int[] dx = { -1, 0, 1, -1, 1, -1, 0, 1 };
        int[] dy = { -1, -1, -1, 0, 0, 1, 1, 1 };

        for (int i = 0; i < 8; i++)
        {
            int curX = x + dx[i];
            int curY = y + dy[i];
            bool foundOpponent = false;

            while (curX >= 0 && curX < size && curY >= 0 && curY < size)
            {
                var cell = board[curY * size + curX];
                if (cell == opponent)
                {
                    foundOpponent = true;
                }
                else if (cell == player)
                {
                    if (foundOpponent) return true;
                    break;
                }
                else
                {
                    break;
                }
                curX += dx[i];
                curY += dy[i];
            }
        }

        return false;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        int size = board.Size;
        int x = to % size;
        int y = to / size;
        Player opponent = player == Player.X ? Player.O : Player.X;

        board.MakeMove(to, player, PieceType.Mark);

        int[] dx = { -1, 0, 1, -1, 1, -1, 0, 1 };
        int[] dy = { -1, -1, -1, 0, 0, 1, 1, 1 };

        for (int i = 0; i < 8; i++)
        {
            int curX = x + dx[i];
            int curY = y + dy[i];
            var toFlip = new List<int>();

            while (curX >= 0 && curX < size && curY >= 0 && curY < size)
            {
                int index = curY * size + curX;
                var cell = board[index];
                if (cell == opponent)
                {
                    toFlip.Add(index);
                }
                else if (cell == player)
                {
                    foreach (int flipIndex in toFlip)
                    {
                        board.MakeMove(flipIndex, player, PieceType.Mark);
                    }
                    break;
                }
                else
                {
                    break;
                }
                curX += dx[i];
                curY += dy[i];
            }
        }
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        var result = CheckResult(board);
        if (result == (maximizer == Player.X ? GameResult.XWins : GameResult.OWins)) return 10000;
        if (result == (maximizer == Player.X ? GameResult.OWins : GameResult.XWins)) return -10000;
        if (result == GameResult.Draw) return 0;

        int score = 0;
        int size = board.Size;
        Player opponent = maximizer == Player.X ? Player.O : Player.X;

        // Weights for different positions
        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == Player.None) continue;

            int x = i % size;
            int y = i / size;
            int weight = 1;

            // Corners are very valuable
            if ((x == 0 || x == size - 1) && (y == 0 || y == size - 1))
                weight = 50;
            // Edges are valuable
            else if (x == 0 || x == size - 1 || y == 0 || y == size - 1)
                weight = 5;

            if (board[i] == maximizer) score += weight;
            else score -= weight;
        }

        // Mobility: number of moves available
        var maxMoves = GetValidDestinations(board, -1, maximizer).Count;
        var oppMoves = GetValidDestinations(board, -1, opponent).Count;
        score += (maxMoves - oppMoves) * 10;

        return score;
    }

    public int[]? GetWinningLine(Board board) => null;

    public int GetPointers(int index) => 0;
}
