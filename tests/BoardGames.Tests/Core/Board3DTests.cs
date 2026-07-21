using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using Xunit;

namespace BoardGames.Tests.Core;

public class Board3DTests
{
    private readonly TicTacToeRules _rules = new();

    [Fact]
    public void New3DBoard_HasCorrectCellCount()
    {
        var config = new BoardConfiguration(3, 3, 3);
        var board = new Board(config);
        Assert.Equal(27, board.CellCount);
    }

    [Fact]
    public void CheckResult_Detects3DWin_AcrossLayers()
    {
        var config = new BoardConfiguration(3, 3, 3);
        var board = new Board(config);
        _rules.InitializeBoard(board);
        
        // (0,0,0), (0,0,1), (0,0,2)
        board.MakeMove(0, Player.X, PieceType.Mark);
        board.MakeMove(9, Player.X, PieceType.Mark);
        board.MakeMove(18, Player.X, PieceType.Mark);
        
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board));
    }

    [Fact]
    public void CheckResult_Detects3DDiagonalWin()
    {
        var config = new BoardConfiguration(3, 3, 3);
        var board = new Board(config);
        _rules.InitializeBoard(board);
        
        // (0,0,0), (1,1,1), (2,2,2)
        // 0*9 + 0*3 + 0 = 0
        // 1*9 + 1*3 + 1 = 13
        // 2*9 + 2*3 + 2 = 26
        board.MakeMove(0, Player.X, PieceType.Mark);
        board.MakeMove(13, Player.X, PieceType.Mark);
        board.MakeMove(26, Player.X, PieceType.Mark);
        
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board));
    }
}
