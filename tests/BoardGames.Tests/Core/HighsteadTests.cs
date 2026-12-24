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

    // ── More players, and powers ────────────────────────────────────

    /// <summary>A game past the placing, with builders of X and O where given and X to step.</summary>
    private static (H Rules, Board Board) Powered(H.Power x, H.Power o, int[] xs, int[] os)
    {
        var rules = new H(new Random(1));
        var board = new Board(new BoardConfiguration(H.Size, H.Size) { Variant = 1 });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, H.OfferFrom + (int)x, 0, Player.X);
        rules.ExecuteMove(board, H.OfferFrom + (int)o, 0, Player.X);
        rules.ExecuteMove(board, H.PickFrom + (int)o, 0, Player.O);
        foreach (int s in xs) rules.ExecuteMove(board, -1, s, Player.X);
        foreach (int s in os) rules.ExecuteMove(board, -1, s, Player.O);
        return (rules, board);
    }

    private static readonly int B2 = H.Cell(3, 1), D2 = H.Cell(3, 3), B4 = H.Cell(1, 1), D4 = H.Cell(1, 3), B3 = H.Cell(2, 1), C3 = H.Cell(2, 2);

    [Fact]
    public void TheFirstPlayerLaysOutThePowers_AndGetsTheOneLeft()
    {
        var (_, board) = Powered(H.Power.Mason, H.Power.Trader, [], []);
        Assert.Equal((H.Power.Mason, H.Power.Trader), (H.PowerOf(board, Player.X), H.PowerOf(board, Player.O)));
        Assert.Equal((H.Step.Place, Player.X), (H.StepOf(board), board[H.TurnCell]));
    }

    [Fact]
    public void Nimble_MayStepTwice_ButNotBack()
    {
        var (rules, board) = Powered(H.Power.Nimble, H.Power.Mason, [B2, D2], [B4, D4]);
        rules.ExecuteMove(board, B2, B3, Player.X);
        var on = rules.GetValidDestinations(board, B3, Player.X);
        Assert.DoesNotContain(B2, on);
        Assert.Contains(C3, on);
        rules.ExecuteMove(board, H.SkipFrom, 0, Player.X);
        Assert.Equal(H.Step.Build, H.StepOf(board));
    }

    [Fact]
    public void MasonAndStacker_MayBuildTwice()
    {
        var (rules, board) = Powered(H.Power.Mason, H.Power.Stacker, [B2, D2], [B4, D4]);
        rules.ExecuteMove(board, B2, B3, Player.X);
        rules.ExecuteMove(board, B3, B2, Player.X);
        Assert.DoesNotContain(B2, rules.GetValidDestinations(board, B3, Player.X));
        rules.ExecuteMove(board, B3, C3, Player.X);
        rules.ExecuteMove(board, D4, H.Cell(1, 2), Player.O);
        rules.ExecuteMove(board, H.Cell(1, 2), D4, Player.O);
        Assert.Equal([D4], rules.GetValidDestinations(board, H.Cell(1, 2), Player.O));
        rules.ExecuteMove(board, H.Cell(1, 2), D4, Player.O);
        Assert.Equal((2, Player.X), (H.Storeys(board, D4), board[H.TurnCell]));
    }

    [Fact]
    public void Shover_PushesARivalStraightOn_AndTraderSwaps()
    {
        var (rules, board) = Powered(H.Power.Shover, H.Power.Trader, [B2, D2], [B3, D4]);
        rules.ExecuteMove(board, B2, B3, Player.X);
        Assert.Equal((Player.X, Player.O, Player.None), (board[B3], board[B4], board[B2]));
        rules.ExecuteMove(board, B3, B2, Player.X);
        rules.ExecuteMove(board, B4, B3, Player.O);
        Assert.Equal((Player.O, Player.X), (board[B3], board[B4]));
    }

    [Fact]
    public void Roofer_RoofsLowBuildings_AndJumperWinsGoingDown()
    {
        var (rules, board) = Powered(H.Power.Roofer, H.Power.Jumper, [B2, D2], [B4, D4]);
        rules.ExecuteMove(board, B2, B3, Player.X);
        rules.ExecuteMove(board, H.SwitchFrom, 0, Player.X);
        rules.ExecuteMove(board, B3, B2, Player.X);
        Assert.True(H.Storeys(board, B2) >= H.Roof);
        board.SetCount(B4, 2);
        rules.ExecuteMove(board, B4, H.Cell(0, 1), Player.O);
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));
    }

    [Fact]
    public void EarlyBird_BuildsFirst_ThenMayNotClimb_AndHeavyBootsHoldOthersDown()
    {
        var (rules, board) = Powered(H.Power.EarlyBird, H.Power.HeavyBoots, [B2, D2], [B4, D4]);
        rules.ExecuteMove(board, H.SwitchFrom, 0, Player.X);
        rules.ExecuteMove(board, B2, B3, Player.X);
        Assert.Equal([B2], rules.GetAvailableMoves(board, Player.X));
        Assert.DoesNotContain(B3, rules.GetValidDestinations(board, B2, Player.X));
        rules.ExecuteMove(board, B2, H.Cell(3, 0), Player.X);
        rules.ExecuteMove(board, H.Cell(3, 0), B2, Player.X);
        rules.ExecuteMove(board, B4, B3, Player.O); // climbs in its boots
        rules.ExecuteMove(board, B3, B4, Player.O);
        Assert.DoesNotContain(B2, rules.GetValidDestinations(board, H.Cell(3, 0), Player.X));
    }

    [Fact]
    public void WithThree_ASideThatCantStep_DropsOut()
    {
        var rules = new H(new Random(1));
        var board = new Board(new BoardConfiguration(H.Size, H.Size) { Players = 3 });
        rules.InitializeBoard(board);
        int a5 = H.Cell(0, 0), b5 = H.Cell(0, 1);
        foreach (var (s, p) in new[] { (B2, Player.X), (D2, Player.X), (a5, Player.O), (b5, Player.O), (H.Cell(4, 4), Player.P3), (H.Cell(4, 3), Player.P3) })
            rules.ExecuteMove(board, -1, s, p);
        foreach (int s in new[] { H.Cell(1, 0), B4, H.Cell(1, 2), H.Cell(0, 2) }) board.SetCount(s, 2);
        rules.ExecuteMove(board, B2, B3, Player.X);
        rules.ExecuteMove(board, B3, B2, Player.X);
        Assert.Equal((Player.None, Player.None, Player.P3), (board[a5], board[b5], board[H.TurnCell]));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
    }

    [Fact]
    public void WithFour_PartnersShareTheBuilders()
    {
        var rules = new H(new Random(1));
        var board = new Board(new BoardConfiguration(H.Size, H.Size) { Players = 4 });
        rules.InitializeBoard(board);
        foreach (var (s, p) in new[] { (B2, Player.X), (B4, Player.O), (D2, Player.P3), (D4, Player.P4) }) rules.ExecuteMove(board, -1, s, p);
        Assert.Equal(Player.X, board[D2]);
        rules.ExecuteMove(board, D2, C3, Player.X);
        rules.ExecuteMove(board, C3, D2, Player.X);
        Assert.Equal([B4, D4], rules.GetAvailableMoves(board, Player.O));
        board.SetCount(B2, 2);
        board.SetCount(B3, 3);
        rules.ExecuteMove(board, D4, H.Cell(0, 3), Player.O);
        rules.ExecuteMove(board, H.Cell(0, 3), D4, Player.O);
        rules.ExecuteMove(board, B2, B3, Player.P3);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Equal("X and P3 win.", rules.DescribeResult(board, p => p.ToString()));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void PowerGames_PlayToTheEnd(int players)
    {
        for (int seed = 0; seed < 12; seed++)
        {
            var rules = new H(new Random(seed));
            var board = new Board(new BoardConfiguration(H.Size, H.Size) { Variant = 1, Players = players });
            rules.InitializeBoard(board);
            for (int k = 0; rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                Assert.True(k < 1000);
                var p = board[H.TurnCell];
                int m = rules.ChooseAiMove(board, p, Difficulty.Easy)!.Value;
                var before = board.Clone();
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
                Assert.NotNull(rules.Describe(before, board, m / 10000 - 1, m % 10000, p));
            }
        }
    }
}
