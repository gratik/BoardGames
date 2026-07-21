using Xunit;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using System.Linq;

namespace BoardGames.Tests.Core;

public class ClassicMBRulesTests
{
    [Fact]
    public void Battleship_GetAvailableMoves_UsesPlacementSentinel()
    {
        var rules = new BattleshipRules();
        var board = new Board(new BoardConfiguration(10, 3));
        rules.InitializeBoard(board);

        Assert.Equal(new[] { -1 }, rules.GetAvailableMoves(board, Player.X));
        Assert.True(rules.GetValidDestinations(board, -1, Player.X).Count > 0);
    }

    [Fact]
    public void Battleship_InitializeBoard_UsesDeterministicLayout()
    {
        var rules = new BattleshipRules();
        var boardA = new Board(new BoardConfiguration(10, 3));
        var boardB = new Board(new BoardConfiguration(10, 3));

        rules.InitializeBoard(boardA);
        rules.InitializeBoard(boardB);

        for (int i = 0; i < boardA.CellCount; i++)
        {
            Assert.Equal(boardA[i], boardB[i]);
            Assert.Equal(boardA.GetPiece(i), boardB.GetPiece(i));
        }
    }

    [Fact]
    public void Battleship_ExecuteMove_DetectsHit()
    {
        var rules = new BattleshipRules();
        var board = new Board(new BoardConfiguration(10, 3));
        
        // Manual placement for deterministic test
        board.MakeMove(0, Player.O, PieceType.Destroyer);
        
        // Player X shoots at (0,0)
        rules.ExecuteMove(board, -1, 0, Player.X);
        
        Assert.Equal(PieceType.Hit, board.GetPiece(0));
        Assert.Equal(Player.X, board[0]); // Current player owns the hit mark
    }

    [Fact]
    public void Battleship_CheckResult_DetectsAllSunk()
    {
        var rules = new BattleshipRules();
        var board = new Board(new BoardConfiguration(10, 3));
        
        // Place an X ship to keep game in progress
        board.MakeMove(99, Player.X, PieceType.Destroyer);
        
        // Manual placement for O ship
        board.MakeMove(0, Player.O, PieceType.Destroyer);
        
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        
        // Sink O's only ship
        rules.ExecuteMove(board, -1, 0, Player.X);
        
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public void CodeBreaker_GetAvailableMoves_UsesPlacementSentinel()
    {
        var rules = new CodeBreakerRules();
        var board = new Board(new BoardConfiguration(11, 3));
        rules.InitializeBoard(board);

        Assert.Equal(new[] { -1 }, rules.GetAvailableMoves(board, Player.X));
        Assert.Contains(0, rules.GetValidDestinations(board, -1, Player.X));
        Assert.Contains(4, rules.GetValidDestinations(board, -1, Player.X));
    }

    [Fact]
    public void CodeBreaker_ExecuteMove_CyclesColors()
    {
        var rules = new CodeBreakerRules();
        var board = new Board(new BoardConfiguration(11, 3));
        rules.InitializeBoard(board);

        // Click first cell
        rules.ExecuteMove(board, -1, 0, Player.X);
        Assert.Equal(PieceType.Mark, board.GetPiece(0));

        // Click again
        rules.ExecuteMove(board, -1, 0, Player.X);
        Assert.Equal(PieceType.Pawn, board.GetPiece(0));
    }

    [Fact]
    public void CodeBreaker_CalculateFeedback_DetectsWin()
    {
        var rules = new CodeBreakerRules();
        var board = new Board(new BoardConfiguration(11, 3));
        
        // Secret code: Mark, Mark, Mark, Mark
        for (int i = 0; i < 4; i++) board.MakeMove(110 + i, Player.O, PieceType.Mark);

        // Guess (first 3): Mark, Mark, Mark
        for (int i = 0; i < 3; i++) board.MakeMove(i, Player.X, PieceType.Mark);

        // Execute move on 4th cell.
        // ExecuteMove will cycle current PieceType.None to PieceType.Mark (first color)
        rules.ExecuteMove(board, -1, 3, Player.X);

        // Submit the completed guess (column 4)
        rules.ExecuteMove(board, -1, 4, Player.X);

        // Check feedback (columns 4-7)
        for (int i = 4; i < 8; i++)
        {
            Assert.Equal(PieceType.BlackPeg, board.GetPiece(i));
        }
    }
}
