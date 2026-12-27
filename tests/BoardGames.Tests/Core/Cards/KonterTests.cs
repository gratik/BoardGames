using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Cards;
using static BoardGames.Tests.Core.Cards.CardTestKit;

namespace BoardGames.Tests.Core.Cards;

/// <summary>Konter a Matt, the card game of Luxembourg.</summary>
public class KonterTests
{
    private const int Spades = 0, Hearts = 1, Clubs = 3;
    private readonly KonterRules _rules = new(new Random(4));

    private void PlayCards(Board board, string cards)
    {
        foreach (int card in Pack(cards))
        {
            var t = Read(board);
            _rules.ExecuteMove(board, CardTable.HandCell(t.Turn, t.Hands[t.Turn].IndexOf(card)), CardTable.TableCell(t.Turn), (Player)(t.Turn + 1));
        }
    }

    private void Call(Board board, int code) => _rules.ExecuteMove(board, CardRules.CodeFrom + code, 0, (Player)(Read(board).Turn + 1));

    /// <summary>A hand with trumps named by O, who leads. Seat 0 dealt.</summary>
    private Board Hand(int trumps, params string[] hands)
    {
        var board = Dealt(_rules, 4);
        Call(board, KonterRules.NameTrumps + trumps);
        return Arrange(board, t => SetHands(t, hands));
    }

    /// <summary>The last trick of a hand: O leads, and the points won so far are given.</summary>
    private Table Last(int ours, int theirs, int ourTricks = 2, int theirTricks = 3, int worth = 0)
    {
        var board = Arrange(Hand(Spades, "9H", "9D", "TH", "TD"), t =>
        {
            t.Numbers[CardTable.Free + 1] = worth;
            t.Numbers[CardTable.Free + 26] = ourTricks; t.Numbers[CardTable.Free + 27] = theirTricks;
            t.Numbers[CardTable.Free + 32] = ours; t.Numbers[CardTable.Free + 33] = theirs;
        });
        PlayCards(board, "9D TH TD 9H"); // worth nothing, and player 4's
        return new(Read(board), _rules.DescribePhase(board, (Player)(Read(board).Turn + 1))!);
    }
    private sealed record Table(CardTable T, string Says)
    {
        public (int, int) Left => (KonterRules.Left(T, 0), KonterRules.Left(T, 1));
    }

    [Fact]
    public void TheNextPlayerNamesTrumpsFromThreeCards_ThenEveryoneHasSix()
    {
        var board = Dealt(_rules, 4);
        var t = Read(board);
        Assert.Equal([0, 3, 0, 0], t.Hands.Select(h => h.Count));
        Assert.Equal((KonterRules.NameStage, 1), (t.Stage, t.Turn));
        var first = t.Hands[1].ToList();
        Call(board, KonterRules.NameTrumps + Hearts);
        t = Read(board);
        Assert.All(t.Hands, h => Assert.Equal(6, h.Count));
        Assert.Equal(24, t.Hands.SelectMany(h => h).Distinct().Count());
        Assert.Subset(t.Hands[1].ToHashSet(), first.ToHashSet());
        Assert.Equal((TrickRules.PlayStage, 1, Hearts), (t.Stage, t.Turn, _rules.Trumps(t)));
        Assert.Equal(40, t.Hands.SelectMany(h => h).Sum(KonterRules.CardPoints));
    }

    [Theory]
    [InlineData(Clubs, "AC QS QH QD KC QC JC TC 9C")]
    [InlineData(Spades, "AS QS QH QD KS JS TS 9S")]
    [InlineData(Hearts, "AH QS QH QD KH JH TH 9H")]
    public void TheThreeQueensStandBelowTheAceOfTrumps(int trumps, string order)
    {
        var t = Read(Hand(trumps));
        var cards = Pack(order);
        for (int k = 1; k < cards.Count; k++) Assert.True(_rules.Beats(t, cards[k - 1], cards[k]) && !_rules.Beats(t, cards[k], cards[k - 1]));
        Assert.All(cards, c => Assert.True(_rules.Beats(t, c, C(trumps == Clubs ? "AD" : "AC"))));
    }

    [Fact]
    public void FollowSuitOrTrump_AndTheQueensBelongToTrumps()
    {
        var board = Hand(Spades, "9C AD KH", "AH 9H 9S", "QH KC 9D", "JH QD TS TC");
        PlayCards(board, "AH");
        Assert.Equal(3, _rules.Legal(Read(board)).Count); // the queen of hearts is no heart: anything goes
        PlayCards(board, "KC");
        Assert.Equal(Pack("JH QD TS").Order(), _rules.Legal(Read(board)).Order());
        PlayCards(board, "QD KH");
        var t = Read(board);
        Assert.Equal((3, 12), (t.Turn, TrickRules.PointsOf(t, 3)));
        Assert.Equal(1 << Hearts, t.Voids(2)); // player 4 trumped with a heart in hand, which shows nothing
        Assert.Equal(0, t.Voids(3));
    }

