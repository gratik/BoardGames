using System;
using System.Diagnostics;
using System.Linq;
using static BoardGames.App.Core.Services.ThreewaysRules;

namespace BoardGames.Tests.Core;

/// <summary>Threeways: the hexagon, rings, bridges and forks, the pie rule, and the computer.</summary>
public class ThreewaysTests
{
    private readonly ThreewaysRules _rules = new(new Random(1));

    private static int P(string name) => Parse(name);

    private static Board Empty() => new(new BoardConfiguration(Size, Size));

    private static void Put(Board board, Player p, params string[] points)
    {
        foreach (var name in points) board.MakeMove(P(name), p, PieceType.Mark);
    }

    private static readonly string[] RingAroundH8 = ["h7", "h9", "i7", "i8", "g7", "g8"];

    [Fact]
    public void TheHexagon_Has169Points_SixCorners_AndSixSides()
    {
        Assert.Equal(169, Points.Count);
        Assert.Equal(6, Points.Count(p => Corner(p) != 0));
        Assert.All(new[] { "a1", "a8", "h1", "h15", "o1", "o8" }, c => Assert.NotEqual(0, Corner(P(c))));
        Assert.Equal(6, Points.Select(Edge).Where(e => e != 0).Distinct().Count());
        Assert.Equal(6 * 6, Points.Count(p => Edge(p) != 0)); // six to a side, between the corners
        Assert.Equal(6, Neighbours(P("h8")).Count());
        Assert.Equal(3, Neighbours(P("a1")).Count());
        Assert.Equal("h8", PointName(P("h8")));
    }

    [Fact]
    public void ARing_AroundAnEmptyPoint_Wins()
    {
        var board = Empty();
        Put(board, Player.X, RingAroundH8.Take(5).ToArray());
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board));
        Put(board, Player.X, RingAroundH8[5]);
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board));
        Assert.Equal(Shape.Ring, Winning(board, Player.X).Shape);
        Assert.Equal(6, _rules.GetWinningLine(board)!.Length);
    }

    [Fact]
    public void ARing_AroundTheOpponentsStone_StillWins()
    {
        var board = Empty();
        Put(board, Player.O, "h8");
        Put(board, Player.X, RingAroundH8);
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board));
    }

    [Fact]
    public void AWallAgainstTheRim_IsNotARing()
    {
        var board = Empty();
        // Round a1, the corner: its three neighbours fence it against the edge, which isn't a ring.
        Put(board, Player.O, Neighbours(P("a1")).Select(PointName).ToArray());
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board));
    }

    [Fact]
    public void ABridge_JoinsTwoCorners()
    {
        var board = Empty();
        Put(board, Player.O, "a1", "a2", "a3", "a4", "a5", "a6", "a7");
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board));
        Put(board, Player.O, "a8");
        Assert.Equal(GameResult.OWins, _rules.CheckResult(board));
        Assert.Equal(Shape.Bridge, Winning(board, Player.O).Shape);
    }

    [Fact]
    public void AFork_JoinsThreeSides_ButCornersDontCount()
    {
        var board = Empty();
        Put(board, Player.X, "b1", "b2", "b3", "b4", "b5", "b6", "b7", "b8", "b9"); // two sides
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board));
        Put(board, Player.X, "a5"); // and the bottom
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board));
        Assert.Equal(Shape.Fork, Winning(board, Player.X).Shape);

        var corner = Empty();
        Put(corner, Player.X, "b1", "b2", "b3", "b4", "b5", "b6", "b7", "b8", "b9");
        Put(corner, Player.O, "a5");
        Put(corner, Player.X, "a1"); // a corner is on no side, and one corner isn't a bridge
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(corner));
    }

    [Fact]
    public void AmberMayBeSwapped_OnlyAfterTheFirstStone()
    {
        var board = Empty();
        Assert.Empty(_rules.GetActions(board, Player.X));
        _rules.ExecuteMove(board, -1, P("h8"), Player.X);
        Assert.Single(_rules.GetActions(board, Player.O));
        _rules.ExecuteMove(board, -1, SwapMove, Player.O);
        Assert.Equal(Player.O, board[P("h8")]);
        Assert.DoesNotContain(SwapMove, _rules.GetValidDestinations(board, -1, Player.X));
        _rules.ExecuteMove(board, -1, P("c3"), Player.X);
        Assert.Empty(_rules.GetActions(board, Player.O));
    }

    [Fact]
    public void TheComputer_WinsWhenItCan_AndBlocksWhenItMust()
    {
        var win = Empty();
        Put(win, Player.X, RingAroundH8.Take(5).ToArray());
        Put(win, Player.O, "a1", "c3", "e5", "o1", "m3");
        Assert.Equal(P(RingAroundH8[5]), _rules.ChooseAiMove(win, Player.X, Difficulty.Medium));
        Assert.Equal(P(RingAroundH8[5]), _rules.ChooseAiMove(win, Player.O, Difficulty.Medium));
    }

    [Fact]
    public void Notation_NamesTheShape_AndTheScreenReaderNamesCornersAndSides()
    {
        var board = Empty();
        Put(board, Player.X, RingAroundH8.Take(5).ToArray());
        var after = board.Clone();
        Put(after, Player.X, RingAroundH8[5]);
        Assert.Equal("g8, ring", _rules.Describe(board, after, -1, P("g8"), Player.X));
        Assert.Equal("h7", _rules.Describe(board, board, -1, P("h7"), Player.X));
        string Read(int cell) => CellDescription.Describe(GameType.Threeways, cell, Size, board[cell], board.GetPiece(cell), board.GetCount(cell));
        Assert.Equal("h7, Amber stone", Read(P("h7")));
        Assert.Equal("a1, a corner, empty", Read(P("a1")));
        Assert.Equal("a4, on a side, empty", Read(P("a4")));
        Assert.Equal("Not a point", Read(0));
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
