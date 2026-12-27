using System.Linq;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Cards;
using static BoardGames.Tests.Core.Cards.CardTestKit;

namespace BoardGames.Tests.Core.Cards;

/// <summary>Jass, Five Hundred and Tarok.</summary>
public class TrumpAuctionTests
{
    private static void Call(CardRules rules, Board board, int code) =>
        rules.ExecuteMove(board, CardRules.CodeFrom + code, 0, (Player)(Read(board).Turn + 1));

    private static void PlayCard(CardRules rules, Board board, int card)
    {
        var t = Read(board);
        rules.Play(t, card);
        t.Save(board);
    }

    // ── Jass ────────────────────────────────────────────────────────

    [Theory]
    [InlineData(1)]
    [InlineData(JassRules.Obenabe)]
    [InlineData(JassRules.Undenufe)]
    public void Jass_APackIsWorth152(int contract)
    {
        int[] ranks = [1, 6, 7, 8, 9, 10, 11, 12, 13];
        Assert.Equal(152, Enumerable.Range(0, 4).Sum(s => ranks.Sum(r => JassRules.CardPoints(contract, Card.Of(s, r)))));
    }

    [Fact]
    public void Jass_Melds()
    {
        Assert.Equal([20], JassRules.Melds(Pack("6S 7S 8S TS"), 0).Select(m => m.Points));
        Assert.Equal([150], JassRules.Melds(Pack("9H TH JH QH KH AH"), 0).Select(m => m.Points));
        Assert.Equal([200], JassRules.Melds(Pack("JS JH JD JC"), 0).Select(m => m.Points));
        Assert.Empty(JassRules.Melds(Pack("8S 8H 8D 8C AS 6S"), 0));
        // Fours of a kind beat a run of five, and among equal runs the one in trumps wins.
        Assert.True(JassRules.Melds(Pack("QS QH QD QC"), 0)[0].Key > JassRules.Melds(Pack("TS JS QS KS AS"), 0)[0].Key);
        Assert.True(JassRules.Melds(Pack("6H 7H 8H"), 1)[0].Key > JassRules.Melds(Pack("6S 7S 8S"), 1)[0].Key);
        Assert.True(JassRules.Melds(Pack("6S 7S 8S"), JassRules.Undenufe)[0].Key > JassRules.Melds(Pack("QH KH AH"), JassRules.Undenufe)[0].Key);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Jass_FirstCardCarriesPrivateChoice(bool quiet)
    {
        var rules = new JassRules();
        var board = Board(4);
        var deal = Assert.Single(rules.GetActions(board, Player.X));
        rules.ExecuteMove(board, deal.From, deal.To, Player.X);
        Arrange(board, t => SetHands(t, "6S 7S 8S 9H QH QC JS 8C TC", "9D TD JD QD AS AH 6C 8H KC",
            "7D KS KH AC 9C TH 6H 8D QS", "KD 9S AD TS 6D 7H JH 7C JC"));
        Call(rules, board, JassRules.NameGame + 1);
        Assert.True(JassRules.CanKeepQuiet(Read(board)));
        Assert.Equal(0, Read(board).Score(1));
        var before = board.Clone();
        int from = CardTable.HandCell(1, 0), to = CardTable.TableCell(1);
        rules.ExecuteMove(board, from + (quiet ? JassRules.SilentFrom : 0), to, Player.O);
        Assert.Equal(rules.Describe(before, board, from, to, Player.O),
            rules.Describe(before, board, from + JassRules.SilentFrom, to, Player.O));
        for (int i = 0; i < 3; i++)
        {
            var table = Read(board);
            PlayCard(rules, board, rules.Legal(table)[0]);
        }
        var result = Read(board);
        Assert.Equal(quiet ? 40 : 0, result.Score(0));
        Assert.Equal(quiet ? 0 : 100, result.Score(1));
        Assert.False(JassRules.CanKeepQuiet(result));
        Assert.Empty(rules.GetValidDestinations(board, CardTable.HandCell(result.Turn, 0) + JassRules.SilentFrom, (Player)(result.Turn + 1)));
    }

    [Fact]
    public void Jass_LegacyDealStillScoresAtContract()
    {
        var rules = new JassRules();
        var board = JassWith(rules, 1, "6S 7S 8S", "9D TD JD QD", "6C 7C 8C", "KC AC");
        Assert.False(JassRules.PrivateWeis(board));
        Assert.Equal(100, Read(board).Score(1));
    }

    [Fact]
    public void Jass_ComputersFinishWithDeferredWeis()
    {
        var rules = new JassRules(new System.Random(7));
        var board = Board(4, 1);
        for (int i = 0; rules.CheckResult(board) == GameResult.InProgress; i++)
        {
            Assert.True(i < 10000);
            var player = (Player)(Read(board).Turn + 1);
            int move = rules.ChooseAiMove(board, player, Difficulty.Medium)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, player);
            Assert.True(JassRules.PrivateWeis(board));
        }
    }

