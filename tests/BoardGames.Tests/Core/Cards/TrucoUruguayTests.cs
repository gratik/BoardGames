using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Cards;
using static BoardGames.Tests.Core.Cards.CardTestKit;
using static BoardGames.App.Core.Services.Cards.TrucoRules;

namespace BoardGames.Tests.Core.Cards;

/// <summary>Uruguay's Truco: the card turned up makes the piezas. J is the page and Q the horse. Seat 0 deals, so seat 1 is the mano.</summary>
public class TrucoUruguayTests
{
    private const int Uruguay = 8;
    private readonly TrucoRules rules = new(new Random(808));

    /// <summary>A deal with these hands and this muestra.</summary>
    private CardTable Table(string muestra, params string[] hands)
    {
        var t = Read(Dealt(rules, hands.Length, Uruguay));
        SetHands(t, hands);
        t.Turned = C(muestra);
        t.Where[t.Turned] = CardTable.Gone;
        Array.Clear(t.Numbers, FlorHolders, FlorTold + 4 - FlorHolders);
        t.Numbers[Paid] = 0;
        (t.Stage, t.Turn) = (PlayCard, t.Leader);
        OpenFlor(t);
        return t;
    }

    private CardTable Play(CardTable t, params int[] codes)
    {
        foreach (int code in codes)
        {
            Assert.Contains(code, rules.Moves(t));
            rules.Play(t, code);
        }
        return t;
    }

    private static CardTable Turned(string muestra)
    {
        var t = Read(Dealt(new TrucoRules(new Random(1)), 2, Uruguay));
        t.Turned = C(muestra);
        return t;
    }

    [Fact]
    public void TwoToFourPlay_AndOneCardIsTurnedUp()
    {
        Assert.Equal([2, 3, 4], GameCatalog.Get(GameType.Truco).PlayerCountsFor(Uruguay)!);
        var t = Read(Dealt(rules, 4, Uruguay));
        Assert.True(t.Turned >= 0);
        Assert.Equal(39, t.Hands.SelectMany(h => h).Concat(t.Stock).Where(c => c != t.Turned).Distinct().Count());
    }

    [Theory]
    [InlineData("7C", "2C 4C 5C QC JC", "2S 2H 2D", "KS KH KD KC", "QS QH QD", "JS JH JD", "7H", "5S 5H 5D", "4S 4H 4D")]
    // The horse is turned up, so the king is the fourth pieza.
    [InlineData("QC", "2C 4C 5C KC JC", "2S 2H 2D", "KS KH KD", "QS QH QD", "JS JH JD", "7H 7C", "5S 5H 5D", "4S 4H 4D")]
    [InlineData("2D", "KD 4D 5D QD JD", "2S 2H 2C", "KS KH KC", "QS QH QC", "JS JH JC", "7H 7C", "5S 5H 5C", "4S 4H 4C")]
    public void TheWholeCardOrder(string muestra, string piezas, string twos, string kings, string horses, string pages, string sevens, string fives, string fours)
    {
        var t = Turned(muestra);
        string[] order = [.. piezas.Split(' '), "AS", "AC", "7S", "7D", "3S 3H 3D 3C", twos, "AH AD", kings, horses, pages, sevens, "6S 6H 6D 6C", fives, fours];
        int[] ranks = [.. order.Select(row => Assert.Single(Pack(row).Select(c => Rank(t, c)).Distinct()))];
        Assert.Equal(ranks.OrderDescending(), ranks);
        Assert.Equal(ranks.Length, ranks.Distinct().Count());
        Assert.True(ranks[^1] > 0); // even a four can win a trick
        Assert.Equal(39, order.Sum(row => Pack(row).Count));
    }

    [Theory]
    [InlineData("7D", "2D 7H 4C", 37)]
    [InlineData("7D", "JD 3H 6C", 33)]
    [InlineData("7D", "QD KH JC", 27)]
    [InlineData("7D", "4D 5C 3H", 34)] // Conecta Games' example
    [InlineData("7D", "2C 7C 4H", 29)] // the two of another suit is just a two
    [InlineData("4D", "KD 6H 1C", 35)] // the king for the four
    [InlineData("4D", "KH 6H 1C", 26)]
    [InlineData("7D", "KD 6H 5C", 6)]
    public void Envido(string muestra, string hand, int value)
    {
        var h = Pack(hand.Replace("1C", "AC"));
        Assert.Equal(value, Points(Turned(muestra), h[0], h[1], h[2]));
        Assert.Equal(value, Points(Turned(muestra), h[2], h[0], h[1]));
    }

