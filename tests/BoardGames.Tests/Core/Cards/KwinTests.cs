using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Cards;
using static BoardGames.Tests.Core.Cards.CardTestKit;

namespace BoardGames.Tests.Core.Cards;

/// <summary>Kwin, the set-laying card game of Papua New Guinea.</summary>
public class KwinTests
{
    private readonly KwinRules _rules = new(new Random(4));

    [Fact]
    public void DealGivesSevenEachAndStartsTheSeatAfterTheDealer()
    {
        var board = Dealt(_rules, 4);
        var t = Read(board);
        Assert.All(t.Hands, h => Assert.Equal(7, h.Count));
        Assert.Equal((1, KwinRules.TakeStage), (t.Turn, t.Stage));
        Assert.True(t.Turned >= 0);
        Assert.Equal(23, t.Stock.Count);
        Assert.Equal(CardTable.Gone, t.Where[t.Turned]);
    }

    [Fact]
    public void TheTurnedCardMayOnlyBeTakenAsAKick()
    {
        var board = Dealt(_rules, 4);
        var t = Read(Arrange(board, u =>
        {
            u.Turn = 1;
            u.Stage = KwinRules.TakeStage;
            u.Turned = C("9H");
            u.Where[u.Turned] = CardTable.Gone;
            u.Hands[1].Clear();
            u.Hands[1].AddRange(Pack("7H 8H 3C 4C"));
        }));
        Assert.Contains(KwinRules.FirstSetCode + SetPlace("7H 8H 9H"), _rules.Moves(t));
        _rules.Play(t, KwinRules.FirstSetCode + SetPlace("7H 8H 9H"));
        Assert.Equal((C("7H"), C("8H"), C("9H")), (t.Table[8], t.Table[9], t.Table[10])); // a run is laid in start order
        Assert.Equal(2, t.Hands[1].Count);
        Assert.Equal((1, KwinRules.LayStage), (t.Turn, t.Stage));
    }

    [Theory]
    [InlineData("KH AH 2H", "KH AH 2H")]
    [InlineData("AH 2H KH", "KH AH 2H")]
    public void KA2IsARunAndIsKeptInOrder(string hand, string order)
    {
        var board = Dealt(_rules, 4);
        var t = Read(Arrange(board, u =>
        {
            u.Turn = 1;
            u.Stage = KwinRules.LayStage;
            u.Hands[1].Clear();
            u.Hands[1].AddRange(Pack(hand));
        }));
        int place = SetPlace("KH AH 2H");
        Assert.Contains(KwinRules.FirstSetCode + place, _rules.Moves(t));
        _rules.Play(t, KwinRules.FirstSetCode + place);
        Assert.Equal(Pack(order), t.Table.Skip(8).Take(3).Where(c => c >= 0).ToArray());
    }

    [Fact]
    public void SameRankIsASetAndAFourthCanOnlyBeAddedToThree()
    {
        var board = Dealt(_rules, 4);
        var t = Read(Arrange(board, u =>
        {
            u.Turn = 1;
            u.Stage = KwinRules.LayStage;
            u.Hands[1].Clear();
            u.Hands[1].AddRange(Pack("5S 5H 5D 5C 6C"));
        }));
        int place = SetPlace("5S 5H 5D");
        int lay = KwinRules.FirstSetCode + place;
        Assert.Contains(lay, _rules.Moves(t));
        _rules.Play(t, lay);
        Assert.Equal(2, t.Hands[1].Count);
        int set = 2;
        int add = KwinRules.AddCode + C("5C") * 10 + set;
        Assert.Contains(add, _rules.Moves(t));
        _rules.Play(t, add);
        Assert.Equal(4, Enumerable.Range(8, 4).Count(k => t.Table[k] >= 0));
        Assert.DoesNotContain(KwinRules.AddCode + C("5S") * 10 + set, _rules.Moves(t));
    }

