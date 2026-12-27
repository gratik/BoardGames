using System;
using System.Linq;
using static BoardGames.App.Core.Services.CrazyEightsRules;

namespace BoardGames.Tests.Core;

/// <summary>Crazy Eights: the deal, following suit or rank, eights and calling, drawing, reshuffling, blocks, secrecy and the computer.</summary>
public class CrazyEightsTests
{
    private readonly CrazyEightsRules _rules = new(new Random(1));

    private static Board NewBoard(int players = 2) => new(new BoardConfiguration(Size, Size) { Players = players });

    private Board Dealt(int players = 2, int seed = 1234)
    {
        var board = NewBoard(players);
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + seed, StockCell, Player.X);
        return board;
    }

    private static int C(string name)
    {
        string rank = name[..^1], suit = name[^1..];
        int r = rank switch { "A" => 1, "J" => 11, "Q" => 12, "K" => 13, _ => int.Parse(rank) };
        return Card.Of(Array.IndexOf(Card.Suits, suit), r);
    }

    private static int[] Cs(params string[] names) => names.Select(C).ToArray();

    private static Board Arranged(string[][] hands, string top, string[] stock, string[]? below = null, int turn = 0)
    {
        var board = NewBoard(hands.Length);
        new CrazyEightsRules().InitializeBoard(board);
        Arrange(board, hands.Select(h => (IReadOnlyList<int>)Cs(h)).ToList(), C(top), Cs(stock), below is null ? null : Cs(below), turn);
        return board;
    }

    private static int CellOf(Board board, int seat, string card) =>
        Enumerable.Range(0, HandSlots).Select(j => HandCell(seat, j)).First(c => board.GetCount(c) == C(card) + 1);

    [Theory]
    [InlineData(2, 7)]
    [InlineData(3, 5)]
    [InlineData(4, 5)]
    public void TheDeal_GivesEachSeatItsCards_AndTurnsUpANonEight(int players, int each)
    {
        var board = Dealt(players);
        for (int seat = 0; seat < players; seat++) Assert.Equal(each, HandCount(board, seat));
        Assert.NotEqual(8, Card.Rank(TopCard(board)));
        Assert.Equal(52 - players * each - 1, StockLeft(board));
        var all = Enumerable.Range(0, players).SelectMany(s => Hand(board, s)).Append(TopCard(board))
            .Concat(Enumerable.Range(0, StockLeft(board)).Select(i => board.GetCount(StockStart + i) - 1));
        Assert.Equal(52, all.Distinct().Count());
        Assert.Equal(Player.X, ToMove(board));
    }

    [Fact]
    public void ACard_FollowsSuitOrRank_AndAnEightGoesOnAnything()
    {
        var board = Arranged([["7♥", "3♣", "9♠", "8♦"], ["2♠", "4♠"]], "9♥", ["K♣"]);
        Assert.Equal([DiscardCell], _rules.GetValidDestinations(board, CellOf(board, 0, "7♥"), Player.X)); // same suit
        Assert.Equal([DiscardCell], _rules.GetValidDestinations(board, CellOf(board, 0, "9♠"), Player.X)); // same rank
        Assert.Empty(_rules.GetValidDestinations(board, CellOf(board, 0, "3♣"), Player.X));
        Assert.Equal(Enumerable.Range(0, 4).Select(SuitCell), _rules.GetValidDestinations(board, CellOf(board, 0, "8♦"), Player.X));
        Assert.Empty(_rules.GetValidDestinations(board, StockCell, Player.X)); // can play, so may not draw
    }

    [Fact]
    public void AnEight_CallsTheSuitToFollow()
    {
        var board = Arranged([["8♦", "3♣"], ["2♠", "4♣", "4♥"]], "9♥", ["K♣"]);
        var before = board.Clone();
        _rules.ExecuteMove(board, CellOf(board, 0, "8♦"), SuitCell(3), Player.X);
        Assert.Equal("8♦, calls clubs", _rules.Describe(before, board, CellOf(before, 0, "8♦"), SuitCell(3), Player.X));
        Assert.Equal(3, SuitToFollow(board));
        Assert.Equal(Player.O, ToMove(board));
        Assert.Equal([DiscardCell], _rules.GetValidDestinations(board, CellOf(board, 1, "4♣"), Player.O));
        Assert.Empty(_rules.GetValidDestinations(board, CellOf(board, 1, "4♥"), Player.O)); // hearts no longer
        _rules.ExecuteMove(board, CellOf(board, 1, "4♣"), DiscardCell, Player.O);
        Assert.Equal(3, SuitToFollow(board)); // the call is over: the 4♣ sets the suit itself
        Assert.Equal(0, board.GetCount(CalledCell));
    }

    [Fact]
    public void APlayerWhoCantPlay_DrawsUntilTheyCan()
    {
        var board = Arranged([["3♣"], ["2♠"]], "9♥", ["K♣", "5♥"]);
        Assert.Contains(StockCell, _rules.GetAvailableMoves(board, Player.X));
        int slot = _rules.GetValidDestinations(board, StockCell, Player.X).Single();
        _rules.ExecuteMove(board, StockCell, slot, Player.X);
        Assert.Equal(Player.X, ToMove(board)); // still X's turn
        Assert.Contains(C("5♥"), Hand(board, 0));
        Assert.Equal([DiscardCell], _rules.GetValidDestinations(board, CellOf(board, 0, "5♥"), Player.X));
    }

    [Fact]
    public void WithTheStockEmpty_APlayerWhoCantPlay_Passes()
    {
        var board = Arranged([["3♣"], ["2♠"]], "9♥", [], below: ["4♦", "6♦"]);
        Assert.Equal([PassFrom], _rules.GetAvailableMoves(board, Player.X));
        Assert.Empty(_rules.GetValidDestinations(board, StockCell, Player.X));
        _rules.ExecuteMove(board, PassFrom, PassCell, Player.X);
        Assert.Equal(Player.O, ToMove(board));
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board));
    }

    [Fact]
    public void EmptyingYourHand_Wins_AndABlockGoesToTheLowestHand()
    {
        var board = Arranged([["7♥"], ["2♠", "4♠"]], "9♥", ["K♣"]);
        _rules.ExecuteMove(board, CellOf(board, 0, "7♥"), DiscardCell, Player.X);
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board));

        var blocked = Arranged([["3♣", "K♣"], ["2♠"]], "9♥", []);
        _rules.ExecuteMove(blocked, PassFrom, PassCell, Player.X);
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(blocked));
        _rules.ExecuteMove(blocked, PassFrom, PassCell, Player.O);
        Assert.Equal(GameResult.OWins, _rules.CheckResult(blocked)); // 2 against 13
        Assert.Equal(50, Penalty(C("8♠")));
    }

    [Fact]
    public void HandsAreSecret_AndTheStockNeverShows()
    {
        var board = Dealt();
        int mine = HandCell(0, 0), theirs = HandCell(1, 0);
        Assert.True(PieceVisibility.IsVisible(GameType.CrazyEights, mine, Player.X, PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X, Player.X));
        Assert.False(PieceVisibility.IsVisible(GameType.CrazyEights, theirs, Player.O, PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X, Player.X));
        Assert.False(PieceVisibility.IsVisible(GameType.CrazyEights, theirs, Player.O, PieceType.Pawn, GameResult.InProgress, GameMode.Online, Player.O, Player.None));
        Assert.True(IsSecret(StockStart));
        Assert.True(PieceVisibility.HidesInformation(GameType.CrazyEights));
    }

    [Theory]
    [InlineData(Difficulty.Easy, 2)]
    [InlineData(Difficulty.Medium, 3)]
    [InlineData(Difficulty.Hard, 4)]
    public void TheComputer_PlaysEachGameToItsEnd(Difficulty level, int players)
    {
        foreach (int seed in new[] { 1, 2, 3, 4, 5 })
        {
            var rules = new CrazyEightsRules(new Random(seed));
            var board = NewBoard(players);
            rules.InitializeBoard(board);
            rules.ExecuteMove(board, DealFrom + seed, StockCell, Player.X);
            for (int moves = 0; rules.CheckResult(board) == GameResult.InProgress; moves++)
            {
                Assert.True(moves < 3000, $"The game should end (seed {seed}): hands {string.Join(",", Enumerable.Range(0, players).Select(x => HandCount(board, x)))}, stock {StockLeft(board)}, top {Card.Name(TopCard(board))}, pass {board.GetCount(PassCell)}, hand0 {string.Join(" ", Hand(board, 0).Select(Card.Name))}");
                var p = ToMove(board);
                var m = rules.ChooseAiMove(board, p, level);
                Assert.NotNull(m);
                rules.ExecuteMove(board, m.Value / 10000 - 1, m.Value % 10000, p);
            }
        }
    }

    [Fact]
    public void TheShuffle_LeavesNoTraceTheBrowserCouldRead()
    {
        // The seed would give every hidden card away: no cell the browser is sent may hold it.
        var board = NewBoard();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 54321, StockCell, Player.X);
        for (int i = 0; i < Size * Size; i++)
            if (!IsSecret(i)) Assert.NotEqual(54321, board.GetCount(i));
    }

    // ── Action cards ────────────────────────────────────────────────

    private static Board WithActions(string[][] hands, string top, params string[] stock)
    {
        var board = new Board(new BoardConfiguration(Size, Size) { Players = hands.Length, Variant = 1 });
        new CrazyEightsRules().InitializeBoard(board);
        Arrange(board, hands.Select(h => (IReadOnlyList<int>)Cs(h)).ToList(), C(top), Cs(stock));
        return board;
    }

    [Theory]
    [InlineData("2♥", 2, 3)]   // the next draws two and misses a turn
    [InlineData("Q♥", 0, 3)]   // the next misses a turn
    [InlineData("A♥", 0, 3)]   // the other way round: seat 3 of 3
    [InlineData("9♥", 0, 2)]
    public void ActionCards_DoSomethingToTheNextPlayer(string card, int draws, int then)
    {
        var board = WithActions([[card, "3♣"], ["4♣", "5♣"], ["6♣", "7♣"]], "K♥", "9♦", "10♦", "J♦");
        _rules.ExecuteMove(board, CellOf(board, 0, card), DiscardCell, Player.X);
        Assert.Equal(2 + draws, HandCount(board, 1));
        Assert.Equal((Player)then, ToMove(board));
        Assert.Equal(3 - draws, StockLeft(board));
    }

    [Fact]
    public void TheEightOfSpades_CallsASuitAndDrawsFour_OtherEightsDont()
    {
        var board = WithActions([["8♠", "8♦", "3♣"], ["4♣", "5♣"]], "K♥", "9♦", "10♦", "J♦", "K♦", "7♦");
        _rules.ExecuteMove(board, CellOf(board, 0, "8♠"), SuitCell(Array.IndexOf(Card.Suits, "♣")), Player.X);
        Assert.Equal(6, HandCount(board, 1));
        Assert.Equal(Player.X, ToMove(board)); // with two players, missing a turn means playing again
        _rules.ExecuteMove(board, CellOf(board, 0, "8♦"), SuitCell(Array.IndexOf(Card.Suits, "♣")), Player.X);
        Assert.Equal((6, Player.O), (HandCount(board, 1), ToMove(board)));
    }

    [Fact]
    public void WithActionCards_OnlyOneCardIsDrawn()
    {
        var board = WithActions([["3♣", "4♣"], ["5♣", "6♣"]], "K♥", "7♥", "9♦");
        _rules.ExecuteMove(board, StockCell, _rules.GetValidDestinations(board, StockCell, Player.X)[0], Player.X);
        Assert.Equal((3, Player.O), (HandCount(board, 0), ToMove(board)));
        _rules.ExecuteMove(board, StockCell, _rules.GetValidDestinations(board, StockCell, Player.O)[0], Player.O);
        Assert.Equal(Player.O, ToMove(board)); // the 7♥ fits, so O may play it
    }

    [Fact]
    public void ActionCards_DoNothingInThePlainGame()
    {
        var board = Arranged([["2♥", "3♣"], ["4♣", "5♣"]], "K♥", ["9♦", "10♦"]);
        _rules.ExecuteMove(board, CellOf(board, 0, "2♥"), DiscardCell, Player.X);
        Assert.Equal((2, Player.O), (HandCount(board, 1), ToMove(board)));
    }

    [Theory, InlineData(2), InlineData(3), InlineData(4)]
    public void ActionCards_EveryGameEnds(int players)
    {
        for (int seed = 0; seed < 5; seed++)
        {
            var board = new Board(new BoardConfiguration(Size, Size) { Players = players, Variant = 1 });
            _rules.InitializeBoard(board);
            for (int k = 0; k < 600 && _rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                var p = ToMove(board);
                int move = _rules.ChooseAiMove(board, p, Difficulty.Medium)!.Value;
                _rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
                int cards = Enumerable.Range(0, players).Sum(s => HandCount(board, s)) + StockLeft(board);
                Assert.InRange(cards, 0, 52);
            }
            Assert.NotEqual(GameResult.InProgress, _rules.CheckResult(board));
        }
    }

    // ── Answering twos, "last card" and a new stock ─────────────────

    private static Board WithMore(string[][] hands, string top, string[] stock, string[]? below = null)
    {
        var board = new Board(new BoardConfiguration(Size, Size) { Players = hands.Length, Variant = 2 });
        new CrazyEightsRules().InitializeBoard(board);
        Arrange(board, hands.Select(h => (IReadOnlyList<int>)Cs(h)).ToList(), C(top), Cs(stock), below is null ? null : Cs(below));
        return board;
    }

    [Fact]
    public void ATwo_CanBeAnsweredWithATwo_AndTheDrawGrows()
    {
        var board = WithMore([["2♥", "3♣", "4♣"], ["2♠", "K♥", "5♣"], ["6♣", "7♥", "9♥"]], "Q♥", ["9♦", "10♦", "J♦", "K♦", "7♦"]);
        _rules.ExecuteMove(board, CellOf(board, 0, "2♥"), DiscardCell, Player.X);
        Assert.Equal((3, 2, Player.O), (HandCount(board, 1), Owed(board), ToMove(board)));
        Assert.Empty(_rules.GetValidDestinations(board, CellOf(board, 1, "K♥"), Player.O)); // a heart isn't an answer
        Assert.NotEmpty(_rules.GetValidDestinations(board, StockCell, Player.O));           // but drawing is allowed
        _rules.ExecuteMove(board, CellOf(board, 1, "2♠"), DiscardCell, Player.O);
        Assert.Equal(4, Owed(board));
        var draw = Assert.Single(_rules.GetActions(board, (Player)3));
        Assert.Equal("Draw 4 cards", draw.Label);
        _rules.ExecuteMove(board, draw.From, draw.To, (Player)3);
        Assert.Equal((7, 0, Player.X), (HandCount(board, 2), Owed(board), ToMove(board)));
    }

    [Theory, InlineData(true, 1), InlineData(false, 3)]
    public void LastCard_IsSaid_OrCostsTwoCards(bool says, int left)
    {
        var board = WithMore([["4♥", "3♣"], ["4♣", "5♣"]], "Q♥", ["9♦", "10♦", "J♦"]);
        if (says) _rules.ExecuteMove(board, SayFrom, SaidCell, Player.X);
        Assert.Equal(says, _rules.GetActions(board, Player.X).Count == 0);
        _rules.ExecuteMove(board, CellOf(board, 0, "4♥"), DiscardCell, Player.X);
        Assert.Equal((left, Player.O), (HandCount(board, 0), ToMove(board)));
    }

    [Fact]
    public void TheDiscards_BecomeANewStock_WithTheTopCardLeftLying()
    {
        var board = WithMore([["4♣", "3♣", "5♣"], ["4♠", "5♠"]], "Q♥", ["9♦"], ["K♥", "J♥", "10♥"]);
        _rules.ExecuteMove(board, StockCell, HandCell(0, 3), Player.X);
        Assert.Equal((C("Q♥"), 3, Player.O), (TopCard(board), StockLeft(board), ToMove(board)));
        Assert.Equal(Cs("K♥", "J♥", "10♥").Order(), Enumerable.Range(0, 3).Select(i => board.GetCount(StockStart + i) - 1).Order());
    }

    [Theory, InlineData(Difficulty.Easy, 2), InlineData(Difficulty.Medium, 4), InlineData(Difficulty.Hard, 3)]
    public void WithTheExtraRules_NoCardIsLost_AndEveryGameEnds(Difficulty level, int players)
    {
        for (int seed = 1; seed <= (level == Difficulty.Hard ? 2 : 12); seed++)
        {
            var rules = new CrazyEightsRules(new Random(seed));
            var board = new Board(new BoardConfiguration(Size, Size) { Players = players, Variant = 2 });
            rules.InitializeBoard(board);
            rules.ExecuteMove(board, DealFrom + seed, StockCell, Player.X);
            for (int moves = 0; rules.CheckResult(board) == GameResult.InProgress; moves++)
            {
                Assert.True(moves < 3000);
                var p = ToMove(board);
                int m = rules.ChooseAiMove(board, p, level)!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
                var all = Enumerable.Range(0, players).SelectMany(s => Hand(board, s)).Append(TopCard(board))
                    .Concat(Enumerable.Range(0, StockLeft(board)).Select(i => board.GetCount(StockStart + i) - 1))
                    .Concat(Enumerable.Range(0, board.GetCount(DiscardCountCell)).Select(i => board.GetCount(DiscardStart + i) - 1));
                Assert.Equal(52, all.Distinct().Count());
            }
        }
    }
}
