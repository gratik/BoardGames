using Xunit;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using System.Linq;

namespace BoardGames.Tests.Core;

public class ConnectFourRulesTests
{
    private readonly ConnectFourRules _rules = new();

    [Fact]
    public void CheckResult_DetectsHorizontalWin()
    {
        var board = new Board(new BoardConfiguration(7, 4));
        _rules.ExecuteMove(board, -1, 42, Player.X); // Row 6, Col 0
        _rules.ExecuteMove(board, -1, 43, Player.X); // Row 6, Col 1
        _rules.ExecuteMove(board, -1, 44, Player.X); // Row 6, Col 2
        _rules.ExecuteMove(board, -1, 45, Player.X); // Row 6, Col 3

        Assert.Equal(GameResult.XWins, _rules.CheckResult(board));
    }

    [Fact]
    public void GetValidDestinations_ObeysGravity()
    {
        var board = new Board(new BoardConfiguration(7, 4));
        var dests = _rules.GetValidDestinations(board, -1, Player.X);
        
        // Initially, all bottom row cells are valid
        Assert.Equal(7, dests.Count);
        Assert.All(dests, d => Assert.True(d >= 42 && d <= 48));

        // Place a piece in col 0
        _rules.ExecuteMove(board, -1, 42, Player.X);
        dests = _rules.GetValidDestinations(board, -1, Player.O);

        // Now col 0 destination should be row 5 (index 35)
        Assert.Contains(35, dests);
        Assert.DoesNotContain(42, dests);
    }
}

public class OthelloRulesTests
{
    private readonly OthelloRules _rules = new();

    [Fact]
    public void InitializeBoard_SetsStartingPieces()
    {
        var board = new Board(new BoardConfiguration(8, 8));
        _rules.InitializeBoard(board);

        Assert.Equal(Player.O, board[27]);
        Assert.Equal(Player.X, board[28]);
        Assert.Equal(Player.X, board[35]);
        Assert.Equal(Player.O, board[36]);
    }

    [Fact]
    public void ExecuteMove_FlipsPieces()
    {
        var board = new Board(new BoardConfiguration(8, 8));
        _rules.InitializeBoard(board);

        // Player X moves to 19 (flips 27)
        _rules.ExecuteMove(board, -1, 19, Player.X);

        Assert.Equal(Player.X, board[19]);
        Assert.Equal(Player.X, board[27]); // Flipped
        Assert.Equal(Player.X, board[28]);
    }

    [Fact]
    public void CheckResult_DetectsEndGame()
    {
        var board = new Board(new BoardConfiguration(4, 4)); // Small board for easy full
        // Fill board manually
        for (int i = 0; i < 16; i++) board.MakeMove(i, Player.X, PieceType.Mark);
        
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board));
    }
}
