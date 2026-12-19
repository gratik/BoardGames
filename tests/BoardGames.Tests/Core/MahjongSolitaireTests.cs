using System;
using System.Diagnostics;
using System.Linq;
using static BoardGames.App.Core.Services.MahjongSolitaireRules;

namespace BoardGames.Tests.Core;

/// <summary>Mahjong Solitaire: the Turtle, free tiles, matching, solvable deals, the result and the computer.</summary>
public class MahjongSolitaireTests
{
    private readonly MahjongSolitaireRules _rules = new(new Random(1));

    private static Board Fresh() => new(new BoardConfiguration(Size, Size));

    private Board Dealt(int number)
    {
        var board = Fresh();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + number, _rules.GetValidDestinations(board, -1, Player.X)[0], Player.X);
        return board;
    }

    private static int CellAt(int x, int y, int z) => Slots.Single(s => s.X == x && s.Y == y && s.Z == z).Cell;

    private static void Set(Board board, int cell, int? tile)
    {
        board.UndoMove(cell); board.SetCount(cell, 0);
        if (tile is not { } t) return;
        board.MakeMove(cell, Player.X, PieceType.Pawn); board.SetCount(cell, t + 1);
    }

    [Fact]
    public void TheTurtle_Has144Places_InLayersOf87_36_16_4_And1()
    {
        Assert.Equal(144, Slots.Length);
        Assert.Equal(new[] { 87, 36, 16, 4, 1 }, Enumerable.Range(0, 5).Select(z => Slots.Count(s => s.Z == z)));
        Assert.Equal(144, Slots.Select(s => s.Cell).Distinct().Count());
        Assert.All(Slots, s => Assert.True(s.Cell % Size < Columns && s.Cell / Size < Rows));
    }

    [Fact]
    public void TheDeal_LaysOutAFullSet()
    {
        var board = Dealt(7);
        Assert.Equal(144, Left(board));
        var tiles = Slots.Select(s => TileAt(board, s.Cell)).ToList();
        Assert.All(Enumerable.Range(0, MahjongTile.Kinds), k => Assert.Equal(4, tiles.Count(t => t == k)));
        Assert.All(Enumerable.Range(MahjongTile.FirstFlower, 8), k => Assert.Equal(1, tiles.Count(t => t == k)));
        Assert.Equal(7, DealNumber(board));
        Assert.Equal(tiles, DealTiles(7).ToList()); // the same number, the same deal
        Assert.NotEqual(tiles, DealTiles(8).ToList());
    }

    [Fact]
    public void FreeTiles_AreUncovered_AndOpenOnOneSide()
    {
        var board = Dealt(3);
        Assert.True(IsFree(board, CellAt(13, 7, 4)));   // the top
        Assert.False(IsFree(board, CellAt(12, 6, 3)));  // under the top
        Assert.True(IsFree(board, CellAt(0, 7, 0)));    // the left end
        Assert.True(IsFree(board, CellAt(28, 7, 0)));   // the outer right end
        Assert.False(IsFree(board, CellAt(26, 7, 0)));  // the inner right end, between the outer one and the row
        Assert.False(IsFree(board, CellAt(2, 6, 0)));   // blocked by the left end on one side, its row on the other
        Assert.True(IsFree(board, CellAt(2, 0, 0)));    // the end of the top row
        Assert.False(IsFree(board, CellAt(12, 0, 0)));  // the middle of the top row

        Set(board, CellAt(0, 7, 0), null);
        Assert.True(IsFree(board, CellAt(2, 6, 0)));    // the left end gone, both middle rows open
        Assert.True(IsFree(board, CellAt(2, 8, 0)));
    }

    [Fact]
    public void MatchingFreeTiles_GoTogether_FlowersWithFlowers()
    {
        var board = Dealt(3);
        int a = CellAt(2, 0, 0), b = CellAt(24, 0, 0), c = CellAt(2, 14, 0);
        Set(board, a, MahjongTile.FirstFlower); Set(board, b, MahjongTile.FirstFlower + 2); Set(board, c, MahjongTile.FirstSeason);
        Assert.Contains(b, _rules.GetValidDestinations(board, a, Player.X));
        Assert.DoesNotContain(c, _rules.GetValidDestinations(board, a, Player.X));
        Assert.Empty(_rules.GetValidDestinations(board, CellAt(12, 0, 0), Player.X)); // not free
        var before = board.Clone();
        _rules.ExecuteMove(board, a, b, Player.X);
        Assert.Equal("plum (flower 1) and chrysanthemum (flower 3)", _rules.Describe(before, board, a, b, Player.X));
        Assert.Equal(142, Left(board));
        Assert.True(IsFree(board, CellAt(4, 0, 0)));
        Assert.Throws<InvalidOperationException>(() => _rules.ExecuteMove(board, CellAt(4, 0, 0), CellAt(12, 2, 1), Player.X));
    }

    [Fact]
    public void ClearingTheTable_Wins_AndNoMatchLeft_Loses()
    {
        var board = Dealt(3);
        foreach (var s in Slots.Skip(2)) Set(board, s.Cell, null);
        Set(board, Slots[0].Cell, 5); Set(board, Slots[1].Cell, 6);
        Assert.Equal(GameResult.OWins, _rules.CheckResult(board));
        Set(board, Slots[1].Cell, 5);
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board));
        _rules.ExecuteMove(board, Slots[0].Cell, Slots[1].Cell, Player.X);
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(42)]
    [InlineData(31337)]
    [InlineData(99999)]
    public void EveryDeal_CanBeWon(int number)
    {
        var board = Dealt(number);
        var plan = new Solver(board).Solve(500_000);
        Assert.NotNull(plan);
        foreach (var (a, b) in plan!) _rules.ExecuteMove(board, Slots[a].Cell, Slots[b].Cell, Player.X);
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board));
    }

    [Theory]
    [InlineData(Difficulty.Hard, 10, 10)]
    [InlineData(Difficulty.Medium, 10, 9)]
    [InlineData(Difficulty.Easy, 20, 2)]
    public void TheComputer_ClearsTheTable(Difficulty difficulty, int deals, int atLeast)
    {
        int won = 0;
        var clock = Stopwatch.StartNew();
        for (int n = 1; n <= deals; n++)
        {
            var board = Dealt(n * 1000 + 7);
            while (_rules.CheckResult(board) == GameResult.InProgress)
            {
                int move = _rules.ChooseAiMove(board, Player.X, difficulty)!.Value;
                _rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.X);
            }
            if (_rules.CheckResult(board) == GameResult.XWins) won++;
        }
        Assert.True(won >= atLeast, $"{difficulty} won {won} of {deals} in {clock.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Easy_PlaysLegalPairs_AndTheDealIsAMove()
    {
        var board = Fresh();
        int deal = _rules.ChooseAiMove(board, Player.X, Difficulty.Easy)!.Value;
        Assert.True(IsDeal(deal / 10000 - 1));
        _rules.ExecuteMove(board, deal / 10000 - 1, deal % 10000, Player.X);
        for (int i = 0; i < 10 && _rules.CheckResult(board) == GameResult.InProgress; i++)
        {
            int move = _rules.ChooseAiMove(board, Player.X, Difficulty.Easy)!.Value;
            Assert.Contains(move % 10000, _rules.GetValidDestinations(board, move / 10000 - 1, Player.X));
            _rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.X);
        }
    }

    [Fact]
    public void Words_NameThePlaces_AndThePhase()
    {
        Assert.Equal("Top tile", PlaceName(CellAt(13, 7, 4)));
        Assert.Equal("Layer 1, left end", PlaceName(CellAt(0, 7, 0)));
        Assert.Equal("Layer 1, row 2, tile 1", PlaceName(CellAt(6, 2, 0)));
        Assert.Equal("Layer 2, row 1, tile 1", PlaceName(CellAt(8, 2, 1)));
        var board = Dealt(12);
        Assert.StartsWith("Deal #12 · 144 tiles left · ", _rules.DescribePhase(board, Player.X));
        Assert.Empty(_rules.GetActions(board, Player.X));
        Assert.Single(_rules.GetActions(Fresh(), Player.X));
    }
}
