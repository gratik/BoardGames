using System;
using System.Linq;
using static BoardGames.App.Core.Services.CribbageRules;

namespace BoardGames.Tests.Core;

/// <summary>Cribbage: the show's counting, the play's pegging and goes, the deal and crib, his heels, the end, secrecy and the computer.</summary>
public class CribbageTests
{
    private readonly CribbageRules _rules = new(new Random(1));

    private static Board NewBoard(int variant = 0) => new(new BoardConfiguration(Size, Size) { Variant = variant });

    private static int C(string name)
    {
        string rank = name[..^1], suit = name[^1..];
        int r = rank switch { "A" => 1, "J" => 11, "Q" => 12, "K" => 13, _ => int.Parse(rank) };
        return Card.Of(Array.IndexOf(Card.Suits, suit), r);
    }

    private static int[] Cs(string names) => names.Split(' ').Select(C).ToArray();

    private static int CellOf(Board board, int seat, string card) =>
        Enumerable.Range(0, HandSlots).Select(j => HandCell(seat, j)).First(c => board.GetCount(c) == C(card) + 1);

    [Theory]
    [InlineData("5♣ 5♦ 5♥ J♠", "5♠", false, 29)] // the best hand there is
    [InlineData("4♣ 5♦ 6♥ 6♠", "Q♣", false, 14)] // fifteens 4-5-6 twice and 5-Q (6), runs 4-5-6 twice (6), the pair of 6s (2)
    [InlineData("2♣ 3♦ 4♥ 9♠", "K♣", false, 7)]  // fifteens 2-4-9 and 2-3-K (4), the run 2-3-4 (3)
    [InlineData("A♥ 3♥ 7♥ 9♥", "K♣", false, 4)]  // a four-card flush
    [InlineData("A♥ 3♥ 7♥ 9♥", "K♣", true, 0)]   // but not in the crib
    [InlineData("A♥ 3♥ 7♥ 9♥", "K♥", true, 5)]   // where all five must match
    [InlineData("A♥ 3♥ 7♥ J♣", "K♣", false, 1)]  // only his nobs: the jack of the starter's suit
    public void TheShow_CountsFifteensPairsRunsFlushesAndNobs(string hand, string starter, bool crib, int expected) =>
        Assert.Equal(expected, ShowPoints(Cs(hand), C(starter), crib));

    [Fact]
    public void ThePlay_PegsFifteensPairsAndRuns()
    {
        Assert.Equal(2, PegPoints(Cs("7♣ 8♦")));                // fifteen
        Assert.Equal(2, PegPoints(Cs("10♣ 5♦ 3♥ 3♠")));         // a pair
        Assert.Equal(6, PegPoints(Cs("4♣ 4♦ 4♥")));             // three of a kind
        Assert.Equal(3, PegPoints(Cs("3♥ 5♣ 4♦")));             // a run in any order
        Assert.Equal(5 + 2, PegPoints(Cs("A♣ 3♦ 2♥ 4♠ 5♣")));   // a run of five that makes fifteen
        Assert.Equal(2, PegPoints(Cs("K♣ Q♦ J♥ A♠")));          // thirty-one
    }