    private static Board JassWith(JassRules rules, int contract, params string[] hands)
    {
        var board = Dealt(rules, 4);
        Arrange(board, t => SetHands(t, hands));
        Call(rules, board, JassRules.NameGame + contract); // seat 1 names, and leads
        return board;
    }

    [Fact]
    public void Jass_YouMayTrumpWhenAbleToFollow_ButNotUnderATrump()
    {
        var rules = new JassRules();
        var board = JassWith(rules, 1, "8C 9C", "AS 6C", "7S 9H", "KS TH JH 6D");
        PlayCard(rules, board, C("AS"));
        Assert.Equal(Pack("7S 9H").Order(), rules.Legal(Read(board)).Order());
        PlayCard(rules, board, C("9H"));
        Assert.Equal(Pack("KS JH").Order(), rules.Legal(Read(board)).Order());
    }

    [Fact]
    public void Jass_ALoneTrumpJackIsNotForcedOut()
    {
        var rules = new JassRules();
        var board = JassWith(rules, 1, "8C 9C", "AH 6C", "JH 9S", "KH TS");
        PlayCard(rules, board, C("AH"));
        Assert.Equal(2, rules.Legal(Read(board)).Count);
        PlayCard(rules, board, C("9S"));
        Assert.Equal([C("KH")], rules.Legal(Read(board)));
    }

    [Fact]
    public void Jass_OnlyTheSideWithTheBestWeisScores_TimesTheContract()
    {
        var rules = new JassRules();
        var board = JassWith(rules, 1, "6S 7S 8S", "9D TD JD QD", "6C 7C 8C", "KC AC");
        var t = Read(board);
        Assert.Equal((0, 100), (t.Score(0), t.Score(1)));
    }

    [Fact]
    public void Jass_PushingLeavesTheChoiceToThePartner_ButTheFirstPlayerLeads()
    {
        var rules = new JassRules();
        var board = Dealt(rules, 4);
        Call(rules, board, JassRules.Push);
        var t = Read(board);
        Assert.Equal(3, t.Turn);
        Assert.DoesNotContain(JassRules.Push, rules.Moves(t));
        Call(rules, board, JassRules.NameGame);
        Assert.Equal(1, Read(board).Turn);
    }

    // ── Five Hundred ────────────────────────────────────────────────

    private static int Bid(int tricks, int suit) => FiveHundredRules.SuitBid + tricks * 5 + System.Array.IndexOf(FiveHundredRules.BidSuits, suit);

    [Theory]
    [InlineData(6, 0, 40)]
    [InlineData(6, 4, 120)]
    [InlineData(7, 0, 140)]
    [InlineData(8, 1, 300)]
    [InlineData(10, 4, 520)]
    public void FiveHundred_BidValues(int tricks, int suit, int worth) => Assert.Equal(worth, FiveHundredRules.Worth(Bid(tricks, suit)));

