using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Services.Cards;
using static BoardGames.Tests.Core.Cards.CardTestKit;

namespace BoardGames.Tests.Core.Cards;

/// <summary>Okey and Remi pe tablă: finished hands, the wild tiles, taking discards, and what a finish pays.</summary>
public class RackRummyTests
{
    /// <summary>Tiles written as "k1 r13 *": the colour (k black, r red, y yellow, b blue) and number, or a tile without one.</summary>
    private static List<int> T(string text) => text.Split(' ').Select(s => s == "*" ? RackRummyRules.Joker : "kryb".IndexOf(s[0]) * 13 + int.Parse(s[1..]) - 1).ToList();

    [Theory]
    [InlineData("k1 k2 k3 r5 y5 b5 r7 r8 r9 r10 k11 r11 y11 b11", 0, true)]
    [InlineData("k12 k13 k1 r5 y5 b5 r7 r8 r9 r10 k11 r11 y11 b11", 0, true)]  // the 1 after 13
    [InlineData("k13 k1 k2 r5 y5 b5 r7 r8 r9 r10 k11 r11 y11 b11", 0, false)]  // but not in between
    [InlineData("k1 k2 k3 r5 r5 b5 r7 r8 r9 r10 k11 r11 y11 b11", 0, false)]   // a set needs different colours
    [InlineData("k1 k3 r5 y5 b5 r7 r8 r9 r10 k11 r11 y11 b11", 1, true)]       // wild in a gap
    [InlineData("k1 k2 k3 r5 y5 b5 r7 r8 r9 r10 k11 r11 y11", 1, true)]        // or on the end
    [InlineData("k3 r3 y3 k3 r3 b3 k4 k5 k6 k7 k8 k9 k10 k11", 0, true)]
    [InlineData("k1 r1 y1 k1 k2 k3 k11 k12 k13 k1 r2 r3 r4 r5", 0, true)]
    public void Fits_FindsSetsAndRuns(string tiles, int wild, bool fits) => Assert.Equal(fits, TileMelds.Fits(T(tiles), wild));

    [Theory]
    [InlineData("k1 k1 r2 r2 y3 y3 b4 b4 k5 k5 r6 r6 y7 y7", 0, 0)]
    [InlineData("k1 k1 r2 r2 y3 y3 b4 b4 k5 k5 r6 r6 y7", 1, 0)]
    [InlineData("k1 k1 r2 r2 y3 y3 b4 b4 k5 k5 r6 r6 y7 y9", 0, 1)]
    [InlineData("k1 k2 k3 r5 y5 b5 r7 r8 r9 r10 k11 r11 y11 b9", 0, 1)]
    [InlineData("k1 k2 k3 r5 y5 b5 r7 r8 r9 r10 k11 r11 b2 b9", 0, 2)]
    public void Distance_CountsTheTilesToExchange(string tiles, int wild, int distance) => Assert.Equal(distance, TileMelds.Distance(T(tiles), wild));

    private static CardTable Table(Board board, string hand, string turned = "r4") => Read(Arrange(board, t =>
    {
        t.Turned = T(turned)[0];
        t.Hands[t.Turn].Clear();
        t.Hands[t.Turn].AddRange(T(hand));
    }));

    [Fact]
    public void Okey_TheTileAfterTheTurnedOneIsWild_AndTheStarStandsForIt()
    {
        var rules = new OkeyRules();
        var t = Table(Dealt(rules, 4), "k1 k2 k3 r5 y6 b6 * r6 r7 r8 k11 r11 y11 b11 b1");
        Assert.True(rules.IsWild(t, T("r5")[0]));
        Assert.False(rules.IsWild(t, RackRummyRules.Joker));
        // The star is the red 5 of a run, and the real red 5 a wild 6 in the set.
        Assert.Equal(T("b1")[0], rules.Finisher(t));
        t.Turned = T("y13")[0];
        Assert.Equal(T("y1")[0], OkeyRules.Okey(t));
    }

    [Theory]
    [InlineData("k1 k2 k3 r7 y7 b7 r8 r9 r10 r11 k12 r12 y12 b12 b1", 0, 18)]
    [InlineData("k1 k1 r2 r2 y3 y3 b4 b4 k6 k6 r7 r7 y8 y8 b1", 0, 16)]
    [InlineData("k1 k2 k3 r7 y7 b7 r8 r9 r10 r11 k12 r12 y12 b12 r5", 0, 16)] // the okey goes last
    [InlineData("k1 k2 k3 k4 k5 k6 k7 k8 k9 k10 k11 k12 k13 k1 b1", 2, 16)]
    public void Okey_AFinishCostsTheOthers(string hand, int variant, int left)
    {
        var rules = new OkeyRules();
        var board = Dealt(rules, 4, variant);
        var t = Table(board, hand);
        int seat = t.Turn;
        var finish = rules.GetActions(board, (Player)(seat + 1)).Single(a => a.Primary);
        rules.ExecuteMove(board, finish.From, finish.To, (Player)(seat + 1));
        t = Read(board);
        Assert.Equal(20, t.Score(seat));
        Assert.Equal(left, t.Score((seat + 1) % 4));
        Assert.Equal(CardRules.DealStage, t.Stage);
    }

