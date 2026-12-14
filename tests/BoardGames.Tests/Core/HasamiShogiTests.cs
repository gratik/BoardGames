namespace BoardGames.Tests.Core;

public class HasamiShogiTests
{
    private static int Sq(int row, int col) => HasamiShogiRules.Cell(row, col);

    private static Board Empty(Player toMove = Player.X)
    {
        var board = new Board(new BoardConfiguration(HasamiShogiRules.Size, HasamiShogiRules.Size));
        board.SetCount(HasamiShogiRules.TurnCell, toMove == Player.O ? 1 : 0);
        return board;
    }

    private static Board With(Board board, Player p, params int[] cells)
    {
        foreach (var c in cells) board.MakeMove(c, p, PieceType.Pawn);
        return board;
    }

    [Fact]
    public void TheStart_HasNinePiecesEach_OnTheBackRows()
    {
        var board = Empty();
        new HasamiShogiRules().InitializeBoard(board);
        Assert.Equal(9, HasamiShogiRules.Pieces(board, Player.X));
        Assert.Equal(9, HasamiShogiRules.Pieces(board, Player.O));
        Assert.All(Enumerable.Range(0, 9), c => Assert.Equal(Player.X, board[Sq(8, c)]));
        Assert.All(Enumerable.Range(0, 9), c => Assert.Equal(Player.O, board[Sq(0, c)]));
    }

    [Fact]
    public void PiecesMoveLikeRooks_AndCantJump()
    {
        var board = With(With(Empty(), Player.X, Sq(4, 4), Sq(4, 6), Sq(8, 8)), Player.O, Sq(0, 0), Sq(0, 1));
        var dests = new HasamiShogiRules().GetValidDestinations(board, Sq(4, 4), Player.X);
        Assert.Contains(Sq(0, 4), dests);
        Assert.Contains(Sq(8, 4), dests);
        Assert.Contains(Sq(4, 0), dests);
        Assert.Contains(Sq(4, 5), dests);
        Assert.DoesNotContain(Sq(4, 7), dests); // behind its own piece
        Assert.DoesNotContain(Sq(3, 3), dests); // no diagonals
    }

    [Fact]
    public void SandwichingALine_CapturesItAll()
    {
        var rules = new HasamiShogiRules();
        // Black on d5 side: Black at (4,1); White at (4,2), (4,3); Black moves to (4,4) from (6,4).
        var board = With(With(Empty(), Player.X, Sq(4, 1), Sq(6, 4), Sq(8, 8)), Player.O, Sq(4, 2), Sq(4, 3), Sq(0, 0), Sq(0, 8));
        rules.ExecuteMove(board, Sq(6, 4), Sq(4, 4), Player.X);
        Assert.Equal(Player.None, board[Sq(4, 2)]);
        Assert.Equal(Player.None, board[Sq(4, 3)]);
        Assert.Equal(2, HasamiShogiRules.Pieces(board, Player.O));
    }

    [Fact]
    public void OneMove_CanCaptureInTwoDirections()
    {
        var rules = new HasamiShogiRules();
        var board = With(With(Empty(), Player.X, Sq(4, 2), Sq(2, 4), Sq(6, 4), Sq(8, 8)), Player.O, Sq(4, 3), Sq(3, 4), Sq(0, 0), Sq(0, 8));
        rules.ExecuteMove(board, Sq(6, 4), Sq(4, 4), Player.X);
        Assert.Equal(Player.None, board[Sq(4, 3)]);
        Assert.Equal(Player.None, board[Sq(3, 4)]);
    }

    [Fact]
    public void MovingInBetweenTwoEnemies_IsSafe()
    {
        var rules = new HasamiShogiRules();
        var board = With(With(Empty(), Player.X, Sq(6, 4), Sq(8, 8), Sq(8, 0)), Player.O, Sq(4, 3), Sq(4, 5), Sq(0, 0));
        rules.ExecuteMove(board, Sq(6, 4), Sq(4, 4), Player.X);
        Assert.Equal(Player.X, board[Sq(4, 4)]);
        Assert.Equal(Player.O, board[Sq(4, 3)]);
        Assert.Equal(Player.O, board[Sq(4, 5)]);
    }

    [Fact]
    public void ACornerPiece_IsTakenByHoldingBothSquaresBesideIt()
    {
        var rules = new HasamiShogiRules();
        var board = With(With(Empty(), Player.X, Sq(0, 1), Sq(3, 0), Sq(8, 8)), Player.O, Sq(0, 0), Sq(5, 5), Sq(6, 6));
        rules.ExecuteMove(board, Sq(3, 0), Sq(1, 0), Player.X);
        Assert.Equal(Player.None, board[Sq(0, 0)]);
    }

    [Fact]
    public void LeavingTheOpponentOnePiece_Wins()
    {
        var rules = new HasamiShogiRules();
        var board = With(With(Empty(), Player.X, Sq(4, 1), Sq(6, 4), Sq(8, 8)), Player.O, Sq(4, 2), Sq(4, 3), Sq(0, 0));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        rules.ExecuteMove(board, Sq(6, 4), Sq(4, 4), Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void AfterTheQuietLimit_MorePiecesWins()
    {
        var board = With(With(Empty(), Player.X, Sq(8, 0), Sq(8, 1), Sq(8, 2)), Player.O, Sq(0, 0), Sq(0, 1));
        board.SetCount(HasamiShogiRules.QuietCell, HasamiShogiRules.QuietLimit);
        Assert.Equal(GameResult.XWins, new HasamiShogiRules().CheckResult(board));
    }

    [Fact]
    public void TheComputer_TakesAFreeCapture()
    {
        var board = With(With(Empty(), Player.X, Sq(4, 1), Sq(6, 4), Sq(8, 8)), Player.O, Sq(4, 2), Sq(4, 3), Sq(0, 0), Sq(0, 8));
        foreach (var level in new[] { Difficulty.Medium, Difficulty.Hard })
        {
            var move = new HasamiShogiRules(new Random(3)).ChooseAiMove(board, Player.X, level);
            Assert.Equal((Sq(6, 4) + 1) * 10000 + Sq(4, 4), move);
        }
    }
}
