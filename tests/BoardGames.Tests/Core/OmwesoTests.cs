using System;
using System.Linq;
using static BoardGames.App.Core.Services.OmwesoRules;

namespace BoardGames.Tests.Core;

/// <summary>Omweso and its cousins: the setups, sowing and relays, each rule set's captures, reverse sowing, the end and the computer.</summary>
public class OmwesoTests
{
    private readonly OmwesoRules _rules = new(new Random(1));

    private Board NewBoard(Set set)
    {
        var board = new Board(new BoardConfiguration(Size, Size) { Variant = (int)set });
        _rules.InitializeBoard(board);
        return board;
    }

    /// <summary>Pits for a test: player p's loop k → seeds.</summary>
    private static int[] Pits(params (int P, int K, int N)[] seeds)
    {
        var pits = new int[32];
        foreach (var (p, k, n) in seeds) pits[p * 16 + k] = n;
        return pits;
    }

    [Theory]
    [InlineData(Set.Omweso, 32)]
    [InlineData(Set.Igisoro, 32)]
    [InlineData(Set.Owela, 24)]
    [InlineData(Set.Tsoro, 32)]
    [InlineData(Set.Tchouba, 32)]
    public void EachRuleSet_StartsWithItsOwnSeeds(Set set, int each)
    {
        var board = NewBoard(set);
        Assert.Equal(each, Seeds(board, 0));
        Assert.Equal(each, Seeds(board, 1));
        Assert.Equal(Player.X, ToMove(board));
        Assert.NotEmpty(_rules.GetAvailableMoves(board, Player.X));
        Assert.Empty(_rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void Sowing_RelaysFromAnOccupiedPit_AndStopsInAnEmptyOne()
    {
        // 2 seeds at k=10 → k=11, 12; k=12 had 1, so relay its 2 → 13, 14 (empty): stop.
        var pits = Pits((0, 10, 2), (0, 12, 1));
        var outcome = Turn(pits, 0, Set.Omweso, 10, 1);
        Assert.Equal(2, outcome.Laps);
        Assert.Equal(new[] { 0, 1, 0, 1, 1 }, Enumerable.Range(10, 5).Select(k => pits[k]).ToArray());
    }

    [Fact]
    public void Omweso_CapturesBothPitsInTheColumn_AndSowsThemFromTheLapsStart()
    {
        // Two seeds from k=0 land on k=1 and k=2; k=2 is occupied and faces North's inner 5 and outer 10.
        var pits = Pits((0, 0, 2), (0, 2, 1), (1, 5, 3), (1, 10, 4));
        var outcome = Turn(pits, 0, Set.Omweso, 0, 1);
        Assert.Equal(7, outcome.Captured);
        Assert.Equal(0, pits[16 + 5]);
        Assert.Equal(0, pits[16 + 10]);
        Assert.Equal(2 + 1 + 7, Enumerable.Range(0, 16).Sum(k => pits[k]));
        Assert.True(pits[0] >= 1); // the captured seeds start in the pit the lap began from
    }

    [Fact]
    public void Omweso_NoCapture_WhenOnlyOneOpposingPitHoldsSeeds()
    {
        var pits = Pits((0, 0, 2), (0, 2, 1), (1, 5, 3));
        Assert.Equal(0, Turn(pits, 0, Set.Omweso, 0, 1).Captured);
    }

    [Fact]
    public void Tchouba_CapturesFromAnEmptyPit_AndTheSeedsLeaveTheGame()
    {
        var pits = Pits((0, 0, 2), (1, 5, 3), (1, 10, 1), (1, 12, 6), (1, 13, 5), (1, 14, 2));
        var outcome = Turn(pits, 0, Set.Tchouba, 0, 1);
        Assert.Equal(3 + 1 + 6 + 5, outcome.Captured);
        Assert.Equal(2, pits.Sum() - 0 - pits.Skip(16).Sum()); // South still has its two
        Assert.Equal(2, pits.Skip(16).Sum());
    }

    [Fact]
    public void Tchouba_ASingleSeed_MovesOnlyWhenNoPitHoldsTwo_AndOnlyIntoAnEmptyPit()
    {
        var pits = Pits((0, 3, 1), (0, 5, 1), (0, 6, 1));
        var starts = Starts(pits, 0, Set.Tchouba);
        Assert.Equal(new[] { 3, 6 }, starts.Select(s => s.K).ToArray());
        Assert.Empty(Starts(pits, 0, Set.Omweso));
    }

    [Fact]
    public void ReverseSowing_IsOnlyOffered_FromTheLeftmostPits_WhenItCaptures()
    {
        // From k=8, two seeds clockwise land on 7 and 6; 6 is occupied and faces North's inner 1 and outer 14.
        var pits = Pits((0, 8, 2), (0, 6, 1), (1, 1, 2), (1, 14, 2));
        var starts = Starts(pits, 0, Set.Omweso);
        Assert.Contains((8, -1), starts);
        Assert.DoesNotContain((8, -1), Starts(pits, 0, Set.Owela));
        var none = Pits((0, 8, 2), (0, 6, 1));
        Assert.DoesNotContain((8, -1), Starts(none, 0, Set.Omweso));
    }

    [Fact]
    public void APlayerWhoCantMove_Loses()
    {
        var board = NewBoard(Set.Omweso);
        for (int p = 0; p < 2; p++) for (int k = 0; k < 16; k++) board.SetCount(CellOf(p, k), 0);
        board.SetCount(CellOf(0, 3), 1);
        board.SetCount(CellOf(1, 3), 2);
        Assert.Equal(GameResult.OWins, _rules.CheckResult(board));
    }

    [Theory]
    [InlineData(Set.Omweso, Difficulty.Hard)]
    [InlineData(Set.Igisoro, Difficulty.Medium)]
    [InlineData(Set.Owela, Difficulty.Medium)]
    [InlineData(Set.Tsoro, Difficulty.Medium)]
    [InlineData(Set.Tchouba, Difficulty.Easy)]
    public void TheComputer_PlaysAGameToTheEnd(Set set, Difficulty level)
    {
        var rules = new OmwesoRules(new Random(4));
        var board = NewBoard(set);
        int seeds = Seeds(board, 0) + Seeds(board, 1);
        for (int moves = 0; rules.CheckResult(board) == GameResult.InProgress; moves++)
        {
            Assert.True(moves <= DrawAfter, "The game should end.");
            var p = ToMove(board);
            var m = rules.ChooseAiMove(board, p, level);
            Assert.NotNull(m);
            rules.ExecuteMove(board, m.Value / 10000 - 1, m.Value % 10000, p);
            if (set != Set.Tchouba) Assert.Equal(seeds, Seeds(board, 0) + Seeds(board, 1));
        }
    }
}
