using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Cards;
using static BoardGames.Tests.Core.Cards.CardTestKit;
using static BoardGames.App.Core.Services.Cards.TrucoRules;

namespace BoardGames.Tests.Core.Cards;

/// <summary>Truco's Flor, in the Argentine (1) and Paraguayan (2) rule sets. The first seat deals, so the second is the mano.</summary>
public class TrucoFlorTests
{
    private const string None = "4S 5H 7D", Low = "KC QC 4C", High = "5S 6S 7S"; // worth 24 and 38
    private readonly TrucoRules rules = new(new Random(77));

    private CardTable Table(int variant, params string[] hands)
    {
        var t = Read(Dealt(rules, hands.Length, variant));
        SetHands(t, hands);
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

    private static (int, int) Scores(CardTable t) => (t.Score(0), t.Score(1));

    [Fact]
    public void WithoutFlorTheHandStartsAsBefore()
    {
        for (int n = 0; n < 300; n++) Assert.Equal(PlayCard, Read(Dealt(rules, 4, 0, n)).Stage);
        Assert.Contains(Envido, rules.Moves(Table(1, None, "4H 5D 7C")));
    }

    [Fact]
    public void ALoneFlorScoresThree_ClosesEnvido_AndKeepsItsCards()
    {
        var t = Table(1, High, None);
        Assert.Equal((FlorStage, 0), (t.Stage, t.Turn));
        Assert.Equal([Flor], rules.Moves(t));
        Play(t, Flor);
        Assert.Equal((PlayCard, 1), (t.Stage, t.Turn));
        Assert.Equal((3, 0), Scores(t));
        Assert.Equal(3, t.Hands[0].Count);
        Assert.DoesNotContain(Envido, rules.Moves(t));
        Assert.Contains(Raise, rules.Moves(t));
    }

    [Fact]
    public void PartnersFloresScoreThreeEach() =>
        Assert.Equal((6, 0), Scores(Play(Table(1, High, None, Low, "4H 5D 6D"), Flor, Flor)));

    [Theory]
    // The second seat has the lower Flor and speaks first.
    [InlineData(1, new[] { Flor, Flor, LetStand }, 6, 0)]
    [InlineData(1, new[] { Flor, GiveIn }, 0, 4)]
    [InlineData(1, new[] { Flor, Contraflor, GiveIn }, 4, 0)]
    [InlineData(1, new[] { Flor, Contraflor, Accept }, 6, 0)]
    [InlineData(2, new[] { Flor, Contraflor, Accept }, 9, 0)]
    [InlineData(1, new[] { Flor, Flor, Contraflor, Accept }, 6, 0)]
    [InlineData(1, new[] { Flor, Flor, Contraflor, GiveIn }, 0, 4)]
    [InlineData(1, new[] { Flor, Contraflor, Resto, GiveIn }, 0, 4)]
    [InlineData(1, new[] { Flor, Resto, GiveIn }, 4, 0)]
    public void Answers(int variant, int[] codes, int x, int o)
    {
        var t = Play(Table(variant, High, Low), codes);
        Assert.Equal((x, o), Scores(t));
        Assert.Equal((PlayCard, 1), (t.Stage, t.Turn));
    }

    [Fact]
    public void ContraflorAlResto_IsWhatTheLeaderNeeds_AndThreeForEachFlor()
    {
        var trailing = Table(1, High, Low);
        trailing.SetScore(0, 6); trailing.SetScore(1, 23);
        Assert.Equal((19, 23), Scores(Play(trailing, Flor, Resto, Accept)));

        var leading = Table(2, High, Low);
        leading.SetScore(0, 15); leading.SetScore(1, 3);
        Play(leading, Flor, Resto, Accept);
        Assert.Equal((CardRules.DealStage, 26), (leading.Stage, leading.Score(0)));
        // The game is over, and the Flor that won it lies on the table.
        Assert.Equal(Pack(High).Order(), leading.Table[4..7].Order());
    }

    [Fact]
    public void AFlorCanWinABestOfThreeGame()
    {
        var t = Table(3, High, None);
        t.SetScore(0, 28);
        Play(t, Flor);
        Assert.Equal(CardRules.DealStage, t.Stage);
        Assert.Equal(31, t.Score(0));
        Assert.Equal(1, t.Score(2));
        Assert.Equal(0, t.Score(3));
    }

    [Fact]
    public void EqualFloresGoToTheMano() => Assert.Equal((0, 6), Scores(Play(Table(1, High, "5C 6C 7C"), Flor, Flor, LetStand)));

    [Fact]
    public void InFours_TheOnesWhoSpokeAnswer_AndQuietFloresCountToo()
    {
        // Seats 2 and 4 (indices 1 and 3) are partners with a Flor each; the third seat raises before the last has spoken.
        var t = Play(Table(1, None, Low, High, "KH QH 4H"), Flor, Contraflor);
        Assert.Equal(1, t.Turn);
        Assert.Equal((9, 0), Scores(Play(t, Accept)));
        Assert.Equal((4, 0), Scores(Play(Table(1, None, Low, High, "KH QH 4H"), Flor, Contraflor, GiveIn)));
    }

    [Fact]
    public void TheFlorIsShownAtTheEndOfTheHand()
    {
        var t = Play(Table(1, High, None), Flor);
        Play(t, t.Hands[1][0], t.Hands[0][0]);
        while (t.Stage != CardRules.DealStage) Play(t, rules.Moves(t).First(c => c < CardTable.Cards));
        Assert.Equal(Pack(High).Order(), t.Table[4..7].Order());
    }

    [Fact]
    public void FaltaEnvidoGoesByParaguaysTwenty()
    {
        var t = Table(2, None, "4H 5D 7C");
        t.SetScore(0, 15);
        Assert.Equal(5, Play(t, Falta).Numbers[Offer]);
    }

    /// <summary>Plays a whole game and returns the side that won.</summary>
    private static int Game(int seed, int variant, int players, Difficulty even, Difficulty odd)
    {
        var rules = new TrucoRules(new Random(seed));
        var luck = new Random(seed + 1);
        var board = Dealt(rules, players, variant, seed);
        var t = Read(board);
        for (int n = 0; n < 5000; n++)
        {
            if (t.Score(0) >= Target(t)) return 0;
            if (t.Score(1) >= Target(t)) return 1;
            if (t.Stage == CardRules.DealStage)
            {
                t.Save(board);
                rules.ExecuteMove(board, CardRules.DealFrom + luck.Next(9000), CardTable.StockCell, (Player)(t.Turn + 1));
                t = Read(board);
                continue;
            }
            int code = rules.Decide(t, t.Turn % 2 == 0 ? even : odd, luck);
            Assert.Contains(code, rules.Moves(t));
            rules.Play(t, code);
        }
        throw new InvalidOperationException("The game didn't end.");
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(0, 4)]
    [InlineData(1, 2)]
    [InlineData(1, 4)]
    [InlineData(2, 2)]
    [InlineData(2, 4)]
    [InlineData(0, 6)]
    [InlineData(1, 6)]
    public void MediumBeatsEasyWithFlor(int variant, int players)
    {
        int won = Enumerable.Range(0, 200).Count(g => Game(g, variant, players, g % 2 == 0 ? Difficulty.Medium : Difficulty.Easy, g % 2 == 0 ? Difficulty.Easy : Difficulty.Medium) == g % 2);
        Assert.True(won >= 110, $"Medium won {won} of 200");
    }
}