    [Fact]
    public void ARunCanTakeAFourthAtEitherEnd()
    {
        var board = Dealt(_rules, 4);
        var t = Read(Arrange(board, u =>
        {
            u.Turn = 1;
            u.Stage = KwinRules.LayStage;
            u.Hands[1].Clear();
            u.Hands[1].AddRange(Pack("9H TH JH QH"));
            u.Table[12] = C("TH");
            u.Table[13] = C("JH");
            u.Table[14] = C("QH");
        }));
        Assert.Contains(KwinRules.AddCode + C("9H") * 10 + 3, _rules.Moves(t));
    }

    [Fact]
    public void APlayerMayAddToAnotherPlayersSet()
    {
        var board = Dealt(_rules, 4);
        var t = Read(Arrange(board, u =>
        {
            u.Turn = 2;
            u.Stage = KwinRules.LayStage;
            u.Hands[2].Clear();
            u.Hands[2].AddRange(Pack("KH"));
            u.Table[12] = C("TH");
            u.Table[13] = C("JH");
            u.Table[14] = C("QH");
        }));
        Assert.Contains(KwinRules.AddCode + C("KH") * 10 + 3, _rules.Moves(t));
    }

    [Fact]
    public void ReshuffleKeepsAllCardsAndReplaysTheSame()
    {
        var rules1 = new KwinRules(new Random(8));
        var board1 = Dealt(rules1, 4, 0, 31);
        var board2 = Dealt(rules1, 4, 0, 31);
        var a = Read(board1);
        var b = Read(board2);
        Assert.Equal(a.Stock, b.Stock);
        Assert.Equal(52, a.Hands.SelectMany(h => h).Concat(a.Stock).Concat(a.Turned >= 0 ? [a.Turned] : []).Distinct().Count());
        Assert.Equal((a.Stock.Count, a.Turned), (b.Stock.Count, b.Turned));
    }

    /// <summary>The second seat to lay, with these cards and nothing in the other hands but what the deal gave them.</summary>
    private CardTable Holding(string hand)
    {
        var t = Read(Dealt(_rules, 4));
        (t.Turn, t.Stage) = (1, KwinRules.LayStage);
        t.Hands[1].Clear();
        t.Hands[1].AddRange(Pack(hand));
        return t;
    }

    private void Lay(CardTable t, string set) => _rules.Play(t, KwinRules.FirstSetCode + SetPlace(set));

    [Fact]
    public void AThreeAndAFourWinTheHand()
    {
        var t = Holding("5S 5H 5D 5C 7H 8H 9H KC");
        Lay(t, "5S 5H 5D");
        _rules.Play(t, KwinRules.AddCode + C("5C") * 10 + 2);
        Assert.Equal((KwinRules.LayStage, 0), (t.Stage, t.Score(1)));
        Lay(t, "7H 8H 9H");
        Assert.Equal((CardRules.DealStage, 1), (t.Stage, t.Score(1)));
    }

    [Fact]
    public void TwoThreesWinOnlyWithACardAddedToASet()
    {
        var t = Holding("5S 5H 5D 7H 8H 9H KC TD");
        Lay(t, "5S 5H 5D");
        Lay(t, "7H 8H 9H");
        Assert.Equal((KwinRules.LayStage, 0), (t.Stage, t.Score(1)));
        (t.Table[0], t.Table[1], t.Table[2]) = (C("KS"), C("KH"), C("KD"));
        _rules.Play(t, KwinRules.AddCode + C("KC") * 10);
        Assert.Equal((CardRules.DealStage, 1), (t.Stage, t.Score(1)));
    }

    [Theory]
    [InlineData("5S 5H 5D 5C 7H 8H 9H", 0)] // only an odd card is still to be thrown away
    [InlineData("5S 5H 5D 5C 7H 8H KC", 1)]
    [InlineData("5S 5H 5D 7H 8H 9H KC", 1)]
    [InlineData("5S 5H 7D 8D QC KC 2H", 3)]
    public void MissingCountsTheCardsStillToCome(string hand, int missing) => Assert.Equal(missing, KwinRules.Missing(Holding("KC"), Pack(hand)));

