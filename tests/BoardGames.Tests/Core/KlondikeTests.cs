using System;
using System.Collections.Generic;
using System.Linq;
using static BoardGames.App.Core.Services.KlondikeRules;

namespace BoardGames.Tests.Core;

/// <summary>Klondike: the deal, building down and home, the stock and waste, the end of a game, and the computer.</summary>
public class KlondikeTests
{
    private readonly KlondikeRules _rules = new(new Random(1));

    private static Board Fresh(int variant = 0) => new(new BoardConfiguration(Size, Size) { Variant = variant });

    private Board Dealt(int number = 7, int variant = 0)
    {
        var board = Fresh(variant);
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + number, StockCell, Player.X);
        return board;
    }

    /// <summary>A dealt table cleared of every card, with an empty stock and waste, then laid out as the test wants.</summary>
    private static Board Table(params (int Cell, int Card, bool Down)[] cards)
    {
        var board = Fresh();
        var rules = new KlondikeRules(new Random(1));
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, DealFrom + 1, StockCell, Player.X);
        for (int cell = 0; cell < Size * Size; cell++)
            if (IsTableau(cell) || IsFoundation(cell)) { board.UndoMove(cell); board.SetCount(cell, 0); }
        SetPiles(board, [], []);
        foreach (var (cell, card, down) in cards)
        {
            board.MakeMove(cell, Player.X, PieceType.Pawn);
            board.SetCount(cell, card + 1 + (down ? FaceDown : 0));
        }
        return board;
    }

    private static int C(string name)
    {
        string rank = name[..^1], suit = name[^1..];
        int r = rank switch { "A" => 1, "J" => 11, "Q" => 12, "K" => 13, _ => int.Parse(rank) };
        return Card.Of(Array.IndexOf(Card.Suits, suit), r);
    }

    [Fact]
    public void TheDeal_LaysOut28Cards_TheLastOfEachColumnFaceUp_AndLeaves24InTheStock()
    {
        var board = Dealt();
        for (int col = 0; col < Columns; col++)
        {
            Assert.Equal(col + 1, Height(board, col));
            for (int d = 0; d <= col; d++) Assert.Equal(d < col, IsFaceDown(board, Tableau(col, d)));
        }
        Assert.Equal(24, StockCount(board));
        Assert.Equal(0, WasteCount(board));
        Assert.Equal(7, DealNumber(board));
        // Every card once.
        var seen = Enumerable.Range(0, Columns).SelectMany(col => Enumerable.Range(0, col + 1).Select(d => CardAt(board, Tableau(col, d)))).ToList();
        Assert.Equal(28, seen.Distinct().Count());
    }

    [Fact]
    public void TheSameDealNumber_DealsTheSameCards()
    {
        Assert.Equal(Shuffle(4321), Shuffle(4321));
        Assert.NotEqual(Shuffle(4321), Shuffle(4322));
        Assert.Equal(Card.Count, Shuffle(99_999).Distinct().Count());
    }

    [Fact]
    public void BeforeTheDeal_TheOnlyMoveIsTheDealButton()
    {
        var board = Fresh();
        _rules.InitializeBoard(board);
        Assert.Equal([-1], _rules.GetAvailableMoves(board, Player.X));
        Assert.Equal([StockCell], _rules.GetValidDestinations(board, -1, Player.X));
        Assert.Equal([StockCell], _rules.GetValidDestinations(board, DealFrom + 5, Player.X)); // the engine checks the deal like any move
        var deal = Assert.Single(_rules.GetActions(board, Player.X));
        Assert.True(IsDeal(deal.From));
        Assert.Equal(StockCell, deal.Cell);
        Assert.Throws<InvalidOperationException>(() => _rules.ExecuteMove(board, -1, StockCell, Player.X));
    }

    [Fact]
    public void TheCardsGoDownInAlternatingColours_AndOnlyAKingFillsAnEmptyColumn()
    {
        var board = Table(
            (Tableau(0, 0), C("8♠"), false),
            (Tableau(1, 0), C("7♥"), false),
            (Tableau(2, 0), C("7♣"), false),
            (Tableau(3, 0), C("Q♦"), false),
            (Tableau(4, 0), C("K♠"), false));
        Assert.Contains(Tableau(0, 0), _rules.GetValidDestinations(board, Tableau(1, 0), Player.X));
        Assert.DoesNotContain(Tableau(0, 0), _rules.GetValidDestinations(board, Tableau(2, 0), Player.X));
        // Columns 5 and 6 are empty: the king may go there, the queen may not, but the queen may go on the king.
        Assert.Contains(Tableau(5, 0), _rules.GetValidDestinations(board, Tableau(4, 0), Player.X));
        Assert.DoesNotContain(Tableau(5, 0), _rules.GetValidDestinations(board, Tableau(3, 0), Player.X));
        Assert.Contains(Tableau(4, 0), _rules.GetValidDestinations(board, Tableau(3, 0), Player.X));
    }

    [Fact]
    public void ARun_MovesTogether_AndTheCardItUncoversTurnsOver()
    {
        var board = Table(
            (Tableau(0, 0), C("2♣"), true),
            (Tableau(0, 1), C("9♥"), false),
            (Tableau(0, 2), C("8♠"), false),
            (Tableau(0, 3), C("7♦"), false),
            (Tableau(1, 0), C("10♣"), false));
        var before = board.Clone();
        _rules.ExecuteMove(board, Tableau(0, 1), Tableau(1, 0), Player.X);
        Assert.Equal("9♥ and 2 more on 10♣", _rules.Describe(before, board, Tableau(0, 1), Tableau(1, 0), Player.X));
        Assert.Equal(4, Height(board, 1));
        Assert.Equal(C("7♦"), CardAt(board, Tableau(1, 3)));
        Assert.Equal(1, Height(board, 0));
        Assert.False(IsFaceDown(board, Tableau(0, 0)));
    }

    [Fact]
    public void TheFoundations_BuildUpBySuitFromTheAce_AndTheTopCardCanComeBack()
    {
        var board = Table(
            (Tableau(0, 0), C("A♥"), false),
            (Tableau(1, 0), C("2♥"), false),
            (Tableau(2, 0), C("3♣"), false));
        Assert.DoesNotContain(Foundation(1), _rules.GetValidDestinations(board, Tableau(1, 0), Player.X));
        _rules.ExecuteMove(board, Tableau(0, 0), Foundation(1), Player.X);
        _rules.ExecuteMove(board, Tableau(1, 0), Foundation(1), Player.X);
        Assert.Equal(2, FoundationRank(board, 1));
        // The 2♥ may come back down onto the 3♣.
        Assert.Contains(Tableau(2, 0), _rules.GetValidDestinations(board, Foundation(1), Player.X));
        _rules.ExecuteMove(board, Foundation(1), Tableau(2, 0), Player.X);
        Assert.Equal(1, FoundationRank(board, 1));
        Assert.Equal(C("2♥"), CardAt(board, Tableau(2, 1)));
    }

    [Fact]
    public void TheStock_TurnsOneAtATime_AndTheWasteTurnsBackOverWhenItRunsOut()
    {
        var board = Dealt();
        int top = Shuffle(7)[^1];
        _rules.ExecuteMove(board, StockCell, WasteCell, Player.X);
        Assert.Equal(23, StockCount(board));
        Assert.Equal(top, WasteFan(board).Top);
        for (int i = 0; i < 23; i++) _rules.ExecuteMove(board, StockCell, WasteCell, Player.X);
        Assert.Equal(0, StockCount(board));
        Assert.False(board[StockCell] != Player.None);
        Assert.Equal("↻ Turn the waste over", Assert.Single(_rules.GetActions(board, Player.X)).Label);
        _rules.ExecuteMove(board, StockCell, WasteCell, Player.X);
        Assert.Equal(24, StockCount(board));
        Assert.Equal(1, Passes(board));
        _rules.ExecuteMove(board, StockCell, WasteCell, Player.X);
        Assert.Equal(top, WasteFan(board).Top); // the same order the second time round
    }

    [Fact]
    public void DrawThree_TurnsThreeAndFansThem()
    {
        var board = Dealt(variant: 1);
        var pack = Shuffle(7);
        _rules.ExecuteMove(board, StockCell, WasteCell, Player.X);
        Assert.Equal(21, StockCount(board));
        Assert.Equal((pack[^3], pack[^2], pack[^1]), WasteFan(board));
        Assert.Equal([pack[^3], pack[^2], pack[^1]], FanOf(board.GetCount(WasteCell)));
    }

    [Fact]
    public void AllFiftyTwoHome_Wins()
    {
        var board = Table(Enumerable.Range(0, 4).Select(s => (Foundation(s), Card.Of(s, 13), false)).ToArray());
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board));
    }

    [Fact]
    public void WithNothingThatHelps_TheGameIsLost_ButACardStillInTheStockKeepsItGoing()
    {
        // Every column taken, nothing builds on anything, and no ace to start a foundation.
        var stuck = Table(
            (Tableau(0, 0), C("5♠"), true),
            (Tableau(0, 1), C("K♣"), false),
            (Tableau(1, 0), C("9♦"), false),
            (Tableau(2, 0), C("9♥"), false),
            (Tableau(3, 0), C("4♣"), false),
            (Tableau(4, 0), C("4♠"), false),
            (Tableau(5, 0), C("J♣"), false),
            (Tableau(6, 0), C("J♠"), false));
        Assert.Equal(GameResult.OWins, _rules.CheckResult(stuck));

        // A card in the stock with somewhere to go keeps the game alive: the 8♣ fits on the 9♦.
        SetPiles(stuck, [C("8♣")], []);
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(stuck));
        SetPiles(stuck, [], [C("4♥")]);
        Assert.Equal(GameResult.OWins, _rules.CheckResult(stuck));
        // An ace anywhere in the stock or waste can always go home.
        SetPiles(stuck, [C("A♥"), C("4♥")], []);
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(stuck));
    }

    [Fact]
    public void TheComputer_DealsThenPlaysEveryGameToAnEnd()
    {
        int won = 0;
        for (int game = 0; game < 40; game++)
        {
            var rules = new KlondikeRules(new Random(game));
            var board = Fresh();
            rules.InitializeBoard(board);
            int moves = 0;
            while (rules.CheckResult(board) == GameResult.InProgress)
            {
                var m = rules.ChooseAiMove(board, Player.X, game % 2 == 0 ? Difficulty.Hard : Difficulty.Easy);
                if (m is null) throw new Exception($"Game {game}, move {moves}: no move. Useful: {string.Join(", ", UsefulMoves(board))}; stock {StockCount(board)}, waste {WasteCount(board)}");
                rules.ExecuteMove(board, m.Value / 10000 - 1, m.Value % 10000, Player.X);
                Assert.True(++moves < 3000, "The game should end.");
            }
            if (rules.CheckResult(board) == GameResult.XWins) won++;
        }
        Assert.InRange(won, 1, 39); // at Hard and at Easy, every game ends, with a legal move each time
    }

    [Fact]
    public void ADoubleClickedCard_GoesHome_AndWithNothingHidden_TheDealCanBeFinished()
    {
        var board = Table((Tableau(0, 0), C("A♠"), false), (Tableau(1, 0), C("3♠"), false), (Tableau(1, 1), C("2♠"), false));
        Assert.Equal(Foundation(Card.Suit(C("A♠"))), _rules.HomeFor(board, Tableau(0, 0)));
        Assert.Null(_rules.HomeFor(board, Tableau(1, 1))); // the 2 must wait for the ace
        Assert.True(_rules.CanFinish(board));

        var hidden = Table((Tableau(0, 0), C("A♠"), false), (Tableau(1, 0), C("2♠"), true), (Tableau(1, 1), C("3♠"), false));
        Assert.False(_rules.CanFinish(hidden));
    }
}
