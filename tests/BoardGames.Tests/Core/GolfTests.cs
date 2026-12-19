using System;
using System.Linq;
using static BoardGames.App.Core.Services.GolfRules;

namespace BoardGames.Tests.Core;

/// <summary>Golf: the deal, one rank up or down, nothing on a king (unless turning the corner), the stock, and the computer.</summary>
public class GolfTests
{
    private readonly GolfRules _rules = new(new Random(1));

    private static Board Fresh(int variant = 0) => new(new BoardConfiguration(Size, Size) { Variant = variant });

    private Board Dealt(int number, int variant = 0)
    {
        var board = Fresh(variant);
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

    private static void Set(Board board, int cell, string card)
    {
        board.MakeMove(cell, Player.X, PieceType.Pawn); board.SetCount(cell, C(card) + 1);
    }

    [Fact]
    public void TheDeal_LaysSevenColumnsOfFive_AFoundationCard_AndSixteenInTheStock()
    {
        var board = Dealt(3);
        Assert.All(Enumerable.Range(0, Columns), c => Assert.Equal(5, Height(board, c)));
        Assert.Equal(16, StockCount(board));
        Assert.True(CardAt(board, FoundationCell) >= 0);
    }

    [Fact]
    public void OnlyALastCard_OneRankUpOrDown_Goes()
    {
        var board = Dealt(3);
        Set(board, FoundationCell, "8♣");
        Set(board, Tableau(0, 4), "9♥"); Set(board, Tableau(1, 4), "7♠"); Set(board, Tableau(2, 4), "8♦"); Set(board, Tableau(3, 3), "7♦");
        Assert.Equal([FoundationCell], _rules.GetValidDestinations(board, Tableau(0, 4), Player.X));
        Assert.Equal([FoundationCell], _rules.GetValidDestinations(board, Tableau(1, 4), Player.X));
        Assert.Empty(_rules.GetValidDestinations(board, Tableau(2, 4), Player.X));
        Assert.Empty(_rules.GetValidDestinations(board, Tableau(3, 3), Player.X)); // covered
        var before = board.Clone();
        _rules.ExecuteMove(board, Tableau(0, 4), FoundationCell, Player.X);
        Assert.Equal("9♥ on 8♣", _rules.Describe(before, board, Tableau(0, 4), FoundationCell, Player.X));
        Assert.Equal(4, Height(board, 0));
    }

    [Theory]
    [InlineData(0, false, false)]
    [InlineData(1, true, true)]
    public void NothingGoesOnAKing_UnlessTurningTheCorner(int variant, bool queenOnKing, bool aceOnKing)
    {
        Assert.False(Follows(12, 13, corner: false));
        Assert.Equal(queenOnKing, Follows(12, 13, variant == 1));
        Assert.Equal(aceOnKing, Follows(1, 13, variant == 1));
        Assert.Equal(variant == 1, Follows(13, 1, variant == 1));
    }

    [Fact]
    public void TheStock_TurnsOntoTheFoundation_Once()
    {
        var board = Dealt(3);
        for (int k = 0; k < 16; k++) _rules.ExecuteMove(board, StockCell, FoundationCell, Player.X);
        Assert.Equal(0, StockCount(board));
        Assert.Empty(_rules.GetValidDestinations(board, StockCell, Player.X));
    }

    [Theory]
    [InlineData(Difficulty.Easy, 0)]
    [InlineData(Difficulty.Medium, 0)]
    [InlineData(Difficulty.Hard, 1)]
    public void TheComputer_PlaysEachGameToItsEnd(Difficulty level, int variant)
    {
        foreach (int deal in new[] { 1, 2, 3, 4 })
        {
            var rules = new GolfRules(new Random(deal));
            var board = Fresh(variant);
            rules.InitializeBoard(board);
            rules.ExecuteMove(board, DealFrom + deal, StockCell, Player.X);
            for (int moves = 0; rules.CheckResult(board) == GameResult.InProgress; moves++)
            {
                Assert.True(moves < 100, "The game should end.");
                var m = rules.ChooseAiMove(board, Player.X, level);
                Assert.NotNull(m);
                rules.ExecuteMove(board, m.Value / 10000 - 1, m.Value % 10000, Player.X);
            }
        }
    }
}
