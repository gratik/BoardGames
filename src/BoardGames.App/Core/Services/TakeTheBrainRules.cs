using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

public sealed class TakeTheBrainRules : IGameRules
{
    public GameType Type => GameType.TakeTheBrain;

    private static readonly int[] Pointers = new int[64]
    {
        28, 60, 60, 60, 60, 60, 60, 56,
        30, 62, 62, 62, 62, 62, 62, 120,
        31, 127, 127, 127, 127, 127, 127, 241,
        31, 255, 255, 255, 255, 255, 255, 241,
        31, 255, 255, 255, 255, 255, 255, 241,
        15, 254, 254, 254, 254, 254, 254, 193,
        7, 227, 227, 227, 227, 227, 227, 193,
        7, 71, 71, 71, 71, 71, 71, 193
    };

    private static readonly int[] PlayerXNumskullStarts = { 7 * 8 + 2, 7 * 8 + 3, 7 * 8 + 5, 5 * 8 + 3 };
    private static readonly int[] PlayerONumskullStarts = { 0 * 8 + 2, 0 * 8 + 4, 0 * 8 + 5, 2 * 8 + 4 };

    public void InitializeBoard(Board board)
    {
        if (board.Size != 8) return;

        // Player O (Red) at top
        board.MakeMove(0 * 8 + 2, Player.O, PieceType.Numskull);
        board.MakeMove(0 * 8 + 3, Player.O, PieceType.Brain);
        board.MakeMove(0 * 8 + 4, Player.O, PieceType.Numskull);
        board.MakeMove(0 * 8 + 5, Player.O, PieceType.Numskull);
        
        board.MakeMove(1 * 8 + 1, Player.O, PieceType.Ninny);
        board.MakeMove(1 * 8 + 2, Player.O, PieceType.Ninny);
        board.MakeMove(1 * 8 + 3, Player.O, PieceType.Ninny);
        board.MakeMove(1 * 8 + 4, Player.O, PieceType.Ninny);
        board.MakeMove(1 * 8 + 5, Player.O, PieceType.Ninny);
        board.MakeMove(1 * 8 + 6, Player.O, PieceType.Ninny);
        
        board.MakeMove(2 * 8 + 3, Player.O, PieceType.Ninny);
        board.MakeMove(2 * 8 + 4, Player.O, PieceType.Numskull);

        // Player X (Blue) at bottom
        board.MakeMove(7 * 8 + 2, Player.X, PieceType.Numskull);
        board.MakeMove(7 * 8 + 4, Player.X, PieceType.Brain);
        board.MakeMove(7 * 8 + 3, Player.X, PieceType.Numskull);
        board.MakeMove(7 * 8 + 5, Player.X, PieceType.Numskull);
        
        board.MakeMove(6 * 8 + 1, Player.X, PieceType.Ninny);
        board.MakeMove(6 * 8 + 2, Player.X, PieceType.Ninny);
        board.MakeMove(6 * 8 + 3, Player.X, PieceType.Ninny);
        board.MakeMove(6 * 8 + 4, Player.X, PieceType.Ninny);
        board.MakeMove(6 * 8 + 5, Player.X, PieceType.Ninny);
        board.MakeMove(6 * 8 + 6, Player.X, PieceType.Ninny);
        
        board.MakeMove(5 * 8 + 4, Player.X, PieceType.Ninny);
        board.MakeMove(5 * 8 + 3, Player.X, PieceType.Numskull);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        bool xBrainExists = false;
        bool oBrainExists = false;

        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == Player.X && board.GetPiece(i) == PieceType.Brain)
            {
                xBrainExists = true;
            }
            else if (board[i] == Player.O && board.GetPiece(i) == PieceType.Brain)
            {
                oBrainExists = true;
            }
        }

        if (!xBrainExists) return GameResult.OWins;
        if (!oBrainExists) return GameResult.XWins;

        // Tie if only brains left
        bool otherPiecesX = false;
        bool otherPiecesO = false;
        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == Player.X && board.GetPiece(i) != PieceType.Brain) otherPiecesX = true;
            if (board[i] == Player.O && board.GetPiece(i) != PieceType.Brain) otherPiecesO = true;
            if (otherPiecesX && otherPiecesO) break;
        }

        if (!otherPiecesX && !otherPiecesO) return GameResult.Draw;

        return GameResult.InProgress;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        var sources = new List<int>();
        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == player && GetValidDestinations(board, i, player).Count > 0)
                sources.Add(i);
        }
        return sources;
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (from < 0 || from >= 64 || board[from] != player) return Array.Empty<int>();

        var dests = new List<int>();
        int r = from / 8;
        int c = from % 8;
        var piece = board.GetPiece(from);
        int pointers = Pointers[from];

        var directions = new (int dr, int dc, int flag)[]
        {
            (-1, 0, 1),    // N
            (-1, 1, 2),    // NE
            (0, 1, 4),     // E
            (1, 1, 8),     // SE
            (1, 0, 16),    // S
            (1, -1, 32),   // SW
            (0, -1, 64),   // W
            (-1, -1, 128)  // NW
        };

        foreach (var dir in directions)
        {
            if ((pointers & dir.flag) != 0)
            {
                if (piece == PieceType.Numskull)
                {
                    int currR = r + dir.dr;
                    int currC = c + dir.dc;
                    while (IsInside(currR, currC))
                    {
                        int index = currR * 8 + currC;
                        if (board[index] == player) break;
                        dests.Add(index);
                        if (board[index] != Player.None) break;
                        currR += dir.dr;
                        currC += dir.dc;
                    }
                }
                else // Brain or Ninny
                {
                    AddIfValid(board, r + dir.dr, c + dir.dc, player, dests);
                }
            }
        }

        return dests;
    }

    private bool IsInside(int r, int c) => r >= 0 && r < 8 && c >= 0 && c < 8;

    private void AddIfValid(Board board, int r, int c, Player player, List<int> dests)
    {
        if (IsInside(r, c))
        {
            int index = r * 8 + c;
            if (board[index] != player)
                dests.Add(index);
        }
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (from == -1) throw new ArgumentException("Take the Brain requires a source cell.");
        var piece = board.GetPiece(from);
        board.UndoMove(from);

        // Ninny to Numskull promotion
        if (piece == PieceType.Ninny)
        {
            var targetStarts = player == Player.X ? PlayerONumskullStarts : PlayerXNumskullStarts;
            if (targetStarts.Contains(to))
            {
                piece = PieceType.Numskull;
            }
        }

        board.MakeMove(to, player, piece);
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int score = 0;
        int xBrainPos = -1;
        int oBrainPos = -1;

        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == Player.None) continue;

            int value = board.GetPiece(i) switch
            {
                PieceType.Brain => 10000,
                PieceType.Numskull => 100,
                PieceType.Ninny => 20,
                _ => 0
            };

            if (board[i] == Player.X)
            {
                if (board.GetPiece(i) == PieceType.Brain) xBrainPos = i;
                score += (maximizer == Player.X ? value : -value);
            }
            else
            {
                if (board.GetPiece(i) == PieceType.Brain) oBrainPos = i;
                score += (maximizer == Player.O ? value : -value);
            }
        }

        // Add bonus for being closer to opponent's brain
        if (xBrainPos != -1 && oBrainPos != -1)
        {
            int xr = xBrainPos / 8, xc = xBrainPos % 8;
            int or = oBrainPos / 8, oc = oBrainPos % 8;
            int dist = Math.Abs(xr - or) + Math.Abs(xc - oc);
            score += (maximizer == Player.X ? (16 - dist) * 10 : -(16 - dist) * 10);
        }

        return score;
    }

    public int[]? GetWinningLine(Board board) => null;

    public int GetPointers(int index) => (index >= 0 && index < 64) ? Pointers[index] : 0;
}