    [Fact]
    public void TheDiscardsAreShuffledFourTimes_ThenTheHandIsVoid()
    {
        var t = Holding("2S 4H 6D 8C TS QH KD");
        t.Stage = KwinRules.TakeStage;
        foreach (int c in t.Stock) t.Where[c] = CardTable.Gone;
        for (int n = 0; n < 4; n++)
        {
            int gone = Enumerable.Range(0, Card.Count).Count(c => t.Where[c] == CardTable.Gone && c != t.Turned);
            t.Stock.Clear();
            _rules.Play(t, KwinRules.Draw);
            Assert.Equal((gone - 1, KwinRules.LayStage), (t.Stock.Count, t.Stage));
            foreach (int c in t.Stock) t.Where[c] = CardTable.Gone;
            t.Stage = KwinRules.TakeStage;
        }
        t.Stock.Clear();
        _rules.Play(t, KwinRules.Draw);
        Assert.Equal(CardRules.DealStage, t.Stage);
        Assert.All(Enumerable.Range(0, 4), s => Assert.Equal(0, t.Score(s)));
    }

    [Fact]
    public void NoOneMayMoveOutOfTurn()
    {
        var board = Dealt(_rules, 4);
        var t = Read(board);
        Assert.Empty(_rules.GetAvailableMoves(board, Player.X));
    }

    [Theory]
    [InlineData(Difficulty.Medium, Difficulty.Easy, 400, 145)]
    [InlineData(Difficulty.Hard, Difficulty.Medium, 400, 108)]
    public void BetterComputersWinMore(Difficulty better, Difficulty worse, int games, int atLeast)
    {
        int wins = 0;
        for (int g = 0; g < games; g++)
        {
            var rules = new KwinRules(new Random(100 + g));
            var board = Board(4, 1);
            rules.InitializeBoard(board);
            int moves = 0;
            while (rules.CheckResult(board) == GameResult.InProgress && moves < 2000)
            {
                int seat = Read(board).Turn;
                int move = rules.ChooseAiMove(board, (Player)(seat + 1), seat == g % 4 ? better : worse)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, (Player)(seat + 1));
                moves++;
            }
            Assert.True(moves < 2000, $"Kwin loop reached 2,000 moves in game {g}");
            if (rules.CheckResult(board) == ((Player)(g % 4 + 1)).WinFor()) wins++;
        }
        Assert.True(wins >= atLeast, $"{better} won {wins} of {games} against {worse}");
    }

    [Fact]
    public void FiveMediumOneHandLengthAndVoidCount()
    {
        int totalTurns = 0, voids = 0;
        for (int g = 0; g < 200; g++)
        {
            var rules = new KwinRules(new Random(200 + g));
            var board = Board(5, 1);
            rules.InitializeBoard(board);
            int moves = 0, turns = 0;
            while (rules.CheckResult(board) == GameResult.InProgress && moves < 2000)
            {
                var t = Read(board);
                int seat = t.Turn;
                int move = rules.ChooseAiMove(board, (Player)(seat + 1), Difficulty.Medium)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, (Player)(seat + 1));
                moves++;
                var after = Read(board);
                if (after.Stage == KwinRules.TakeStage && after.Turn != seat) turns++;
            }
            Assert.True(moves < 2000, $"Five-Medium Kwin loop reached 2,000 moves in game {g}");
            var end = Read(board);
            if (end.Numbers[CardTable.Free + 3] == 1) voids++;
            totalTurns += turns;
        }
        // Eight or nine rounds: 43 turns when this was written.
        Assert.InRange(totalTurns / 200.0, 25, 70);
        Assert.InRange(voids, 0, 5);
    }

    [Fact]
    public void HardAnswersWithinThreeSeconds()
    {
        var board = Dealt(_rules, 5);
        Timing.Within(TimeSpan.FromSeconds(3), () => _rules.ChooseAiMove(board, (Player)(Read(board).Turn + 1), Difficulty.Hard));
    }

    private static int SetPlace(string cards) =>
        KwinRules.AllThreeSets
            .Select((set, i) => (set, i))
            .First(x => x.set.ToHashSet().SetEquals(Pack(cards).ToHashSet()))
            .i;
}
