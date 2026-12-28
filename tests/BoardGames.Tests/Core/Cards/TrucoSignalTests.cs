using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Cards;
using static BoardGames.Tests.Core.Cards.CardTestKit;
using static BoardGames.App.Core.Services.Cards.TrucoRules;

namespace BoardGames.Tests.Core.Cards;

public class TrucoSignalTests
{
    private readonly TrucoRules rules = new(new Random(812));

    [Theory]
    [InlineData("AS 6H 4D", TrucoSignal.AceOfSwords)]
    [InlineData("AC 6H 4D", TrucoSignal.AceOfClubs)]
    [InlineData("7S 6H 4D", TrucoSignal.GoodSeven)]
    [InlineData("7D 6H 4S", TrucoSignal.GoodSeven)]
    [InlineData("3S 6H 4D", TrucoSignal.Three)]
    [InlineData("2S 6H 4D", TrucoSignal.Two)]
    [InlineData("AH 6S 4D", TrucoSignal.AceOfCupsOrCoins)]
    [InlineData("AD 6S 4D", TrucoSignal.AceOfCupsOrCoins)]
    [InlineData("KC QH JD", TrucoSignal.BadCards)]
    public void NamedHandsChooseTheRightSign(string cards, TrucoSignal expected)
    {
        var t = Read(Dealt(rules, 4, 4));
        SetHands(t, cards);
        Assert.Equal(expected, TrucoRules.ChooseSignal(t, 0));
    }

    [Fact]
    public void StrongEnvidoWinsPriorityAndOnlyWhenOpen()
    {
        var t = Read(Dealt(rules, 4, 4));
        SetHands(t, "7H 6H AS", "4S 5S 6S");
        Assert.Equal(TrucoSignal.StrongEnvido, TrucoRules.ChooseSignal(t, 0));
        t.Numbers[Paid] = 2;
        Assert.Equal(TrucoSignal.AceOfSwords, TrucoRules.ChooseSignal(t, 0));
    }

    [Theory]
    [InlineData(4, 4, true)]
    [InlineData(6, 4, false)]
    [InlineData(4, 0, false)]
    [InlineData(4, 1, false)]
    [InlineData(4, 2, false)]
    [InlineData(4, 3, false)]
    [InlineData(2, 4, false)]
    public void SignalMoveIsOnlyAvailableInTheSignalsVariantAndNotDuels(int players, int variant, bool available)
    {
        var t = Read(Dealt(rules, players, variant));
        SetHands(t, Enumerable.Range(0, players).Select(s => s switch
        {
            0 => "AS 6H 4D",
            1 => "7S 6S 5S",
            2 => "3S 2H JC",
            _ => "4S 5H 7D"
        }).ToArray());
        t.Stage = PlayCard;
        t.Turn = t.Leader;
        if (players == 6 && variant == 4)
        {
            t.SetScore(4, 1);
            t.SitOut([0, 1, 2, 3, 4, 5]);
        }
        Assert.Equal(available, rules.Moves(t).Contains(Signal));
    }

    [Fact]
    public void SendingAPlantDoesNotChangeThePosition()
    {
        var t = Read(Dealt(rules, 4, 4));
        SetHands(t, "AS 6H 4D", "7S 6S 5S", "3S 2H JC", "4S 5H 7D");
        var before = t.Clone();
        rules.Play(t, Signal);
        Assert.Equal(before.Turn, t.Turn);
        Assert.Equal(before.Stage, t.Stage);
        Assert.All(Enumerable.Range(0, t.Players), s => Assert.Equal(before.Hands[s], t.Hands[s]));
        Assert.Equal(before.Score(0), t.Score(0));
        Assert.Equal(before.Score(1), t.Score(1));
        Assert.DoesNotContain(Signal, rules.Moves(t));
    }

    [Fact]
    public void FourThousandSeedsCatchTwentyFivePercent()
    {
        int caught = 0;
        for (int seed = 0; seed < 4000; seed++)
        {
            var t = Read(Dealt(rules, 4, 4, seed));
            SetHands(t, "AS 6H 4D", "7S 6S 5S", "3S 2H JC", "4S 5H 7D");
            t.Stage = PlayCard;
            t.Turn = 0;
            t.Numbers[14] = 0;
            t.Numbers[15] = seed;
            rules.Play(t, Signal);
            if ((t.Numbers[14] & 16) != 0) caught++;
        }
        Assert.InRange(caught, 920, 1080);
    }

    [Fact]
    public void TheFifthVariantIsLastAndAvailableForFourOrSix()
    {
        Assert.Equal("Argentina, with Flor and signals", TrucoRules.Variants[4]);
        Assert.Equal(5, TrucoRules.Variants.Length);
        var catalog = GameCatalog.Get(GameType.Truco);
        Assert.Equal([4, 6], catalog.PlayerCountsFor(4));
    }

    [Theory]
    [InlineData(4, Difficulty.Easy)]
    [InlineData(4, Difficulty.Medium)]
    [InlineData(4, Difficulty.Hard)]
    [InlineData(6, Difficulty.Easy)]
    [InlineData(6, Difficulty.Medium)]
    [InlineData(6, Difficulty.Hard)]
    public void WholeComputerMatchesWithSignals(int players, Difficulty level)
    {
        for (int seed = 0; seed < 10; seed++)
        {
            var luck = new Random(seed);
            var board = Dealt(rules, players, 4, seed);
            var t = Read(board);
            for (int move = 0; move < 5000 && rules.CheckResult(board) == GameResult.InProgress; move++)
            {
                if (t.Stage == CardRules.DealStage)
                {
                    rules.ExecuteMove(board, CardRules.DealFrom + luck.Next(CardRules.Seeds), CardTable.StockCell,
                        (Player)(t.Turn + 1));
                    t = Read(board);
                    continue;
                }
                int code = rules.Decide(t, level, luck);
                Assert.Contains(code, rules.Moves(t));
                rules.Play(t, code);
                t.Save(board);
                t = Read(board);
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
        }
    }
}