    [Theory]
    [InlineData("7H 6H 5H", 38)]
    [InlineData("KH QH JH", 20)]
    [InlineData("2D 4D 5D", 47)]
    [InlineData("2D 5D KH", 38)] // Conecta Games' example
    [InlineData("JD QD 7H", 41)]
    [InlineData("2D 4H 6H", 40)]
    [InlineData("4D 3D 6D", 38)]
    [InlineData("2D 4H 6C", 0)]
    [InlineData("7H 6H 5C", 0)]
    [InlineData("KD 4H 6C", 0)]
    public void Flor_AndWhatItCounts(string text, int value)
    {
        var t = Turned("7D");
        var hand = Pack(text);
        Assert.Equal(value > 0, IsFlor(t, [.. hand]));
        if (value > 0) Assert.Equal(value, FlorValue(t, hand));
    }

    [Fact]
    public void OnlyOneSideHasFlor()
    {
        Assert.Equal([0, 3], Scores(Play(Table("7D", "3S 3H 2S", "2D 4H 6H"), Flor)));
        Assert.Equal([6, 0], Scores(Play(Table("7D", "2D 4H 6H", "3S 3H 2S", "4D 4S 6S", "AS AC 2C"), Flor, Flor)));
        Assert.DoesNotContain(TrucoRules.Envido, rules.Moves(Play(Table("7D", "3S 3H 2S", "2D 4H 6H"), Flor)));
    }

    // The mano has 47 and the dealer 38. The scores are 10 and 30.
    [Theory]
    [InlineData(new[] { Flor, Flor, LetStand }, 10, 33)]
    [InlineData(new[] { Flor, Flor, Contraflor, Accept }, 10, 35)]
    [InlineData(new[] { Flor, Flor, Contraflor, GiveIn }, 10, 33)]
    [InlineData(new[] { Flor, Contraflor, Accept }, 10, 35)]
    [InlineData(new[] { Flor, Contraflor, GiveIn }, 13, 30)]
    [InlineData(new[] { Flor, GiveIn }, 10, 33)]
    [InlineData(new[] { Flor, Contraflor, Resto, GiveIn }, 10, 33)]
    [InlineData(new[] { Flor, Resto, Accept }, 10, 40)]
    public void BothSidesHaveFlor(int[] codes, int dealer, int mano)
    {
        var t = Table("7D", "7S 6S 5S", "2D 4D 5D");
        t.SetScore(0, 10);
        t.SetScore(1, 30);
        Assert.Equal([dealer, mano], Scores(Play(t, codes)));
    }

    [Fact]
    public void ContraflorAlResto_IsWhatTheLeadersNeed()
    {
        var t = Table("7D", "2D 4D 5D", "7S 6S 5S");
        t.SetScore(0, 10);
        t.SetScore(1, 30);
        Assert.Equal([20, 30], Scores(Play(t, Flor, Resto, Accept)));
        Assert.Equal(PlayCard, t.Stage);
    }

    private static int[] Scores(CardTable t) => [t.Score(0), t.Score(1)];

    [Fact]
    public void TheCardsThatWonTheEnvidoAreLaidOut()
    {
        var t = Play(Table("7D", "AS 6S 5H", "4C 2D 7H"), TrucoRules.Envido, Accept);
        Assert.Equal([0, 2], Scores(t));
        while (t.Stage == PlayCard) Play(t, t.Hands[t.Turn][0]);
        Assert.Equal(Pack("2D 7H").Order(), t.Table[4..6].Order());
    }

    [Fact]
    public void ItSaysWhatIsTurnedUp_AndCallsItsBetByName()
    {
        string Text(CardTable x) { var b = Board(2, Uruguay); x.Save(b); return rules.DescribePhase(b, (Player)(x.Turn + 1), p => p.ToString())!; }
        Assert.Contains("Muestra: 7 of coins", Text(Table("7D", "3S 3H 2S", "4S 4H 5S")));
        Assert.DoesNotContain("Trumps", Text(Table("7D", "3S 3H 2S", "4S 4H 5S")));
        Assert.Contains("says Con flor envido", Text(Play(Table("7D", "7S 6S 5S", "2D 4D 5D"), Flor, Contraflor)));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void TheComputerPlaysWholeGames_WithoutLookingAtHiddenCards(int players)
    {
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
            for (int game = 0; game < 3; game++)
            {
                var luck = new Random(800 + 100 * game + players);
                var board = Board(players, Uruguay);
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
                    var other = t.Clone();
                    var hidden = CardRules.Shuffle(Enumerable.Range(0, players).Where(s => s != t.Turn).SelectMany(s => t.Hands[s]).Concat(t.Stock), luck);
                    for (int s = 0; s < players; s++)
                        if (s != t.Turn)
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
                Assert.True(Math.Max(end.Score(0), end.Score(1)) >= 40);
            }
    }
}
