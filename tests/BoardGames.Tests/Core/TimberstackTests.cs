using System;
using System.Linq;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using static BoardGames.App.Core.Services.TimberstackRules;

namespace BoardGames.Tests.Core;

/// <summary>Timberstack: the tower, which blocks may be pulled, nudges, toppling and the computer players.</summary>
public class TimberstackTests
{
    private static (TimberstackRules Rules, Board Board) Start(int seed = 1)
    {
        var rules = new TimberstackRules(new Random(seed));
        var board = new Board(new BoardConfiguration(Size, Size));
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, StackFrom + 1234, StackCell, Player.X);
        return (rules, board);
    }

    private static void Pull(TimberstackRules rules, Board board, int cell, int seed = Seeds - 1)
    {
        var p = ToAct(board);
        rules.ExecuteMove(board, -1, cell, p);
        rules.ExecuteMove(board, PullFrom + seed, cell, p);
    }

    [Fact]
    public void TheTower_Starts18LevelsHigh_WithEveryBlockButTheTopTwoLevelsPullable()
    {
        var (_, board) = Start();
        Assert.Equal(StartLevels - 1, Top(board));
        Assert.All(Enumerable.Range(0, StartLevels), l => Assert.Equal(3, InLevel(board, l)));
        // The top level is full, so only it is off limits.
        Assert.Equal((StartLevels - 1) * 3, Pullable(board).Count);
    }

    [Fact]
    public void TheGrips_AreNeverOnTheVisibleGrid()
    {
        var (_, board) = Start();
        Assert.All(Enumerable.Range(SecretStart, Blocks), i => Assert.True(IsSecret(i)));
        Assert.All(Enumerable.Range(0, TowerCells), i => Assert.False(IsSecret(i)));
        Assert.Equal(10, BoardShape.Rows(GameType.Timberstack, Size));
    }

    [Fact]
    public void APulledBlock_GoesOnTop_MiddleFirst_AndTheTurnPasses()
    {
        var (rules, board) = Start();
        Pull(rules, board, Cell(4, 1));
        Assert.False(Has(board, Cell(4, 1)));
        Assert.True(Has(board, Cell(StartLevels, 1)));
        Assert.Equal(Player.O, ToAct(board));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        // While the top level is unfinished, the level under it is off limits too.
        Assert.DoesNotContain(Cell(StartLevels - 1, 0), Pullable(board));
    }

    [Fact]
    public void LeavingOneEdgeBlock_AlwaysToppleTheTower()
    {
        var (rules, board) = Start();
        Pull(rules, board, Cell(2, 1));
        Assert.Equal(1.0, Risk(board, Cell(2, 0), 0, 0));
        Pull(rules, board, Cell(2, 0), seed: Seeds - 1); // even the luckiest pull
        Assert.True(Fallen(board));
        Assert.Equal(GameResult.XWins, rules.CheckResult(board)); // O pulled it, so X wins
        Assert.Empty(rules.GetAvailableMoves(board, Player.X));
    }

    [Fact]
    public void TwoEdges_WithTheMiddleGone_StillStand()
    {
        var (rules, board) = Start();
        Pull(rules, board, Cell(3, 1));
        Assert.True(Risk(board, Cell(5, 1), 0.5, 0) < 0.05);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
    }

    [Fact]
    public void TightBlocks_AndLowBlocks_AreRiskier()
    {
        var (_, board) = Start();
        Assert.True(Risk(board, Cell(5, 0), 0.9, 0) > Risk(board, Cell(5, 0), 0.1, 0));
        Assert.True(Risk(board, Cell(1, 0), 0.6, 0) > Risk(board, Cell(14, 0), 0.6, 0));
        Assert.True(Risk(board, Cell(5, 0), 0.6, 0) > Risk(board, Cell(5, 1), 0.6, 0)); // edges carry more than the middle
    }

    [Fact]
    public void ANudge_ShowsTheGrip_ToEveryone_AndAddsSway()
    {
        var (rules, board) = Start();
        rules.ExecuteMove(board, -1, Cell(6, 1), Player.X);
        Assert.Equal(0, Known(board, Cell(6, 1)));
        rules.ExecuteMove(board, NudgeFrom, Cell(6, 1), Player.X);
        Assert.InRange(Known(board, Cell(6, 1)), 1, 3);
        Assert.True(Wobble(board) > 0);
        // A nudged block can't be nudged again; the sway goes once the turn ends.
        Assert.Empty(rules.GetValidDestinations(board, NudgeFrom, Player.X));
        rules.ExecuteMove(board, PullFrom + Seeds - 1, Cell(6, 1), Player.X);
        Assert.Equal(0, Wobble(board));
        Assert.InRange(Known(board, Cell(StartLevels, 1)), 1, 3); // the block keeps what was found
    }

    [Fact]
    public void ALowRoll_Topples_AndAHighOneDoesnt()
    {
        var (rules, board) = Start();
        var copy = board.Clone();
        Pull(rules, board, Cell(8, 0), seed: 0);
        Assert.True(Fallen(board));
        Pull(rules, copy, Cell(8, 0), seed: Seeds - 1);
        Assert.False(Fallen(copy));
    }

    [Fact]
    public void TheActions_OfferNudgeAndPull_ForThePickedBlock()
    {
        var (rules, board) = Start();
        Assert.Empty(rules.GetActions(board, Player.X));
        rules.ExecuteMove(board, -1, Cell(3, 2), Player.X);
        var actions = rules.GetActions(board, Player.X);
        Assert.Contains(actions, a => a.From == NudgeFrom && a.To == Cell(3, 2));
        Assert.Contains(actions, a => IsPull(a.From) && a.To == Cell(3, 2) && a.Primary);
        Assert.Empty(rules.GetActions(board, Player.O));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_PlaysWholeGames(Difficulty level)
    {
        for (int g = 0; g < 10; g++)
        {
            var rules = new TimberstackRules(new Random(g));
            var board = new Board(new BoardConfiguration(Size, Size));
            rules.InitializeBoard(board);
            int steps = 0;
            while (rules.CheckResult(board) == GameResult.InProgress)
            {
                Assert.True(steps++ < 2000);
                var p = ToAct(board);
                int m = rules.ChooseAiMove(board, p, level)!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
        }
    }

    [Fact]
    public void TheMoveList_SaysWhatHappened()
    {
        var (rules, board) = Start();
        var before = board.Clone();
        rules.ExecuteMove(board, -1, Cell(2, 1), Player.X);
        rules.ExecuteMove(board, PullFrom + Seeds - 1, Cell(2, 1), Player.X);
        string? text = rules.Describe(before, board, PullFrom + Seeds - 1, Cell(2, 1), Player.X);
        Assert.StartsWith("Pulled the middle block of level 3", text);
        Assert.Contains("% chance", text);
    }
}
