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

    [Theory]
    [InlineData(0, 69)]
    [InlineData(1, 39)]
    public void StackExcludesTheStartingTileAndTileInHand(int variant, int left)
    {
        var (rules, board) = NewGame(variant: variant);
        Assert.Equal(left, S.TilesLeft(board));
        Assert.Contains($"{left} tiles left", rules.DescribePhase(board, Player.X));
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

    // ── Farmers ─────────────────────────────────────────────────────

    /// <summary>A tile's fields as text: each half edge's field (a, b…), clockwise from the north edge's western half, "." for a town.</summary>
    private static string FieldMap(int type) => string.Concat(Enumerable.Range(0, 8).Select(h =>
        Array.FindIndex(S.Fields[type], f => (f.Halves >> h & 1) == 1) is var i and >= 0 ? (char)('a' + i) : '.'));

    [Theory]
    [InlineData("an abbey", "aaaaaaaa")]
    [InlineData("an abbey with a road", "aaaaaaaa")]            // the road stops at the abbey
    [InlineData("a straight road", "abbbbaaa")]
    [InlineData("a bend in the road", "aaaaabba")]
    [InlineData("a T-junction", "aaabbcca")]
    [InlineData("a crossroads", "abbccdda")]
    [InlineData("a town edge with a road", "..abbbba")]
    [InlineData("a town edge with a junction", "..abbcca")]
    [InlineData("two town edges, opposite", "..aa..aa")]
    [InlineData("a town across the tile", "aa..bb..")]
    [InlineData("a town corner with a road", "....abba")]
    [InlineData("a town on three sides with a road", "....ab..")]
    [InlineData("a walled town", "........")]
    public void RoadsAndTowns_CutATileIntoFields(string name, string map) => Assert.Equal(map, FieldMap(TypeNamed(name)));

    [Fact]
    public void AFieldKnowsTheTownsBesideIt()
    {
        var road = S.Fields[TypeNamed("a town edge with a road")];
        Assert.Equal([1, 0], road.Select(f => f.Towns)); // the road shuts the southern field off from the town
        Assert.Equal([1, 1], S.Fields[TypeNamed("a town across the tile")].Select(f => f.Towns));
        Assert.Equal([1, 1], S.Fields[TypeNamed("a town on three sides with a road")].Select(f => f.Towns));
        Assert.Equal([3], S.Fields[TypeNamed("two town edges, opposite")].Select(f => f.Towns));
    }

    [Fact]
    public void Farmers_ScoreThreeForEachFinishedTown_AtTheEnd()
    {
        var rules = new S(new Random(1));
        var board = new Board(new BoardConfiguration(S.Size, 3) { Players = 2, Variant = 2 });
        rules.InitializeBoard(board);
        // The start tile's town, closed by a town edge above it: one finished town.
        int above = S.Centre - S.Size, edge = TypeNamed("a town edge");
        Put(board, above, edge, 2);
        int farm = S.Tiles[S.StartTile].Segments.Length; // the start tile's northern field
        var (_, of) = S.Features(board);
        Assert.Equal(3, S.Value(of[(S.Centre, farm)], final: true));
        Assert.Equal(0, S.Value(of[(S.Centre, farm + 1)], final: true)); // south of the road
        Assert.Equal(3, S.Value(of[(above, S.Tiles[edge].Segments.Length)], final: true));
        Assert.False(of[(S.Centre, farm)].Complete);

        // A tile to the east joins the two northern fields round the end of the town's wall.
        Put(board, S.Centre + 1, TypeNamed("a straight road"), 1);
        Put(board, above + 1, TypeNamed("an abbey"), 0);
        (_, of) = S.Features(board);
        Assert.Same(of[(S.Centre, farm)], of[(above, S.Tiles[edge].Segments.Length)]);
        Assert.Equal(3, S.Value(of[(S.Centre, farm)], final: true)); // still one town
        Assert.NotSame(of[(S.Centre, farm)], of[(S.Centre, farm + 1)]);
    }

    [Fact]
    public void AFarmerNeedsAnEmptyField_AndOnlyInAGameWithFarmers()
    {
        foreach (int variant in new[] { 0, 2 })
        {
            var (rules, board) = NewGame(variant: variant);
            int m = rules.ChooseAiMove(board, Player.X, Difficulty.Easy)!.Value;
            rules.ExecuteMove(board, m / 10000 - 1, m % 10000, Player.X);
            int type = S.TypeAt(board, S.Placed(board));
            Assert.Equal(variant == 2 && S.Fields[type].Length > 0, S.WardenSpots(board, Player.X).Any(s => s >= S.Tiles[type].Segments.Length));
        }
    }

    [Theory]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void Computers_UseFarmers_AndGetThemHomeAtTheEnd(Difficulty level)
    {
        var (rules, board) = NewGame(players: 2, variant: 3, seed: 5);
        int farmers = 0;
        while (rules.CheckResult(board) == GameResult.InProgress)
        {
            var p = S.ToAct(board);
            int m = rules.ChooseAiMove(board, p, level)!.Value, from = m / 10000 - 1;
            if (S.IsWarden(from) && from - S.WardenFrom >= S.Tiles[S.TypeAt(board, S.Placed(board))].Segments.Length) farmers++;
            rules.ExecuteMove(board, from, m % 10000, p);
        }
        Assert.True(farmers > 0);
        Assert.Equal((S.Wardens, S.Wardens), (S.WardensLeft(board, Player.X), S.WardensLeft(board, Player.O)));
    }

    [Fact]
    public void TheBoardDrawsTheSameFields()
    {
        string js = System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../../src/BoardGames.App/wwwroot/js/board3d/pieces.js"));
        string expected = "SHIRE_FIELDS = [" + string.Join(", ", S.Fields.Select(f => $"[{string.Join(", ", f.Select(x => x.Halves))}]")) + "];";
        Assert.Contains(expected, js);
    }
}
