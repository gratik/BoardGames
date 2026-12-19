using System;
using System.Linq;
using static BoardGames.App.Core.Services.HeartsRules;

namespace BoardGames.Tests.Core;

/// <summary>Hearts: the deal and the pass, following suit, the first trick and breaking hearts, scoring, the moon, the end, secrecy and the computer.</summary>
public class HeartsTests
{
    private readonly HeartsRules _rules = new(new Random(1));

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
    public void TheDeal_GivesThirteenEach_ThenEachPassesThreeToTheLeft()
    {
        var board = NewBoard();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 7, PassCell, Player.X);
        for (int s = 0; s < Seats; s++) Assert.Equal(13, Hand(board, s).Count);
        Assert.Equal(Stage.Pass, StageOf(board));
        Assert.Equal(1, PassShift(board)); // the first hand passes left
        var before = Enumerable.Range(0, Seats).Select(s => Hand(board, s)).ToArray();
        var passed = new int[Seats][];
        for (int k = 0; k < Seats; k++)
        {
            int seat = SeatOf(ToMove(board));
            passed[seat] = before[seat].Take(3).ToArray();
            for (int j = 0; j < 3; j++) _rules.ExecuteMove(board, HandCell(seat, 0), PassCell, PlayerAt(seat));
        }
        Assert.Equal(Stage.Play, StageOf(board));
        for (int s = 0; s < Seats; s++)
        {
            Assert.Equal(13, Hand(board, s).Count);
            Assert.All(passed[(s + 3) % Seats], c => Assert.Contains(c, Hand(board, s))); // from the right-hand neighbour
        }
        Assert.Contains(TwoOfClubs, Hand(board, SeatOf(ToMove(board)))); // the 2♣ leads
    }

    [Fact]
    public void YouMustFollowSuit_AndTheHighestOfTheSuitLedTakesTheTrick()
    {
        var board = NewBoard();
        Arrange(board, [Cs("5♦ K♣"), Cs("9♦ A♣"), Cs("2♠ 3♠"), Cs("J♦ 4♥")], leader: 0, broken: true);
        Play(board, 0, "5♦");
        Assert.Equal([C("9♦")], Legal(board, 1)); // must follow
        Play(board, 1, "9♦");
        Assert.Equal(Cs("2♠ 3♠").Order(), Legal(board, 2).Order()); // none: anything
        Play(board, 2, "3♠");
        Play(board, 3, "J♦");
        Assert.Equal(Player.P4, ToMove(board)); // the J♦ wins; the spade doesn't count
        Assert.Equal(1, board.GetCount(WonStart + 3));
    }

    [Fact]
    public void TheFirstTrick_StartsWithTheTwoOfClubs_AndTakesNoPoints()
    {
        var board = NewBoard();
        Arrange(board, [Cs("2♣ 3♦"), Cs("Q♠ 4♥ 9♦"), Cs("5♣"), Cs("7♣")], leader: 0, tricksPlayed: 0);
        Assert.Equal([TwoOfClubs], Legal(board, 0));
        Play(board, 0, "2♣");
        Assert.Equal([C("9♦")], Legal(board, 1)); // no clubs, but no points on the first trick
    }

    [Fact]
    public void HeartsCantBeLed_UntilBroken_UnlessThatsAllYouHave()
    {
        var board = NewBoard();
        Arrange(board, [Cs("2♥ 8♦"), Cs("3♦"), Cs("4♦"), Cs("5♦")], leader: 0);
        Assert.Equal([C("8♦")], Legal(board, 0));
        Arrange(board, [Cs("2♥ 8♥"), Cs("3♦"), Cs("4♦"), Cs("5♦")], leader: 0);
        Assert.Equal(2, Legal(board, 0).Count);
    }

    [Fact]
    public void AHand_ScoresHeartsAndTheQueen_AndTheNextIsDealtAfterIt()
    {
        var board = NewBoard();
        Arrange(board, [Cs("A♠"), Cs("Q♠"), Cs("2♥"), Cs("3♥")], leader: 0, broken: true, tricksPlayed: 12);
        Play(board, 0, "A♠");
        Play(board, 1, "Q♠");
        Play(board, 2, "2♥");
        Play(board, 3, "3♥");
        Assert.Equal(15, Score(board, 0));
        Assert.Equal(0, Score(board, 1));
        Assert.Equal(Stage.Deal, StageOf(board));
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board));
    }

    [Fact]
    public void TakingEveryPoint_ShootsTheMoon()
    {
        var board = NewBoard();
        Arrange(board, [Cs("A♠"), Cs("2♠"), Cs("3♠"), Cs("4♠")], leader: 0, broken: true, tricksPlayed: 12);
        board.SetCount(TakenStart + 0, 26 - 0); // everything already taken by X
        Play(board, 0, "A♠"); Play(board, 1, "2♠"); Play(board, 2, "3♠"); Play(board, 3, "4♠");
        Assert.Equal(0, Score(board, 0));
        Assert.All(new[] { 1, 2, 3 }, s => Assert.Equal(26, Score(board, s)));
        Assert.Contains("shot the moon", HandText(board, s => $"#{s}"));
    }

    [Fact]
    public void WhenSomeoneReachesTheTarget_TheLowestScoreWins()
    {
        var board = NewBoard(variant: 1); // to 50
        Arrange(board, [Cs("A♠"), Cs("Q♠"), Cs("2♣"), Cs("3♣")], leader: 0, broken: true, tricksPlayed: 12);
        board.SetCount(ScoreStart + 0, 40);
        board.SetCount(ScoreStart + 2, 20);
        board.SetCount(ScoreStart + 3, 10);
        board.SetCount(ScoreStart + 1, 30);
        Play(board, 0, "A♠"); Play(board, 1, "Q♠"); Play(board, 2, "2♣"); Play(board, 3, "3♣");
        Assert.Equal(53, Score(board, 0));
        Assert.Equal(GameResult.P4Wins, _rules.CheckResult(board));
        Assert.StartsWith("Final scores: D 10", _rules.DescribeResult(board, p => "ABCD"[SeatOf(p)].ToString()));
    }

    [Fact]
    public void TheShuffle_LeavesNoTraceTheBrowserCouldRead()
    {
        var board = NewBoard();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 54321, PassCell, Player.X);
        for (int i = 0; i < Size * Size; i++)
            if (!IsSecret(i)) Assert.NotEqual(54321, board.GetCount(i));
    }

    [Fact]
    public void OnlyYourOwnHand_IsShown()
    {
        var board = NewBoard();
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 3, PassCell, Player.X);
        int mine = HandCell(0, 0), theirs = HandCell(2, 0);
        Assert.True(PieceVisibility.IsVisible(GameType.Hearts, mine, Player.X, PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X, Player.X));
        Assert.False(PieceVisibility.IsVisible(GameType.Hearts, theirs, Player.P3, PieceType.Pawn, GameResult.InProgress, GameMode.PvC, Player.X, Player.X));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_PlaysAGameToTheEnd(Difficulty level)
    {
        foreach (int seed in new[] { 1, 2 })
        {
            var rules = new HeartsRules(new Random(seed));
            var board = NewBoard(variant: 1);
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
