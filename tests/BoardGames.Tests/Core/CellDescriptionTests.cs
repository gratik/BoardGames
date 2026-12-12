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

    [Fact]
    public void Backgammon_NamesItsPointsTraysAndDice()
    {
        const int n = BackgammonRules.BoardDimension;
        Assert.Equal("Point 24, X checker ×15", CellDescription.Describe(GameType.Backgammon, 23, n, Player.X, PieceType.Pawn, 15));
        Assert.Equal("O's tray, O checker ×2", CellDescription.Describe(GameType.Backgammon, BackgammonRules.OOff, n, Player.O, PieceType.Pawn, 2));
        Assert.Equal("Dice, X to use 1 and 3", CellDescription.Describe(GameType.Backgammon, BackgammonRules.DiceCell, n, Player.X, PieceType.Hit, 1 * 7 + 3));
        Assert.Equal("O rolls next", CellDescription.Describe(GameType.Backgammon, BackgammonRules.RollerCell, n, Player.O, PieceType.Hit));
        Assert.Equal("X may take 2 more checkers from the head this turn",
            CellDescription.Describe(GameType.Backgammon, BackgammonRules.HeadCell, n, Player.X, PieceType.Hit, 2));
        Assert.Equal("Dice, empty", CellDescription.Describe(GameType.Backgammon, BackgammonRules.DiceCell, n, Player.None, PieceType.None));
    }

    [Fact]
    public void PachisiAndLudo_ReadTheirThrows()
    {
        const int n = PachisiBoard.Size;
        Assert.Equal("Charkoni, X threw 10 (1 shell up)", CellDescription.Describe(GameType.Pachisi, PachisiRules.ThrowCell, n, Player.X, PieceType.Hit, 2));
        int code = 3 * ((20 * 21 + 5) * 21 + 3); // amounts 20, 5, 3 and no doubles
        Assert.Equal("Dice, O to use 3 and 5, and a bonus of 20", CellDescription.Describe(GameType.Pachisi, PachisiRules.ThrowCell, n, Player.O, PieceType.Miss, code));
        Assert.Equal("O throws next", CellDescription.Describe(GameType.Pachisi, PachisiRules.ThrowerCell, n, Player.O, PieceType.Mark));
        Assert.Equal("Centre, player 3 rolled 6", CellDescription.Describe(GameType.Ludo, LudoRules.DiceCell, LudoBoard.Size, Player.P3, PieceType.Hit, 6));
    }

    [Fact]
    public void BookkeepingCells_ReadAsWhatTheyMean_NotAsHits()
    {
        // Mancala: pits and stores by name, the extra-turn marker, and spare cells.
        Assert.Equal("X's pit 3, 4 seeds", CellDescription.Describe(GameType.Mancala, 2, 4, Player.X, PieceType.Mark, 4));
        Assert.Equal("O's store, 1 seed", CellDescription.Describe(GameType.Mancala, MancalaRules.OStore, 4, Player.O, PieceType.Mark, 1));
        Assert.Equal("O's pit 7, empty", CellDescription.Describe(GameType.Mancala, 14, 5, Player.None, PieceType.None)); // Congkak
        Assert.Equal("X goes again", CellDescription.Describe(GameType.Mancala, MancalaRules.ExtraTurnCell, 4, Player.X, PieceType.Hit));
        Assert.Equal("Not in play", CellDescription.Describe(GameType.Mancala, 15, 4, Player.None, PieceType.None));

        Assert.Equal("Row 1, column 1, O completed a box and goes again",
            CellDescription.Describe(GameType.DotsAndBoxes, DotsAndBoxesRules.ExtraTurnCell, 11, Player.O, PieceType.Hit));

        Assert.Equal("X has placed 5 of 9 men", CellDescription.Describe(GameType.NineMensMorris, NineMensMorrisRules.XPlacedCell, 7, Player.None, PieceType.None, 5));
        Assert.Equal("O must remove one of the other side's men",
            CellDescription.Describe(GameType.NineMensMorris, NineMensMorrisRules.RemoveMarkerCell, 7, Player.O, PieceType.Hit));
        Assert.Equal("12 moves without a mill", CellDescription.Describe(GameType.NineMensMorris, NineMensMorrisRules.QuietMovesCell, 7, Player.None, PieceType.None, 12));
        Assert.Equal("Not a point", CellDescription.Describe(GameType.NineMensMorris, 7, 7, Player.None, PieceType.None));
        Assert.Equal("Row 1, column 1, empty", CellDescription.Describe(GameType.NineMensMorris, 0, 7, Player.None, PieceType.None));

        Assert.Equal("Secret code locked", CellDescription.Describe(GameType.CodeBreaker, CodeBreakerRules.LockCell, 11, Player.O, PieceType.Hit));
        Assert.Equal("Row 3, guess scored", CellDescription.Describe(GameType.CodeBreaker, 2 * 11 + CodeBreakerRules.SubmittedMarkerColumn, 11, Player.O, PieceType.Hit));
    }

    [Fact]
    public void Ur_ReadsSquaresByRoute_AndItsPiles()
    {
        const int n = UrRules.BoardDimension;
        Assert.Equal("X's square 4, rosette, empty", CellDescription.Describe(GameType.Ur, UrRules.CellAt(Player.X, 4), n, Player.None, PieceType.None));
        Assert.Equal("O's square 13, O", CellDescription.Describe(GameType.Ur, UrRules.CellAt(Player.O, 13), n, Player.O, PieceType.Pawn, 1));
        Assert.Equal("Middle row, square 8, rosette, X", CellDescription.Describe(GameType.Ur, UrRules.CellAt(Player.X, 8), n, Player.X, PieceType.Pawn, 1));
        Assert.Equal("X's start, 7 pieces waiting", CellDescription.Describe(GameType.Ur, UrRules.StartCell(Player.X), n, Player.X, PieceType.Pawn, 7));
        Assert.Equal("O's finished pieces, none yet", CellDescription.Describe(GameType.Ur, UrRules.OffCell(Player.O), n, Player.None, PieceType.None));
        Assert.Equal("Dice, O threw 3", CellDescription.Describe(GameType.Ur, UrRules.DiceCell, n, Player.O, PieceType.Hit, 0b1101 + 1));
    }
}
