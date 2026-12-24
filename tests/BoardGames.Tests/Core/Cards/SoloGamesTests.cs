using System;
using System.Linq;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Cards;
using static BoardGames.Tests.Core.Cards.CardTestKit;

namespace BoardGames.Tests.Core.Cards;

/// <summary>Zole, Skat and Mariáš: one player alone against two.</summary>
public class SoloGamesTests
{
    private static void Call(CardRules rules, Board board, int code)
    {
        var t = Read(board);
        rules.ExecuteMove(board, CardRules.CodeFrom + code, 0, (Player)(t.Turn + 1));
    }

    // ── Zole ────────────────────────────────────────────────────────

    [Theory]
    [InlineData(ZoleRules.Ordinary, 61, 5, 1)]
    [InlineData(ZoleRules.Ordinary, 91, 6, 2)]
    [InlineData(ZoleRules.Ordinary, 120, 8, 3)]
    [InlineData(ZoleRules.Ordinary, 60, 4, -2)]
    [InlineData(ZoleRules.Ordinary, 30, 2, -3)]
    [InlineData(ZoleRules.Ordinary, 11, 0, -4)]
    [InlineData(ZoleRules.Zole, 61, 5, 4)]
    [InlineData(ZoleRules.Zole, 60, 4, -5)]
    public void Zole_Stakes(int contract, int points, int tricks, int stake) => Assert.Equal(stake, ZoleRules.Stake(contract, points, tricks));

    [Fact]
    public void Zole_QueensAndJacksAreTrumps_AboveTheDiamonds()
    {
        var rules = new ZoleRules();
        var t = Read(Dealt(rules, 3));
        Assert.All(t.Hands, h => Assert.Equal(8, h.Count));
        Assert.Equal(2, t.Stock.Count);
        Assert.True(rules.Beats(t, C("QC"), C("QS")));
        Assert.True(rules.Beats(t, C("JD"), C("AD")));
        Assert.True(rules.Beats(t, C("7D"), C("AS")));
        Assert.False(rules.Beats(t, C("AH"), C("9S")));
    }

    [Fact]
    public void Zole_TheTalonIsTakenUp_AndTwoCardsBuried()
    {
        var rules = new ZoleRules();
        var board = Dealt(rules, 3);
        Call(rules, board, SoloRules.Pass);
        Call(rules, board, SoloRules.Pass + ZoleRules.Ordinary);
        Assert.Contains(Call2(rules, board), new[] { SoloRules.Pass });
        var t = Read(board);
        Assert.Equal((SoloRules.BuryStage, 2, 10), (t.Stage, t.Turn, t.Hands[2].Count));
        for (int k = 0; k < 2; k++) rules.ExecuteMove(board, CardTable.HandCell(2, 0), CardTable.StockCell, Player.P3);
        t = Read(board);
        Assert.Equal((TrickRules.PlayStage, 1, 8, 2), (t.Stage, t.Turn, t.Hands[2].Count, t.Stock.Count));
    }

    private static int Call2(CardRules rules, Board board) { Call(rules, board, SoloRules.Pass); return SoloRules.Pass; }

    // ── Skat ────────────────────────────────────────────────────────

    [Theory]
    [InlineData(4, false, 0, 1, 18, 61, 6, 24)]   // clubs, with one, game two
    [InlineData(4, false, 0, 1, 18, 60, 6, -48)]
    [InlineData(4, false, 0, 1, 27, 70, 6, -72)]  // overbid: the next multiple of 12 is 36
    [InlineData(1, true, 0, 2, 18, 95, 8, 55)]    // spades, with two, game three, hand four, schneider five
    [InlineData(5, true, 3, 4, 18, 120, 10, 264)] // the highest game there is
    [InlineData(5, false, 0, 2, 18, 25, 2, -192)] // schneider against the lone player
    [InlineData(6, false, 0, 0, 23, 0, 0, 23)]
    [InlineData(6, false, 0, 0, 24, 0, 0, -46)]
    [InlineData(7, true, 0, 0, 23, 0, 0, 59)]
    public void Skat_Values(int game, bool hand, int announced, int matadors, int bid, int points, int tricks, int score) =>
        Assert.Equal(score, SkatRules.Score(game, hand, announced, matadors, bid, points, tricks));

    [Fact]
    public void Skat_MatadorsCountWithOrWithout()
    {
        Assert.Equal(1, SkatRules.Matadors(Pack("JC JH AS"), 1));
        Assert.Equal(2, SkatRules.Matadors(Pack("JH AS"), 1));
        Assert.Equal(6, SkatRules.Matadors(Pack("JC JS JH JD AS TS QS"), 1));
        Assert.Equal(4, SkatRules.Matadors(Pack("JC JS JH JD AS"), SkatRules.Grand));
    }

    [Fact]
    public void Skat_MiddlehandBidsToForehand_ThenTheDealer()
    {
        var rules = new SkatRules();
        var board = Dealt(rules, 3); // X deals: O is forehand, player 3 middlehand
        Assert.Equal(2, Read(board).Turn);
        Call(rules, board, SkatRules.Raise); // 18
        Call(rules, board, SkatRules.Yes);
        Call(rules, board, SkatRules.Raise); // 20
        Call(rules, board, SoloRules.Pass);  // forehand is out
        Assert.Equal(0, Read(board).Turn);
        Call(rules, board, SoloRules.Pass);
        var t = Read(board);
        Assert.Equal((SkatRules.SkatStage, 2, 2), (t.Stage, t.Turn, SoloRules.Declarer(t)));
        Call(rules, board, SkatRules.Hand);
        Call(rules, board, SkatRules.NameGame + SkatRules.Grand * 4);
        t = Read(board);
        Assert.Equal((TrickRules.PlayStage, 1), (t.Stage, t.Turn));
    }