    [Fact]
    public void TheDeal_GivesSixEach_AndTheCribTakesTwoFromEach_ThenTheCut()
    {
        var board = NewBoard();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 7, StockCell, Player.X);
        Assert.Equal(6, Hand(board, 0).Count);
        Assert.Equal(6, Hand(board, 1).Count);
        Assert.Equal(Player.O, ToMove(board)); // the non-dealer throws first
        for (int k = 0; k < 2; k++) _rules.ExecuteMove(board, HandCell(1, 0), CribCell, Player.O);
        Assert.Equal(Player.X, ToMove(board));
        Assert.Equal(Stage.Discard, StageOf(board));
        for (int k = 0; k < 2; k++) _rules.ExecuteMove(board, HandCell(0, 0), CribCell, Player.X);
        Assert.Equal(Stage.Play, StageOf(board));
        Assert.True(Starter(board) >= 0);
        Assert.Equal(Player.O, ToMove(board));
        Assert.Equal(4, Hand(board, 0).Count);
        Assert.Equal(4, board.GetCount(CribCell));
    }

    [Fact]
    public void AGo_PegsOne_AndTheCountStartsAgain()
    {
        // O leads the K, X plays the Q (20), O the 10 (30): neither can play under 31 now, so O pegs 1 for the go.
        var board = NewBoard();
        new CribbageRules().InitializeBoard(board);
        Arrange(board, Cs("Q♣ 9♦ 9♥ 8♠"), Cs("K♦ 10♥ 5♠ 6♠"), C("2♣"), Cs("A♣ A♦ A♥ A♠"), dealer: 0, turn: 1);
        _rules.ExecuteMove(board, CellOf(board, 1, "K♦"), PlayCell, Player.O);
        _rules.ExecuteMove(board, CellOf(board, 0, "Q♣"), PlayCell, Player.X); // 20
        _rules.ExecuteMove(board, CellOf(board, 1, "10♥"), PlayCell, Player.O); // 30: X can't go on 9s, O can't on 5 or 6
        Assert.Equal(1, Score(board, 1)); // the go
        Assert.Equal(0, RunningCount(board));
        Assert.Equal(Player.X, ToMove(board)); // the other player leads the new count
    }

    [Fact]
    public void AfterThePlay_TheShowCounts_AndTheDealPasses()
    {
        var board = NewBoard();
        new CribbageRules().InitializeBoard(board);
        Arrange(board, Cs("5♣"), Cs("10♦"), C("K♠"), Cs("2♣ 3♦ 4♥ 9♠"), dealer: 0, turn: 1);
        _rules.ExecuteMove(board, CellOf(board, 1, "10♦"), PlayCell, Player.O);
        _rules.ExecuteMove(board, CellOf(board, 0, "5♣"), PlayCell, Player.X); // fifteen 2, then the last card 1
        Assert.Equal(Stage.Deal, StageOf(board));
        Assert.Equal(Player.O, ToMove(board)); // O deals next
        // Shown: O's hand is just the 10♦ with the K♠ (0), X's the 5♣ with it (fifteen 2), and X's crib 2-3-4-9 with it 7.
        Assert.Equal(2 + 1 + 2 + 7, Score(board, 0));
        Assert.Equal(0, Score(board, 1));
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board));
    }

    [Fact]
    public void AJackCut_PegsTheDealerTwo_ForHisHeels()
    {
        for (int seed = 1; ; seed++)
        {
            var board = NewBoard();
            _rules.InitializeBoard(board);
            _rules.ExecuteMove(board, DealFrom + seed, StockCell, Player.X);
            for (int k = 0; k < 2; k++) _rules.ExecuteMove(board, HandCell(1, 0), CribCell, Player.O);
            for (int k = 0; k < 2; k++) _rules.ExecuteMove(board, HandCell(0, 0), CribCell, Player.X);
            if (Card.Rank(Starter(board)) != 11) { Assert.Equal(0, Score(board, 0)); continue; }
            Assert.Equal(2, Score(board, 0));
            Assert.Equal(0, Score(board, 1));
            return;
        }
    }

    [Fact]
    public void ReachingTheTarget_WinsAtOnce()
    {
        var board = NewBoard(variant: 1); // to 61
        new CribbageRules().InitializeBoard(board);
        Arrange(board, Cs("7♣ 8♦"), Cs("A♠ 2♠"), C("3♣"), [], dealer: 0, turn: 1, scoreX: 60, scoreO: 10);
        _rules.ExecuteMove(board, CellOf(board, 1, "A♠"), PlayCell, Player.O);
        _rules.ExecuteMove(board, CellOf(board, 0, "7♣"), PlayCell, Player.X);
        _rules.ExecuteMove(board, CellOf(board, 1, "2♠"), PlayCell, Player.O); // 10
        _rules.ExecuteMove(board, CellOf(board, 0, "8♦"), PlayCell, Player.X); // 18, last card: X reaches 61
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board));
        Assert.Equal("Xavier pegs out: 61 to 10. A skunk!", _rules.DescribeResult(board, p => p == Player.X ? "Xavier" : "Olive"));
    }

    [Fact]
    public void HandsAndTheCribAreSecret()
    {
        Assert.True(PieceVisibility.HidesInformation(GameType.Cribbage));
        Assert.False(PieceVisibility.IsVisible(GameType.Cribbage, HandCell(1, 0), Player.O, PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X, Player.X));
        Assert.True(PieceVisibility.IsVisible(GameType.Cribbage, PlayedCell(1, 0), Player.O, PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X, Player.X));
        Assert.True(IsSecret(CribStart));
        Assert.True(IsSecret(StockStart));
        var board = NewBoard();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 54321, StockCell, Player.X);
        for (int i = 0; i < Size * Size; i++)
            if (!IsSecret(i)) Assert.NotEqual(54321, board.GetCount(i));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_PlaysAGameToTheEnd(Difficulty level)
    {
        foreach (int seed in new[] { 1, 2, 3 })
        {
            var rules = new CribbageRules(new Random(seed));
            var board = NewBoard();
            rules.InitializeBoard(board);
            for (int moves = 0; rules.CheckResult(board) == GameResult.InProgress; moves++)
            {
                Assert.True(moves < 2000, $"The game should end (seed {seed}).");
                var p = ToMove(board);
                var m = rules.ChooseAiMove(board, p, level);
                Assert.NotNull(m);
                rules.ExecuteMove(board, m.Value / 10000 - 1, m.Value % 10000, p);
            }
        }
    }
}
