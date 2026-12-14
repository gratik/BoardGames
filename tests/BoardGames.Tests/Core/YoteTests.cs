namespace BoardGames.Tests.Core;

public class YoteTests
{
    private const Player P = Player.X, S = Player.O; // pebbles, sticks

    private static int Sq(int row, int col) => YoteRules.Cell(row, col);

    /// <summary>A board with the given pieces on it and in hand, <paramref name="toMove"/> to play.</summary>
    private static Board Position(int pebblesInHand, int sticksInHand, int[] pebbles, int[] sticks, Player toMove = P)
    {
        var board = new Board(new BoardConfiguration(YoteRules.Size, YoteRules.Size));
        if (pebblesInHand > 0) { board.MakeMove(YoteRules.HandX, P, PieceType.Pawn); board.SetCount(YoteRules.HandX, pebblesInHand); }
        if (sticksInHand > 0) { board.MakeMove(YoteRules.HandO, S, PieceType.Pawn); board.SetCount(YoteRules.HandO, sticksInHand); }
        foreach (var c in pebbles) board.MakeMove(c, P, PieceType.Pawn);
        foreach (var c in sticks) board.MakeMove(c, S, PieceType.Pawn);
        board.SetCount(YoteRules.TurnCell, toMove == S ? 1 : 0);
        return board;
    }

    [Fact]
    public void TheGame_StartsWithTwelveInEachHand_AndAnEmptyBoard()
    {
        var board = new Board(new BoardConfiguration(YoteRules.Size, YoteRules.Size));
        var rules = new YoteRules();
        rules.InitializeBoard(board);
        Assert.Equal(12, YoteRules.InHand(board, P));
        Assert.Equal(12, YoteRules.InHand(board, S));
        Assert.Equal(0, YoteRules.OnBoard(board, P));
        // The only thing to do is place: every one of the 30 squares.
        Assert.Equal([YoteRules.HandX], rules.GetAvailableMoves(board, P));
        Assert.Equal(30, rules.GetValidDestinations(board, YoteRules.HandX, P).Count);
    }

    [Fact]
    public void Placing_TakesAPieceFromTheHand_AndPassesTheTurn()
    {
        var rules = new YoteRules();
        var board = Position(12, 12, [], []);
        rules.ExecuteMove(board, YoteRules.HandX, Sq(2, 2), P);
        Assert.Equal(P, board[Sq(2, 2)]);
        Assert.Equal(11, YoteRules.InHand(board, P));
        Assert.Equal(S, YoteRules.ToMove(board));
    }

    [Fact]
    public void PiecesStepOneSquare_AcrossOrUpAndDown()
    {
        var dests = new YoteRules().GetValidDestinations(Position(5, 5, [Sq(2, 2)], [Sq(0, 0)]), Sq(2, 2), P);
        Assert.Equal([Sq(1, 2), Sq(2, 1), Sq(2, 3), Sq(3, 2)], dests.Order());
    }

    [Fact]
    public void AJump_Captures_ThenTheSamePlayerTakesASecondPieceFromTheBoard()
    {
        var rules = new YoteRules();
        var board = Position(5, 0, [Sq(2, 1), Sq(4, 5)], [Sq(2, 2), Sq(0, 5), Sq(4, 0), Sq(0, 0), Sq(0, 1)]);
        rules.ExecuteMove(board, Sq(2, 1), Sq(2, 3), P);
        Assert.Equal(Player.None, board[Sq(2, 2)]);
        Assert.Equal(P, YoteRules.ToMove(board));
        Assert.Equal([Sq(2, 3)], rules.GetAvailableMoves(board, P));
        Assert.Equal([Sq(0, 0), Sq(0, 1), Sq(0, 5), Sq(4, 0)], rules.GetValidDestinations(board, Sq(2, 3), P).Order());
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));

        rules.ExecuteMove(board, Sq(2, 3), Sq(0, 5), P);
        Assert.Equal(Player.None, board[Sq(0, 5)]);
        Assert.Equal(S, YoteRules.ToMove(board));
        Assert.Equal(3, YoteRules.Total(board, S));
    }

    [Fact]
    public void TheSecondPiece_CanComeFromTheHand()
    {
        var rules = new YoteRules();
        var board = Position(5, 6, [Sq(2, 1)], [Sq(2, 2)]);
        rules.ExecuteMove(board, Sq(2, 1), Sq(2, 3), P);
        Assert.Contains(YoteRules.HandO, rules.GetValidDestinations(board, Sq(2, 3), P));
        rules.ExecuteMove(board, Sq(2, 3), YoteRules.HandO, P);
        Assert.Equal(5, YoteRules.InHand(board, S));
        Assert.Equal(S, YoteRules.ToMove(board));
    }

    [Fact]
    public void TakingTheLastPieces_Wins()
    {
        var rules = new YoteRules();
        var board = Position(4, 0, [Sq(2, 1)], [Sq(2, 2), Sq(4, 4)]);
        rules.ExecuteMove(board, Sq(2, 1), Sq(2, 3), P);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board)); // still to take the second
        rules.ExecuteMove(board, Sq(2, 3), Sq(4, 4), P);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public void BothDownToThreeOrFewer_IsADraw()
    {
        var board = Position(1, 0, [Sq(0, 0), Sq(0, 1)], [Sq(4, 4), Sq(4, 5), Sq(3, 5)]);
        Assert.Equal(GameResult.Draw, new YoteRules().CheckResult(board));
    }

    [Fact]
    public void MovesAreWritten_WithDropsAndSecondPieces()
    {
        var rules = new YoteRules();
        var board = Position(5, 6, [Sq(2, 1)], [Sq(2, 2)]);
        var before = board.Clone();
        rules.ExecuteMove(board, Sq(2, 1), Sq(2, 3), P);
        Assert.Equal("b3×d3", rules.Describe(before, board, Sq(2, 1), Sq(2, 3), P));
        var mid = board.Clone();
        rules.ExecuteMove(board, Sq(2, 3), YoteRules.HandO, P);
        Assert.Equal("and one from the hand", rules.Describe(mid, board, Sq(2, 3), YoteRules.HandO, P));
        Assert.Equal("@a1", rules.Describe(Position(3, 3, [], []), board, YoteRules.HandX, Sq(4, 0), P));
    }

    [Fact]
    public void TheComputer_TakesAJump_AndThenAPieceThatThreatensIt()
    {
        // After the jump to d3 the sticks' d4 piece could jump back (d4 over d3 to d2); taking d4 stops it.
        var board = Position(4, 0, [Sq(2, 1), Sq(4, 5)], [Sq(2, 2), Sq(1, 3), Sq(4, 0), Sq(0, 0), Sq(0, 5)]);
        foreach (var level in new[] { Difficulty.Medium, Difficulty.Hard })
        {
            var rules = new YoteRules(new Random(5));
            Assert.Equal((Sq(2, 1) + 1) * 10000 + Sq(2, 3), rules.ChooseAiMove(board, P, level));
            var after = board.Clone();
            rules.ExecuteMove(after, Sq(2, 1), Sq(2, 3), P);
            Assert.Equal((Sq(2, 3) + 1) * 10000 + Sq(1, 3), rules.ChooseAiMove(after, P, level));
        }
    }
}