    [Fact]
    public void Turns_TheFirstPlayerDiscardsAndTheNextMayTakeIt()
    {
        var rules = new OkeyRules();
        var board = Dealt(rules, 2);
        Assert.Equal((15, 14, 76), (Read(board).Hands[1].Count, Read(board).Hands[0].Count, Read(board).Stock.Count));
        var t = Table(board, "k1 k2 k3 r7 y7 b7 r8 r9 r10 k12 r12 y12 b2 b2 b9");
        int second = CardTable.HandCell(1, t.Hands[1].LastIndexOf(T("b2")[0]));
        Assert.Contains(second, rules.GetAvailableMoves(board, Player.O)); // either of two alike can be clicked
        rules.ExecuteMove(board, second, CardTable.TableCell(1), Player.O);
        t = Read(board);
        Assert.Single(t.Hands[1], T("b2")[0]);
        Assert.Contains(RackRummyRules.TakeDiscard, rules.Moves(t));
        rules.Play(t, RackRummyRules.TakeDiscard);
        Assert.Equal((15, -1), (t.Hands[0].Count, t.Table[1]));
    }

    [Theory]
    [InlineData("k1 k2 k3 r5 y5 b5 r7 r8 r9 r10 k11 r11 y11 b11 b1", 250)]
    [InlineData("k1 * k3 r5 y5 b5 r7 r8 r9 r10 k11 r11 y11 b11 b1", 200)]
    [InlineData("k1 k2 k3 r5 y5 b5 r7 r8 r9 r10 k11 r11 y11 b11 *", 500)]
    [InlineData("k1 k2 k3 k5 k6 k7 r7 r8 r9 r10 r11 k11 k12 k13 b1", 500)]
    [InlineData("k1 k2 k3 r5 y5 b5 r6 y6 b6 k7 r7 y7 b7 k4 b9", 500)]
    [InlineData("k1 k1 r2 r2 y3 y3 b4 b4 k6 k6 r7 r7 y8 y8 b1", 1000)]
    [InlineData("k1 r2 y3 b4 k5 r6 y7 b8 k9 r10 y11 b12 k13 r1 b1", 250)]
    [InlineData("k1 k2 k3 k4 k5 k6 k7 k8 k9 k10 k11 * k13 k1 b1", 900)]
    public void Remi_FinerHandsPayMore(string hand, int points)
    {
        var rules = new RemiRules();
        var board = Dealt(rules, 3);
        var t = Table(board, hand);
        int seat = t.Turn;
        rules.Play(t, RackRummyRules.Finish + rules.Finisher(t));
        Assert.Equal((2 * points, -points), (t.Score(seat), t.Score((seat + 1) % 3)));
    }

    [Fact]
    public void Remi_ShowingTheTwinOfTheAtuPaysOnce()
    {
        var rules = new RemiRules();
        var t = Table(Dealt(rules, 2), "k1 k2 k3 r4 y5 b5 r7 r8 r9 r10 k11 r11 y12 b13 b1");
        Assert.Contains(RackRummyRules.Show, rules.Moves(t));
        rules.Play(t, RackRummyRules.Show);
        Assert.Equal((100, -100), (t.Score(1), t.Score(0)));
        Assert.DoesNotContain(RackRummyRules.Show, rules.Moves(t));
    }

    [Fact]
    public void Okey_PartnersShareOneScore()
    {
        var rules = new OkeyRules();
        var board = Dealt(rules, 4, 3);
        var t = Table(board, "k1 k2 k3 r7 y7 b7 r8 r9 r10 r11 k12 r12 y12 b12 b1");
        int seat = t.Turn;
        for (int s = 0; s < 4; s++) t.SetScore(s, s % 2 == seat % 2 ? 20 : 2);
        rules.Play(t, RackRummyRules.Finish + rules.Finisher(t));
        Assert.Equal((20, 0, 0), (t.Score((seat + 2) % 4), t.Score((seat + 1) % 4), t.Score((seat + 3) % 4)));
        t.Save(board);
        Assert.Equal(((Player)(seat % 2 + 1)).WinFor(), rules.CheckResult(board));
        Assert.True(rules.ArePartners(board, Player.X, (Player)3));
        Assert.False(rules.ArePartners(Dealt(rules, 3, 3), Player.X, (Player)3));
    }

