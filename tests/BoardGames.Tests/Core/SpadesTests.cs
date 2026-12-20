using System;
using System.Linq;
using static BoardGames.App.Core.Services.SpadesRules;

namespace BoardGames.Tests.Core;

/// <summary>Spades: the deal and bidding, spades always trump, breaking spades, the score with bags and nil, the end, secrecy and the computer.</summary>
public class SpadesTests
{
    private readonly SpadesRules _rules = new(new Random(1));

    private static Board NewBoard(int variant = 0) => new(new BoardConfiguration(Size, Size) { Players = 4, Variant = variant });

    private static int C(string name)
    {
        string rank = name[..^1], suit = name[^1..];
        int r = rank switch { "A" => 1, "J" => 11, "Q" => 12, "K" => 13, _ => int.Parse(rank) };
        return Card.Of(Array.IndexOf(Card.Suits, suit), r);
    }

    private static int[] Cs(string names) => names.Split(' ').Select(C).ToArray();

    private static int CellOf(Board board, int seat, string card) =>
        Enumerable.Range(0, HandSlots).Select(j => HandCell(seat, j)).First(c => board.GetCount(c) == C(card) + 1);

    private void Play(Board board, int seat, string card) => _rules.ExecuteMove(board, CellOf(board, seat, card), TrickCell(seat), PlayerAt(seat));

