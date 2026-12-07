using Xunit;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using System.Linq;

namespace BoardGames.Tests.Core;

public class ClassicMBRulesTests
{
    // Battleship rules are covered in BattleshipTests.

    [Fact]
    public void CodeBreaker_GetAvailableMoves_UsesPlacementSentinel()
    {
        var rules = new CodeBreakerRules();
        var board = new Board(new BoardConfiguration(11, 3));
        rules.InitializeBoard(board);
        LockSecret(rules, board);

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
        LockSecret(rules, board);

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
        
        // Secret code: Mark, Mark, Mark, Mark (all colour 0), set and locked by the maker
        LockSecret(rules, board, code: 0);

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

    /// <summary>Code maker sets and locks a secret (code 0 = four reds by default).</summary>
    private static void LockSecret(CodeBreakerRules rules, Board board, int code = 0) =>
        rules.ExecuteMove(board, CodeBreakerRules.EncodedMoveBase + code, CodeBreakerRules.LockCell, Player.O);
}
