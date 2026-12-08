using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

public sealed class TakeTheBrainRules : IGameRules
{
    public GameType Type => GameType.TakeTheBrain;

    // The printed board (REFERENCE/TakeTheBrain/GameBrain.webp) is 8 squares across and 7 down, with
    // one player starting down each side. Read exactly as printed, row by row from the top; each
    // value is the square's pointers as bits N=1, NE=2, E=4, SE=8, S=16, SW=32, W=64, NW=128.
    // The pointing hands are single pointers. The layout looks the same turned half a turn.
    private static readonly int[,] PrintedPointers =
    {
        {  4, 68, 84,  68,  56, 84, 68, 80 },
        { 21, 20, 81,  85,  16, 85, 82, 81 },
        { 21, 85, 170, 69,  84, 170, 85, 81 },
        { 21, 21, 17, 255, 255, 17, 81, 81 },
        { 21, 85, 170, 69,  84, 170, 85, 81 },
        { 21, 37, 85,   1,  85, 21, 65, 81 },
        {  5, 68, 69, 131,  68, 69, 68, 64 },
    };

    /// <summary>Squares across and down in play. The board is stored in an 8×8 grid whose last column is unused.</summary>
    public const int Columns = 7, Rows = 8;

    // In play the printed board is turned a quarter turn anticlockwise, so its left-hand player (X)
    // sits at the bottom and its right-hand player (O) at the top, like every other game here.
    // Printed square (r, c) becomes row 7 − c, column r, and each pointer turns with it (N → W, E → N…).
    private static readonly int[] Pointers = BuildPointers();

    private static int[] BuildPointers()
    {
        var pointers = new int[64];
        for (int r = 0; r < 7; r++)
            for (int c = 0; c < 8; c++)
            {
                int m = PrintedPointers[r, c];
                pointers[(7 - c) * 8 + r] = ((m << 6) | (m >> 2)) & 0xFF;
            }
        return pointers;
    }

    // Each side starts on its own edge: the Brain in the middle, two Numskulls either side of it, and
    // seven Ninnies in the row in front (the circles printed on the board).
    private static readonly int[] PlayerXNumskullStarts = { 7 * 8 + 1, 7 * 8 + 2, 7 * 8 + 4, 7 * 8 + 5 };
    private static readonly int[] PlayerONumskullStarts = { 0 * 8 + 1, 0 * 8 + 2, 0 * 8 + 4, 0 * 8 + 5 };
    private const int PlayerXBrainStart = 7 * 8 + 3, PlayerOBrainStart = 0 * 8 + 3;

    /// <summary>Whether cell <paramref name="index"/> is on the board (column h of the grid is not).</summary>
    public static bool IsOnBoard(int index) => index >= 0 && index < 64 && index % 8 < Columns;

    public void InitializeBoard(Board board)
    {
        if (board.Size != 8) return;

        board.MakeMove(PlayerOBrainStart, Player.O, PieceType.Brain);
        foreach (var i in PlayerONumskullStarts) board.MakeMove(i, Player.O, PieceType.Numskull);
        for (int c = 0; c < Columns; c++) board.MakeMove(1 * 8 + c, Player.O, PieceType.Ninny);

        board.MakeMove(PlayerXBrainStart, Player.X, PieceType.Brain);
        foreach (var i in PlayerXNumskullStarts) board.MakeMove(i, Player.X, PieceType.Numskull);
        for (int c = 0; c < Columns; c++) board.MakeMove(6 * 8 + c, Player.X, PieceType.Ninny);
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

    private static bool IsInside(int r, int c) => r >= 0 && r < Rows && c >= 0 && c < Columns;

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

        // A Ninny reaching one of the opponent's Numskull starting squares is swapped for one of its
        // own Numskulls that was captured earlier, so it only happens once a Numskull has been lost.
        if (piece == PieceType.Ninny)
        {
            var targetStarts = player == Player.X ? PlayerONumskullStarts : PlayerXNumskullStarts;
            if (targetStarts.Contains(to) && CountPieces(board, player, PieceType.Numskull) < PlayerXNumskullStarts.Length)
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

    private static int CountPieces(Board board, Player player, PieceType piece)
    {
        int n = 0;
        for (int i = 0; i < board.CellCount; i++)
            if (board[i] == player && board.GetPiece(i) == piece) n++;
        return n;
    }

    public int[]? GetWinningLine(Board board) => null;

    public int GetPointers(int index) => (index >= 0 && index < 64) ? Pointers[index] : 0;
}