    [Fact]
    public void TheDeal_GivesThirteenEach_ThenEveryoneBids_FromTheDealersLeft()
    {
        var board = NewBoard();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 7, DealSpot, Player.X);
        for (int s = 0; s < Seats; s++) Assert.Equal(13, Hand(board, s).Count);
        Assert.Equal(Stage.Bid, StageOf(board));
        Assert.Equal(Player.O, ToMove(board));
        Assert.Equal(14, _rules.GetActions(board, Player.O).Count);
        Assert.Single(_rules.GetActions(board, Player.O), a => a.Primary);
        foreach (var (seat, bid) in new[] { (1, 3), (2, 0), (3, 4), (0, 5) })
            _rules.ExecuteMove(board, BidFrom + bid, BidCell(seat), PlayerAt(seat));
        Assert.Equal(Stage.Play, StageOf(board));
        Assert.Equal(Player.O, ToMove(board)); // the dealer's left leads
        Assert.Equal(0, Bid(board, 2));
        Assert.Equal(5, Bid(board, 0));
    }

    [Fact]
    public void SpadesCantBeLed_UntilBroken_AndAlwaysTrump()
    {
        var board = NewBoard();
        Arrange(board, [Cs("A♦ 2♠"), Cs("5♠ 9♣"), Cs("K♦ 3♣"), Cs("4♦ 5♣")], [1, 1, 1, 1], leader: 0);
        Assert.Equal([C("A♦")], Legal(board, 0));
        Play(board, 0, "A♦");
        Play(board, 1, "5♠"); // no diamonds: trump
        Play(board, 2, "K♦");
        Play(board, 3, "4♦");
        Assert.Equal(Player.O, ToMove(board));
        Assert.Equal(1, TricksOf(board, 1));
        Assert.True(Broken(board));
        Assert.Equal(Cs("9♣"), Legal(board, 1));
    }

    [Fact]
    public void OnlySpadesInHand_MayLeadThem()
    {
        var board = NewBoard();
        Arrange(board, [Cs("A♠ 2♠"), Cs("5♦ 9♣"), Cs("K♦ 3♣"), Cs("4♦ 5♣")], [1, 1, 1, 1], leader: 0);
        Assert.Equal(2, Legal(board, 0).Count);
    }

    [Theory]
    [InlineData(4, 3, 5, 3, 71, 1)]   // bid 7, took 8: 70 and a bag
    [InlineData(4, 3, 2, 1, -70, 0)]  // bid 7, took 3: set
    [InlineData(0, 4, 0, 5, 141, 1)]  // nil made, partner 4 bid took 5
    [InlineData(0, 4, 2, 4, -60, 2)]  // nil failed (2 bags), partner made 4 exactly
    [InlineData(0, 0, 0, 1, 0, 1)]    // both nil: one made, one failed
    public void HandScore_CountsBids_Bags_AndNil(int bidA, int bidB, int tricksA, int tricksB, int points, int bags)
    {
        Assert.Equal((points, bags), HandScore(bidA, bidB, tricksA, tricksB));
    }

    [Fact]
    public void TenBags_CostAHundred()
    {
        var board = NewBoard();
        _rules.InitializeBoard(board);
        board.SetCount(BagsStart, 9);
        // Every trick to X's side: bids 1 + 1, they take 13 → 11 bags; 9 + 11 = 20 bags → −200.
        var hands = new[] { Cs("A♠"), Cs("2♣"), Cs("3♣"), Cs("4♣") };
        Arrange(board, hands, [1, 1, 1, 1], leader: 0, broken: true, tricksPlayed: 12);
        board.SetCount(WonStart, 12);
        Play(board, 0, "A♠"); Play(board, 1, "2♣"); Play(board, 2, "3♣"); Play(board, 3, "4♣");
        Assert.Equal(Stage.Deal, StageOf(board));
        Assert.Equal(20 + 11 - 200, Score(board, 0));
        Assert.Equal(0, Bags(board, 0));
        Assert.Equal(-20, Score(board, 1)); // bid 2, took none
        Assert.Equal(-169, Last(board, 0));
    }

    [Fact]
    public void ReachingTheTarget_WinsTheGame()
    {
        var board = NewBoard(variant: 1);
        _rules.InitializeBoard(board);
        board.SetCount(ScoreStart, Offset + 290);
        Arrange(board, [Cs("A♠"), Cs("2♣"), Cs("3♣"), Cs("4♣")], [1, 1, 1, 1], leader: 0, broken: true, tricksPlayed: 12);
        board.SetCount(WonStart + 2, 1);
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board));
        Play(board, 0, "A♠"); Play(board, 1, "2♣"); Play(board, 2, "3♣"); Play(board, 3, "4♣");
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board));
    }

    [Fact]
    public void Hands_AreHidden_EvenFromYourPartner()
    {
        Assert.True(PieceVisibility.IsVisible(GameType.Spades, HandCell(0, 0), Player.X, PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X, Player.X));
        Assert.False(PieceVisibility.IsVisible(GameType.Spades, HandCell(2, 0), Player.P3, PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X, Player.X));
    }

    [Fact]
    public void Bidding_CountsWinners_AndNilNeedsAPoorHand()
    {
        Assert.Equal(0, SuggestBid(Cs("2♥ 3♥ 4♥ 5♦ 6♦ 7♦ 2♣ 3♣ 4♣ 5♣ 2♠ 3♠ 4♠"), partnerBid: -1, allowNil: true));
        Assert.True(SuggestBid(Cs("A♠ K♠ Q♠ J♠ 10♠ A♥ K♥ A♦ K♦ A♣ 2♣ 3♣ 4♣"), -1, true) >= 9);
        Assert.Equal(1, SuggestBid(Cs("2♥ 3♥ 4♥ 5♦ 6♦ 7♦ 2♣ 3♣ 4♣ 5♣ 2♠ 3♠ 4♠"), partnerBid: 0, allowNil: true)); // not both nil
    }

    [Fact]
    public void ANilBidder_DucksWhenItCan()
    {
        var board = NewBoard();
        Arrange(board, [Cs("10♦ 2♣"), Cs("K♦ 9♦ 2♥"), Cs("8♦ 3♣"), Cs("4♦ 5♣")], [3, 0, 3, 3], leader: 0);
        Play(board, 0, "10♦");
        var rules = new SpadesRules(new Random(3));
        int move = rules.ChooseAiMove(board, Player.O, Difficulty.Medium)!.Value;
        Assert.Equal(C("9♦") + 1, board.GetCount(move / 10000 - 1));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_PlaysAGameToTheEnd(Difficulty level)
    {
        var rules = new SpadesRules(new Random(2));
        var board = NewBoard(variant: 1);
        rules.InitializeBoard(board);
        for (int moves = 0; rules.CheckResult(board) == GameResult.InProgress; moves++)
        {
            Assert.True(moves < 8000, "The game should end.");
            var p = ToMove(board);
            var m = rules.ChooseAiMove(board, p, level);
            Assert.NotNull(m);
            rules.ExecuteMove(board, m.Value / 10000 - 1, m.Value % 10000, p);
        }
    }
}
