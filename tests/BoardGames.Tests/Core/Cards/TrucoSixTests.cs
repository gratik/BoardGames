using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Cards;
using static BoardGames.Tests.Core.Cards.CardTestKit;
using static BoardGames.App.Core.Services.Cards.TrucoRules;

namespace BoardGames.Tests.Core.Cards;

/// <summary>Truco for six: hands for everyone (redonda) between rounds of three duels (pica-pica). Seat 0 deals first.</summary>
public class TrucoSixTests
{
    private const string None = "4S 5H 7D", Low = "KC QC 4C", High = "5S 6S 7S"; // no Flor, one of 24 and one of 38
    private readonly TrucoRules rules = new(new Random(41));

    private CardTable Play(CardTable t, params int[] codes)
    {
        foreach (int code in codes)
        {
            Assert.Contains(code, rules.Moves(t));
            rules.Play(t, code);
        }
        return t;
    }

    private CardTable NextHand(CardTable t)
    {
        t.Stage = CardRules.DealStage;
        var board = Board(6, t.Variant);
        t.Save(board);
        rules.ExecuteMove(board, CardRules.DealFrom + 5, CardTable.StockCell, (Player)(t.Turn + 1));
        return Read(board);
    }

    /// <summary>The first redonda, or the given duel of the round after it, which seat 1 deals. Seats without a hand named hold nothing.</summary>
    private CardTable Table(int variant, int duel, params string[] hands)
    {
        var t = Read(Dealt(rules, 6, variant));
        for (int k = 0; k < duel; k++) t = NextHand(t);
        SetHands(t, hands);
        Array.Clear(t.Numbers, FlorHolders, 60 - FlorHolders);
        t.Numbers[Paid] = 0;
        (t.Stage, t.Turn) = (PlayCard, t.Leader);
        if (variant > 0) OpenFlor(t);
        return t;
    }

    private static int[] InPlay(CardTable t) => [.. Enumerable.Range(0, 6).Where(s => t.Hands[s].Count == 3)];

    [Fact]
    public void ARedondaThenThreeDuels_AndTheDealPassesAfterEach()
    {
        (int Dealer, int Duel, int Leader, int[] Seats)[] expected =
        [
            (0, 0, 1, [0, 1, 2, 3, 4, 5]),
            (1, 1, 2, [2, 5]), (1, 2, 3, [0, 3]), (1, 3, 4, [1, 4]),
            (2, 0, 3, [0, 1, 2, 3, 4, 5]),
            (3, 1, 4, [1, 4]), (3, 2, 5, [2, 5]), (3, 3, 0, [0, 3]),
            (4, 0, 5, [0, 1, 2, 3, 4, 5]),
        ];
        var t = Read(Dealt(rules, 6));
        foreach (var (dealer, duel, leader, seats) in expected)
        {
            Assert.Equal((dealer, duel, leader, leader), (t.Dealer, Duel(t), t.Leader, t.Turn));
            Assert.Equal(seats, InPlay(t));
            Assert.Equal(seats.Length, t.TrickSize);
            Assert.Equal(40 - 3 * seats.Length, t.Stock.Count);
            t = NextHand(t);
        }
    }

    [Fact]
    public void FromTwentyFiveOnlyRedondas_ButARoundBegunIsPlayedOut()
    {
        var t = NextHand(Read(Dealt(rules, 6)));
        t.SetScore(0, 25);
        int[] duels = new int[6];
        for (int k = 0; k < 6; k++) (t, duels[k]) = (NextHand(t), Duel(t));
        Assert.Equal([1, 2, 3, 0, 0, 0], duels);
    }

