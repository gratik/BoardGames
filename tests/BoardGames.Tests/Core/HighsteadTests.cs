using System;
using System.Linq;
using H = BoardGames.App.Core.Services.HighsteadRules;

namespace BoardGames.Tests.Core;

/// <summary>Highstead: placing, stepping up and down, building, winning by climbing or by blocking, and the computer.</summary>
public class HighsteadTests
{
    private static (H Rules, Board Board) NewGame(int seed = 1)
    {
        var rules = new H(new Random(seed));
        var board = new Board(new BoardConfiguration(H.Size, H.Size));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>X on b2 and d2, O on b4 and d4.</summary>
    private static (H Rules, Board Board) Placed()
    {
        var (rules, board) = NewGame();
        foreach (var (r, c, p) in new[] { (3, 1, Player.X), (3, 3, Player.X), (1, 1, Player.O), (1, 3, Player.O) })
            rules.ExecuteMove(board, -1, H.Cell(r, c), p);
        return (rules, board);
    }

    [Fact]
    public void EachSidePlacesTwoBuilders_ThenBlueSteps()
    {
        var (rules, board) = Placed();
        Assert.Equal(H.Step.Move, H.StepOf(board));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
        Assert.Equal([H.Cell(3, 1), H.Cell(3, 3)], rules.GetAvailableMoves(board, Player.X));
        Assert.Equal(8, rules.GetValidDestinations(board, H.Cell(3, 1), Player.X).Count);
    }

    [Fact]
    public void AfterStepping_TheSameBuilderBuilds_NextToItself()
    {
        var (rules, board) = Placed();
        rules.ExecuteMove(board, H.Cell(3, 1), H.Cell(2, 1), Player.X);
        Assert.Equal([H.Cell(2, 1)], rules.GetAvailableMoves(board, Player.X));
        var builds = rules.GetValidDestinations(board, H.Cell(2, 1), Player.X);
        Assert.Contains(H.Cell(3, 1), builds); // where it came from
        Assert.DoesNotContain(H.Cell(1, 1), builds); // a builder is there
        rules.ExecuteMove(board, H.Cell(2, 1), H.Cell(2, 2), Player.X);
        Assert.Equal(1, H.Storeys(board, H.Cell(2, 2)));
        Assert.NotEmpty(rules.GetAvailableMoves(board, Player.O));
        Assert.Empty(rules.GetAvailableMoves(board, Player.X));
    }

    [Fact]
    public void ABuilderClimbsOneStoreyAtMost_ButMayComeDownAnyNumber()
    {
        var (rules, board) = Placed();
        board.SetCount(H.Cell(2, 1), 2);
        board.SetCount(H.Cell(2, 2), 1);
        board.SetCount(H.Cell(3, 2), H.Roof);
        var steps = rules.GetValidDestinations(board, H.Cell(3, 1), Player.X);
        Assert.DoesNotContain(H.Cell(2, 1), steps);
        Assert.Contains(H.Cell(2, 2), steps);
        Assert.DoesNotContain(H.Cell(3, 2), steps);
        board.SetCount(H.Cell(3, 1), 3);
        Assert.Contains(H.Cell(4, 1), rules.GetValidDestinations(board, H.Cell(3, 1), Player.X));
    }

    [Fact]
    public void SteppingUpToAThirdStorey_Wins_AndSoDoesBlockingTheOther()
    {
        var (rules, board) = Placed();
        board.SetCount(H.Cell(3, 1), 2);
        board.SetCount(H.Cell(2, 1), 3);
        var blocked = board.Clone();
        rules.ExecuteMove(board, H.Cell(3, 1), H.Cell(2, 1), Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board, Player.O));
        Assert.Equal([H.Cell(2, 1)], rules.GetWinningLine(board)!);

        for (int r = 0; r < 5; r++)
            for (int c = 0; c < 5; c++)
                if (blocked[H.Cell(r, c)] == Player.None) blocked.SetCount(H.Cell(r, c), H.Roof);
        Assert.Equal(GameResult.OWins, rules.CheckResult(blocked, Player.X));
    }

    [Fact]
    public void TheComputer_TakesAWin_AndRoofsTheOthersTower()
    {
        var (rules, board) = Placed();
        board.SetCount(H.Cell(3, 1), 2);
        board.SetCount(H.Cell(2, 1), 3);
        Assert.Equal((H.Cell(3, 1) + 1) * 10000 + H.Cell(2, 1), rules.ChooseAiMove(board, Player.X, Difficulty.Medium));

        // O is about to climb onto c5; X must roof it, and can only do so from c4 or thereabouts.
        (rules, board) = Placed();
        board.SetCount(H.Cell(1, 1), 2);
        board.SetCount(H.Cell(2, 1), 3);
        int move = rules.ChooseAiMove(board, Player.X, Difficulty.Hard)!.Value;
        rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.X);
        move = rules.ChooseAiMove(board, Player.X, Difficulty.Hard)!.Value;
        rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.X);
        Assert.Equal(H.Roof, H.Storeys(board, H.Cell(2, 1)));
    }
}
