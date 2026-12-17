using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

/// <summary>Toguz Korgool: Mancala's engine with 9 pits, 9 stones and the tuzdyk.</summary>
public class ToguzKorgoolTests
{
    // Layout: X's pits 0–8, X's store 9, O's pits 10–18, O's store 19, extra-turn 20, tuzdyks 21 (X) and 22 (O).
    private const int XStore = 9, OStore = 19, XTuzdyk = 21, OTuzdyk = 22;

    private static Board NewBoard()
    {
        var board = new Board(new BoardConfiguration(ToguzKorgoolRules.BoardDimension, ToguzKorgoolRules.BoardDimension));
        new ToguzKorgoolRules(new Random(1)).InitializeBoard(board);
        return board;
    }

    /// <summary>A board with exactly these counts (everything else empty).</summary>
    private static Board Position(params (int Cell, int Count)[] cells)
    {
        var board = new Board(new BoardConfiguration(ToguzKorgoolRules.BoardDimension, ToguzKorgoolRules.BoardDimension));
        foreach (var (cell, count) in cells)
        {
            var owner = cell is >= 10 and <= 19 || cell == OTuzdyk ? Player.O : Player.X;
            board.MakeMove(cell, owner, cell >= 20 ? PieceType.Hit : PieceType.Mark);
            board.SetCount(cell, count);
        }
        return board;
    }

    [Fact]
    public void Setup_NinePitsOfNine()
    {
        var board = NewBoard();
        Assert.All(Enumerable.Range(0, 9).Concat(Enumerable.Range(10, 9)), i => Assert.Equal(9, board.GetCount(i)));
        Assert.Equal(0, board.GetCount(XStore));
        Assert.Equal(0, board.GetCount(OStore));
        Assert.Equal(Enumerable.Range(0, 9), new ToguzKorgoolRules().GetValidDestinations(board, -1, Player.X));
    }

    [Fact]
    public void Sowing_StartsInTheEmptiedPit_AndSkipsTheStores()
    {
        var board = NewBoard();
        new ToguzKorgoolRules().ExecuteMove(board, -1, 8, Player.X); // 9 stones from X's 9th pit

        Assert.Equal(1, board.GetCount(8));   // the first stone goes back
        Assert.Equal(0, board.GetCount(OStore)); // never into a store
        // The other 8 land on O's pits 1–8; the last makes 10 there (even), so X takes it.
        Assert.All(Enumerable.Range(10, 7), i => Assert.Equal(10, board.GetCount(i)));
        Assert.Equal(0, board.GetCount(17));
        Assert.Equal(10, board.GetCount(XStore));
    }

    [Fact]
    public void ALoneStone_MovesOn()
    {
        var board = Position((0, 1), (5, 4), (12, 5));
        new ToguzKorgoolRules().ExecuteMove(board, -1, 0, Player.X);
        Assert.Equal(0, board.GetCount(0));
        Assert.Equal(1, board.GetCount(1));
    }

    [Fact]
    public void MakingThree_WinsATuzdyk_ThatBanksLaterStones()
    {
        // X's pit 8 holds 3: it sows 8, O's pit 1 and O's pit 2, which then holds 3.
        var board = Position((8, 3), (11, 2), (12, 5), (2, 6));
        var rules = new ToguzKorgoolRules();
        rules.ExecuteMove(board, -1, 8, Player.X);

        Assert.Equal(11, MancalaRules.TuzdykOf(board, Player.X));
        Assert.Equal(0, board.GetCount(11));
        Assert.Equal(3, board.GetCount(XStore));

        // Later, a stone sown into the tuzdyk (O's pit 2) goes to X's store instead.
        var later = Position((7, 4), (12, 1), (XTuzdyk, 12));
        rules.ExecuteMove(later, -1, 7, Player.X); // 7, 8, O's pit 1, then O's pit 2: the tuzdyk
        Assert.Equal(0, later.GetCount(11));
        Assert.Equal(1, later.GetCount(XStore));
    }

    [Fact]
    public void NoTuzdyk_OnTheNinthPit_OrASecondOne()
    {
        var rules = new ToguzKorgoolRules();
        var ninth = Position((8, 10), (18, 2), (12, 5)); // 8, then all of O's row, ending on their 9th pit → 3
        rules.ExecuteMove(ninth, -1, 8, Player.X);
        Assert.Equal(-1, MancalaRules.TuzdykOf(ninth, Player.X));
        Assert.Equal(3, ninth.GetCount(18));

        var second = Position((8, 3), (11, 2), (12, 5), (XTuzdyk, 15));
        rules.ExecuteMove(second, -1, 8, Player.X);
        Assert.Equal(14, MancalaRules.TuzdykOf(second, Player.X)); // still the first one
        Assert.Equal(3, second.GetCount(11));
    }

    [Fact]
    public void NoTuzdyk_MatchingTheOpponents()
    {
        // O's tuzdyk is X's pit 2 (cell 1); X can't take O's pit 2 (cell 11) as a tuzdyk.
        var board = Position((8, 3), (11, 2), (12, 5), (OTuzdyk, 2));
        new ToguzKorgoolRules().ExecuteMove(board, -1, 8, Player.X);
        Assert.Equal(-1, MancalaRules.TuzdykOf(board, Player.X));
        Assert.Equal(3, board.GetCount(11));
    }

    [Fact]
    public void EightyTwo_Wins()
    {
        var board = Position((0, 2), (12, 1), (XStore, 80), (OStore, 70));
        Assert.Equal(GameResult.InProgress, new ToguzKorgoolRules().CheckResult(board));
        board.SetCount(XStore, 82);
        Assert.Equal(GameResult.XWins, new ToguzKorgoolRules().CheckResult(board));
    }

    [Fact]
    public void AnOpponentWithNothingToSow_EndsTheGame_AndYouBankYourRow()
    {
        // O's last stone is taken: X's 2 in pit 8 go to 8 and O's pit 1, making 2 (even).
        var board = Position((8, 2), (3, 4), (10, 1), (XStore, 60), (OStore, 70));
        new ToguzKorgoolRules().ExecuteMove(board, -1, 8, Player.X);

        Assert.Equal(0, Enumerable.Range(10, 9).Sum(board.GetCount));
        Assert.Equal(0, Enumerable.Range(0, 9).Sum(board.GetCount));
        Assert.Equal(60 + 2 + 1 + 4, board.GetCount(XStore));
        Assert.NotEqual(GameResult.InProgress, new ToguzKorgoolRules().CheckResult(board));
    }

    [Fact]
    public async Task Computers_PlayAGameToTheEnd_AndTheStonesAddUp()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new ToguzKorgoolRules(new Random(5))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.ToguzKorgool, GameMode.CvC, Difficulty.Medium,
            new BoardConfiguration(ToguzKorgoolRules.BoardDimension, ToguzKorgoolRules.BoardDimension));
        for (int i = 0; i < 2000 && engine.Result == GameResult.InProgress; i++)
        {
            await engine.TriggerAiMove();
            int total = Enumerable.Range(0, 20).Sum(engine.Board.GetCount);
            Assert.Equal(162, total);
        }
        Assert.NotEqual(GameResult.InProgress, engine.Result);
    }
}
