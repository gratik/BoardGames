using System;
using System.Linq;
using static BoardGames.App.Core.Services.SpiderRules;

namespace BoardGames.Tests.Core;

/// <summary>Spider: the deal, one-suit runs, the stock, runs clearing themselves, and the computer.</summary>
public class SpiderTests
{
    private readonly SpiderRules _rules = new(new Random(1));

    private static Board Fresh(int variant = 2)
    {
        return new Board(new BoardConfiguration(Size, Size) { Variant = variant });
    }

    private Board Dealt(int number, int variant = 2)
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

    /// <summary>A dealt board with every column cleared, then laid out as the test wants (a leading ~ means face down).</summary>
    private Board Table(int stockRows, params (int Col, string[] Cards)[] columns) => Table(stockRows, 2, columns);

    private Board Table(int stockRows, int variant, params (int Col, string[] Cards)[] columns)
    {
        var board = Dealt(1, variant);
        for (int cell = 0; cell < Size * Size; cell++)
            if (IsTableau(cell)) { board.UndoMove(cell); board.SetCount(cell, 0); }
        foreach (var (col, cards) in columns)
            for (int d = 0; d < cards.Length; d++)
            {
                bool down = cards[d].StartsWith('~');
                board.MakeMove(Tableau(col, d), Player.X, PieceType.Pawn);
                board.SetCount(Tableau(col, d), C(cards[d].TrimStart('~')) + 1 + (down ? FaceDown : 0));
            }
        board.SetCount(StockCell, FaceDown + stockRows * Columns);
        return board;
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    public void TheDeal_Lays54Cards_TheLastOfEachFaceUp(int variant, int suits)
    {
        var board = Dealt(7, variant);
        for (int col = 0; col < Columns; col++)
        {
            int h = Height(board, col);
            Assert.Equal(col < 4 ? 6 : 5, h);
            for (int d = 0; d < h; d++) Assert.Equal(d < h - 1, IsFaceDown(board, Tableau(col, d)));
        }
        Assert.Equal(50, StockCount(board));
        var pack = Shuffle(7, suits);
        Assert.Equal(suits, pack.Select(Card.Suit).Distinct().Count());
        Assert.All(pack.GroupBy(c => c), g => Assert.Equal(8 / suits, g.Count()));
        Assert.Equal(pack, Shuffle(7, suits));
    }

    [Fact]
    public void OnlyARunInOneSuit_MovesTogether_AndTheCardUnderneathTurnsOver()
    {
        var board = Table(5,
            (0, ["~K♣", "9♥", "8♥", "7♥"]),
            (1, ["~A♣", "10♠"]),
            (2, ["~A♦", "9♠", "8♥"]),
            (3, ["~2♦", "9♣"]));
        // The 8♥ on the 9♠ can't take the 9♠ with it: they're different suits.
        Assert.Empty(_rules.GetValidDestinations(board, Tableau(2, 1), Player.X));
        // 9♥ 8♥ 7♥ goes onto the 10♠ (any suit), and the K♣ turns over.
        Assert.Contains(Tableau(1, 1), _rules.GetValidDestinations(board, Tableau(0, 1), Player.X));
        var before = board.Clone();
        _rules.ExecuteMove(board, Tableau(0, 1), Tableau(1, 1), Player.X);
        Assert.Equal("9♥ and 2 more on 10♠", _rules.Describe(before, board, Tableau(0, 1), Tableau(1, 1), Player.X));
        Assert.Equal(5, Height(board, 1));
        Assert.False(IsFaceDown(board, Tableau(0, 0)));
        Assert.Equal(C("K♣"), CardAt(board, Tableau(0, 0)));
    }

    [Fact]
    public void TheStock_DealsOneCardOntoEveryColumn_ButNotWithAColumnEmpty()
    {
        var board = Dealt(3);
        Assert.Contains(GameActions(board), a => a.Cell == StockCell);
        var tops = Enumerable.Range(0, Columns).Select(c => Height(board, c)).ToArray();
        _rules.ExecuteMove(board, StockCell, DealRowCell, Player.X);
        Assert.Equal(40, StockCount(board));
        for (int c = 0; c < Columns; c++)
        {
            Assert.Equal(tops[c] + 1, Height(board, c));
            Assert.False(IsFaceDown(board, Tableau(c, tops[c])));
        }
        var gap = Table(5, (0, ["K♠"]), (1, ["Q♠"]));
        Assert.Empty(_rules.GetValidDestinations(gap, StockCell, Player.X));
    }

    private System.Collections.Generic.IReadOnlyList<GameAction> GameActions(Board board) => _rules.GetActions(board, Player.X);

    [Fact]
    public void AFullRunInOneSuit_ClearsItself()
    {
        string[] run = ["K♠", "Q♠", "J♠", "10♠", "9♠", "8♠", "7♠", "6♠", "5♠", "4♠", "3♠", "2♠"];
        var board = Table(5, (0, ["~5♥", .. run]), (1, ["~7♦", "A♠"]), (2, ["3♣"]), (3, ["4♣"]), (4, ["5♣"]), (5, ["6♣"]), (6, ["7♣"]), (7, ["8♣"]), (8, ["9♣"]), (9, ["10♣"]));
        var before = board.Clone();
        _rules.ExecuteMove(board, Tableau(1, 1), Tableau(0, 12), Player.X);
        Assert.Equal(1, ClearedCount(board));
        Assert.Equal(C("K♠"), CardAt(board, Cleared(0)));
        Assert.Equal(1, Height(board, 0));
        Assert.False(IsFaceDown(board, Tableau(0, 0))); // the 5♥ underneath turns over
        Assert.False(IsFaceDown(board, Tableau(1, 0))); // and so does the 7♦ the ace came from
        Assert.Equal("A♠ on 2♠ (a run cleared)", _rules.Describe(before, board, Tableau(1, 1), Tableau(0, 12), Player.X));
    }

    [Fact]
    public void AllEightRunsCleared_Wins_AndNoMoveLeft_Loses()
    {
        // Ten cards, no two a rank apart, and no stock: nothing can move.
        string[] stuck = ["K♠", "J♠", "9♠", "7♠", "5♠", "3♠", "A♠", "K♥", "J♥", "9♥"];
        var board = Table(0, stuck.Select((c, col) => (col, new[] { c })).ToArray());
        Assert.Equal(GameResult.OWins, _rules.CheckResult(board));
        for (int col = 0; col < Columns; col++) { board.UndoMove(Tableau(col, 0)); board.SetCount(Tableau(col, 0), 0); }
        for (int k = 0; k < Runs; k++) { board.MakeMove(Cleared(k), Player.X, PieceType.Pawn); board.SetCount(Cleared(k), C("K♠") + 1); }
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board));
    }

    [Theory]
    [InlineData(Difficulty.Easy, 0)]
    [InlineData(Difficulty.Medium, 0)]
    [InlineData(Difficulty.Hard, 2)]
    public void TheComputer_PlaysEachGameToItsEnd(Difficulty level, int variant)
    {
        int won = 0;
        foreach (int deal in new[] { 1, 2, 3 })
        {
            var rules = new SpiderRules(new Random(deal));
            var board = Fresh(variant);
            rules.InitializeBoard(board);
            rules.ExecuteMove(board, DealFrom + deal, StockCell, Player.X);
            for (int moves = 0; rules.CheckResult(board) == GameResult.InProgress; moves++)
            {
                Assert.True(moves < 3000, "The game should end.");
                var m = rules.ChooseAiMove(board, Player.X, level);
                Assert.NotNull(m);
                rules.ExecuteMove(board, m.Value / 10000 - 1, m.Value % 10000, Player.X);
            }
            if (rules.CheckResult(board) == GameResult.XWins) won++;
        }
        if (level == Difficulty.Medium) Assert.True(won >= 1, $"Medium should win most one-suit deals; won {won} of 3");
    }

    [Fact]
    public void HardIgnoresTheFacesUnderTheTableauAndInStock()
    {
        var board = Dealt(17);
        var other = board.Clone();
        int hidden = Tableau(0, 0);
        int stock = Enumerable.Range(0, Size * Size).First(c => c != StockCell && !IsTableau(c)
            && IsFaceDown(board, c) && board.GetCount(c) != board.GetCount(hidden));
        other.SetCount(stock, board.GetCount(hidden));
        other.SetCount(hidden, board.GetCount(stock));
        Assert.Equal(_rules.ChooseAiMove(board, Player.X, Difficulty.Hard),
            new SpiderRules(new Random(1)).ChooseAiMove(other, Player.X, Difficulty.Hard));
    }

    [Theory]
    [InlineData(1, 102)]
    [InlineData(2, 1)]
    public void MediumBuildsRunsBeforeItGetsStuck(int variant, int deal)
    {
        var board = Dealt(deal, variant);
        for (int n = 0; n < 300 && ClearedCount(board) < 2; n++)
        {
            var move = _rules.ChooseAiMove(board, Player.X, Difficulty.Medium);
            if (move is null) break;
            _rules.ExecuteMove(board, move.Value / 10000 - 1, move.Value % 10000, Player.X);
        }
        Assert.True(ClearedCount(board) >= 2);
    }

    /// <summary>What the computer makes of a four-suit position.</summary>
    private int Worth(params (int Col, string[] Cards)[] columns) => SpiderRules.Table.FromBoard(Table(0, columns)).Score();

    [Fact]
    public void WithFourSuits_OneLongRunBeatsTwoShortOnes()
    {
        // Four joins in suit either way, but only a run of thirteen leaves the table.
        int oneLong = Worth((0, ["9♥", "8♥", "7♥", "6♥", "5♥"]), (1, ["9♠"]));
        int twoShort = Worth((0, ["9♥", "8♥", "7♥"]), (1, ["9♠", "8♠", "7♠"]));
        Assert.True(oneLong > twoShort, $"{oneLong} against {twoShort}");
    }

    [Fact]
    public void WithFourSuits_TheShorterPileOfHiddenCardsComesFirst()
    {
        // Four hidden cards either way: with one and three left a column is nearly free, with two and two neither is.
        int turnedTheDeepPile = Worth((0, ["~2♥", "~2♠", "9♥"]), (1, ["~3♥", "~3♠", "9♠"]));
        int turnedTheShortPile = Worth((0, ["~2♥", "9♥"]), (1, ["~2♠", "~3♥", "~3♠", "9♠"]));
        Assert.True(turnedTheDeepPile > turnedTheShortPile, $"{turnedTheDeepPile} against {turnedTheShortPile}");
    }

    /// <summary>Four-suit deals the computer cleared nothing on before December 2026. Every move is legal, and the game is won.</summary>
    [Theory, InlineData(610), InlineData(618)]
    public void MediumWinsWithFourSuits(int deal)
    {
        var board = Dealt(deal);
        for (int n = 0; n < 1000 && _rules.CheckResult(board) == GameResult.InProgress; n++)
        {
            int move = _rules.ChooseAiMove(board, Player.X, Difficulty.Medium)!.Value;
            Assert.Contains(move % 10000, _rules.GetValidDestinations(board, move / 10000 - 1, Player.X));
            _rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.X);
        }
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board));
    }

    /// <summary>Boards alike in all that shows, with the hidden cards and the stock in another order, get the same move.</summary>
    [Theory, InlineData(5), InlineData(20), InlineData(40), InlineData(80), InlineData(120)]
    public void WithFourSuits_TheComputerDoesNotPeek(int moves)
    {
        var board = Dealt(17);
        for (int n = 0; n < moves; n++)
        {
            int move = _rules.ChooseAiMove(board, Player.X, Difficulty.Medium)!.Value;
            _rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.X);
        }
        var hidden = Enumerable.Range(0, Size * Size).Where(c => c != StockCell && IsFaceDown(board, c)).ToArray();
        Assert.True(hidden.Select(board.GetCount).Distinct().Count() > 1);
        var other = board.Clone();
        for (int i = 0; i < hidden.Length; i++) other.SetCount(hidden[i], board.GetCount(hidden[^(i + 1)]));
        foreach (var level in new[] { Difficulty.Medium, Difficulty.Hard })
            Assert.Equal(new SpiderRules(new Random(1)).ChooseAiMove(board, Player.X, level), new SpiderRules(new Random(1)).ChooseAiMove(other, Player.X, level));
    }
}
