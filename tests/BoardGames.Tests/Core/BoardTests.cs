using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;

namespace BoardGames.Tests.Core;

public class BoardTests
{
    private readonly TicTacToeRules _rules = new();

    [Fact]
    public void NewBoard_AllCellsEmpty()
    {
        var board = new Board();
        Assert.All(board.Cells, c => Assert.Equal(Player.None, c));
    }

    [Fact]
    public void MakeMove_PlacesPlayer_OnEmptyCell()
    {
        var board = new Board();
        board.MakeMove(4, Player.X, PieceType.Mark);
        Assert.Equal(Player.X, board[4]);
        Assert.Equal(PieceType.Mark, board.GetPiece(4));
    }

    [Theory]
    [InlineData(0, 1, 2)] // top row
    [InlineData(3, 4, 5)] // mid row
    [InlineData(6, 7, 8)] // bottom row
    [InlineData(0, 3, 6)] // left col
    [InlineData(1, 4, 7)] // mid col
    [InlineData(2, 5, 8)] // right col
    [InlineData(0, 4, 8)] // diag
    [InlineData(2, 4, 6)] // anti-diag
    public void CheckResult_DetectsXWin_ForAllWinLines(int a, int b, int c)
    {
        var board = new Board();
        board.MakeMove(a, Player.X, PieceType.Mark);
        board.MakeMove(b, Player.X, PieceType.Mark);
        board.MakeMove(c, Player.X, PieceType.Mark);
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board));
    }

    [Fact]
    public void CheckResult_DetectsOWin()
    {
        var board = new Board();
        board.MakeMove(0, Player.O, PieceType.Mark);
        board.MakeMove(1, Player.O, PieceType.Mark);
        board.MakeMove(2, Player.O, PieceType.Mark);
        Assert.Equal(GameResult.OWins, _rules.CheckResult(board));
    }

    [Fact]
    public void CheckResult_ReturnsDraw_WhenBoardFull_NoWinner()
    {
        var board = new Board();
        // X O X / O X O / O X O — draw
        int[] xMoves = [0, 2, 4, 7];
        int[] oMoves = [1, 3, 5, 6, 8];
        foreach (var i in xMoves) board.MakeMove(i, Player.X, PieceType.Mark);
        foreach (var i in oMoves) board.MakeMove(i, Player.O, PieceType.Mark);
        Assert.Equal(GameResult.Draw, _rules.CheckResult(board));
    }

    [Fact]
    public void CheckResult_ReturnsInProgress_WhenMovesRemain()
    {
        var board = new Board();
        board.MakeMove(0, Player.X, PieceType.Mark);
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board));
    }

    [Fact]
    public void GetAvailableMoves_ReturnsAllNine_WhenEmpty()
    {
        var board = new Board();
        Assert.Equal(9, board.GetAvailableMoves().Count);
    }

    [Fact]
    public void Clone_CreatesIndependentCopy()
    {
        var board = new Board();
        board.MakeMove(0, Player.X, PieceType.Mark);
        var clone = board.Clone();
        clone.MakeMove(1, Player.O, PieceType.Mark);

        Assert.Equal(Player.None, board[1]); // original unaffected
    }

    [Fact]
    public void GetWinningLine_ReturnsNull_WhenNoWinner()
    {
        var board = new Board();
        Assert.Null(_rules.GetWinningLine(board));
    }

    [Fact]
    public void GetWinningLine_ReturnsCorrectLine()
    {
        var board = new Board();
        board.MakeMove(0, Player.X, PieceType.Mark);
        board.MakeMove(1, Player.X, PieceType.Mark);
        board.MakeMove(2, Player.X, PieceType.Mark);
        var line = _rules.GetWinningLine(board);
        Assert.NotNull(line);
        Assert.Equal([0, 1, 2], line);
    }
}
