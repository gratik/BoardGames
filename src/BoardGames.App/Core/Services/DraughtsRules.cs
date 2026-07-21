using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

public sealed class DraughtsRules : IGameRules
{
    public GameType Type => GameType.Draughts;

    public void InitializeBoard(Board board)
    {
        if (board.Size != 8) return; // Draughts expects 8x8

        for (int r = 0; r < 8; r++)
        {
            for (int c = 0; c < 8; c++)
            {
                int index = r * 8 + c;
                if ((r + c) % 2 != 0) // Only dark squares are used
                {
                    if (r < 3)
                        board.MakeMove(index, Player.O, PieceType.Pawn); // Player O (Black) at top
                    else if (r > 4)
                        board.MakeMove(index, Player.X, PieceType.Pawn); // Player X (Red) at bottom
                }
            }
        }
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        bool xHasPieces = false;
        bool oHasPieces = false;
        bool xCanMove = false;
        bool oCanMove = false;

        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == Player.X)
            {
                xHasPieces = true;
                if (!xCanMove && GetValidDestinations(board, i, Player.X).Count > 0)
                    xCanMove = true;
            }
            else if (board[i] == Player.O)
            {
                oHasPieces = true;
                if (!oCanMove && GetValidDestinations(board, i, Player.O).Count > 0)
                    oCanMove = true;
            }
        }

        if (!xHasPieces || (xHasPieces && !xCanMove)) return GameResult.OWins;
        if (!oHasPieces || (oHasPieces && !oCanMove)) return GameResult.XWins;

        return GameResult.InProgress;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        var sources = new List<int>();
        var jumpSources = new List<int>();

        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == player)
            {
                var dests = GetValidDestinations(board, i, player);
                if (dests.Count > 0)
                {
                    sources.Add(i);
                    // Check if any destination is a jump
                    if (dests.Any(d => Math.Abs(d / 8 - i / 8) == 2))
                        jumpSources.Add(i);
                }
            }
        }

        // If there are jumps, player MUST jump (standard Draughts rule)
        return jumpSources.Count > 0 ? jumpSources : sources;
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (from < 0 || board[from] != player) return Array.Empty<int>();

        var dests = new List<int>();
        var jumps = new List<int>();
        
        int r = from / 8;
        int c = from % 8;
        bool isKing = board.GetPiece(from) == PieceType.King;

        // Possible directions
        int[] dr = player == Player.X ? new[] { -1 } : new[] { 1 };
        if (isKing) dr = new[] { -1, 1 };

        int[] dc = { -1, 1 };

        foreach (int rowDir in dr)
        {
            foreach (int colDir in dc)
            {
                // Simple move
                int tr = r + rowDir;
                int tc = c + colDir;
                if (IsInside(tr, tc) && board[tr * 8 + tc] == Player.None)
                {
                    dests.Add(tr * 8 + tc);
                }

                // Jump move
                int mr = r + rowDir;
                int mc = c + colDir;
                int jr = r + rowDir * 2;
                int jc = c + colDir * 2;
                if (IsInside(jr, jc) && board[jr * 8 + jc] == Player.None)
                {
                    var midPiece = board[mr * 8 + mc];
                    if (midPiece != Player.None && midPiece != player)
                    {
                        jumps.Add(jr * 8 + jc);
                    }
                }
            }
        }

        return jumps.Count > 0 ? jumps : dests;
    }

    private bool IsInside(int r, int c) => r >= 0 && r < 8 && c >= 0 && c < 8;

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (from == -1) throw new ArgumentException("Draughts requires a source cell.");
        
        int fr = from / 8;
        int fc = from % 8;
        int tr = to / 8;
        int tc = to % 8;

        var piece = board.GetPiece(from);

        // Capture logic
        if (Math.Abs(tr - fr) == 2)
        {
            int mr = (fr + tr) / 2;
            int mc = (fc + tc) / 2;
            board.UndoMove(mr * 8 + mc);
        }

        board.UndoMove(from);
        
        // Promotion logic
        if ((player == Player.X && tr == 0) || (player == Player.O && tr == 7))
        {
            piece = PieceType.King;
        }

        board.MakeMove(to, player, piece);
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int score = 0;
        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == Player.None) continue;

            int value = board.GetPiece(i) == PieceType.King ? 30 : 10;
            if (board[i] == maximizer) score += value;
            else score -= value;
        }
        return score;
    }
    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;
}
