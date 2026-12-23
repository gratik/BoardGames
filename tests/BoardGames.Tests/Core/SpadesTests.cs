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

    // ── The optional extras ─────────────────────────────────────────

    private static void SetScores(Board board, int first, int second)
    {
        board.SetCount(ScoreStart, first + Offset);
        board.SetCount(ScoreStart + 1, second + Offset);
    }

    [Fact]
    public void ABlindNil_IsOfferedBeforeLooking_ToASideAHundredBehind()
    {
        var board = NewBoard(variant: 2);
        _rules.InitializeBoard(board);
        SetScores(board, 200, 100);
        _rules.ExecuteMove(board, DealFrom + 7, DealSpot, Player.X);

        // O's side is behind: its cards lie face down, even to O.
        Assert.True(Unseen(board, 1));
        Assert.False(Unseen(board, 0));
        int cell = HandCell(1, 0);
        Assert.False(PieceVisibility.IsVisible(GameType.Spades, cell, board[cell], board.GetPiece(cell), GameResult.InProgress, GameMode.PvC, Player.O, Player.O));
        Assert.Equal([LookFrom, BlindNilFrom], _rules.GetActions(board, Player.O).Select(a => a.From));

        _rules.ExecuteMove(board, LookFrom, BidCell(1), Player.O);
        Assert.False(Unseen(board, 1));
        Assert.Equal(Player.O, ToMove(board));
        Assert.Equal(14, _rules.GetActions(board, Player.O).Count);
    }

    [Fact]
    public void ABlindNil_SwapsTwoCardsWithTheirPartner_AndScoresDouble()
    {
        var board = NewBoard(variant: 2);
        _rules.InitializeBoard(board);
        SetScores(board, 200, 100);
        _rules.ExecuteMove(board, DealFrom + 7, DealSpot, Player.X);
        _rules.ExecuteMove(board, BlindNilFrom, BidCell(1), Player.O);
        _rules.ExecuteMove(board, BidFrom + 3, BidCell(2), Player.P3);
        Assert.DoesNotContain(BlindNilFrom, _rules.GetAvailableMoves(board, Player.P4)); // one a side
        _rules.ExecuteMove(board, LookFrom, BidCell(3), Player.P4);
        _rules.ExecuteMove(board, BidFrom + 4, BidCell(3), Player.P4);
        _rules.ExecuteMove(board, BidFrom + 3, BidCell(0), Player.X);

        Assert.Equal(Stage.Pass, StageOf(board));
        Assert.Equal(Player.O, ToMove(board));
        var given = Hand(board, 1).Take(2).ToList();
        foreach (int _ in given) _rules.ExecuteMove(board, HandCell(1, 0), BidCell(3), Player.O);
        Assert.Equal(11, Hand(board, 1).Count);

        Assert.Equal(Player.P4, ToMove(board));
        int own = Hand(board, 3)[0];
        _rules.ExecuteMove(board, ReturnFrom + 1, BidCell(1), Player.P4);   // one of the two straight back
        _rules.ExecuteMove(board, HandCell(3, 0), BidCell(1), Player.P4);   // and one of its own
        for (int s = 0; s < Seats; s++) Assert.Equal(13, Hand(board, s).Count);
        Assert.Contains(given[1], Hand(board, 1));
        Assert.Contains(own, Hand(board, 1));
        Assert.Contains(given[0], Hand(board, 3));
        Assert.Equal(52, Enumerable.Range(0, Seats).SelectMany(s => Hand(board, s)).Distinct().Count());
        Assert.Equal(Stage.Play, StageOf(board));
        Assert.Equal(Player.O, ToMove(board));

        Assert.Equal((240, 0), HandScore(0, 4, 0, 4, blindA: true));
        Assert.Equal((-160, 1), HandScore(0, 4, 1, 4, blindA: true));
    }

    [Fact]
    public void BidsOfExactlyTen_AreWorth200_WithThatExtra()
    {
        Assert.Equal((200, 0), HandScore(6, 4, 6, 4, ten: true));
        Assert.Equal((202, 2), HandScore(6, 4, 7, 5, ten: true));
        Assert.Equal((-200, 0), HandScore(6, 4, 5, 4, ten: true));
        Assert.Equal((100, 0), HandScore(6, 4, 6, 4));
        Assert.Equal((90, 0), HandScore(5, 4, 5, 4, ten: true));
    }

    [Fact]
    public void Jokers_AreTheTopSpades_AndReplaceTwoTwos()
    {
        var board = NewBoard(variant: 4);
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, DealFrom + 7, DealSpot, Player.X);
        var all = Enumerable.Range(0, Seats).SelectMany(s => Hand(board, s)).ToHashSet();
        Assert.Equal(52, all.Count);
        Assert.Contains(Card.BigJoker, all);
        Assert.Contains(Card.LittleJoker, all);
        Assert.DoesNotContain(C("2♥"), all);
        Assert.DoesNotContain(C("2♣"), all);

        Assert.Equal(2, Winning([(0, C("A♠")), (1, Card.LittleJoker), (2, Card.BigJoker), (3, C("K♠"))]));
        Arrange(board, [Cs("3♠ 4♦"), [Card.LittleJoker, C("5♦")], Cs("6♣ 6♦"), Cs("7♣ 7♦")], [1, 1, 1, 1], leader: 0, broken: true);
        Play(board, 0, "3♠");
        Assert.Equal([Card.LittleJoker], Legal(board, 1)); // a joker follows a spade
        Assert.Equal("Big joker", Card.Name(Card.BigJoker));
    }

    [Theory]
    [InlineData(2, Difficulty.Medium)]
    [InlineData(5, Difficulty.Medium)]
    [InlineData(5, Difficulty.Hard)]
    public void TheComputer_PlaysTheExtras(int variant, Difficulty level)
    {
        bool blind = false;
        for (int seed = 1; seed <= (level == Difficulty.Hard ? 1 : 12); seed++)
        {
            var rules = new SpadesRules(new Random(seed));
            var board = NewBoard(variant);
            rules.InitializeBoard(board);
            for (int moves = 0; rules.CheckResult(board) == GameResult.InProgress; moves++)
            {
                Assert.True(moves < 8000, "The game should end.");
                var p = ToMove(board);
                int m = rules.ChooseAiMove(board, p, level)!.Value;
                blind |= m / 10000 - 1 == BlindNilFrom;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
            }
        }
        if (level == Difficulty.Medium) Assert.True(blind, "In a dozen games, somebody far enough behind should try a blind nil.");
    }
}