    [Fact]
    public void FiveHundred_MisereNeedsABidOfSeven_AndEightBeatsIt()
    {
        var rules = new FiveHundredRules();
        var board = Dealt(rules, 4);
        Assert.DoesNotContain(FiveHundredRules.Misere, rules.Moves(Read(board)));
        Call(rules, board, Bid(7, 4));
        Assert.Contains(FiveHundredRules.Misere, rules.Moves(Read(board)));
        Call(rules, board, FiveHundredRules.Misere);
        var moves = rules.Moves(Read(board));
        Assert.Contains(Bid(8, 0), moves);
        Assert.DoesNotContain(Bid(7, 4), moves);
        Assert.Contains(FiveHundredRules.OpenMisere, moves);
    }

    private static Board Contracted(FiveHundredRules rules, int bid)
    {
        var board = Dealt(rules, 4);
        Call(rules, board, bid);
        for (int k = 0; k < 3; k++) Call(rules, board, SoloRules.Pass);
        for (int k = 0; k < 3; k++) rules.ExecuteMove(board, CardTable.HandCell(1, 0), CardTable.StockCell, Player.O);
        return board;
    }

    [Fact]
    public void FiveHundred_BowersAndTheJokerAreTheTopTrumps()
    {
        var rules = new FiveHundredRules();
        var t = Read(Contracted(rules, Bid(6, 1)));
        Assert.Equal((TrickRules.PlayStage, 1, 10), (t.Stage, t.Turn, t.Hands[1].Count));
        Assert.True(rules.Beats(t, C("JD"), C("AH")));
        Assert.True(rules.Beats(t, C("JH"), C("JD")));
        Assert.True(rules.Beats(t, FiveHundredRules.Joker, C("JH")));
        Assert.False(rules.Beats(t, C("JS"), C("AH")));
    }

