using System;
using System.Linq;
using S = BoardGames.App.Core.Services.ShiresRules;

namespace BoardGames.Tests.Core;

/// <summary>Shires: the tiles, matching edges, turning, wardens, finishing and scoring features, the end and the computer.</summary>
public class ShiresTests
{
    private static (S Rules, Board Board) NewGame(int players = 2, int variant = 0, int seed = 4)
    {
        var rules = new S(new Random(seed));
        var board = new Board(new BoardConfiguration(S.Size, 3) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, S.DealFrom + 321, S.DealCell, Player.X);
        return (rules, board);
    }

    private static int TypeNamed(string name) => Array.FindIndex(S.Tiles, t => t.Name == name);

    /// <summary>Puts a tile straight onto the map (for setting up positions).</summary>
    private static void Put(Board board, int cell, int type, int turn, Player warden = Player.None, int segment = -1)
    {
        board.MakeMove(cell, warden, PieceType.Pawn);
        board.SetCount(cell, 1 + type * 4 + turn + (segment >= 0 ? 1000 * (segment + 1) : 0));
    }

    [Fact]
    public void TheStackHasSeventyTiles_AndEveryTileIsConsistent()
    {
        Assert.Equal(70, S.StackSize(0));
        foreach (var t in S.Tiles)
        {
            int covered = 0;
            foreach (var seg in t.Segments.Where(s => s.Kind != 'A'))
            {
                Assert.Equal(0, covered & seg.Edges); // no edge in two parts
                covered |= seg.Edges;
                for (int e = 0; e < 4; e++)
                    if ((seg.Edges >> e & 1) == 1) Assert.Equal(seg.Kind, t.Edges[e]);
            }
            for (int e = 0; e < 4; e++) Assert.Equal(t.Edges[e] != 'F', (covered >> e & 1) == 1);
        }
    }

    [Fact]
    public void TheShuffleTurnsUpATile_AndItMustMatchItsNeighbours()
    {
        var (rules, board) = NewGame();
        Assert.Equal(S.Step.Place, S.StepOf(board));
        int type = S.InHand(board);
        Assert.InRange(type, 0, S.Tiles.Length - 1);
        var spots = rules.GetValidDestinations(board, -1, Player.X);
        Assert.NotEmpty(spots);
        Assert.All(spots, c => Assert.True(S.Fits(board, c, type, S.Turn(board))));
        // The start tile shows a town to the north: only a town edge may sit above it.
        int above = S.Centre - S.Size;
        Assert.True(S.Fits(board, above, TypeNamed("a town edge"), 2));
        Assert.False(S.Fits(board, above, TypeNamed("a town edge"), 0));
        Assert.False(S.Fits(board, S.Centre - 2 * S.Size, TypeNamed("a town edge"), 2)); // must touch the map
    }

    [Fact]
    public void TurningTheTile_MovesToATurnThatFits()
    {
        var (rules, board) = NewGame();
        int before = S.Turn(board);
        if (rules.GetActions(board, Player.X).Any(a => a.From == S.RotateFrom))
        {
            rules.ExecuteMove(board, S.RotateFrom, S.HandCell, Player.X);
            Assert.NotEqual(before, S.Turn(board));
            Assert.NotEmpty(S.Spots(board, S.InHand(board), S.Turn(board)));
        }
    }

    [Fact]
    public void ClosingATown_ScoresTwoATile_AndBringsTheWardenHome()
    {
        var (rules, board) = NewGame();
        // The start tile's town faces north; a town edge turned south above it closes a two-tile town.
        board.SetCount(S.HandCell, TypeNamed("a town edge") + 1);
        board.SetCount(S.TurnOfCell, 2);
        int above = S.Centre - S.Size;
        rules.ExecuteMove(board, S.PlaceFrom + 2, above, Player.X);
        Assert.Equal(S.Step.Warden, S.StepOf(board));
        Assert.Contains(0, S.WardenSpots(board, Player.X));
        rules.ExecuteMove(board, S.WardenFrom, above, Player.X);
        Assert.Equal(4, S.PointsOf(board, Player.X));
        Assert.Equal(S.Wardens, S.WardensLeft(board, Player.X));
        Assert.Equal(-1, S.WardenSegment(board, above));
        Assert.Equal(Player.O, S.ToAct(board));
        Assert.Equal(S.Step.Place, S.StepOf(board));
    }

    [Fact]
    public void AHeldRoad_CantTakeAnotherWarden()
    {
        var (rules, board) = NewGame();
        int west = S.Centre - 1;
        // A straight road east–west to the west of the start tile, with O's warden on it.
        Put(board, west, TypeNamed("a straight road"), 1, Player.O, 0);
        board.SetCount(S.HandCell, TypeNamed("a straight road") + 1);
        board.SetCount(S.TurnOfCell, 1);
        rules.ExecuteMove(board, S.PlaceFrom + 1, S.Centre + 1, Player.X);
        Assert.Empty(S.WardenSpots(board, Player.X));
        Assert.Single(rules.GetActions(board, Player.X)); // just "Done"
    }

    [Fact]
    public void AnAbbey_ScoresNine_WhenSurrounded()
    {
        var board = new Board(new BoardConfiguration(S.Size, 3) { Players = 2 });
        var rules = new S(new Random(1));
        rules.InitializeBoard(board);
        int abbey = TypeNamed("an abbey");
        int c = 3 * S.Size + 3;
        Put(board, c, abbey, 0, Player.X, 0);
        var (features, of) = S.Features(board);
        Assert.False(of[(c, 0)].Complete);
        foreach (int dr in new[] { -1, 0, 1 })
            foreach (int dc in new[] { -1, 0, 1 })
                if ((dr | dc) != 0) Put(board, c + dr * S.Size + dc, abbey, 0);
        (features, of) = S.Features(board);
        Assert.True(of[(c, 0)].Complete);
        Assert.Equal(9, S.Value(of[(c, 0)], final: false));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void ComputersPlayAShortGameToTheEnd(Difficulty difficulty)
    {
        var (rules, board) = NewGame(players: 3, variant: 1, seed: 8);
        int moves = 0;
        while (rules.CheckResult(board) == GameResult.InProgress)
        {
            Assert.True(moves++ < 500);
            var p = S.ToAct(board);
            int m = rules.ChooseAiMove(board, p, difficulty)!.Value;
            rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
        }
        var players = new[] { Player.X, Player.O, (Player)3 };
        Assert.All(players, p => Assert.Equal(S.Wardens, S.WardensLeft(board, p))); // all home after the final scoring
        Assert.True(players.Sum(p => S.PointsOf(board, p)) > 0);
    }

    [Fact]
    public void TheStackStaysSecret()
    {
        Assert.True(S.IsSecret(S.StackRow * S.Size));
        Assert.False(S.IsSecret(S.HandCell));
        Assert.True(PieceVisibility.HidesInformation(GameType.Shires));
    }
}
