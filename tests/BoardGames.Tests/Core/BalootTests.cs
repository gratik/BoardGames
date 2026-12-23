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

    // ── The full rules ──────────────────────────────────────────────

    private Board Sold(int variant = 2)
    {
        var board = NewBoard(variant);
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 7, DealSpot, Player.X);
        return board;
    }

    [Fact]
    public void Full_PlayGoesTheOtherWay_AndTheStakesClimbToGahwa()
    {
        var board = Sold();
        Assert.Equal(Player.P4, ToMove(board));
        Say(board, 3, HokmBid + Card.Suit(UpCard(board)));
        foreach (int s in new[] { 2, 1, 0 }) Say(board, s, Pass);
        Assert.Equal(Stage.Raise, StageOf(board));
        Assert.Equal(Player.P3, ToMove(board)); // the first opponent of the buyer
        Say(board, 2, NoRaise);
        Assert.Equal(Player.X, ToMove(board));
        Say(board, 0, DoubleLocked);
        Assert.True(Locked(board));
        Say(board, 3, Triple);
        Assert.False(Locked(board));
        Assert.Equal(Player.X, ToMove(board));
        Say(board, 0, Four);
        Say(board, 3, Gahwa);
        Assert.Equal(Stage.Play, StageOf(board));
        Assert.Equal(Player.P4, ToMove(board));
        Assert.Equal(5, Level(board));
        Assert.Equal(32, Enumerable.Range(0, Seats).SelectMany(s => Hand(board, s)).Distinct().Count());
    }

    [Fact]
    public void Full_BothOpponentsMayLeaveIt()
    {
        var board = Sold();
        Say(board, 3, HokmBid + Card.Suit(UpCard(board)));
        foreach (int s in new[] { 2, 1, 0 }) Say(board, s, Pass);
        Say(board, 2, NoRaise);
        Say(board, 0, NoRaise);
        Assert.Equal(Stage.Play, StageOf(board));
        Assert.Equal(1, Level(board));
    }

    [Fact]
    public void Full_AshkalIsForTheLastTwo_AndTheirPartnerBuysSun()
    {
        var board = Sold();
        int up = UpCard(board);
        Assert.DoesNotContain(Ashkal, Bids(board));
        Say(board, 3, Pass);
        Assert.DoesNotContain(Ashkal, Bids(board));
        Say(board, 2, Pass);
        Assert.Contains(Ashkal, Bids(board));
        Say(board, 1, Ashkal);
        Assert.Equal(Contract.Sun, ContractOf(board));
        Assert.Equal(3, Buyer(board));
        Assert.Contains(up, Hand(board, 3));
        Assert.Equal(Stage.Play, StageOf(board)); // Sun is doubled only when one side is past 100
    }

    [Fact]
    public void Full_SunIsDoubledOnlyWhenOneSideIsPastAHundred()
    {
        var board = Sold();
        board.SetCount(ScoreStart, 110);
        Say(board, 3, SunBid);
        Assert.Equal(Stage.Raise, StageOf(board));
        Assert.Equal([NoRaise, BalootRules.Double], Raises(board));
        Say(board, 2, BalootRules.Double);
        Assert.Equal(Stage.Play, StageOf(board));
    }

    [Fact]
    public void Full_LockedTrumpsMayNotBeLed_UnlessYouHoldNothingElse()
    {
        Assert.Equal(Cs("7♣"), Legal(Cs("J♥ 9♥ 7♣").ToList(), [], 1, locked: true));
        Assert.Equal(2, Legal(Cs("J♥ 9♥").ToList(), [], 1, locked: true).Count);
    }

    [Fact]
    public void Full_AProjectCountsOnlyIfItsSideDeclaredTheBest_AndThePartnerThenShowsTheirs()
    {
        var board = NewBoard(2);
        Arrange(board, [Cs("K♠ Q♠ J♠ 7♥ 8♥ 7♦ 8♦ 7♣"), Cs("A♦ K♦ Q♦ J♦ 8♣ 9♣ 9♥ 7♠"), Cs("A♥ K♥ Q♥ 9♦ 10♦ J♣ 8♠ 9♠"), Cs("A♠ 10♠ 10♥ J♥ 10♣ Q♣ K♣ A♣")], Contract.Sun, trumps: 0, buyer: 0, leader: 0);
        _rules.ExecuteMove(board, DeclareFrom, DealSpot, Player.X);
        Assert.Empty(Declarable(board, 0));
        Play(board, 0, "7♥");
        Play(board, 3, "10♥"); // says nothing
        Play(board, 2, "A♥");  // says nothing either, but their partner has declared
        Play(board, 1, "9♥");  // holds a fifty, and forgets it
        Assert.Equal(40, board.GetCount(ProjectStart));
        Assert.Equal(0, board.GetCount(ProjectStart + 1));
    }

    [Theory]
    [InlineData(Contract.Hokm, 0, 95, 67, 0, 0, 1, 9, 7)]
    [InlineData(Contract.Hokm, 0, 97, 65, 0, 0, 1, 10, 6)]
    [InlineData(Contract.Hokm, 0, 81, 81, 0, 0, 1, 8, 8)]    // an equal split is made
    [InlineData(Contract.Sun, 0, 75, 55, 0, 0, 1, 15, 11)]
    [InlineData(Contract.Hokm, 0, 100, 62, 0, 20, 2, 36, 0)] // projects count twice, never more
    [InlineData(Contract.Hokm, 0, 60, 102, 0, 20, 4, 0, 68)]
    public void Full_Scoring(Contract contract, int buyer, int a, int b, int projA, int projB, int level, int scoreA, int scoreB) =>
        Assert.Equal([scoreA, scoreB], FullScore(contract, buyer, [a, b], [4, 4], [projA, projB], [0, 0], level));

    [Fact]
    public void Full_GahwaWinsTheGame()
    {
        var board = NewBoard(2);
        Arrange(board, [Cs("7♥"), Cs("8♣"), Cs("9♣"), Cs("J♥")], Contract.Hokm, trumps: 1, buyer: 3, leader: 0, tricksPlayed: 7);
        board.SetCount(DoubleCell, 5);
        board.SetCount(ScoreStart, 140);
        board.SetCount(PointsStart + 1, 100);
        board.SetCount(WonStart + 1, 4);
        board.SetCount(WonStart, 3);
        Play(board, 0, "7♥");
        Play(board, 3, "J♥");
        Play(board, 2, "9♣");
        Play(board, 1, "8♣");
        Assert.Equal(GameResult.OWins, _rules.CheckResult(board));
        Assert.Contains("Gahwa", HandText(board));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheFullGame_PlaysToTheEnd(Difficulty level)
    {
        var rules = new BalootRules(new Random(4));
        var board = NewBoard(3);
        rules.InitializeBoard(board);
        for (int moves = 0; rules.CheckResult(board) == GameResult.InProgress; moves++)
        {
            Assert.True(moves < 8000, "The game should end.");
            var p = ToMove(board);
            var m = rules.ChooseAiMove(board, p, level);
            Assert.NotNull(m);
            var before = board.Clone();
            rules.ExecuteMove(board, m.Value / 10000 - 1, m.Value % 10000, p);
            Assert.NotNull(rules.Describe(before, board, m.Value / 10000 - 1, m.Value % 10000, p));
        }
    }
}
