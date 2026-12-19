using System;
using System.Linq;
using static BoardGames.App.Core.Services.WhistRules;

namespace BoardGames.Tests.Core;

/// <summary>Whist: the deal and trumps, following suit, trumping, partnerships, scoring the odd tricks, the end, secrecy and the computer.</summary>
public class WhistTests
{
    private readonly WhistRules _rules = new(new Random(1));

    private static Board NewBoard(int variant = 0) => new(new BoardConfiguration(Size, Size) { Players = 4, Variant = variant });

    private static int C(string name)
    {
        string rank = name[..^1], suit = name[^1..];
        int r = rank switch { "A" => 1, "J" => 11, "Q" => 12, "K" => 13, _ => int.Parse(rank) };
        return Card.Of(Array.IndexOf(Card.Suits, suit), r);
    }

    private static int[] Cs(string names) => names.Split(' ').Select(C).ToArray();

    private static int S(string suit) => Array.IndexOf(Card.Suits, suit);

    private static int CellOf(Board board, int seat, string card) =>
        Enumerable.Range(0, HandSlots).Select(j => HandCell(seat, j)).First(c => board.GetCount(c) == C(card) + 1);

    private void Play(Board board, int seat, string card) => _rules.ExecuteMove(board, CellOf(board, seat, card), TrickCell(seat), PlayerAt(seat));

