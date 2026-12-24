using System.Linq;

namespace BoardGames.Tests.Core;

/// <summary>Anywoli, Nsolo and Dala: rule sets of Mancala, Omweso and Dara for South Sudan, Zambia and Sudan.</summary>
public class NileGamesTests
{
    // ── Anywoli ─────────────────────────────────────────────────────

    private static Board Anywoli(params (int Pit, int Seeds)[] pits)
    {
        var board = new Board(new BoardConfiguration(MancalaRules.AnywoliBoardDimension, MancalaRules.AnywoliBoardDimension) { Variant = MancalaRules.Anywoli });
        if (pits.Length == 0) new MancalaRules().InitializeBoard(board);
        foreach (var (pit, seeds) in pits)
        {
            board.MakeMove(pit, pit <= 12 ? Player.X : Player.O, PieceType.Mark);
            board.SetCount(pit, seeds);
        }
        return board;
    }

    [Fact]
    public void Anywoli_StartsWithFourInEachOfTwentyFourPits()
    {
        var board = Anywoli();
        Assert.Equal(96, Enumerable.Range(0, 26).Sum(board.GetCount));
        Assert.Equal(12, new MancalaRules().GetValidDestinations(board, -1, Player.X).Count);
    }

    [Fact]
    public void Anywoli_AFourOnTheWayGoesToItsOwnRow_TheLastOneToTheMover()
    {
        // X sows 3 from the last pit: O's first pit becomes 4 (O's), the next 1, and the last makes 4 (X's).
        var board = Anywoli((11, 3), (13, 3), (15, 3), (3, 9), (20, 9));
        new MancalaRules().ExecuteMove(board, -1, 11, Player.X);
        Assert.Equal((4, 4), (board.GetCount(12), board.GetCount(25)));
        Assert.Equal((0, 1, 0), (board.GetCount(13), board.GetCount(14), board.GetCount(15)));
    }

    [Fact]
    public void Anywoli_SowsOnFromAnOccupiedPit()
    {
        var board = Anywoli((0, 1), (1, 1), (8, 9), (20, 9));
        new MancalaRules().ExecuteMove(board, -1, 0, Player.X); // 1 to pit 2, which makes two: on to pits 3 and 4
        Assert.Equal((0, 0, 1, 1), (board.GetCount(0), board.GetCount(1), board.GetCount(2), board.GetCount(3)));
    }

    [Fact]
    public void Anywoli_TheLastEightGoToWhoeverBegan()
    {
        var board = Anywoli((11, 1), (13, 3), (0, 7), (12, 40), (25, 45));
        new MancalaRules().ExecuteMove(board, -1, 11, Player.X);
        Assert.Equal((51, 45), (board.GetCount(12), board.GetCount(25)));
        Assert.Equal(GameResult.XWins, new MancalaRules().CheckResult(board));
    }

    // ── Nsolo ───────────────────────────────────────────────────────

    private static readonly OmwesoRules.Game Nsolo = OmwesoRules.Set.Nsolo;

    [Fact]
    public void Nsolo_LeavesTheRightmostInnerPitEmpty()
    {
        int variant = System.Array.IndexOf(OmwesoRules.Games, Nsolo);
        var board = new Board(new BoardConfiguration(OmwesoRules.Size, OmwesoRules.Size) { Variant = variant });
        new OmwesoRules().InitializeBoard(board);
        Assert.Equal((30, 30), (OmwesoRules.Seeds(board, 0), OmwesoRules.Seeds(board, 1)));
        Assert.Equal(0, board.GetCount(OmwesoRules.CellOf(Nsolo, 0, 0)));
    }

    [Fact]
    public void Nsolo_CapturesTheFacingPitAndAsManyAgain()
    {
        var pits = new int[32];
        pits[1] = 2;            // sown to 2 and 3, and 3 is empty
        pits[16 + 4] = 3;       // facing pit 3
        pits[16 + 12] = 5;
        pits[16 + 9] = 1;
        var turn = OmwesoRules.Turn(pits, 0, Nsolo, 1, 1);
        Assert.Equal(6, turn.Captured);
        Assert.Equal((0, 2, 1), (pits[20], pits[28], pits[25]));
    }

    [Fact]
    public void Nsolo_SingleSeedsMoveOnlyWhenNothingElseCan()
    {
        var pits = new int[32];
        pits[2] = 1; pits[3] = 1; pits[8] = 2;
        Assert.Equal([(8, 1)], OmwesoRules.Starts(pits, 0, Nsolo));
        pits[8] = 0;
        Assert.Equal([(3, 1)], OmwesoRules.Starts(pits, 0, Nsolo)); // 2 is followed by an occupied pit
    }

    // ── Dala ────────────────────────────────────────────────────────

    private static int Hole(int row, int col) => (row + 1) * DaraRules.DalaSize + col;

    private static Board Dala(string[]? rows = null)
    {
        var board = new Board(new BoardConfiguration(DaraRules.DalaSize, DaraRules.DalaSize) { Variant = DaraRules.Dala });
        if (rows is null) { new DaraRules().InitializeBoard(board); return board; }
        for (int r = 0; r < 6; r++)
            for (int c = 0; c < 6; c++)
                if (rows[r][c] != '.') board.MakeMove(Hole(r, c), rows[r][c] == 'x' ? Player.X : Player.O, PieceType.Pawn);
        return board;
    }

    [Fact]
    public void Dala_FillsTheMiddleFirst()
    {
        var rules = new DaraRules();
        var board = Dala();
        Assert.Equal([Hole(2, 2), Hole(2, 3), Hole(3, 2), Hole(3, 3)], rules.GetValidDestinations(board, -1, Player.X).Order());
        var p = Player.X;
        foreach (int cell in new[] { Hole(2, 2), Hole(2, 3), Hole(3, 2), Hole(3, 3) }) { rules.ExecuteMove(board, -1, cell, p); p = p == Player.X ? Player.O : Player.X; }
        Assert.Equal(32, rules.GetValidDestinations(board, -1, Player.X).Count);
    }

    [Fact]
    public void Dala_AThreeTakesAnyPiece_EvenOneInAThree()
    {
        var rules = new DaraRules();
        var board = Dala(["xx....", "..x...", "ooo...", "......", "o.....", "......"]);
        rules.ExecuteMove(board, Hole(1, 2), Hole(0, 2), Player.X);
        Assert.Equal(4, rules.GetValidDestinations(board, -1, Player.X).Count);
        rules.ExecuteMove(board, -1, Hole(2, 1), Player.X);
        Assert.Equal(3, DaraRules.Total(board, Player.O));
    }

    [Fact]
    public void Dala_AFourIsAllowedButTakesNothing()
    {
        var rules = new DaraRules();
        var board = Dala(["xx.x..", "..x...", "......", "o..o..", "o.....", "......"]);
        rules.ExecuteMove(board, Hole(1, 2), Hole(0, 2), Player.X);
        Assert.Equal(Player.None, board[DaraRules.TakeCell]);
        Assert.NotEmpty(rules.GetAvailableMoves(board, Player.O));
    }
}