    [Fact]
    public void Okey_PlayersWithoutPointsLeave_AndTheRestGoOn()
    {
        var rules = new OkeyRules();
        var board = Dealt(rules, 4, 4);
        var t = Table(board, "k1 k2 k3 r7 y7 b7 r8 r9 r10 r11 k12 r12 y12 b12 b1");
        int seat = t.Turn, next = (seat + 1) % 4;
        t.SetScore(next, 1);
        rules.Play(t, RackRummyRules.Finish + rules.Finisher(t));
        t.Save(board);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        var dealer = (Player)(t.Turn + 1);
        var deal = rules.GetActions(board, dealer).Single();
        rules.ExecuteMove(board, deal.From, deal.To, dealer);
        t = Read(board);
        Assert.Empty(t.Hands[next]);
        Assert.Equal(43, t.Hands.Sum(h => h.Count));
        Assert.NotEqual(next, t.Turn);
        rules.Play(t, t.Hands[t.Turn][0]);
        Assert.NotEqual(next, t.Turn);
        Assert.True(RackRummyRules.Offered(t) >= 0); // from the player before, past the empty chair
        // Down to the last one with points.
        for (int s = 0; s < 4; s++) t.SetScore(s, s == seat ? 5 : 0);
        t.Stage = CardRules.DealStage;
        t.Save(board);
        Assert.Equal(((Player)(seat + 1)).WinFor(), rules.CheckResult(board));
    }

    [Theory]
    [InlineData("k8 k8 r8 r8 y8 y8 b8 b8 k1 r3 y5 b9 k12 r13 b2", 1000)]
    [InlineData("k8 k8 r8 r8 y8 y8 b8 * k1 r3 y5 b9 k12 r13 b2", 900)]
    [InlineData("k8 k8 r8 r8 y8 y8 b8 b8 k1 r3 y5 b9 k12 r13 *", 1000)]
    public void Remi_EightOfANumberPayWhateverTheRest(string hand, int points)
    {
        var rules = new RemiRules();
        var t = Table(Dealt(rules, 3), hand);
        int seat = t.Turn;
        rules.Play(t, RackRummyRules.Finish + rules.Finisher(t));
        Assert.Equal(2 * points, t.Score(seat));
    }

    [Fact]
    public void Remi_ThreeDoublesMayCallTheDealOff_BeforeTheFirstDiscard()
    {
        var rules = new RemiRules();
        var board = Dealt(rules, 3);
        var t = Table(board, "k1 k1 r3 r3 y5 y5 b9 k12 r13 b2 k7 r9 y11 b4 k10");
        int dealer = t.Dealer, seat = t.Turn;
        Assert.Contains(RackRummyRules.CallOff, rules.Moves(t));
        var played = t.Clone();
        rules.Play(t, RackRummyRules.CallOff);
        Assert.Equal((CardRules.DealStage, dealer, 0), (t.Stage, t.Turn, t.Score(seat)));
        // Not with a pair the joker makes, nor once a tile has been discarded.
        Assert.DoesNotContain(RackRummyRules.CallOff, rules.Moves(Table(Dealt(rules, 3), "k1 k1 r3 r3 y5 * b9 k12 r13 b2 k7 r9 y11 b4 k10")));
        rules.Play(played, played.Hands[seat][14]);
        played.Turn = seat;
        Assert.DoesNotContain(RackRummyRules.CallOff, rules.Moves(played));
    }

    [Theory]
    [InlineData("k5", true)]
    [InlineData("r6", false)]
    public void Remi_TheThirdDoubleMustComeFromTheStock(string drawn, bool may)
    {
        var rules = new RemiRules();
        var t = Table(Dealt(rules, 3), "k1 k1 r3 r3 k5 b9 k12 r13 b2 k7 r9 y11 b4 k10");
        t.Stage = RackRummyRules.DrawStage;
        t.Stock[^1] = T(drawn)[0];
        t.Table[(t.Turn + 2) % 3] = T("k5")[0];
        var taking = t.Clone();
        rules.Play(t, RackRummyRules.Draw);
        Assert.Equal(may, rules.Moves(t).Contains(RackRummyRules.CallOff));
        rules.Play(taking, RackRummyRules.TakeDiscard);
        Assert.DoesNotContain(RackRummyRules.CallOff, rules.Moves(taking));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(true, 4)]
    [InlineData(false, 2)]
    public void AGameBetweenEasyPlayersEnds(bool okey, int players)
    {
        CardRules rules = okey ? new OkeyRules(new Random(3)) : new RemiRules(new Random(3));
        var board = CardTestKit.Board(players, okey ? 1 : 0);
        rules.InitializeBoard(board);
        int n = 0;
        for (; n < 6000; n++)
        {
            var player = (Player)(CardTable.Load(board).Turn + 1);
            if (rules.CheckResult(board, player) != GameResult.InProgress) break;
            int move = rules.ChooseAiMove(board, player, Difficulty.Easy)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, player);
        }
        Assert.True(n < 6000, "The game was still going after 6,000 moves.");
    }
}
