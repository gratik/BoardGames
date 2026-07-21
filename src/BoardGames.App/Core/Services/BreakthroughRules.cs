using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

public sealed class BreakthroughRules : IGameRules
{
    public GameType Type => GameType.Breakthrough;

    public void InitializeBoard(Board board)
    {
        if (board.Size != 8) return;

        // Player O (Black) at top (rows 0, 1)
        for (int i = 0; i < 16; i++)
        {
            board.MakeMove(i, Player.O, PieceType.Pawn);
        }

        // Player X (White) at bottom (rows 6, 7)
        for (int i = 48; i < 64; i++)
        {
            board.MakeMove(i, Player.X, PieceType.Pawn);
        }
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        // Check if any Player X reached row 0
        for (int i = 0; i < board.Size; i++)
        {
            if (board[i] == Player.X) return GameResult.XWins;
        }

        // Check if any Player O reached row Size-1
        int lastRowStart = (board.Size - 1) * board.Size;
        for (int i = lastRowStart; i < lastRowStart + board.Size; i++)
        {
            if (board[i] == Player.O) return GameResult.OWins;
        }

        // Check if any player has no pieces left
        bool xExists = false;
        bool oExists = false;
        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == Player.X) xExists = true;
            else if (board[i] == Player.O) oExists = true;
            if (xExists && oExists) break;
        }

        if (!xExists) return GameResult.OWins;
        if (!oExists) return GameResult.XWins;

        return GameResult.InProgress;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        var sources = new List<int>();
        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == player)
            {
                if (GetValidDestinations(board, i, player).Count > 0)
                {
                    sources.Add(i);
                }
            }
        }
        return sources;
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (from < 0 || board[from] != player) return Array.Empty<int>();

        var dests = new List<int>();
        int r = from / board.Size;
        int c = from % board.Size;
        int dir = player == Player.X ? -1 : 1;

        int nr = r + dir;
        if (nr >= 0 && nr < board.Size)
        {
            // Forward, Left-Diagonal, Right-Diagonal
            for (int dc = -1; dc <= 1; dc++)
            {
                int nc = c + dc;
                if (nc >= 0 && nc < board.Size)
                {
                    int target = nr * board.Size + nc;
                    var targetPlayer = board[target];

                    if (dc == 0) // Straight forward
                    {
                        if (targetPlayer == Player.None)
                        {
                            dests.Add(target);
                        }
                    }
                    else // Diagonal
                    {
                        if (targetPlayer != player) // Empty or Opponent
                        {
                            dests.Add(target);
                        }
                    }
                }
            }
        }

        return dests;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        board.UndoMove(from);
        board.MakeMove(to, player, PieceType.Pawn);
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        var result = CheckResult(board);
        if (result == (maximizer == Player.X ? GameResult.XWins : GameResult.OWins)) return 10000;
        if (result == (maximizer == Player.X ? GameResult.OWins : GameResult.XWins)) return -10000;

        int score = 0;
        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == Player.None) continue;

            int r = i / board.Size;
            int dist = maximizer == Player.X ? (board.Size - 1 - r) : r;
            
            if (board[i] == maximizer)
            {
                score += 10 + dist * dist;
            }
            else
            {
                score -= 10 + (board.Size - 1 - dist) * (board.Size - 1 - dist);
            }
        }

        return score;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;
}
