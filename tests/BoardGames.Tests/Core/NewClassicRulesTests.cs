using Xunit;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using System.Linq;

namespace BoardGames.Tests.Core;

public class NewClassicRulesTests
{
    [Fact]
    public void Gomoku_CheckResult_DetectsFiveInRow()
    {
        var rules = new GomokuRules();
        var board = new Board(new BoardConfiguration(15, 5));
        rules.InitializeBoard(board);

        // Place 4 in a row
        for (int i = 0; i < 4; i++) board.MakeMove(i, Player.X, PieceType.Mark);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));

        // Place 5th
        board.MakeMove(4, Player.X, PieceType.Mark);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public void Breakthrough_CheckResult_DetectsHomeRowReach()
    {
        var rules = new BreakthroughRules();
        var board = new Board(new BoardConfiguration(8, 3)); // Use valid winLength
        rules.InitializeBoard(board);

        // Player X starts at rows 6, 7. Reach row 0 to win.
        board.MakeMove(0, Player.X, PieceType.Pawn);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));

        // Reset and check Player O (starts at 0, 1. Reach row 7 to win)
        board.UndoMove(0);
        board.MakeMove(63, Player.O, PieceType.Pawn);
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));
    }

    [Fact]
    public void Breakthrough_GetValidDestinations_RestrictsMovement()
    {
        var rules = new BreakthroughRules();
        var board = new Board(new BoardConfiguration(8, 3));
        
        // Player X at (row 5, col 4) index = 5*8 + 4 = 44
        board.MakeMove(44, Player.X, PieceType.Pawn);

        var dests = rules.GetValidDestinations(board, 44, Player.X);
        // Should move to row 4: (4,3), (4,4), (4,5) -> indices 35, 36, 37
        Assert.Contains(35, dests);
        Assert.Contains(36, dests);
        Assert.Contains(37, dests);
        Assert.Equal(3, dests.Count);

        // Block straight forward with own piece
        board.MakeMove(36, Player.X, PieceType.Pawn);
        dests = rules.GetValidDestinations(board, 44, Player.X);
        Assert.DoesNotContain(36, dests);
        Assert.Equal(2, dests.Count);

        // Block diagonal with own piece
        board.MakeMove(35, Player.X, PieceType.Pawn);
        dests = rules.GetValidDestinations(board, 44, Player.X);
        Assert.Single(dests);
        Assert.Contains(37, dests);

        // Can capture opponent diagonally
        board.MakeMove(35, Player.O, PieceType.Pawn);
        dests = rules.GetValidDestinations(board, 44, Player.X);
        Assert.Contains(35, dests);
        Assert.Contains(37, dests);
        Assert.Equal(2, dests.Count);
    }
}