    [Fact]
    public void FiveHundred_InMisereThePartnerSitsOut()
    {
        var rules = new FiveHundredRules();
        var board = Contracted(rules, FiveHundredRules.OpenMisere);
        Arrange(board, t => SetHands(t, "9S 9H", "5S 4H", "7S 7H", "8S 8H"));
        PlayCard(rules, board, C("5S"));
        Assert.Equal(2, Read(board).Turn);
        PlayCard(rules, board, C("7S"));
        Assert.Equal(0, Read(board).Turn);
        PlayCard(rules, board, C("9S"));
        var t = Read(board);
        Assert.Equal((0, 2), (t.Turn, t.Open));
        PlayCard(rules, board, C("9H")); PlayCard(rules, board, C("4H")); PlayCard(rules, board, C("7H"));
        t = Read(board);
        Assert.Equal((0, 500), (t.Score(0), t.Score(1)));
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));
    }

    [Fact]
    public void FiveHundred_WithoutTrumps_TheJokerIsLedForASuitNotYetLed()
    {
        var rules = new FiveHundredRules();
        var board = Contracted(rules, Bid(6, 4));
        Arrange(board, t => { SetHands(t, "9S 9H 9D", "AS 4H", "7S 7H 7D", "8S 8H 8D"); t.Hands[1].Add(FiveHundredRules.Joker); });
        foreach (string card in new[] { "AS", "7S", "8S", "9S" }) PlayCard(rules, board, C(card));
        var moves = rules.Moves(Read(board));
        Assert.Contains(FiveHundredRules.LeadJoker + 1, moves);
        Assert.DoesNotContain(FiveHundredRules.LeadJoker, moves);
        Assert.DoesNotContain(FiveHundredRules.Joker, moves);
        PlayCard(rules, board, FiveHundredRules.LeadJoker + 1);
        Assert.Equal([C("7H")], rules.Legal(Read(board)));
    }

    // ── Tarok ───────────────────────────────────────────────────────

    private const int I = CardWords.FirstTarot;

    [Fact]
    public void Tarok_ThePackIsWorth70()
    {
        var rules = new TarokRules();
        var t = Read(Dealt(rules, 3));
        var all = t.Hands.SelectMany(h => h).Concat(t.Stock).ToList();
        Assert.Equal((54, 210), (all.Distinct().Count(), all.Sum(c => rules.Points(t, c))));
        Assert.True(rules.Beats(t, C("AH"), C("4H"))); // the red plain cards run backwards
        Assert.True(rules.Beats(t, CardWords.FirstKnight, C("JS")));
        Assert.True(rules.Beats(t, C("QS"), CardWords.FirstKnight));
    }

    [Fact]
    public void Tarok_AnEarlierPlayerMayMatchALaterBid()
    {
        var rules = new TarokRules();
        var board = Dealt(rules, 3); // seat 1 speaks first, then 2, then the dealer
        Call(rules, board, SoloRules.Pass + TarokRules.Three);
        Assert.DoesNotContain(SoloRules.Pass + TarokRules.Three, rules.Moves(Read(board)));
        Call(rules, board, SoloRules.Pass + TarokRules.Two);
        Call(rules, board, SoloRules.Pass);
        Assert.Equal(1, Read(board).Turn);
        Assert.Contains(SoloRules.Pass + TarokRules.Two, rules.Moves(Read(board)));
        Call(rules, board, SoloRules.Pass);
        var t = Read(board);
        Assert.Equal((TarokRules.PickStage, 2, 3), (t.Stage, t.Turn, rules.Moves(t).Count));
        Call(rules, board, TarokRules.PickSet + 1);
        t = Read(board);
        Assert.Equal((SoloRules.BuryStage, 18), (t.Stage, t.Hands[2].Count));
        for (int k = 0; k < 2; k++) PlayCard(rules, board, rules.Moves(Read(board))[0]);
        for (int k = 0; k < 3; k++) Call(rules, board, TarokRules.Done); // nobody announces anything
        t = Read(board);
        Assert.Equal((TrickRules.PlayStage, 1, 16), (t.Stage, t.Turn, t.Hands[2].Count));
    }

    [Fact]
    public void Tarok_ThePagatWinsWhenFoolMondAndPagatMeet()
    {
        var rules = new TarokRules();
        var board = Dealt(rules, 3);
        for (int k = 0; k < 2; k++) Call(rules, board, SoloRules.Pass);
        Call(rules, board, SoloRules.Pass + TarokRules.Without); // the dealer plays alone, and leads
        for (int k = 0; k < 3; k++) Call(rules, board, TarokRules.Done); // nobody doubles it
        Arrange(board, t =>
        {
            for (int s = 0; s < 3; s++) t.Hands[s].Clear();
            t.Hands[0].AddRange([I + 20, C("7S")]); t.Hands[1].AddRange([I, C("8S")]); t.Hands[2].AddRange([I + 21, C("9S")]);
        });
        PlayCard(rules, board, TarokRules.Mond); PlayCard(rules, board, TarokRules.Pagat); PlayCard(rules, board, TarokRules.Skis);
        var t = Read(board);
        Assert.Equal((1, -21), (t.Turn, t.Score(0)));
    }

    [Fact]
    public void Tarok_InKlopYouMustBeatTheTrick_AndKeepThePagat()
    {
        var rules = new TarokRules();
        var board = Dealt(rules, 3);
        for (int k = 0; k < 3; k++) Call(rules, board, SoloRules.Pass);
        Arrange(board, t =>
        {
            for (int s = 0; s < 3; s++) t.Hands[s].Clear();
            t.Hands[1].AddRange([C("9S"), C("7H")]); t.Hands[2].AddRange([C("7S"), C("JS"), I]); t.Hands[0].AddRange([I, I + 4, C("3H")]);
        });
        PlayCard(rules, board, C("9S"));
        Assert.Equal([C("JS")], rules.Legal(Read(board)));
        PlayCard(rules, board, C("JS"));
        Assert.Equal([I + 4], rules.Legal(Read(board)));
    }
}
