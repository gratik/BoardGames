namespace BoardGames.Tests.Core;

public class CellDescriptionTests
{
    [Theory]
    [InlineData(GameType.Chess, 36, 8, Player.X, PieceType.Knight, "e4, White knight")]
    [InlineData(GameType.Chess, 4, 8, Player.O, PieceType.King, "e8, Black king")]
    [InlineData(GameType.Go, 0, 9, Player.X, PieceType.Pawn, "A9, Black stone")]
    [InlineData(GameType.Go, 8, 9, Player.O, PieceType.Pawn, "J9, White stone")]
    [InlineData(GameType.Go, 9 * 19 + 9, 19, Player.X, PieceType.Pawn, "K10, Black stone")]
    [InlineData(GameType.Othello, 27, 8, Player.O, PieceType.Pawn, "d5, White stone")]
    [InlineData(GameType.TicTacToe, 4, 3, Player.X, PieceType.Mark, "Row 2, column 2, marked X")]
    [InlineData(GameType.TicTacToe, 13, 3, Player.None, PieceType.None, "Layer 2, Row 2, column 2, empty")]
    [InlineData(GameType.ConnectFour, 45, 7, Player.O, PieceType.Pawn, "Row 7, column 4, Yellow disc")]
    [InlineData(GameType.Draughts, 40, 8, Player.X, PieceType.King, "a3, X king")]
    [InlineData(GameType.Battleship, 3, 10, Player.X, PieceType.Hit, "Row 1, column 4, hit")]
    public void Describes_PositionAndContents(GameType game, int index, int size, Player owner, PieceType piece, string expected) =>
        Assert.Equal(expected, CellDescription.Describe(game, index, size, owner, piece));

    [Fact]
    public void HiddenPieces_AreNotGivenAway() =>
        Assert.Equal("hidden", CellDescription.Contents(GameType.Battleship, Player.O, PieceType.Carrier, visible: false));

    [Fact]
    public void Seeds_AreCounted()
    {
        Assert.Equal("4 seeds", CellDescription.Contents(GameType.Mancala, Player.None, PieceType.None, 4));
        Assert.Equal("1 seed", CellDescription.Contents(GameType.Mancala, Player.None, PieceType.None, 1));
    }

    [Fact]
    public void Counts_OnlyForStackingGames()
    {
        Assert.Equal("White pawn", CellDescription.Contents(GameType.Chess, Player.X, PieceType.Pawn, 2));
        Assert.Equal("X checker ×3", CellDescription.Contents(GameType.Backgammon, Player.X, PieceType.Pawn, 3));
    }

    [Fact]
    public void Position_MatchesMoveHistorySquares()
    {
        var board = new Board(new BoardConfiguration(8, 8));
        for (int i = 0; i < 64; i++)
            Assert.Equal(MoveNotation.Square(board, i), CellDescription.Position(GameType.Chess, i, 8));
    }
}
