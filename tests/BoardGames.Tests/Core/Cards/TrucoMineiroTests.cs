using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Cards;
using static BoardGames.Tests.Core.Cards.CardTestKit;
using static BoardGames.App.Core.Services.Cards.TrucoRules;

namespace BoardGames.Tests.Core.Cards;

/// <summary>Brazil's Truco Mineiro: fixed trumps, stakes to 12, and hands played at 10. Seat 0 deals first.</summary>
public class TrucoMineiroTests
{
    private const int Mineiro = 7;
    private readonly TrucoRules rules = new(new Random(712));

    private CardTable Play(CardTable t, params int[] codes)
    {
        foreach (int code in codes)
        {
            Assert.Contains(code, rules.Moves(t));
            rules.Play(t, code);
        }
        return t;
    }

    private CardTable Deal(int players = 2, int first = 0, int second = 0, params string[] hands)
    {
        var board = Board(players, Mineiro);
        rules.InitializeBoard(board);
        Arrange(board, t => { t.SetScore(0, first); t.SetScore(1, second); });
        rules.ExecuteMove(board, CardRules.DealFrom + 7, CardTable.StockCell, Player.X);
        var t = Read(board);
        if (hands.Length == 0) return t;
        SetHands(t, hands);
        return t;
    }

    [Fact]
    public void TwoOrFourPlay() => Assert.Equal([2, 4], GameCatalog.Get(GameType.Truco).PlayerCountsFor(Mineiro)!);

    [Fact]
    public void TheWholeCardOrderIsFixed()
    {
        var t = Deal();
        string[] names =
        [
            "4C", "7H", "AS", "7D",
            "3S", "3H", "3D", "3C",
            "2S", "2H", "2D", "2C",
            "AH", "AD", "AC",
            "KS", "KH", "KD", "KC",
            "JS", "JH", "JD", "JC",
            "QS", "QH", "QD", "QC",
            "7S", "7C", "6S", "6H", "6D", "6C",
            "5S", "5H", "5D", "5C", "4S", "4H", "4D"
        ];
        int[] ranks = names.Select(name => Rank(t, C(name))).ToArray();
        Assert.Equal([14, 13, 12, 11, 10, 10, 10, 10, 9, 9, 9, 9, 8, 8, 8, 7, 7, 7, 7, 6, 6, 6, 6, 5, 5, 5, 5, 4, 4, 3, 3, 3, 3, 2, 2, 2, 2, 1, 1, 1], ranks);
    }

    [Fact]
    public void TheHandIsWorth2_4_8_10_12_AndARefusalPaysTheStakeBefore()
    {
        int[] stakes = [2, 4, 8, 10, 12];
        for (int calls = 1; calls <= 4; calls++)
        {
            var refused = Play(Deal(), [.. Enumerable.Repeat(Raise, calls), Refuse]);
            Assert.Equal(stakes[calls - 1], refused.Score(calls % 2));
            Assert.Equal(0, refused.Score(1 - calls % 2));

            var accepted = Play(Deal(2, 0, 0, "4S 4H 5S", "3S 3H 2S"), [.. Enumerable.Repeat(Raise, calls), Accept]);
            while (accepted.Stage == PlayCard) Play(accepted, accepted.Hands[accepted.Turn][0]);
            Assert.Equal(stakes[calls], accepted.Score(1));
        }
        Assert.Equal([Accept, Refuse], rules.Moves(Play(Deal(), Raise, Raise, Raise, Raise)));
    }

