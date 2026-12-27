using System;
using System.Diagnostics;
using System.Linq;
using static BoardGames.App.Core.Services.YRules;

namespace BoardGames.Tests.Core;

/// <summary>Y: the triangle, joining all three sides, the pie rule, and the computer.</summary>
public class YTests
{
    private readonly YRules _rules = new(new Random(1));

    private static int P(string name) => Parse(name);

    private static Board Empty() => new(new BoardConfiguration(Side, Side));

    private static void Put(Board board, Player p, params string[] points)
    {
        foreach (var name in points) board.MakeMove(P(name), p, PieceType.Mark);
    }

    [Fact]
    public void TheTriangle_Has91Points_AndCornersTouchTwoSides()
    {
        Assert.Equal(91, Points.Count);
        Assert.Equal(0, P("a13"));
        Assert.True(IsPoint(P("a1")) && IsPoint(P("m1")) && IsPoint(P("g7")));
        Assert.False(IsPoint(P("b13")));
        Assert.Equal(3, Sides(P("a13"))); // the apex: left and right
        Assert.Equal(5, Sides(P("a1")));  // left and bottom
        Assert.Equal(6, Sides(P("m1")));  // right and bottom
        Assert.Equal(0, Sides(P("d7")));
        Assert.Equal(6, Neighbours(P("d7")).Count());
        Assert.Equal(2, Neighbours(P("a13")).Count());
    }

    [Fact]
    public void AStoneGoesOnAnyEmptyPoint_AndOnlyThere()
    {
        var board = Empty();
        Assert.Equal([-1], _rules.GetAvailableMoves(board, Player.X));
        Assert.Equal(91, _rules.GetValidDestinations(board, -1, Player.X).Count);
        _rules.ExecuteMove(board, -1, P("g7"), Player.X);
        Assert.Equal(Player.X, board[P("g7")]);
        Assert.DoesNotContain(P("g7"), _rules.GetValidDestinations(board, -1, Player.O));
        _rules.ExecuteMove(board, -1, P("b13"), Player.O);
        Assert.Equal(Player.None, board[P("b13")]);
    }

    [Fact]
    public void AGroupTouchingAllThreeSides_Wins()
    {
        var board = Empty();
        // Down the left side from the apex to the bottom: that touches left, right (the apex) and bottom.
        Put(board, Player.X, Enumerable.Range(1, Side).Select(n => $"a{n}").ToArray());
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board));
        Assert.Equal(Side, _rules.GetWinningLine(board)!.Length);
    }

    [Fact]
    public void TwoSidesAreNotEnough()
    {
        var board = Empty();
        // a1 up to a12 runs along the left side to the bottom, but stops one short of the apex, where the right side starts.
        Put(board, Player.O, Enumerable.Range(1, Side - 1).Select(n => $"a{n}").ToArray());
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board));
        Assert.Equal(1, Distance(board, Player.O));
        Put(board, Player.O, "b12");
        Assert.Equal(GameResult.OWins, _rules.CheckResult(board));
    }

    [Fact]
    public void AFullBoard_AlwaysHasAWinner()
    {
        var random = new Random(3);
        for (int game = 0; game < 20; game++)
        {
            var board = Empty();
            var order = Points.OrderBy(_ => random.Next()).ToList();
            for (int k = 0; k < order.Count; k++) board.MakeMove(order[k], k % 2 == 0 ? Player.X : Player.O, PieceType.Mark);
            Assert.NotEqual(GameResult.InProgress, _rules.CheckResult(board));
            Assert.NotEqual(GameResult.Draw, _rules.CheckResult(board));
        }
    }

    [Fact]
    public void WhiteMayTakeBlacksFirstStone_OnlyThen()
    {
        var board = Empty();
        Assert.Empty(_rules.GetActions(board, Player.X));
        _rules.ExecuteMove(board, -1, P("f6"), Player.X);
        Assert.Contains(SwapMove, _rules.GetValidDestinations(board, -1, Player.O));
        Assert.Single(_rules.GetActions(board, Player.O));
        Assert.Equal("Swap (pie rule)", _rules.Describe(board, board, -1, SwapMove, Player.O));
        _rules.ExecuteMove(board, -1, SwapMove, Player.O);
        Assert.Equal(Player.O, board[P("f6")]);
        Assert.Equal(1, Points.Count(p => board[p] != Player.None));
        Assert.DoesNotContain(SwapMove, _rules.GetValidDestinations(board, -1, Player.X));
        _rules.ExecuteMove(board, -1, P("c3"), Player.X);
        Assert.DoesNotContain(SwapMove, _rules.GetValidDestinations(board, -1, Player.O));
        Assert.Empty(_rules.GetActions(board, Player.O));
    }

    [Fact]
    public void TheComputer_TakesAStrongFirstStone_ButNotAnEdgeOne()
    {
        var centre = Empty();
        Put(centre, Player.X, "e5");
        Assert.Equal(SwapMove, _rules.ChooseAiMove(centre, Player.O, Difficulty.Medium));
        var edge = Empty();
        Put(edge, Player.X, "a5");
        Assert.NotEqual(SwapMove, _rules.ChooseAiMove(edge, Player.O, Difficulty.Medium));
    }

    [Fact]
    public void TheComputer_WinsWhenItCan_AndBlocksWhenItMust()
    {
        var win = Empty();
        Put(win, Player.X, Enumerable.Range(1, Side).Where(n => n != 6).Select(n => $"a{n}").ToArray());
        Put(win, Player.O, "c3", "d4", "e5");
        Assert.Equal(P("a6"), _rules.ChooseAiMove(win, Player.X, Difficulty.Medium));

        var block = Empty();
        Put(block, Player.X, Enumerable.Range(1, Side).Where(n => n != 6).Select(n => $"a{n}").ToArray());
        Put(block, Player.O, "c3", "d4", "e5");
        Assert.Equal(P("a6"), _rules.ChooseAiMove(block, Player.O, Difficulty.Medium));
    }

    [Fact]
    public void Notation_AndScreenReader_NamePoints()
    {
        var board = Empty();
        Put(board, Player.X, "g7");
        Assert.Equal("g7", _rules.Describe(board, board, -1, P("g7"), Player.X));
        string Read(int cell) => CellDescription.Describe(GameType.Y, cell, Side, board[cell], board.GetPiece(cell), board.GetCount(cell));
        Assert.Equal("g7, Black stone", Read(P("g7")));
        Assert.Equal("a13, empty", Read(P("a13")));
        Assert.Equal("Not a point", Read(1));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_PlaysWholeGames_Quickly(Difficulty difficulty)
    {
        var slowest = TimeSpan.Zero;
        Timing.Within(TimeSpan.FromSeconds(5), () =>
        {
            var board = Empty();
            var p = Player.X;
            slowest = TimeSpan.Zero;
            while (_rules.CheckResult(board) == GameResult.InProgress)
            {
                var watch = Stopwatch.StartNew();
                int to = _rules.ChooseAiMove(board, p, difficulty)!.Value;
                slowest = watch.Elapsed > slowest ? watch.Elapsed : slowest;
                Assert.Contains(to, _rules.GetValidDestinations(board, -1, p));
                _rules.ExecuteMove(board, -1, to, p);
                p = p == Player.X ? Player.O : Player.X;
            }
            return slowest;
        });
        Assert.True(slowest < TimeSpan.FromSeconds(5), $"slowest move {slowest.TotalSeconds:0.0}s");
    }
}
