using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

public sealed class CodeBreakerRules : IGameRules
{
    public GameType Type => GameType.CodeBreaker;

    private readonly Random _random = new();

    // The secret code is stored in the last 4 cells of the board (index 110-113 for a 11x11 board)
    private const int SecretCodeStart = 110;
    private const int RowSize = 11;
    private const int CodeSize = 4;

    public void InitializeBoard(Board board)
    {
        // 11 rows, 6 columns
        // Row 10 (index 60-63) holds the secret code
        var possibleColors = GetPossibleColors();
        for (int i = 0; i < CodeSize; i++)
        {
            var color = possibleColors[_random.Next(possibleColors.Length)];
            board.MakeMove(SecretCodeStart + i, Player.O, color);
        }
    }

    private PieceType[] GetPossibleColors() => new[]
    {
        PieceType.Mark,
        PieceType.Pawn,
        PieceType.King,
        PieceType.Brain,
        PieceType.Numskull,
        PieceType.Ninny
    };

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        int currentRow = GetCurrentRow(board);
        if (currentRow > 0)
        {
            // Check if previous row was a win
            if (IsRowWin(board, currentRow - 1)) return GameResult.XWins;
        }

        if (currentRow >= 10) return GameResult.OWins; // Out of attempts

        return GameResult.InProgress;
    }

    private bool IsRowWin(Board board, int row)
    {
        int feedbackStart = row * RowSize + 4;
        int blackPegs = 0;
        for (int i = 0; i < 4; i++)
        {
            var type = board.GetPiece(feedbackStart + i);
            if (type == PieceType.BlackPeg) blackPegs++;
        }
        return blackPegs == 4;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (player != Player.X) return Array.Empty<int>();

        int currentRow = GetCurrentRow(board);
        if (currentRow >= 10) return Array.Empty<int>();

        return new[] { -1 };
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (from != -1 || player != Player.X) return Array.Empty<int>();

        int currentRow = GetCurrentRow(board);
        if (currentRow >= 10) return Array.Empty<int>();

        var moves = new List<int>();
        int rowStart = currentRow * RowSize;

        for (int i = 0; i < CodeSize; i++)
            moves.Add(rowStart + i);

        moves.Add(rowStart + 4);
        return moves;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (from != -1) throw new ArgumentException("Code Breaker requires from == -1.");
        if (player != Player.X) throw new ArgumentException("Only the code breaker (X) can move.");

        int currentRow = GetCurrentRow(board);
        int rowStart = currentRow * RowSize;

        // If clicking a guess cell
        if (to >= rowStart && to < rowStart + CodeSize)
        {
            var colors = GetPossibleColors();
            var currentType = board.GetPiece(to);
            int currentIndex = Array.IndexOf(colors, currentType);
            int nextIndex = (currentIndex + 1) % colors.Length;

            board.UndoMove(to);
            board.MakeMove(to, player, colors[nextIndex]);
            return;
        }

        // If clicking the submit button (column 4)
        if (to == rowStart + 4)
        {
            bool full = true;
            for (int i = 0; i < CodeSize; i++)
            {
                if (board[rowStart + i] == Player.None) { full = false; break; }
            }

            if (full)
            {
                CalculateFeedback(board, currentRow);
                // Mark row as submitted using index 10 (last column) with a dummy piece
                board.MakeMove(rowStart + 10, Player.O, PieceType.Hit);
            }
        }
    }

    private void CalculateFeedback(Board board, int row)
    {
        int rowStart = row * RowSize;
        var guess = new List<PieceType>();
        for (int i = 0; i < CodeSize; i++) guess.Add(board.GetPiece(rowStart + i));

        var secret = new List<PieceType>();
        for (int i = 0; i < CodeSize; i++) secret.Add(board.GetPiece(SecretCodeStart + i));

        int black = 0;
        int white = 0;

        var secretUsed = new bool[CodeSize];
        var guessUsed = new bool[CodeSize];

        // Black pegs
        for (int i = 0; i < CodeSize; i++)
        {
            if (guess[i] == secret[i])
            {
                black++;
                secretUsed[i] = true;
                guessUsed[i] = true;
            }
        }

        // White pegs
        for (int i = 0; i < CodeSize; i++)
        {
            if (guessUsed[i]) continue;
            for (int j = 0; j < CodeSize; j++)
            {
                if (!secretUsed[j] && guess[i] == secret[j])
                {
                    white++;
                    secretUsed[j] = true;
                    break;
                }
            }
        }

        // Place feedback pegs in columns 4-7
        // (Wait, I'll use 8 columns total)
        for (int i = 0; i < black; i++) board.MakeMove(rowStart + 4 + i, Player.O, PieceType.BlackPeg);
        for (int i = 0; i < white; i++) board.MakeMove(rowStart + 4 + black + i, Player.O, PieceType.WhitePeg);
    }

    private int GetCurrentRow(Board board)
    {
        for (int r = 0; r < 10; r++)
        {
            int rowStart = r * RowSize;
            // A row is "submitted" if the marker in column 10 is present
            if (board.GetPiece(rowStart + 10) == PieceType.None) return r;
        }
        return 10;
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => 0; // AI doesn't "play" CodeBreaker yet beyond setting code
    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;
}