    [Fact]
    public void ADuelIsAHandForTwo()
    {
        var t = Table(0, 1, "", "", "7S 6S AC", "", "", "AS 4H 4D");
        Play(t, Envido, Accept); // 33 against 4
        Assert.Equal((2, 33), (t.Score(0), Told(t, Said, 2) - 1));
        Play(t, Raise, Accept);
        Play(t, C("7S"));
        Assert.Equal(5, t.Turn);
        Play(t, C("AS"));
        Assert.Equal(5, t.Turn);
        Play(t, C("4H"));
        Assert.Equal(2, t.Turn);
        Play(t, C("6S"), C("AC"), C("4D"));
        Assert.Equal((CardRules.DealStage, 4, 0), (t.Stage, t.Score(0), t.Score(1)));
    }

    [Fact]
    public void ARefusalEndsADuelAtOnce()
    {
        var t = Play(Table(0, 1, "", "", None, "", "", Low), Raise, Refuse);
        Assert.Equal((CardRules.DealStage, 1, 0), (t.Stage, t.Score(0), t.Score(1)));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    [InlineData(3, 4)]
    public void ThreeTiesGoToTheMano(int duel, int mano)
    {
        var hands = Enumerable.Repeat("", 6).ToArray();
        (hands[mano], hands[(mano + 3) % 6]) = ("4S 5S 6S", "4H 5H 6H");
        var t = Table(0, duel, hands);
        foreach (string card in new[] { "4S", "4H", "5S", "5H", "6S", "6H" }) Play(t, C(card));
        Assert.Equal((CardRules.DealStage, 1), (t.Stage, t.Score(mano % 2)));
    }

    [Fact]
    public void InARedonda_SixCardsMakeATrick()
    {
        // The first of two partners who tie leads on; opponents who tie leave the lead where it was.
        var t = Table(0, 0, "4S 4H 5S", "3S 3C 5H", "5C 6S 5D", "3H 2S 6H", "6D 3D 6C", "JS JH JD");
        Play(t, C("3S"), C("5C"), C("3H"), C("6D"), C("JS"), C("4S"));
        Assert.Equal((2, 1), (t.Numbers[Results], t.Turn));
        Play(t, C("3C"), C("6S"), C("2S"), C("3D"), C("JH"));
        Assert.Equal(1, t.Numbers[Tricks]);
        Play(t, C("4H"));
        // The second trick is tied, so the first decides the hand.
        Assert.Equal((0, CardRules.DealStage, 1), (t.Numbers[Results + 1], t.Stage, t.Score(1)));
    }

    [Fact]
    public void AllThreePartnersMustRefuse()
    {
        var t = Play(Table(0, 0, None, None, None, None, None, None), Raise);
        foreach (int seat in new[] { 2, 4, 0 })
        {
            Assert.Equal((Answer, seat), (t.Stage, t.Turn));
            Play(t, Refuse);
        }
        Assert.Equal((CardRules.DealStage, 1), (t.Stage, t.Score(1)));

        t = Play(Table(0, 0, None, None, None, None, None, None), Envido, Refuse, Refuse);
        Assert.Equal((Compare, 0), (t.Stage, t.Turn));
        Play(t, Refuse);
        Assert.Equal((PlayCard, 1, 1), (t.Stage, t.Turn, t.Score(1)));
    }

    [Fact]
    public void SixTellTheirEnvidoFromTheMano_AndTheProofLiesBesideTheTrick()
    {
        // From the mano 20, 25, 23, 33, 7, 27. Seat 4's side already leads with 25, so nobody else needs to speak.
        string[] hands = ["7H KH 4D", "KS QS 4C", "5D KD 4H", "3C KC 5H", "7S 6S 5C", "7D 6H 4S"];
        var t = Play(Table(0, 0, hands), Envido, Accept);
        Assert.Equal([21, 26, -1, -1, -1, -1], new[] { 1, 2, 3, 4, 5, 0 }.Select(s => Told(t, Said, s)));
        Assert.Equal((5, 33, 2), (t.Numbers[Best], t.Numbers[WinningValue], t.Score(0)));
        Assert.All(new[] { Tricks, Results, Results + 1, Results + 2, HandSide }, k => Assert.Equal(0, t.Numbers[k]));

        Play(t, Raise, Refuse, Refuse, Refuse);
        Assert.Equal(Pack("7S 6S").Order(), t.Table[6..8].Order());
        Assert.All(t.Table[..6], c => Assert.Equal(-1, c));
    }

    [Fact]
    public void TheFifthAndSixthSeatKeepWhatTheyTold()
    {
        // Both speak: seat 4 with 25, then seat 5 with 33. Saving and loading keeps it.
        var t = Play(Table(0, 0, "4H 5D 6C", "4S 5C 6H", "4D 5H 6S", "4C 5S 6D", "5S KS 7H", "7D 6D JC"), Envido, Accept);
        var board = Board(6);
        t.Save(board);
        t = Read(board);
        Assert.Equal((26, 34), (Told(t, Said, 4), Told(t, Said, 5)));
    }

    [Fact]
    public void ThreePartnersFloresScoreNine() =>
        Assert.Equal(9, Play(Table(1, 0, High, None, Low, "4H 5D JC", "4D 5D 6D", "JS QH 6C"), Flor, Flor, Flor).Score(0));

    [Fact]
    public void AFlorOnEachSideInTheLastSeats_IsToldAndShown()
    {
        var t = Play(Table(1, 0, None, "JS QH 6C", "JD QS 6H", "4H 5D JC", Low, High), Flor, Flor, LetStand);
        Assert.Equal((0, 6), (t.Score(0), t.Score(1)));
        Assert.Equal((25, 39), (Told(t, FlorTold, 4), Told(t, FlorTold, 5)));
        Assert.Equal(0, Duel(t));
        Play(t, Raise, Refuse, Refuse, Refuse);
        Assert.Equal(Pack(High).Order(), t.Table[6..9].Order());
    }

    [Fact]
    public void AFlorInADuel()
    {
        var t = Table(1, 1, "", "", None, "", "", High);
        Assert.Equal((FlorStage, 5), (t.Stage, t.Turn));
        Play(t, Flor);
        Assert.Equal((3, 1, 2), (t.Score(1), Duel(t), t.Turn));
    }

    [Fact]
    public void AGameWonInADuelEndsTheRound_AndTheNextGameStartsWithARedonda()
    {
        var t = Table(3, 2, None, "", "", Low.Replace("4C", "4H"), "", "");
        t.SetScore(0, 12);
        t.SetScore(1, 29);
        Play(t, Raise, Refuse); // seat 3 leads
        Assert.Equal((30, 1), (t.Score(1), t.Score(3)));
        t = NextHand(t);
        Assert.Equal((0, 0, 0, 1), (t.Score(0), t.Score(1), t.Score(2), t.Score(3)));
        Assert.Equal((0, 2), (Duel(t), t.Dealer));
        Assert.Equal([1, 2, 3], new[] { t = NextHand(t), t = NextHand(t), t = NextHand(t) }.Select(Duel));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void DecisionsIgnoreOtherHandsAndStock(int duel)
    {
        var t = Read(Dealt(rules, 6));
        for (int k = 0; k < duel; k++) t = NextHand(t);
        Play(t, Raise, Envido);
        var copy = t.Clone();
        copy.Stock.Clear();
        for (int s = 0; s < 6; s++) if (s != t.Turn) copy.Hands[s].Clear();
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
            for (int seed = 0; seed < 15; seed++)
                Assert.Equal(rules.Decide(t, level, new Random(seed)), rules.Decide(copy, level, new Random(seed)));
    }

    [Fact]
    public void ParaguaysRulesAreForTwoOrFour()
    {
        var info = GameCatalog.All.Single(g => g.Type == GameType.Truco);
        Assert.Equal([2, 4], info.PlayerCountsFor(2));
        Assert.All(new[] { 0, 1, 3 }, v => Assert.Equal([2, 4, 6], info.PlayerCountsFor(v)));
    }
}