    [Fact]
    public void ATrumpLedMustBeFollowedWithATrump()
    {
        var board = Hand(Clubs, "9H 9D", "QH 9S", "QD AS KS", "AH TH");
        PlayCards(board, "QH");
        Assert.Equal(Pack("QD"), _rules.Legal(Read(board)));
        PlayCards(board, "QD");
        Assert.Equal(2, _rules.Legal(Read(board)).Count);
    }

    [Theory]
    [InlineData("QS 9S TS JS KS AS", new[] { 1 })]
    [InlineData("QH QD TS JS KS AS", new[] { 0 })]
    [InlineData("QH 9D TS JS KS AS", new int[0])]
    [InlineData("QH QD QS JS KS AS", new[] { 0, 1, 2 })]
    public void OnlyTheHolderMayAnnounce(string hand, int[] what)
    {
        var board = Hand(Hearts, "9H", hand, "TH", "JH");
        Assert.Equal(what, _rules.Moves(Read(board)).Where(c => c >= KonterRules.Announce).Select(c => c - KonterRules.Announce));
    }

    [Fact]
    public void AnAnnouncementComesBeforeTheFirstCard_AndOnlyOnce()
    {
        var board = Hand(Hearts, "9H 9C 9D TC TD JC", "QH QD QS JS KS AS", "TH AC AD KC KD JD", "QC JH KH AH 9S TS");
        Call(board, KonterRules.Announce + 2);
        var t = Read(board);
        Assert.Equal((3, 1), (KonterRules.Worth(t), t.Turn));
        Assert.DoesNotContain(_rules.Moves(t), c => c >= KonterRules.Announce);
        Assert.All(Pack("QS QH QD"), c => Assert.Equal(CardTable.InHand + 2, t.Where[c]));
        Assert.Equal("Konter a Matt ♥", CardWords.PlateText(t.Plates[1]));

        board = Hand(Hearts, "9H 9C 9D TC TD JC", "QH QD QS JS KS AS", "TH AC AD KC KD JD", "QC JH KH AH 9S TS");
        PlayCards(board, "QH TH JH 9H");
        Assert.DoesNotContain(_rules.Moves(Read(board)), c => c >= KonterRules.Announce); // too late
    }

    [Theory]
    [InlineData(21, 19, 0, 8, 10)]  // the side that named trumps lost: it adds one
    [InlineData(19, 21, 0, 9, 8)]
    [InlineData(20, 20, 0, 9, 10)]  // a draw costs the side that named trumps
    [InlineData(30, 10, 3, 6, 12)]
    [InlineData(10, 30, 2, 9, 7)]
    [InlineData(20, 20, 3, 9, 12)]
    public void LinesAreCrossedOutAndAdded(int ours, int theirs, int worth, int left, int theirLeft)
    {
        var end = Last(ours, theirs, worth: worth);
        Assert.Equal((left, theirLeft), end.Left);
        Assert.Equal((CardRules.DealStage, 1), (end.T.Stage, end.T.Turn)); // whoever named trumps deals next
        Assert.Contains($"Lines left: X and player 3 {left}, O and player 4 {theirLeft}.", end.Says);
    }

    [Fact]
    public void TakingEveryTrick_CrossesOutOneLineMore() => Assert.Equal((9, 7), Last(0, 40, 0, 5).Left);

    [Theory]
    [InlineData(0, 8)]
    [InlineData(1, 4)]
    public void ASideWithNoLinesLeftWins(int variant, int crossed)
    {
        var board = Dealt(_rules, 4, variant);
        Call(board, KonterRules.NameTrumps);
        Arrange(board, t => { SetHands(t, "9H", "9D", "TH", "TD"); t.SetScore(1, crossed); t.Numbers[CardTable.Free + 32] = 5; t.Numbers[CardTable.Free + 33] = 35; t.Numbers[CardTable.Free + 26] = 1; });
        PlayCards(board, "9D TH TD 9H");
        Assert.Equal(Player.O.WinFor(), _rules.CheckResult(board));
        Assert.StartsWith("O and player 4 win.", _rules.DescribeResult(board, p => p == Player.X ? "X" : p == Player.O ? "O" : $"player {(int)p}"));
    }

    [Theory]
    [InlineData(Difficulty.Medium, Difficulty.Easy, 60, 39)]
    [InlineData(Difficulty.Hard, Difficulty.Easy, 12, 9)]
    public void BetterComputersWinMore(Difficulty better, Difficulty worse, int games, int atLeast)
    {
        int wins = 0;
        for (int g = 0; g < games; g++)
        {
            var rules = new KonterRules(new Random(100 + g));
            var board = Board(4, 1);
            rules.InitializeBoard(board);
            while (rules.CheckResult(board) == GameResult.InProgress)
            {
                int seat = Read(board).Turn;
                int move = rules.ChooseAiMove(board, (Player)(seat + 1), seat % 2 == g % 2 ? better : worse)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, (Player)(seat + 1));
            }
            if (rules.CheckResult(board) == ((Player)(g % 2 + 1)).WinFor()) wins++;
        }
        Assert.True(wins >= atLeast, $"{better} won {wins} of {games} against {worse}");
    }
}