    [Fact]
    public void TheDeal_GivesThirteenEach_TurnsUpTheDealersLastCardForTrumps_AndTheNextPlayerLeads()
    {
        var board = NewBoard();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 7, TrumpCardCell, Player.X);
        for (int s = 0; s < Seats; s++) Assert.Equal(13, Hand(board, s).Count);
        int trumpCard = board.GetCount(TrumpCardCell) - 1;
        Assert.Contains(trumpCard, Hand(board, 0)); // the dealer's
        Assert.Equal(Card.Suit(trumpCard), Trumps(board));
        Assert.Equal(Player.O, ToMove(board));
        Assert.Equal(Stage.Play, StageOf(board));
    }

    [Fact]
    public void YouMustFollowSuit_ButWithNoneYouMayTrump_AndTheTrumpWins()
    {
        var board = NewBoard();
        Arrange(board, [Cs("A♦ 2♣"), Cs("5♠ 9♣"), Cs("K♦ 3♣"), Cs("4♦ 5♣")], trumps: S("♠"), leader: 0);
        Play(board, 0, "A♦");
        Assert.Equal(Cs("5♠ 9♣").Order(), Legal(board, 1).Order()); // no diamonds: anything
        Play(board, 1, "5♠");
        Assert.Equal([C("K♦")], Legal(board, 2));
        Play(board, 2, "K♦");
        Play(board, 3, "4♦");
        Assert.Equal(Player.O, ToMove(board)); // the little trump beats the ace
        Assert.Equal(1, Tricks(board, 1));
    }

    [Fact]
    public void WithoutTrumps_TheHighestOfTheSuitLed_Wins_AndPartnersShareTheirTricks()
    {
        var board = NewBoard();
        Arrange(board, [Cs("10♣ 2♦"), Cs("J♣ 3♦"), Cs("A♣ 4♦"), Cs("A♥ 5♦")], trumps: S("♠"), leader: 0);
        Play(board, 0, "10♣"); Play(board, 1, "J♣"); Play(board, 2, "A♣"); Play(board, 3, "A♥");
        Assert.Equal(Player.P3, ToMove(board));
        Assert.Equal(1, Tricks(board, 0)); // X and player 3
    }

    [Fact]
    public void AHand_ScoresAPointForEachTrickOverSix()
    {
        var board = NewBoard();
        Arrange(board, [Cs("A♣"), Cs("2♣"), Cs("3♣"), Cs("4♣")], trumps: S("♠"), leader: 0, tricksPlayed: 12);
        board.SetCount(TricksStart, 8);
        board.SetCount(TricksStart + 1, 4);
        Play(board, 0, "A♣"); Play(board, 1, "2♣"); Play(board, 2, "3♣"); Play(board, 3, "4♣");
        Assert.Equal(3, Score(board, 0)); // nine tricks: three over the book of six
        Assert.Equal(0, Score(board, 1));
        Assert.Equal(Stage.Deal, StageOf(board));
        Assert.Equal(Player.O, ToMove(board)); // the deal passes left
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board));
    }

    [Fact]
    public void TheFirstSideToFive_Wins()
    {
        var board = NewBoard();
        Arrange(board, [Cs("A♣"), Cs("2♣"), Cs("3♣"), Cs("4♣")], trumps: S("♠"), leader: 1, tricksPlayed: 12);
        board.SetCount(ScoreStart + 1, 4);
        board.SetCount(ScoreStart, 3);
        board.SetCount(TricksStart + 1, 6);
        board.SetCount(TricksStart, 6);
        board.SetCount(TurnCell, 0);
        board.SetCount(LeaderCell, 0);
        Play(board, 0, "A♣"); Play(board, 1, "2♣"); Play(board, 2, "3♣"); Play(board, 3, "4♣");
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board)); // X's side: 7 tricks, 1 point, 4 in all
        Assert.Equal(4, Score(board, 0));

        Arrange(board, [Cs("2♣"), Cs("A♣"), Cs("3♣"), Cs("4♣")], trumps: S("♠"), leader: 0, tricksPlayed: 12);
        board.SetCount(TricksStart + 1, 6);
        board.SetCount(TricksStart, 6);
        Play(board, 0, "2♣"); Play(board, 1, "A♣"); Play(board, 2, "3♣"); Play(board, 3, "4♣");
        Assert.Equal(GameResult.OWins, _rules.CheckResult(board));
        Assert.Equal("O and D win, 5 to 4.", _rules.DescribeResult(board, p => p == Player.O ? "O" : "ABCD"[SeatOf(p)].ToString()));
    }

    [Fact]
    public void TheTrumpCard_IsTakenUp_WhenTheDealerPlaysToTheFirstTrick()
    {
        var board = NewBoard();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 11, TrumpCardCell, Player.X);
        for (int k = 0; k < 3; k++)
        {
            var p = ToMove(board);
            Assert.True(board.GetCount(TrumpCardCell) > 0);
            var m = _rules.ChooseAiMove(board, p, Difficulty.Easy)!.Value;
            _rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
        }
        Assert.Equal(Player.X, ToMove(board));
        var mx = _rules.ChooseAiMove(board, Player.X, Difficulty.Easy)!.Value;
        _rules.ExecuteMove(board, mx / 10000 - 1, mx % 10000, Player.X);
        Assert.Equal(0, board.GetCount(TrumpCardCell));
    }

    [Fact]
    public void YourPartnersHand_IsHiddenToo()
    {
        Assert.True(PieceVisibility.IsVisible(GameType.Whist, HandCell(0, 0), Player.X, PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X, Player.X));
        Assert.False(PieceVisibility.IsVisible(GameType.Whist, HandCell(2, 0), Player.P3, PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X, Player.X));
        Assert.True(PieceVisibility.IsVisible(GameType.Whist, TrumpCardCell, Player.P3, PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X, Player.X));
    }

    [Fact]
    public void TheShuffle_LeavesNoTraceTheBrowserCouldRead()
    {
        var board = NewBoard();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 54321, TrumpCardCell, Player.X);
        for (int i = 0; i < Size * Size; i++) Assert.NotEqual(54321, board.GetCount(i));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_PlaysAGameToTheEnd(Difficulty level)
    {
        foreach (int seed in new[] { 1, 2 })
        {
            var rules = new WhistRules(new Random(seed));
            var board = NewBoard();
            rules.InitializeBoard(board);
            for (int moves = 0; rules.CheckResult(board) == GameResult.InProgress; moves++)
            {
                Assert.True(moves < 5000, $"The game should end (seed {seed}).");
                var p = ToMove(board);
                var m = rules.ChooseAiMove(board, p, level);
                Assert.NotNull(m);
                rules.ExecuteMove(board, m.Value / 10000 - 1, m.Value % 10000, p);
            }
        }
    }
}
