using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

public sealed class BattleshipRules : IGameRules
{
    public GameType Type => GameType.Battleship;

    private const int BoardDimension = 10;

    // Deterministic layouts keep undo/restore stable (no re-randomized fleets on replay).
    private static readonly (int row, int col, bool horizontal, PieceType ship)[] XFleet =
    [
        (0, 0, true, PieceType.Carrier),
        (1, 0, true, PieceType.Battleship),
        (2, 0, true, PieceType.Cruiser),
        (3, 0, true, PieceType.Submarine),
        (4, 0, true, PieceType.Destroyer)
    ];

    private static readonly (int row, int col, bool horizontal, PieceType ship)[] OFleet =
    [
        (9, 5, true, PieceType.Carrier),
        (8, 6, true, PieceType.Battleship),
        (7, 7, true, PieceType.Cruiser),
        (6, 7, true, PieceType.Submarine),
        (5, 8, true, PieceType.Destroyer)
    ];

    public void InitializeBoard(Board board)
    {
        if (board.Size != BoardDimension) return;

        PlaceFleet(board, Player.X, XFleet);
        PlaceFleet(board, Player.O, OFleet);
    }

    private static void PlaceFleet(Board board, Player player, (int row, int col, bool horizontal, PieceType ship)[] layout)
    {
        foreach (var (row, col, horizontal, ship) in layout)
            PlaceShip(board, row, col, GetShipLength(ship), horizontal, player, ship);
    }

    private static int GetShipLength(PieceType ship) => ship switch
    {
        PieceType.Carrier => 5,
        PieceType.Battleship => 4,
        PieceType.Cruiser => 3,
        PieceType.Submarine => 3,
        PieceType.Destroyer => 2,
        _ => 0
    };

    private static void PlaceShip(Board board, int r, int c, int length, bool horizontal, Player player, PieceType ship)
    {
        for (int i = 0; i < length; i++)
        {
            int nr = r + (horizontal ? 0 : i);
            int nc = c + (horizontal ? i : 0);
            board.MakeMove(nr * BoardDimension + nc, player, ship);
        }
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        bool xShipsLeft = false;
        bool oShipsLeft = false;

        for (int i = 0; i < board.CellCount; i++)
        {
            var type = board.GetPiece(i);
            if (IsShip(type))
            {
                if (board[i] == Player.X) xShipsLeft = true;
                else if (board[i] == Player.O) oShipsLeft = true;
            }
            if (xShipsLeft && oShipsLeft) break;
        }

        if (!xShipsLeft) return GameResult.OWins;
        if (!oShipsLeft) return GameResult.XWins;

        return GameResult.InProgress;
    }

    private bool IsShip(PieceType type) => type is PieceType.Carrier or PieceType.Battleship or PieceType.Cruiser or PieceType.Submarine or PieceType.Destroyer;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
        => GetShootableCells(board, player).Count > 0 ? new[] { -1 } : Array.Empty<int>();

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
        => from == -1 ? GetShootableCells(board, player) : Array.Empty<int>();

    private static IReadOnlyList<int> GetShootableCells(Board board, Player player)
    {
        var moves = new List<int>();
        for (int i = 0; i < board.CellCount; i++)
        {
            var type = board.GetPiece(i);
            if (type == PieceType.Hit || type == PieceType.Miss) continue;
            if (board[i] == player) continue;
            moves.Add(i);
        }

        return moves;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (from != -1) throw new ArgumentException("Battleship requires from == -1.");
        if (!GetShootableCells(board, player).Contains(to))
            throw new ArgumentOutOfRangeException(nameof(to), "Cell is not a valid shot.");

        var targetType = board.GetPiece(to);

        if (IsShip(targetType) && board[to] != player)
        {
            board.UndoMove(to);
            board.MakeMove(to, player, PieceType.Hit);
        }
        else
        {
            board.MakeMove(to, player, PieceType.Miss);
        }
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        var result = CheckResult(board);
        if (result == (maximizer == Player.X ? GameResult.XWins : GameResult.OWins)) return 10000;
        if (result == (maximizer == Player.X ? GameResult.OWins : GameResult.XWins)) return -10000;

        int score = 0;
        var opponent = maximizer == Player.X ? Player.O : Player.X;

        for (int i = 0; i < board.CellCount; i++)
        {
            var type = board.GetPiece(i);
            if (IsShip(type))
            {
                if (board[i] == maximizer) score += 10;
                else score -= 10;
            }
            else if (type == PieceType.Hit)
            {
                if (board[i] == maximizer) score += 5; // We hit them
                else score -= 5; // They hit us
            }
        }

        return score;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;
}
