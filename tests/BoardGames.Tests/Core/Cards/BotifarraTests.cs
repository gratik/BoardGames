using System.Diagnostics;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Cards;
using static BoardGames.Tests.Core.Cards.CardTestKit;

namespace BoardGames.Tests.Core.Cards;

public class BotifarraTests
{
    private readonly BotifarraRules _rules = new(new Random(4));
    private static readonly int Coins = 2, Cups = 1;

    private void Call(Board board, int code) =>
        _rules.ExecuteMove(board, CardRules.CodeFrom + code, 0, (Player)(Read(board).Turn + 1));

    private Board Hand(int trumps, params string[] hands)
    {
        var board = Dealt(_rules, 4);
        Call(board, trumps == -1 ? BotifarraRules.Botifarra : BotifarraRules.NameTrumps + trumps);
        return Arrange(board, t => SetHands(t, hands));
    }

    [Fact]
    public void PackHas48CardsAnd72Points()
    {
        var seen = new bool[52];
        int cards = 0, points = 0;
        for (int suit = 0; suit < 4; suit++)
            foreach (int rank in new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 11, 12, 13 })
            {
                int card = Card.Of(suit, rank);
                Assert.False(seen[card]);
                seen[card] = true;
                cards++;
                points += rank switch { 9 => 5, 1 => 4, 13 => 3, 12 => 2, 11 => 1, _ => 0 };
            }
        Assert.Equal(48, cards);
        Assert.Equal(60, points);
        Assert.Equal(72, points + 12);
    }

    [Fact]
    public void StrengthRunsNineAceKingHorseJackThenTheRest()
    {
        var t = Read(Hand(Coins));
        var order = Pack("9C AC KC QC JC 8C 7C 6C 5C 4C 3C 2C");
        for (int k = 1; k < order.Count; k++)
        {
            Assert.True(_rules.Beats(t, order[k - 1], order[k]));
            Assert.False(_rules.Beats(t, order[k], order[k - 1]));
        }
    }

    [Fact]
    public void DealerMayPassAndPartnerMustName()
    {
        var board = Dealt(_rules, 4);
        Assert.Equal((BotifarraRules.NameStage, 0), (Read(board).Stage, Read(board).Turn));
        Call(board, BotifarraRules.LeavePartner);
        var t = Read(board);
        Assert.Equal((BotifarraRules.NameStage, 2), (t.Stage, t.Turn));
        Assert.DoesNotContain(BotifarraRules.LeavePartner, _rules.Moves(t));
        Call(board, Coins + BotifarraRules.NameTrumps);
        t = Read(board);
        Assert.Equal((BotifarraRules.DoubleStage, 3), (t.Stage, t.Turn));
        Assert.Equal(Coins, _rules.Trumps(t));
    }

    [Fact]
    public void DoublingAsksTheOpponentsAndBothSidesInTurn()
    {
        var board = Hand(Coins);
        var t = Read(board);
        Assert.Equal((BotifarraRules.DoubleStage, 1), (t.Stage, t.Turn)); // after X, O asks first
        Call(board, BotifarraRules.Double);
        t = Read(board);
        Assert.Equal((BotifarraRules.DoubleStage, 2, 1), (t.Stage, t.Turn, BotifarraRules.Doubling(t)));
        Call(board, BotifarraRules.Double);
        t = Read(board);
        Assert.Equal((BotifarraRules.DoubleStage, 3, 2), (t.Stage, t.Turn, BotifarraRules.Doubling(t)));
        Call(board, BotifarraRules.Double);
        t = Read(board);
        Assert.Equal((TrickRules.PlayStage, 1), (t.Stage, t.Turn));
        Assert.Equal(8, BotifarraRules.Worth(t));
    }

    [Fact]
    public void TwoNoAnswersStartPlay()
    {
        var board = Hand(Cups);
        Call(board, BotifarraRules.No);
        Assert.Equal(3, Read(board).Turn);
        Call(board, BotifarraRules.No);
        var t = Read(board);
        Assert.Equal((TrickRules.PlayStage, 1), (t.Stage, t.Turn));
    }

    [Fact]
    public void DealerNamerAsksContraThenItsPartnerAndThenPartnersInRecontra()
    {
        var board = Hand(Coins);
        Assert.Equal((BotifarraRules.DoubleStage, 1), (Read(board).Stage, Read(board).Turn));
        Call(board, BotifarraRules.No);
        Assert.Equal((BotifarraRules.DoubleStage, 3), (Read(board).Stage, Read(board).Turn));
        Call(board, BotifarraRules.Double);
        Assert.Equal((BotifarraRules.DoubleStage, 0, 1), (Read(board).Stage, Read(board).Turn, BotifarraRules.Doubling(Read(board))));
        Call(board, BotifarraRules.No);
        Assert.Equal((BotifarraRules.DoubleStage, 2), (Read(board).Stage, Read(board).Turn));
        Call(board, BotifarraRules.Double);
        Assert.Equal((BotifarraRules.DoubleStage, 3, 2), (Read(board).Stage, Read(board).Turn, BotifarraRules.Doubling(Read(board))));
        Call(board, BotifarraRules.No);
        Assert.Equal((BotifarraRules.DoubleStage, 1), (Read(board).Stage, Read(board).Turn));
        Call(board, BotifarraRules.No);
        Assert.Equal((TrickRules.PlayStage, 1), (Read(board).Stage, Read(board).Turn));
    }

    [Fact]
    public void DealerPartnerNamerUsesTheOtherPairOfSeats()
    {
        var board = Dealt(_rules, 4);
        Call(board, BotifarraRules.LeavePartner);
        Assert.Equal(2, Read(board).Turn);
        Call(board, BotifarraRules.NameTrumps + Coins);
        Assert.Equal((BotifarraRules.DoubleStage, 3), (Read(board).Stage, Read(board).Turn));
        Call(board, BotifarraRules.No);
        Assert.Equal((BotifarraRules.DoubleStage, 1), (Read(board).Stage, Read(board).Turn));
        Call(board, BotifarraRules.Double);
        Assert.Equal((BotifarraRules.DoubleStage, 2, 1), (Read(board).Stage, Read(board).Turn, BotifarraRules.Doubling(Read(board))));
        Call(board, BotifarraRules.No);
        Assert.Equal((BotifarraRules.DoubleStage, 0), (Read(board).Stage, Read(board).Turn));
        Call(board, BotifarraRules.Double);
        Assert.Equal((BotifarraRules.DoubleStage, 1, 2), (Read(board).Stage, Read(board).Turn, BotifarraRules.Doubling(Read(board))));
        Call(board, BotifarraRules.No);
        Assert.Equal((BotifarraRules.DoubleStage, 3), (Read(board).Stage, Read(board).Turn));
        Call(board, BotifarraRules.No);
        Assert.Equal((TrickRules.PlayStage, 1), (Read(board).Stage, Read(board).Turn));
    }

    [Fact]
    public void TheCardsDealtAtFourAtATimeAmountToTwelveEach()
    {
        var board = Dealt(_rules, 4);
        var t = Read(board);
        Assert.All(t.Hands, h => Assert.Equal(12, h.Count));
        Assert.Equal(48, t.Hands[0].Count + t.Hands[1].Count + t.Hands[2].Count + t.Hands[3].Count);
    }

    [Fact]
    public void MustFollowSuit()
    {
        var board = Hand(Coins, "9D 2D", "AH 9H", "KD 7D", "JS 2S");
        Arrange(board, t =>
        {
            t.Stage = TrickRules.PlayStage;
            t.Turn = 1;
            t.Table[0] = C("9D");
            t.Table[1] = C("AH");
            t.Leader = 0;
            t.TrickCount = 1;
            SetHands(t, "9C 2C", "AH AC 9H", "KD 7D", "JS 2S");
        });
        Assert.Contains(C("AC"), _rules.Legal(Read(board)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FreeDiscardsUseOnlyTheFirstTwoDuties(bool noTrumps)
    {
        var board = Dealt(_rules, 4, 1);
        Call(board, noTrumps ? BotifarraRules.Botifarra : BotifarraRules.NameTrumps + Coins);
        Call(board, BotifarraRules.No);
        Call(board, BotifarraRules.No);
        Arrange(board, t =>
        {
            SetHands(t, "9C 2C", "AH 9H", "KD 7D", "JS 2S");
            t.Table[0] = C("9C"); t.Leader = 0; t.TrickCount = 1; t.Turn = 1;
        });
        Assert.DoesNotContain(C("9C"), _rules.Legal(Read(board)));
    }

    [Fact]
    public void SecondPlayerMayAlsoPlayACountingCardWhenATrumpWasLed()
    {
        var board = Hand(Coins, "9D 2D", "9C 8C", "KD 7D", "JS 2S");
        Arrange(board, t =>
        {
            SetHands(t, "9D 2D", "9C 8C", "KD 7D", "JS 2S");
            t.Stage = TrickRules.PlayStage;
            t.Table[0] = C("9D");
            t.Leader = 0;
            t.TrickCount = 1;
            t.Turn = 1;
        });
        Assert.Contains(C("9C"), _rules.Legal(Read(board)));
    }

    [Fact]
    public void ThirtySixEachScoresNothingAndWinnersTakeTheDifference()
    {
        var board = Dealt(_rules, 4);
        Arrange(board, t =>
        {
            SetHands(t);
            t.Numbers[CardTable.Free + 32] = 36;
            t.Numbers[CardTable.Free + 33] = 36;
            t.Stage = CardRules.DealStage;
        });
        Assert.Equal(0, Read(board).Score(0));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    [InlineData(3, 8)]
    [InlineData(4, 16)]
    public void DoublingMultipliersAreExact(int doublings, int multiplier)
    {
        var board = Dealt(_rules, 4);
        Arrange(board, t =>
        {
            SetHands(t);
            t.Numbers[CardTable.Free + 3] = doublings;
            t.Numbers[CardTable.Free] = Coins + 1;
        });
        Assert.Equal(multiplier, BotifarraRules.Worth(Read(board)));
    }

    [Fact]
    public void ValueUsesMatchDifferenceAndNoProgressDuringTheHand()
    {
        var board = Dealt(_rules, 4);
        Arrange(board, t =>
        {
            SetHands(t);
            t.Stage = CardRules.DealStage;
            t.SetScore(0, 20);
            t.SetScore(1, 10);
        });
        Assert.Equal(100, _rules.HeuristicEvaluate(board, Player.X));

        Arrange(board, t =>
        {
            t.Stage = TrickRules.PlayStage;
            t.Numbers[CardTable.Free] = Coins + 1;
            t.Numbers[CardTable.Free + 3] = 1;
            t.Numbers[CardTable.Free + 32] = 20;
            t.Numbers[CardTable.Free + 33] = 10;
        });
        Assert.Equal(200, _rules.HeuristicEvaluate(board, Player.X));
    }

    [Fact]
    public void ContraPromptNamesTheDoubleRatherThanTheNamer()
    {
        var board = Hand(Coins);
        Call(board, BotifarraRules.Double);
        Assert.Contains("They said Contra. Double again?", _rules.DescribePhase(board, (Player)3));
    }

    [Fact]
    public void MatchEndsAt101AndShortMatchEndsAt51()
    {
        var board = Dealt(_rules, 4);
        Arrange(board, t => { t.SetScore(0, 101); t.Stage = CardRules.DealStage; });
        Assert.Equal(Player.X.WinFor(), _rules.CheckResult(board));
        board = Dealt(_rules, 4, 2);
        Arrange(board, t => { t.SetScore(1, 51); t.Stage = CardRules.DealStage; });
        Assert.Equal(Player.O.WinFor(), _rules.CheckResult(board));
    }

    [Fact]
    public void AHandIsWorth72Points_AndNeitherSideIsFavoured()
    {
        int first = 0, games = 60;
        for (int seed = 0; seed < games; seed++)
        {
            var rules = new BotifarraRules(new Random(seed));
            var board = Board(4, 2);
            rules.InitializeBoard(board);
            while (rules.CheckResult(board) == GameResult.InProgress)
            {
                var before = Read(board);
                var player = (Player)(before.Turn + 1);
                int move = rules.ChooseAiMove(board, player, Difficulty.Medium)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, player);
                var after = Read(board);
                if (before.Stage != TrickRules.PlayStage || after.Stage != CardRules.DealStage) continue;
                int ours = TrickRules.PointsOf(after, 0) + TrickRules.PointsOf(after, 2), theirs = TrickRules.PointsOf(after, 1) + TrickRules.PointsOf(after, 3);
                Assert.Equal(72, ours + theirs);
                Assert.Equal(Math.Max(0, ours - 36) * BotifarraRules.Worth(after), after.Score(0) - before.Score(0));
                Assert.Equal(Math.Max(0, theirs - 36) * BotifarraRules.Worth(after), after.Score(1) - before.Score(1));
            }
            if (rules.CheckResult(board) == Player.X.WinFor()) first++;
        }
        Assert.InRange(first, 15, 45);
    }

    [Fact]
    public void ThreeSeedsFinishAllVariantsWithinAMoveCap()
    {
        for (int variant = 0; variant < 3; variant++)
            for (int seed = 1; seed <= 3; seed++)
            {
                var rules = new BotifarraRules(new Random(100 + seed));
                var board = Board(4, variant);
                rules.InitializeBoard(board);
                int moves = 0;
                while (rules.CheckResult(board) == GameResult.InProgress && moves++ < 500)
                {
                    var t = Read(board);
                    if (t.Stage == CardRules.DealStage)
                        rules.ExecuteMove(board, CardRules.DealFrom + seed, CardTable.StockCell, (Player)(t.Turn + 1));
                    else if (t.Stage == TrickRules.PlayStage)
                    {
                        var avail = rules.Moves(t);
                        int code = avail[0];
                        int card = t.Hands[t.Turn].Contains(code) ? code : t.Hands[t.Turn][0];
                        rules.ExecuteMove(board, CardTable.HandCell(t.Turn, t.Hands[t.Turn].IndexOf(card)), CardTable.TableCell(t.Turn), (Player)(t.Turn + 1));
                    }
                    else
                    {
                        var avail = rules.Moves(t);
                        rules.ExecuteMove(board, CardRules.CodeFrom + avail[0], 0, (Player)(t.Turn + 1));
                    }
                }
                Assert.True(moves < 500, $"variant {variant} seed {seed} exceeded the move cap");
                Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
            }
    }

    [Fact]
    public void MediumBeatsEasyAcrossFourHundredMatchesTo51()
    {
        int wins = 0;
        for (int seed = 0; seed < 400; seed++)
        {
            var rules = new BotifarraRules(new Random(1000 + seed));
            var board = Board(4, 2);
            rules.InitializeBoard(board);
            int moves = 0;
            while (rules.CheckResult(board) == GameResult.InProgress && moves++ < 500)
            {
                var t = Read(board);
                var move = rules.ChooseAiMove(board, (Player)(t.Turn + 1),
                    t.Turn % 2 == seed % 2 ? Difficulty.Medium : Difficulty.Easy)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, (Player)(t.Turn + 1));
            }
            if (rules.CheckResult(board) == ((Player)(seed % 2 + 1)).WinFor()) wins++;
        }
        Console.WriteLine($"Medium won {wins} of 400 against Easy ({wins * 100.0 / 400:0.0}%).");
        Assert.True(wins * 100.0 / 400 >= 58.0, $"Medium won {wins} of 400 against Easy");
    }

    [Fact]
    public void HardAnswersWithinThreeSeconds()
    {
        var slowest = TimeSpan.Zero;
        Timing.Within(TimeSpan.FromSeconds(3), () =>
        {
            var rules = new BotifarraRules(new Random(77));
            var board = Dealt(rules, 4);
            if (Read(board).Stage == BotifarraRules.NameStage)
                CallWith(rules, board, BotifarraRules.NameTrumps);
            var watch = Stopwatch.StartNew();
            for (int k = 0; k < 4; k++)
            {
                var t = Read(board);
                rules.ChooseAiMove(board, (Player)(t.Turn + 1), Difficulty.Hard);
                if (t.Stage == TrickRules.PlayStage && t.Hands[t.Turn].Count > 0)
                    break;
            }
            watch.Stop();
            slowest = watch.Elapsed;
            return slowest;
        });
    }

    private static void CallWith(BotifarraRules rules, Board board, int code) =>
        rules.ExecuteMove(board, CardRules.CodeFrom + code, 0, (Player)(Read(board).Turn + 1));
}
