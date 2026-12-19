using System;
using System.Diagnostics;
using System.Linq;
using static BoardGames.App.Core.Services.FreeCellRules;

namespace BoardGames.Tests.Core;

/// <summary>FreeCell: the classic numbered deals, free cells, runs, cards going home by themselves, and the computer.</summary>
public class FreeCellTests
{
    private readonly FreeCellRules _rules = new(new Random(1));

    private static Board Fresh() => new(new BoardConfiguration(Size, Size));

    private Board Dealt(int number)
    {
        var board = Fresh();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + number, PackCell, Player.X);
        return board;
    }

    private static int C(string name)
    {
        string rank = name[..^1], suit = name[^1..];
        int r = rank switch { "A" => 1, "J" => 11, "Q" => 12, "K" => 13, _ => int.Parse(rank) };
        return Card.Of(Array.IndexOf(Card.Suits, suit), r);
    }

    /// <summary>A dealt board cleared of every card, then laid out as the test wants.</summary>
    private Board Table(params (int Cell, string Card)[] cards)
    {
        var board = Dealt(1);
        for (int cell = 0; cell < Size * Size; cell++)
            if (IsTableau(cell) || IsFreeCell(cell) || IsFoundation(cell)) { board.UndoMove(cell); board.SetCount(cell, 0); }
        foreach (var (cell, card) in cards) { board.MakeMove(cell, Player.X, PieceType.Pawn); board.SetCount(cell, C(card) + 1); }
        return board;
    }

    [Fact]
    public void Deal1_IsTheClassicDeal1()
    {
        var board = Dealt(1);
        string[] firstRow = ["J♦", "2♦", "9♥", "J♣", "5♦", "7♥", "7♣", "5♥"];
        for (int col = 0; col < Columns; col++) Assert.Equal(C(firstRow[col]), CardAt(board, Tableau(col, 0)));
        for (int col = 0; col < Columns; col++) Assert.Equal(col < 4 ? 7 : 6, Height(board, col));
        Assert.Equal(Card.Count, Shuffle(11982).Distinct().Count());
    }

    [Fact]
    public void ARun_MovesWithRoomInTheFreeCellsAndEmptyColumns()
    {
        // 9♥ 8♠ 7♦ in column 0, a 10♣ in column 1, other columns filled with blockers, free cells full.
        var board = Table(
            (Tableau(0, 0), "9♥"), (Tableau(0, 1), "8♠"), (Tableau(0, 2), "7♦"),
            (Tableau(1, 0), "10♣"),
            (Tableau(2, 0), "K♠"), (Tableau(3, 0), "K♥"), (Tableau(4, 0), "K♦"), (Tableau(5, 0), "K♣"), (Tableau(6, 0), "Q♠"), (Tableau(7, 0), "Q♥"),
            (FreeCell(0), "J♠"), (FreeCell(1), "J♥"), (FreeCell(2), "J♦"), (FreeCell(3), "J♣"));
        Assert.Equal(1, MaxRun(board, false));
        Assert.DoesNotContain(Tableau(1, 0), _rules.GetValidDestinations(board, Tableau(0, 0), Player.X));
        // Empty two free cells: (2 + 1) × 1 = 3 cards may move.
        foreach (int i in new[] { 0, 1 }) { board.UndoMove(FreeCell(i)); board.SetCount(FreeCell(i), 0); }
        Assert.Equal(3, MaxRun(board, false));
        Assert.Contains(Tableau(1, 0), _rules.GetValidDestinations(board, Tableau(0, 0), Player.X));
        var before = board.Clone();
        _rules.ExecuteMove(board, Tableau(0, 0), Tableau(1, 0), Player.X);
        Assert.Equal("9♥ and 2 more on 10♣", _rules.Describe(before, board, Tableau(0, 0), Tableau(1, 0), Player.X));
        Assert.Equal(4, Height(board, 1));
        Assert.Equal(0, Height(board, 0));
    }

    [Fact]
    public void OnlyTheLastCard_GoesToAFreeCell_AndBackOut()
    {
        var board = Table((Tableau(0, 0), "9♥"), (Tableau(0, 1), "5♠"), (Tableau(1, 0), "6♦"));
        Assert.DoesNotContain(FreeCell(0), _rules.GetValidDestinations(board, Tableau(0, 0), Player.X)); // 9♥ 5♠ isn't a run
        Assert.Contains(FreeCell(0), _rules.GetValidDestinations(board, Tableau(0, 1), Player.X));
        _rules.ExecuteMove(board, Tableau(0, 1), FreeCell(2), Player.X);
        Assert.Equal(C("5♠"), CardAt(board, FreeCell(2)));
        Assert.Contains(Tableau(1, 0), _rules.GetValidDestinations(board, FreeCell(2), Player.X));
    }

    [Fact]
    public void AcesTwos_AndCardsNothingNeeds_GoHomeByThemselves()
    {
        var board = Table(
            (Tableau(0, 0), "A♠"), (Tableau(0, 1), "9♦"),
            (Tableau(1, 0), "2♠"), (Tableau(1, 1), "A♥"), (Tableau(2, 0), "10♣"), (Tableau(3, 0), "3♠"));
        var before = board.Clone();
        // 9♦ onto the 10♣ uncovers the A♠, which goes home; the A♥ goes too, which uncovers the 2♠, which follows.
        // The 3♠ stays: a red 2 might still want it.
        _rules.ExecuteMove(board, Tableau(0, 1), Tableau(2, 0), Player.X);
        Assert.Equal(1, FoundationRank(board, 1));
        Assert.Equal(2, FoundationRank(board, 0));
        Assert.Equal(C("3♠"), CardAt(board, Tableau(3, 0)));
        Assert.Equal("9♦ on 10♣ (3 more home)", _rules.Describe(before, board, Tableau(0, 1), Tableau(2, 0), Player.X));
    }

    [Fact]
    public void TheComputer_SolvesDeals_AndEveryGameEnds()
    {
        int solved = 0;
        var watch = Stopwatch.StartNew();
        foreach (int deal in new[] { 1, 2, 3, 617, 1941, 24000 })
        {
            var rules = new FreeCellRules(new Random(deal));
            var board = Fresh();
            rules.InitializeBoard(board);
            rules.ExecuteMove(board, DealFrom + deal, PackCell, Player.X);
            int moves = 0;
            while (rules.CheckResult(board) == GameResult.InProgress)
            {
                var m = rules.ChooseAiMove(board, Player.X, Difficulty.Medium);
                Assert.NotNull(m);
                rules.ExecuteMove(board, m.Value / 10000 - 1, m.Value % 10000, Player.X);
                Assert.True(++moves < 2000, "The game should end.");
            }
            if (rules.CheckResult(board) == GameResult.XWins) solved++;
        }
        Assert.True(solved >= 5, $"Solved {solved} of 6 in {watch.ElapsedMilliseconds} ms");
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Hard)]
    public void EveryLevel_PlaysEachGameToItsEnd(Difficulty level)
    {
        foreach (int deal in new[] { 5, 11982 }) // 11982: the one classic deal that can't be won
        {
            var rules = new FreeCellRules(new Random(deal));
            var board = Fresh();
            rules.InitializeBoard(board);
            rules.ExecuteMove(board, DealFrom + deal, PackCell, Player.X);
            for (int moves = 0; rules.CheckResult(board) == GameResult.InProgress; moves++)
            {
                Assert.True(moves < 2000, "The game should end.");
                var m = rules.ChooseAiMove(board, Player.X, level);
                Assert.NotNull(m);
                rules.ExecuteMove(board, m.Value / 10000 - 1, m.Value % 10000, Player.X);
            }
        }
    }

    [Fact]
    public void ADoubleClickedCard_GoesHome_AndWithEveryColumnInOrder_TheDealCanBeFinished()
    {
        var board = Table((Tableau(0, 0), "2♥"), (Tableau(0, 1), "A♥"), (Tableau(1, 0), "A♣"), (FreeCell(0), "2♣"));
        Assert.Equal(Foundation(Card.Suit(C("A♥"))), _rules.HomeFor(board, Tableau(0, 1)));
        Assert.Null(_rules.HomeFor(board, FreeCell(0)));
        Assert.True(_rules.CanFinish(board));

        var stuck = Table((Tableau(0, 0), "A♥"), (Tableau(0, 1), "2♥"));
        Assert.False(_rules.CanFinish(stuck)); // the ace is under the two
    }
}
