namespace BoardGames.Tests.Core;

public class CaptureTallyTests
{
    private static readonly BoardConfiguration Config = new(8, 8);

    private static Board Make(params (int Cell, Player Owner, PieceType Piece)[] pieces)
    {
        var board = new Board(Config);
        foreach (var (cell, owner, piece) in pieces) board.MakeMove(cell, owner, piece);
        return board;
    }

    [Fact]
    public void CountsMissingPiecesByType_MostValuableFirst()
    {
        var start = Make((0, Player.X, PieceType.Pawn), (1, Player.X, PieceType.Pawn), (2, Player.X, PieceType.Queen), (3, Player.O, PieceType.Pawn));
        var now = Make((0, Player.X, PieceType.Pawn), (3, Player.O, PieceType.Pawn));

        var lost = CaptureTally.Lost(start, now, Player.X);

        Assert.Equal([(PieceType.Queen, 1), (PieceType.Pawn, 1)], lost);
        Assert.Empty(CaptureTally.Lost(start, now, Player.O));
    }

    [Fact]
    public void PromotedPawn_IsNotCountedAsCaptured()
    {
        var start = Make((0, Player.X, PieceType.Pawn), (1, Player.X, PieceType.Pawn));
        var now = Make((9, Player.X, PieceType.King));

        // One pawn became a king, the other was taken.
        Assert.Equal([(PieceType.Pawn, 1)], CaptureTally.Lost(start, now, Player.X));
    }

    [Fact]
    public void NullOrMismatchedBoards_GiveNothing()
    {
        Assert.Empty(CaptureTally.Lost(null, new Board(Config), Player.X));
        Assert.Empty(CaptureTally.Lost(new Board(), new Board(Config), Player.X));
    }
}
