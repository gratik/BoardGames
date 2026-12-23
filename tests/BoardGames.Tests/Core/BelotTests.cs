using System;
using System.Linq;
using static BoardGames.App.Core.Services.BelotRules;

namespace BoardGames.Tests.Core;

/// <summary>Belot: the deal and auction, following and trumping in each contract, declarations, the score and the computer.</summary>
public class BelotTests
{
    private readonly BelotRules _rules = new(new Random(1));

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
    public void TheAuction_EndsAfterThreePasses_ThenEveryoneHasEight()
    {
        var board = NewBoard();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 7, DealSpot, Player.X);
        for (int s = 0; s < Seats; s++) Assert.Equal(5, Hand(board, s).Count);
        Assert.Equal(Player.O, ToMove(board));
        Assert.Equal(7, Bids(board).Count);
        Say(board, 1, 2); // diamonds
        Assert.Equal([Pass, 3, 4, NoTrumps, AllTrumps], Bids(board));
        Say(board, 2, Pass);
        Say(board, 3, NoTrumps);
        Say(board, 0, Pass);
        Say(board, 1, Pass);
        Assert.Equal(Stage.Bid, StageOf(board));
        Say(board, 2, Pass);
        Assert.Equal(Stage.Play, StageOf(board));
        Assert.Equal(NoTrumps, Contract(board));
        Assert.Equal(3, Bidder(board));
        for (int s = 0; s < Seats; s++) Assert.Equal(HandSize, Hand(board, s).Count);
        Assert.Equal(32, Enumerable.Range(0, Seats).SelectMany(s => Hand(board, s)).Distinct().Count());
    }

    [Fact]
    public void FourPasses_ThrowTheHandIn()
    {
        var board = NewBoard();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 5, DealSpot, Player.X);
        for (int k = 1; k <= 4; k++) Say(board, k % 4, Pass);
        Assert.Equal(Stage.Deal, StageOf(board));
        Assert.Equal(Player.O, ToMove(board));
    }

    [Fact]
    public void WithTrumps_YouTrumpOnlyWhenAnOpponentIsWinning()
    {
        var board = NewBoard();
        // Hearts trumps (bid code 3).
        Arrange(board, [Cs("A♦ 7♣"), Cs("8♥ 9♣"), Cs("J♥ 7♥ 8♣"), Cs("K♦ Q♣ 7♦")], contract: 3, bidder: 0, leader: 0);
        Play(board, 0, "A♦");
        Assert.Equal(Cs("8♥"), Legal(board, 1));
        Play(board, 1, "8♥");
        Assert.Equal(Cs("J♥"), Legal(board, 2)); // overtrump
        var b2 = NewBoard();
        Arrange(b2, [Cs("A♦ 7♣"), Cs("10♦ 9♣"), Cs("8♣ 7♥"), Cs("J♥ 8♦")], contract: 3, bidder: 0, leader: 0);
        Play(b2, 0, "A♦");
        Play(b2, 1, "10♦");
        Assert.Equal(2, Legal(b2, 2).Count); // partner is winning: any card
    }

    [Fact]
    public void InAllTrumps_YouMustBeatTheSuitLed_AndNineBeatsAce()
    {
        var board = NewBoard();
        Arrange(board, [Cs("A♠ 7♣"), Cs("9♠ 7♠ 8♣"), Cs("K♦ Q♣"), Cs("8♦ 10♣")], contract: AllTrumps, bidder: 0, leader: 0);
        Play(board, 0, "A♠");
        Assert.Equal(Cs("9♠"), Legal(board, 1));
        Play(board, 1, "9♠");
        Play(board, 2, "K♦");
        Play(board, 3, "8♦");
        Assert.Equal(1, TricksOf(board, 1));
    }

    [Fact]
    public void Declarations_RunsAndFours()
    {
        var p = Declarations(Cs("A♥ K♥ Q♥ J♥ 7♠ 8♠ 9♠ 10♦"), 1);
        Assert.Contains(p, x => x.Points == 50 && x.Run);
        Assert.Contains(p, x => x.Points == 20 && x.Run);
        Assert.Equal(200, Declarations(Cs("J♥ J♠ J♦ J♣ 7♠ 8♥ 9♣ 10♦"), 1).Single().Points);
        Assert.Equal(150, Declarations(Cs("9♥ 9♠ 9♦ 9♣ 7♠ 8♥ A♣ 10♦"), 1).Single().Points);
        Assert.Empty(Declarations(Cs("A♥ K♥ Q♥ J♥ 7♠ 8♠ 9♠ 10♦"), NoTrumps));
        Assert.Equal(1, Belots(Cs("K♥ Q♥ 7♠"), 3));
        Assert.Equal(0, Belots(Cs("K♥ Q♥ 7♠"), 1));
        Assert.Equal(2, Belots(Cs("K♥ Q♥ K♠ Q♠"), AllTrumps));

        var board = NewBoard();
        Arrange(board, [Cs("A♥ K♥ Q♥ 7♦"), Cs("10♠ 9♠ 8♠ 7♠"), Cs("7♣ 9♦"), Cs("8♣ 10♣")], contract: 1, bidder: 0, leader: 0);
        Assert.Equal(0, board.GetCount(DeclStart));
        Assert.Equal(50, board.GetCount(DeclStart + 1));
    }

    [Theory]
    // Clubs made: 100 to 62 → 10 and 6.
    [InlineData(1, 0, 100, 62, 0, 0, 10, 6)]
    // Clubs failed: the defenders take everything.
    [InlineData(1, 0, 60, 102, 0, 0, 0, 16)]
    // No trumps doubles: 80 to 50 → 16 and 10.
    [InlineData(NoTrumps, 1, 50, 80, 0, 0, 10, 16)]
    // Hanging: 91 to 71 + 20 declared, equal; the bidders score nothing.
    [InlineData(1, 0, 91, 71, 0, 20, 0, 9)]
    public void HandScore_ConvertsPointsToGamePoints(int contract, int bidderSide, int a, int b, int declA, int declB, int scoreA, int scoreB)
    {
        var score = HandScore(contract, bidderSide, [a, b], [4, 4], [declA, declB], [0, 0]);
        Assert.Equal([scoreA, scoreB], score);
    }

    [Fact]
    public void AValat_ScoresNinetyMore()
    {
        var score = HandScore(1, 0, [162, 0], [8, 0], [0, 0], [0, 0]);
        Assert.Equal([16 + 9, 0], score);
    }

    [Fact]
    public void Hands_AreHidden_EvenFromYourPartner()
    {
        Assert.True(PieceVisibility.IsVisible(GameType.Belot, HandCell(0, 0), Player.X, PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X, Player.X));
        Assert.False(PieceVisibility.IsVisible(GameType.Belot, HandCell(2, 0), Player.P3, PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X, Player.X));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_PlaysAGameToTheEnd(Difficulty level)
    {
        var rules = new BelotRules(new Random(2));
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

    // ── The full Bulgarian and the Croatian rules ───────────────────

    [Fact]
    public void Full_ContraAndRecontra_AndPlayGoesTheOtherWay()
    {
        var board = NewBoard(variant: 2);
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 7, DealSpot, Player.X);
        Assert.Equal(Player.P4, ToMove(board));
        Say(board, 3, 2);
        Assert.Contains(Contra, Bids(board));
        Say(board, 2, Contra);
        Assert.DoesNotContain(Contra, Bids(board));
        Assert.Contains(Recontra, Bids(board)); // player 2 is player 4's partner
        Say(board, 1, Recontra);
        Assert.Equal(4, Multiplier(board));
        Say(board, 0, Pass);
        Say(board, 3, Pass);
        Assert.Equal(Stage.Bid, StageOf(board));
        Say(board, 2, Pass);
        Assert.Equal(Stage.Play, StageOf(board));
        Assert.Equal(Player.P4, ToMove(board));
        Assert.Equal(32, Enumerable.Range(0, Seats).SelectMany(s => Hand(board, s)).Distinct().Count());
        // A higher contract wipes the contra out.
        var b2 = NewBoard(variant: 2);
        _rules.InitializeBoard(b2);
        _rules.ExecuteMove(b2, DealFrom + 7, DealSpot, Player.X);
        Say(b2, 3, 2);
        Say(b2, 2, Contra);
        Say(b2, 1, AllTrumps);
        Assert.Equal(1, Multiplier(b2));
        Assert.Equal([Pass, Contra], Bids(b2));
    }

    [Fact]
    public void Full_ACardCountsInAFourOrARun_AndThePlayerChooses()
    {
        var board = NewBoard(variant: 2);
        Arrange(board, [Cs("J♠ J♥ J♦ J♣ 10♠ 9♠ 8♠ 7♥"), Cs("A♦ K♦ Q♦ 7♠ 8♥ 9♥ 7♣ 8♣"), Cs("A♠ K♠ Q♠ 7♦ 8♦ 9♦ A♣ K♣"), Cs("A♥ K♥ Q♥ 10♥ 10♦ 10♣ 9♣ Q♣")], contract: 3, bidder: 0, leader: 0);
        Assert.Equal([200, 50], Announcements(board, 0).Select(a => Declared(a).Points));
        int four = Announcements(board, 0)[0], quarte = Announcements(board, 0)[1];
        var other = board.Clone();
        _rules.ExecuteMove(board, AnnounceFrom + four, DealSpot, Player.X);
        Assert.Equal(Player.X, ToMove(board));
        Assert.Equal(20, Declared(Announcements(board, 0).Single()).Points); // 10 9 8 are left
        _rules.ExecuteMove(other, AnnounceFrom + quarte, DealSpot, Player.X);
        Assert.Empty(Announcements(other, 0));
        Play(board, 0, "10♠"); // keeping quiet about the tierce
        Assert.Empty(Announcements(board, 0));
        _rules.ExecuteMove(board, AnnounceFrom + Announcements(board, 3)[0], DealSpot, Player.P4);
        Play(board, 3, Hand(board, 3).Contains(Card.Of(1, 7)) ? "7♥" : "10♥");
        Play(board, 2, "A♠");
        Play(board, 1, "7♠");
        Assert.Equal(200, board.GetCount(DeclStart));
        Assert.Equal(20, board.GetCount(DeclStart + 1));
    }

    [Fact]
    public void Full_BelotIsCalledWithTheFirstOfKingAndQueen()
    {
        var board = NewBoard(variant: 2);
        Arrange(board, [Cs("K♥ Q♥ 7♠"), Cs("7♥ 7♣ 8♣"), Cs("8♥ 9♣ 10♣"), Cs("9♥ 8♠ 9♠")], contract: 3, bidder: 0, leader: 0);
        Assert.Equal(0, board.GetCount(BelotStart));
        Play(board, 0, "K♥");
        Assert.Equal(20, board.GetCount(BelotStart));
        // In All trumps a king thrown away on another suit says nothing.
        var b2 = NewBoard(variant: 2);
        Arrange(b2, [Cs("A♠ 7♠"), Cs("8♦ 7♣"), Cs("9♦ 8♣"), Cs("K♥ Q♥")], contract: AllTrumps, bidder: 0, leader: 0);
        Play(b2, 0, "A♠");
        Play(b2, 3, "K♥");
        Assert.Equal(0, b2.GetCount(BelotStart + 1));
    }

    [Theory]
    [InlineData(1, 0, 86, 76, 0, 0, 1, 8, 8, 0)]   // 6 and 6: only the smaller rounds up
    [InlineData(1, 0, 85, 77, 0, 0, 1, 8, 8, 0)]
    [InlineData(AllTrumps, 0, 134, 124, 0, 0, 1, 13, 13, 0)]
    [InlineData(NoTrumps, 0, 72, 58, 0, 0, 1, 14, 12, 0)]
    [InlineData(1, 0, 81, 81, 0, 0, 1, 0, 8, 8)]
    [InlineData(1, 0, 56, 106, 50, 0, 1, 0, 10, 11)] // belot.bg's example: 10 scored, 11 hanging
    [InlineData(AllTrumps, 0, 104, 154, 50, 0, 1, 0, 15, 16)]
    [InlineData(1, 0, 60, 102, 0, 0, 1, 0, 16, 0)]
    [InlineData(1, 0, 100, 62, 0, 20, 2, 36, 0, 0)] // contra: the winners take both sides' points, doubled
    [InlineData(1, 0, 81, 81, 0, 0, 4, 0, 0, 64)]
    public void Full_Scoring(int contract, int bidder, int a, int b, int declA, int declB, int times, int scoreA, int scoreB, int hanging)
    {
        var (score, hang) = FullScore(contract, bidder, [a, b], [4, 4], [declA, declB], [0, 0], times);
        Assert.Equal([scoreA, scoreB], score);
        Assert.Equal(hanging, hang);
    }

    [Fact]
    public void Full_HangingPointsGoToTheNextWinner_AndAValatCannotEndTheGame()
    {
        var board = NewBoard(variant: 2);
        board.SetCount(HangCell, 8);
        board.SetCount(ScoreStart, 145);
        Arrange(board, [Cs("J♥"), Cs("7♣"), Cs("8♣"), Cs("9♣")], contract: 3, bidder: 0, leader: 0, tricksPlayed: 7);
        board.SetCount(PointsStart, 132);
        board.SetCount(WonStart, 7);
        Play(board, 0, "J♥");
        Play(board, 3, "9♣");
        Play(board, 2, "8♣");
        Play(board, 1, "7♣");
        Assert.Equal(16 + 9 + 8, Last(board, 0));
        Assert.Equal(0, board.GetCount(HangCell));
        Assert.True(Score(board, 0) > Target(board));
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board));
    }

    [Fact]
    public void Bela_TheDealerMustChoose_AndSixCardsAreSeenFirst()
    {
        var board = NewBoard(variant: 4);
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 7, DealSpot, Player.X);
        Assert.All(Enumerable.Range(0, Seats), s => Assert.Equal(6, Hand(board, s).Count));
        foreach (int s in new[] { 3, 2, 1 }) Say(board, s, Pass);
        Assert.Equal([1, 2, 3, 4], Bids(board));
        Say(board, 0, 4);
        Assert.Equal(Stage.Play, StageOf(board));
        Assert.Equal(32, Enumerable.Range(0, Seats).SelectMany(s => Hand(board, s)).Distinct().Count());
    }

    [Fact]
    public void Bela_YouMustBeatTheSuitLed_AndTrumpEvenYourPartner()
    {
        Assert.Equal(Cs("A♦"), Legal(Cs("A♦ 7♦ 8♥").ToList(), [(0, Cs("10♦")[0])], 3, bela: true));
        Assert.Equal(2, Legal(Cs("A♦ 7♦ 8♥").ToList(), [(0, Cs("10♦")[0]), (3, Cs("7♥")[0])], 3, bela: true).Count); // already trumped
        Assert.Equal(Cs("8♥"), Legal(Cs("7♣ 8♥").ToList(), [(0, Cs("A♦")[0]), (3, Cs("7♦")[0])], 3, bela: true));
        Assert.Equal([0, 162 + 40], BelaScore(0, [91, 71], [4, 4], [0, 20], [0, 20])[..2]);
        Assert.Equal([0, 182], BelaScore(0, [91, 71], [4, 4], [0, 20], [0, 0]));
        Assert.Equal([102, 80], BelaScore(0, [102, 60], [4, 4], [0, 20], [0, 0]));
        Assert.Equal([252, 0], BelaScore(0, [162, 0], [8, 0], [0, 50], [0, 0]));
    }

    [Theory]
    [InlineData(3, Difficulty.Easy)]
    [InlineData(3, Difficulty.Medium)]
    [InlineData(3, Difficulty.Hard)]
    [InlineData(5, Difficulty.Medium)]
    [InlineData(5, Difficulty.Hard)]
    public void TheFullAndCroatianGames_PlayToTheEnd(int variant, Difficulty level)
    {
        var rules = new BelotRules(new Random(4));
        var board = NewBoard(variant: variant);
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

    /// <summary>A bela hand with kontra allowed, dealt by X, where player 4 (the first to speak) chooses clubs.</summary>
    private Board ChosenClubs()
    {
        var board = NewBoard(variant: 6);
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 7, DealSpot, Player.X);
        Say(board, 3, 1);
        return board;
    }

    [Fact]
    public void Bela_TheOtherSideMaySayKontra_AndTheChoosersRekontra()
    {
        var board = ChosenClubs();
        Assert.Equal(Stage.Kontra, StageOf(board));
        Assert.Equal(8, Hand(board, 0).Count); // everyone has seen all their cards
        Assert.Equal([Pass, Contra], Bids(board));
        Say(board, 2, Pass);
        Assert.Equal(Player.X, ToMove(board));
        Say(board, 0, Contra);
        Assert.Equal(2, Multiplier(board));
        Assert.Equal(Player.P4, ToMove(board)); // the chooser answers first
        Assert.Equal([Pass, Recontra], Bids(board));
        Say(board, 3, Pass);
        Say(board, 1, Recontra);
        Assert.Equal(4, Multiplier(board));
        Assert.Equal((Stage.Play, Player.P4), (StageOf(board), ToMove(board)));
        Assert.Contains("rekontra", ContractText(board));
    }

    [Fact]
    public void Bela_WithNoKontra_TheHandIsPlayedAsUsual()
    {
        var board = ChosenClubs();
        Say(board, 2, Pass);
        Say(board, 0, Pass);
        Assert.Equal((Stage.Play, Player.P4, 1), (StageOf(board), ToMove(board), Multiplier(board)));
        Assert.Equal(2, Bid(board, 3) + 1); // the chosen suit still shows
    }

    [Fact]
    public void Bela_AfterKontra_TheWinnersOfTheHandTakeEverything()
    {
        Assert.Equal([364, 0], BelaScore(0, [102, 60], [4, 4], [0, 20], [0, 0], multiplier: 2));
        Assert.Equal([0, 364], BelaScore(0, [91, 71], [4, 4], [0, 20], [0, 0], multiplier: 2));
        Assert.Equal([0, 648], BelaScore(0, [81, 81], [4, 4], [0, 0], [0, 0], multiplier: 4)); // half isn't enough
        Assert.Equal([504, 0], BelaScore(0, [162, 0], [8, 0], [0, 0], [0, 0], multiplier: 2)); // every trick: 90 more, doubled too
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public void Bela_AllEightOfASuit_WinsTheGameOutright(int variant)
    {
        var board = NewBoard(variant: variant);
        _rules.InitializeBoard(board);
        Arrange(board, [Cs("A♣ K♣ Q♣ J♣ 10♣ 9♣ 8♣ 7♣"), Cs("A♦ K♦ Q♦ J♦ 10♦ 9♦ 8♦ 7♦"), Cs("A♠ K♠ Q♠ J♠ A♥ K♥ Q♥ J♥"), Cs("10♠ 9♠ 8♠ 7♠ 10♥ 9♥ 8♥ 7♥")], contract: 4, bidder: 0, leader: 1);
        board.SetCount(ScoreStart, 900);
        int belot = Assert.Single(Announcements(board, 1));
        Assert.Equal(8, CardsOf(belot).Count);
        var before = board.Clone();
        Assert.Equal(AnnounceFrom + belot, _rules.ChooseAiMove(board, Player.O, Difficulty.Medium)!.Value / 10000 - 1);
        _rules.ExecuteMove(board, AnnounceFrom + belot, DealSpot, Player.O);
        Assert.Equal(GameResult.OWins, _rules.CheckResult(board));
        Assert.Contains("outright", _rules.DescribeResult(board, p => p.ToString()));
        Assert.Contains("belot", _rules.Describe(before, board, AnnounceFrom + belot, DealSpot, Player.O));
        Assert.Empty(_rules.GetAvailableMoves(board, Player.O));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void BelaWithKontra_PlaysToTheEnd(Difficulty level) => TheFullAndCroatianGames_PlayToTheEnd(7, level);
}
