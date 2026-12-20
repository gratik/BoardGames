using System;
using System.Linq;
using static BoardGames.App.Core.Services.BalootRules;

namespace BoardGames.Tests.Core;

/// <summary>Baloot: the 32-card deal and buying, following and trumping, card points, projects, the score, secrecy and the computer.</summary>
public class BalootTests
{
    private readonly BalootRules _rules = new(new Random(1));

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

    private void Say(Board board, int seat, int code) => _rules.ExecuteMove(board, BidFrom + code, BidCell(seat), PlayerAt(seat));

    [Fact]
    public void ThePack_IsThirtyTwoCards_SevenToAce()
    {
        Assert.Equal(32, Pack.Length);
        Assert.DoesNotContain(Pack, c => Card.Rank(c) is >= 2 and <= 6);
        Assert.Equal(130, Pack.Sum(c => Points(c, false)) + 10);
        Assert.Equal(162, Pack.Sum(c => Points(c, Card.Suit(c) == 1)) + 10);
    }

    [Fact]
    public void TheDeal_GivesFiveEach_AndTurnsOneUp_ThenTheBuyerGetsTheTurnedCard()
    {
        var board = NewBoard();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 7, DealSpot, Player.X);
        for (int s = 0; s < Seats; s++) Assert.Equal(5, Hand(board, s).Count);
        Assert.Equal(Stage.Bid, StageOf(board));
        Assert.Equal(Player.O, ToMove(board));
        int up = UpCard(board);
        Assert.Equal([Pass, SunBid, HokmBid + Card.Suit(up)], Bids(board));
        Say(board, 1, Pass);
        Say(board, 2, HokmBid + Card.Suit(up));
        Assert.Equal([Pass, SunBid], Bids(board)); // after Hokm, only Sun can take it over
        Say(board, 3, Pass);
        Say(board, 0, Pass);
        Assert.Equal(Stage.Play, StageOf(board));
        Assert.Equal(Contract.Hokm, ContractOf(board));
        Assert.Equal(Card.Suit(up), Trumps(board));
        Assert.Equal(2, Buyer(board));
        Assert.Contains(up, Hand(board, 2));
        for (int s = 0; s < Seats; s++) Assert.Equal(HandSize, Hand(board, s).Count);
        Assert.Equal(32, Enumerable.Range(0, Seats).SelectMany(s => Hand(board, s)).Distinct().Count());
        Assert.Equal(Player.O, ToMove(board)); // the dealer's left leads
    }

    [Fact]
    public void Sun_TakesOverHokm_AndEndsTheBidding()
    {
        var board = NewBoard();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 3, DealSpot, Player.X);
        Say(board, 1, HokmBid + Card.Suit(UpCard(board)));
        Say(board, 2, SunBid);
        Assert.Equal(Stage.Play, StageOf(board));
        Assert.Equal(Contract.Sun, ContractOf(board));
        Assert.Equal(-1, Trumps(board));
        Assert.Equal(2, Buyer(board));
    }

    [Fact]
    public void AllPassingTwice_PassesTheDealOn_AndTheSecondRoundOffersOtherSuits()
    {
        var board = NewBoard();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 5, DealSpot, Player.X);
        int up = Card.Suit(UpCard(board));
        for (int k = 1; k <= 4; k++) Say(board, k % 4, Pass);
        var second = Bids(board);
        Assert.Equal(5, second.Count);
        Assert.DoesNotContain(HokmBid + up, second);
        for (int k = 1; k <= 4; k++) Say(board, k % 4, Pass);
        Assert.Equal(Stage.Deal, StageOf(board));
        Assert.Equal(Player.O, ToMove(board)); // the next dealer
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board));
    }

    [Fact]
    public void InHokm_AVoidPlayerMustTrump_AndOvertrump_UnlessPartnerIsWinning()
    {
        var board = NewBoard();
        // Hearts are trumps.
        Arrange(board, [Cs("A♦ 7♣"), Cs("8♥ 9♣"), Cs("J♥ 7♥ 8♣"), Cs("K♦ Q♣ 7♦")], Contract.Hokm, trumps: 1, buyer: 0, leader: 0);
        Play(board, 0, "A♦");
        Assert.Equal(Cs("8♥"), Legal(board, 1)); // no diamonds: must trump
        Play(board, 1, "8♥");
        Assert.Equal(Cs("J♥"), Legal(board, 2)); // a trump must beat the 8♥ if it can
        var b2 = NewBoard();
        Arrange(b2, [Cs("A♦ 7♣"), Cs("10♦ 9♣"), Cs("8♣ 7♥"), Cs("J♥ 8♦")], Contract.Hokm, trumps: 1, buyer: 0, leader: 0);
        Play(b2, 0, "A♦");
        Play(b2, 1, "10♦");
        Assert.Equal(2, Legal(b2, 2).Count); // partner X is winning: any card
    }

    [Fact]
    public void Trumps_RankJackNineAce_AndTheLastTrickIsWorthTen()
    {
        var board = NewBoard();
        Arrange(board, [Cs("A♥"), Cs("9♥"), Cs("J♥"), Cs("10♥")], Contract.Hokm, trumps: 1, buyer: 0, leader: 0, tricksPlayed: 7);
        Play(board, 0, "A♥");
        Play(board, 1, "9♥");
        Play(board, 2, "J♥");
        Play(board, 3, "10♥");
        Assert.Equal(1, TricksOf(board, 2));
        Assert.Equal(Stage.Deal, StageOf(board));
        // X's side took 11 + 14 + 20 + 10 + 10 = 65, all of it: a kaboot, 25 in Hokm.
        Assert.Equal(25, Score(board, 0));
        Assert.Equal(0, Score(board, 1));
    }

    [Fact]
    public void Projects_RunsAndFours_AndOnlyTheBestSideScores()
    {
        var p = Projects(Cs("A♥ K♥ Q♥ J♥ 7♠ 8♠ 9♠ 10♦"), Contract.Hokm);
        Assert.Contains(p, x => x.Points == 50);
        Assert.Contains(p, x => x.Points == 20);
        Assert.Equal(200, Projects(Cs("A♥ A♠ A♦ A♣ 7♠ 8♥ 9♣ 10♦"), Contract.Sun).Single().Points);
        Assert.Equal(100, Projects(Cs("A♥ A♠ A♦ A♣ 7♠ 8♥ 9♣ 10♦"), Contract.Hokm).Single().Points);
        Assert.Equal(100, Projects(Cs("10♥ 9♥ 8♥ 7♥ J♥ A♠ 9♣ 10♦"), Contract.Sun).Single().Points);
        Assert.Empty(Projects(Cs("A♥ 10♥ Q♥ 8♥ 7♠ 8♣ 9♠ 10♦"), Contract.Sun));

        var board = NewBoard();
        Arrange(board, [Cs("A♥ K♥ Q♥ 7♦"), Cs("10♠ 9♠ 8♠ 7♠"), Cs("7♣ 9♦"), Cs("8♣ 10♣")], Contract.Sun, trumps: 0, buyer: 0, leader: 0);
        Assert.Equal(0, board.GetCount(ProjectStart));
        Assert.Equal(50, board.GetCount(ProjectStart + 1));
    }

    [Theory]
    // Hokm made: 100 to 62 card points → 10 and 6.
    [InlineData(Contract.Hokm, 0, 100, 62, 0, 0, 0, 0, 10, 6)]
    // Hokm failed: the defenders take all 16 and both projects.
    [InlineData(Contract.Hokm, 0, 70, 92, 20, 0, 0, 0, 0, 18)]
    // Sun: points are worth a fifth: 80 to 50 → 16 and 10.
    [InlineData(Contract.Sun, 1, 50, 80, 0, 0, 0, 0, 10, 16)]
    // Baloot stays with its holders even when they fail.
    [InlineData(Contract.Hokm, 1, 100, 62, 0, 0, 0, 20, 16, 2)]
    public void HandScore_ConvertsPointsToGamePoints(Contract contract, int buyerSide, int a, int b, int projA, int projB, int balA, int balB, int scoreA, int scoreB)
    {
        var score = HandScore(contract, buyerSide, [a, b], [4, 4], [projA, projB], [balA, balB]);
        Assert.Equal([scoreA, scoreB], score);
    }

    [Fact]
    public void Hands_AreHidden_EvenFromYourPartner()
    {
        Assert.True(PieceVisibility.IsVisible(GameType.Baloot, HandCell(0, 0), Player.X, PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X, Player.X));
        Assert.False(PieceVisibility.IsVisible(GameType.Baloot, HandCell(2, 0), Player.P3, PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X, Player.X));
    }

    [Fact]
    public void Bidding_BuysHokmWithTheJackAndNine_AndSunWithAces()
    {
        Assert.True(HokmValue(Cs("J♥ 9♥ A♥ 8♥ A♠ 7♣"), 1) >= 6.0);
        Assert.True(HokmValue(Cs("7♥ 8♠ 9♣ Q♦ K♠ 7♣"), 1) < 6.0);
        Assert.True(SunValue(Cs("A♥ 10♥ A♠ A♣ 10♣ K♦")) >= 5.6);
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_PlaysAGameToTheEnd(Difficulty level)
    {
        var rules = new BalootRules(new Random(2));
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