    [Theory]
    [InlineData(2, 0, 0)]
    [InlineData(2, 1, 1)]
    [InlineData(4, 0, 2)]
    [InlineData(4, 1, 1)]
    public void OneSideAt10AcceptsOrRefuses(int players, int side, int asked)
    {
        int[] score = [4, 4];
        score[side] = 10;
        CardTable At() => Deal(players, score[0], score[1]);
        var t = At();
        Assert.Equal((ElevenStage, asked), (t.Stage, t.Turn));
        Assert.Equal([Accept, Refuse], rules.Moves(t));

        if (players == 4) Play(t, Refuse);
        var played = Play(t.Clone(), Accept);
        Assert.Equal((PlayCard, 1), (played.Stage, played.Turn));
        while (played.Stage == PlayCard)
        {
            Assert.DoesNotContain(Raise, rules.Moves(played));
            Play(played, played.Hands[played.Turn][0]);
        }

        Assert.Contains((played.Score(side), played.Score(1 - side)), new[] { (14, 4), (10, 8), (10, 4) });

        Assert.Equal((6, 10), (Play(t, Refuse).Score(1 - side), t.Score(side)));
        Assert.Equal(CardRules.DealStage, t.Stage);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void At10AllTheIronHandIsPlayedBlind_AndWinsTheGame(int players)
    {
        var firsts = new HashSet<int>();
        int won = 0;
        for (int seed = 0; seed < 60; seed++)
        {
            var board = Board(players, Mineiro);
            rules.InitializeBoard(board);
            Arrange(board, x => { x.SetScore(0, 10); x.SetScore(1, 10); });
            rules.ExecuteMove(board, CardRules.DealFrom + seed, CardTable.StockCell, Player.X);
            var t = Read(board);
            Assert.Equal((PlayCard, 1), (t.Stage, t.Turn));
            firsts.Add(t.Hands[1].IndexOf(rules.Moves(t)[0]));
            while (t.Stage == PlayCard) Play(t, Assert.Single(rules.Moves(t)));
            if (t.Score(0) + t.Score(1) == 20) continue; // three ties
            Assert.Equal(22, t.Score(0) + t.Score(1));
            t.Save(board);
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
            won++;
        }
        Assert.Equal(3, firsts.Count); // not always the lowest card
        Assert.True(won > 50);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void NothingIsTurnedUp_AndAllCardsAreThere(int players)
    {
        var t = Read(Dealt(rules, players, Mineiro, 3));
        Assert.Equal(-1, t.Turned);
        Assert.Equal(40, t.Hands.SelectMany(h => h).Concat(t.Stock).Distinct().Count());
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void TheComputerPlaysWholeGames_WithoutLookingAtHiddenCards(int players)
    {
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
            for (int game = 0; game < 6; game++)
            {
                var luck = new Random(100 * game + players);
                var board = Board(players, Mineiro);
                rules.InitializeBoard(board);
                int steps = 0;
                while (rules.CheckResult(board) == GameResult.InProgress)
                {
                    Assert.True(++steps < 2000);
                    var t = Read(board);
                    if (t.Stage == CardRules.DealStage)
                    {
                        rules.ExecuteMove(board, CardRules.DealFrom + luck.Next(CardRules.Seeds), CardTable.StockCell, (Player)(t.Turn + 1));
                        continue;
                    }
                    int seed = luck.Next();
                    int code = rules.Decide(t, level, new Random(seed));
                    Assert.Contains(code, rules.Moves(t));
                    bool Known(int seat) => (seat + t.Turn) % 2 == 0 && KnowsPartner(t, t.Turn); // looked at
                    var other = t.Clone();
                    var hidden = CardRules.Shuffle(Enumerable.Range(0, players).Where(s => s != t.Turn && !Known(s)).SelectMany(s => t.Hands[s]).Concat(t.Stock), luck);
                    for (int s = 0; s < players; s++)
                        if (s != t.Turn && !Known(s))
                            for (int k = 0; k < other.Hands[s].Count; k++)
                            {
                                other.Hands[s][k] = hidden[^1];
                                hidden.RemoveAt(hidden.Count - 1);
                            }
                    for (int k = 0; k < other.Stock.Count; k++) other.Stock[k] = hidden[k];
                    Assert.Equal(code, rules.Decide(other, level, new Random(seed)));
                    rules.Play(t, code);
                    t.Save(board);
                }
                var end = Read(board);
                Assert.InRange(Math.Max(end.Score(0), end.Score(1)), 12, 23);
            }
    }

    [Fact]
    public void ItSaysNoTurnedCardAndUsesMineiroStakesAndSpecialScore()
    {
        var t = Deal(2, 0, 0, "4S 4H 5S", "3S 3H 2S");
        string Text(CardTable x) { var b = Board(2, Mineiro); x.Save(b); return rules.DescribePhase(b, (Player)(x.Turn + 1), p => p.ToString())!; }
        Assert.DoesNotContain("Trumps:", Text(t));
        Assert.Contains("Truco for 4", Text(Play(t.Clone(), Raise)));
        Assert.Contains("Seis for 8", Text(Play(t.Clone(), Raise, Raise)));
        Assert.Contains("Nove for 10", Text(Play(t.Clone(), Raise, Raise, Raise)));
        Assert.Contains("Doze for 12", Text(Play(t.Clone(), Raise, Raise, Raise, Raise)));
        Assert.Contains("give up 2", Text(Deal(2, 10, 3)));
        Assert.Contains("for 4", Text(Deal(2, 10, 3)));
        Assert.Contains("blind", Text(Deal(2, 10, 10)));
    }
}