    [Fact]
    public void Skat_ForehandMayPlayFor18_WhenNobodyBids()
    {
        var rules = new SkatRules();
        var board = Dealt(rules, 3);
        Call(rules, board, SoloRules.Pass); Call(rules, board, SoloRules.Pass);
        Assert.Equal(1, Read(board).Turn);
        var thrown = board.Clone();
        Call(rules, thrown, SoloRules.Pass);
        Assert.Equal(CardRules.DealStage, Read(thrown).Stage);
        Call(rules, board, SkatRules.Raise);
        Assert.Equal((SkatRules.SkatStage, 1), (Read(board).Stage, SoloRules.Declarer(Read(board))));
    }

    // ── Mariáš ──────────────────────────────────────────────────────

    /// <summary>A suit game in play: O (seat 1) alone with hearts, on lead.</summary>
    private static Board Marias(MariasRules rules, int contract, params string[] hands) => Arrange(Dealt(rules, 3), t =>
    {
        SetHands(t, hands);
        t.Stock.Clear();
        t.Stage = TrickRules.PlayStage; t.Turn = t.Leader = 1;
        t.Numbers[CardTable.Free] = 2; t.Numbers[CardTable.Free + 1] = contract; t.Numbers[CardTable.Free + 3] = 2;
    });

    private static void PlayCard(CardRules rules, Board board, string card)
    {
        var t = Read(board);
        rules.ExecuteMove(board, CardTable.HandCell(t.Turn, t.Hands[t.Turn].IndexOf(C(card))), CardTable.TableCell(t.Turn), (Player)(t.Turn + 1));
    }

    [Fact]
    public void Marias_BeatIfYouCan_AndTrumpIfYouCantFollow()
    {
        var rules = new MariasRules();
        var board = Marias(rules, MariasRules.Suit, "7H 8H AC", "KS 9C 8C", "AS 7S 9H");
        PlayCard(rules, board, "KS");
        Assert.Equal([C("AS")], rules.Legal(Read(board)));
        PlayCard(rules, board, "AS");
        Assert.Equal(Pack("7H 8H").Order(), rules.Legal(Read(board)).Order());
    }

    [Fact]
    public void Marias_TheOverGoesFirst_AndScoresTheMarriage()
    {
        var rules = new MariasRules();
        var board = Marias(rules, MariasRules.Suit, "7D 8D", "QH KH", "7S 8S");
        Assert.Equal([C("QH")], rules.Legal(Read(board)));
        PlayCard(rules, board, "QH");
        Assert.Equal(40, MariasRules.Marriages(Read(board), 1));
    }

    [Fact]
    public void Marias_HeartsCountDouble_AndTheSevenPaysForTheLastTrick()
    {
        var rules = new MariasRules();
        var board = Marias(rules, MariasRules.Suit, "7D", "7H", "8S");
        PlayCard(rules, board, "7H"); PlayCard(rules, board, "8S"); PlayCard(rules, board, "7D");
        // 10 points to 0 wins the game (1), a quiet seven (1), doubled for hearts: 4 from each.
        var t = Read(board);
        Assert.Equal((-4, 8, -4), (t.Score(0), t.Score(1), t.Score(2)));
    }

    [Fact]
    public void Marias_BetlEndsWithTheFirstTrickTaken()
    {
        var rules = new MariasRules();
        var board = Marias(rules, MariasRules.Betl, "7D 8D", "9D 8C", "TD 8S");
        PlayCard(rules, board, "9D"); PlayCard(rules, board, "TD"); PlayCard(rules, board, "8D");
        Assert.Equal(TrickRules.PlayStage, Read(board).Stage); // the ten beats the 9
        board = Marias(rules, MariasRules.Betl, "7D 8C", "9D 8H", "8D 8S");
        PlayCard(rules, board, "9D"); PlayCard(rules, board, "8D"); PlayCard(rules, board, "7D");
        Assert.Equal((CardRules.DealStage, -10), (Read(board).Stage, Read(board).Score(1)));
    }

    [Fact]
    public void Marias_AnOpponentMayTakeOver_WithAHigherGame()
    {
        var rules = new MariasRules();
        var board = Dealt(rules, 3);
        var t = Read(board);
        Assert.Equal((MariasRules.TrumpStage, 1, 7), (t.Stage, t.Turn, t.Hands[1].Count));
        Call(rules, board, rules.Moves(t)[0]);
        Assert.Equal(12, Read(board).Hands[1].Count);
        Bury(rules, board); Bury(rules, board);
        Call(rules, board, MariasRules.Announce + MariasRules.Betl * 4);
        Call(rules, board, MariasRules.Announce + MariasRules.Durch * 4);
        t = Read(board);
        Assert.Equal((SoloRules.BuryStage, 2, 12), (t.Stage, SoloRules.Declarer(t), t.Hands[2].Count));
    }

    private static void Bury(CardRules rules, Board board)
    {
        int seat = Read(board).Turn;
        rules.ExecuteMove(board, CardTable.HandCell(seat, 0), CardTable.StockCell, (Player)(seat + 1));
    }
}
