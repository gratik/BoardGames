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
}
