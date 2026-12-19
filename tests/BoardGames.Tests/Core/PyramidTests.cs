using System;
using System.Linq;
using static BoardGames.App.Core.Services.PyramidRules;

namespace BoardGames.Tests.Core;

/// <summary>Pyramid: the deal, free cards, pairs making 13, kings alone, the stock's three passes, and the computer.</summary>
public class PyramidTests
{
    private readonly PyramidRules _rules = new(new Random(1));

    private static Board Fresh() => new(new BoardConfiguration(Size, Size));

    private Board Dealt(int number)
    {
        var board = Fresh();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + number, StockCell, Player.X);
        return board;
    }

    private static int C(string name)
    {
        string rank = name[..^1], suit = name[^1..];
        int r = rank switch { "A" => 1, "J" => 11, "Q" => 12, "K" => 13, _ => int.Parse(rank) };
        return Card.Of(Array.IndexOf(Card.Suits, suit), r);
    }

    private static void Set(Board board, int cell, string? card)
    {
        board.UndoMove(cell); board.SetCount(cell, 0);
        if (card is null) return;
        board.MakeMove(cell, Player.X, PieceType.Pawn); board.SetCount(cell, C(card) + 1);
    }

    [Fact]
    public void TheDeal_Builds28CardPyramid_WithTheBottomRowFree()
    {
        var board = Dealt(5);
        Assert.Equal(28, Left(board));
        Assert.Equal(24, StockCount(board));
        Assert.All(Enumerable.Range(0, 7), k => Assert.True(IsFree(board, Peak(6, k))));
        Assert.All(Enumerable.Range(0, 6), k => Assert.False(IsFree(board, Peak(5, k))));
        var cards = PyramidCells.Select(c => CardAt(board, c)).ToList();
        Assert.Equal(28, cards.Distinct().Count());
    }

    [Fact]
    public void FreeCards_AddingTo13_GoTogether_AndUncoverTheCardAbove()
    {
        var board = Dealt(5);
        Set(board, Peak(6, 0), "6♠"); Set(board, Peak(6, 1), "7♥"); Set(board, Peak(5, 0), "Q♣");
        Assert.Contains(Peak(6, 1), _rules.GetValidDestinations(board, Peak(6, 0), Player.X));
        Assert.Empty(_rules.GetValidDestinations(board, Peak(5, 0), Player.X)); // still covered
        var before = board.Clone();
        _rules.ExecuteMove(board, Peak(6, 0), Peak(6, 1), Player.X);
        Assert.Equal("6♠ and 7♥", _rules.Describe(before, board, Peak(6, 0), Peak(6, 1), Player.X));
        Assert.True(IsFree(board, Peak(5, 0)));
        Assert.Equal(C("7♥"), CardAt(board, DiscardCell));
    }

    [Fact]
    public void AKing_GoesOnItsOwn_AndTheWasteTopPairs()
    {
        var board = Dealt(5);
        Set(board, Peak(6, 3), "K♦");
        Assert.Equal([DiscardCell], _rules.GetValidDestinations(board, Peak(6, 3), Player.X));
        _rules.ExecuteMove(board, Peak(6, 3), DiscardCell, Player.X);
        Assert.Equal(27, Left(board));
        _rules.ExecuteMove(board, StockCell, WasteCell, Player.X);
        int waste = CardAt(board, WasteCell);
        Set(board, Peak(6, 4), Card.Rank(waste) == 13 ? "K♣" : Card.Name(Card.Of(0, 13 - Card.Rank(waste))));
        if (Card.Rank(waste) != 13) Assert.Contains(Peak(6, 4), _rules.GetValidDestinations(board, WasteCell, Player.X));
    }

    [Fact]
    public void TheStock_GoesRoundThreeTimes_InTheSameOrder()
    {
        var board = Dealt(9);
        var first = Enumerable.Range(0, 24).Select(_ => { _rules.ExecuteMove(board, StockCell, WasteCell, Player.X); return CardAt(board, WasteCell); }).ToList();
        _rules.ExecuteMove(board, StockCell, WasteCell, Player.X); // turn the waste over
        Assert.Equal(24, StockCount(board));
        var second = Enumerable.Range(0, 24).Select(_ => { _rules.ExecuteMove(board, StockCell, WasteCell, Player.X); return CardAt(board, WasteCell); }).ToList();
        Assert.Equal(first, second);
        _rules.ExecuteMove(board, StockCell, WasteCell, Player.X);
        for (int k = 0; k < 24; k++) _rules.ExecuteMove(board, StockCell, WasteCell, Player.X);
        Assert.Empty(_rules.GetValidDestinations(board, StockCell, Player.X)); // three passes used
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_PlaysEachGameToItsEnd(Difficulty level)
    {
        foreach (int deal in new[] { 1, 2, 3, 4 })
        {
            var rules = new PyramidRules(new Random(deal));
            var board = Fresh();
            rules.InitializeBoard(board);
            rules.ExecuteMove(board, DealFrom + deal, StockCell, Player.X);
            for (int moves = 0; rules.CheckResult(board) == GameResult.InProgress; moves++)
            {
                Assert.True(moves < 500, "The game should end.");
                var m = rules.ChooseAiMove(board, Player.X, level);
                Assert.NotNull(m);
                rules.ExecuteMove(board, m.Value / 10000 - 1, m.Value % 10000, Player.X);
            }
        }
    }
}
