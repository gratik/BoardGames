using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Cards;
using static BoardGames.Tests.Core.Cards.CardTestKit;

namespace BoardGames.Tests.Core.Cards;

/// <summary>Sueca, Briscola and Tarneeb.</summary>
public class PointTrickTests
{
    private static void PlayCard(CardRules rules, Board board, string card)
    {
        var t = Read(board);
        int slot = t.Hands[t.Turn].IndexOf(C(card));
        rules.ExecuteMove(board, CardTable.HandCell(t.Turn, slot), CardTable.TableCell(t.Turn), (Player)(t.Turn + 1));
    }

    private static List<int> Playable(CardRules rules, Board board)
    {
        var t = Read(board);
        return rules.GetAvailableMoves(board, (Player)(t.Turn + 1)).Select(c => board.GetCount(c) - 1).Order().ToList();
    }

    private static void Call(CardRules rules, Board board, int code)
    {
        var t = Read(board);
        rules.ExecuteMove(board, CardRules.CodeFrom + code, 0, (Player)(t.Turn + 1));
    }

    // ── Sueca ───────────────────────────────────────────────────────

    private static Board Sueca(SuecaRules rules, params string[] hands) => Arrange(Dealt(rules, 4), t =>
    {
        SetHands(t, hands);
        t.Numbers[CardTable.Free] = 1; // spades
        t.Turn = t.Leader = 1;
    });

    [Fact]
    public void Sueca_DealsTen_AndTheNextPlayerLeads()
    {
        var t = Read(Dealt(new SuecaRules(), 4));
        Assert.All(t.Hands, h => Assert.Equal(10, h.Count));
        Assert.Equal(1, t.Turn);
        Assert.Contains(t.Turned, t.Hands[0]);
    }

    [Fact]
    public void Sueca_TheSevenBeatsTheKing_AndTheJackTheQueen()
    {
        var rules = new SuecaRules();
        var board = Sueca(rules, "2C 3C", "KH 4C", "7H 5C", "JH 6C");
        PlayCard(rules, board, "KH"); PlayCard(rules, board, "7H"); PlayCard(rules, board, "JH"); PlayCard(rules, board, "2C");
        var t = Read(board);
        Assert.Equal(2, t.Turn);
        Assert.Equal(17, TrickRules.PointsOf(t, 2));
        Assert.True(rules.Strength(t, C("JH")) > rules.Strength(t, C("QH")));
    }

    [Fact]
    public void Sueca_FollowSuit_OrPlayAnything()
    {
        var rules = new SuecaRules();
        var board = Sueca(rules, "2C 3C", "KH 4C", "7H 2H 5S", "JD 2S");
        PlayCard(rules, board, "KH");
        Assert.Equal(Pack("7H 2H").Order(), Playable(rules, board));
        PlayCard(rules, board, "2H");
        Assert.Equal(Pack("JD 2S").Order(), Playable(rules, board));
    }

    [Theory]
    [InlineData(61, 1)]
    [InlineData(91, 2)]
    [InlineData(60, 0)]
    public void Sueca_ScoresGamesByPoints(int ours, int games)
    {
        var rules = new SuecaRules();
        var board = Sueca(rules, "2C", "2H", "3H", "4H");
        Arrange(board, t =>
        {
            t.Numbers[CardTable.Free + 32] = ours; t.Numbers[CardTable.Free + 33] = 120 - ours;
            t.Numbers[CardTable.Free + 26] = 5; t.Numbers[CardTable.Free + 27] = 4;
        });
        foreach (string c in new[] { "2H", "3H", "4H", "2C" }) PlayCard(rules, board, c);
        var t = Read(board);
        Assert.Equal(CardRules.DealStage, t.Stage);
        Assert.Equal(games, t.Score(0));
        Assert.Equal(games == 0 ? 1 : 0, t.Score(2)); // a tie makes the next hand worth more
    }

    // ── Briscola ────────────────────────────────────────────────────

    [Fact]
    public void Briscola_NeedsNoFollowing_ATrumpWins_AndTheWinnerDrawsFirst()
    {
        var rules = new BriscolaRules();
        var board = Arrange(Dealt(rules, 2), t =>
        {
            SetHands(t, "2S KD 5C", "AH 3D 4C");
            t.Numbers[CardTable.Free] = 1;
            t.Stock.Clear(); t.Stock.AddRange(Pack("6H 7H")); // the 7 is on top
            t.Turned = C("7S");
            t.Turn = t.Leader = 1;
        });
        PlayCard(rules, board, "AH");
        Assert.Equal(3, Playable(rules, board).Count);
        PlayCard(rules, board, "2S");
        var t = Read(board);
        Assert.Equal(0, t.Turn);
        Assert.Equal(11, TrickRules.PointsOf(t, 0));
        Assert.Contains(C("7H"), t.Hands[0]);
        Assert.Contains(C("6H"), t.Hands[1]);
    }

    [Fact]
    public void Briscola_TheTurnedCardIsDrawnLast()
    {
        var rules = new BriscolaRules();
        var board = Arrange(Dealt(rules, 2), t =>
        {
            SetHands(t, "2S KD 5C", "AH 3D 4C");
            t.Numbers[CardTable.Free] = 1;
            t.Stock.Clear(); t.Stock.Add(C("6H"));
            t.Turned = C("7S");
            t.Turn = t.Leader = 1;
        });
        PlayCard(rules, board, "4C"); PlayCard(rules, board, "KD");
        var t = Read(board);
        Assert.Equal(1, t.Turn); // another suit doesn't beat the one led
        Assert.Contains(C("7S"), t.Hands[0]);
        Assert.Equal(-1, t.Turned);
    }

    // ── Tarneeb ─────────────────────────────────────────────────────

    [Fact]
    public void Tarneeb_BidsRise_AndTheWinnerNamesTrumpsAndLeads()
    {
        var rules = new TarneebRules();
        var board = Dealt(rules, 4);
        Call(rules, board, 107);
        Assert.Throws<InvalidOperationException>(() => Call(rules, board, 107));
        Call(rules, board, 109); Call(rules, board, TarneebRules.Pass); Call(rules, board, TarneebRules.Pass); Call(rules, board, TarneebRules.Pass);
        var t = Read(board);
        Assert.Equal((TarneebRules.TrumpStage, 2, 9), (t.Stage, t.Turn, TarneebRules.Bid(t)));
        Call(rules, board, TarneebRules.NameTrumps + 1);
        t = Read(board);
        Assert.Equal((TrickRules.PlayStage, 2, 1), (t.Stage, t.Turn, rules.Trumps(t)));
    }

    [Fact]
    public void Tarneeb_WhenAllPass_TheSamePlayerDealsAgain()
    {
        var rules = new TarneebRules();
        var board = Dealt(rules, 4);
        for (int k = 0; k < 4; k++) Call(rules, board, TarneebRules.Pass);
        Assert.Equal((CardRules.DealStage, 0), (Read(board).Stage, Read(board).Turn));
        rules.ExecuteMove(board, CardRules.DealFrom + 3, CardTable.StockCell, Player.X);
        Assert.Equal((0, 1), (Read(board).Dealer, Read(board).Turn));
    }

    [Theory]
    [InlineData(8, 9, 9, 0)]
    [InlineData(8, 7, -8, 6)]
    [InlineData(10, 13, 16, 0)]
    [InlineData(13, 13, 26, 0)]
    [InlineData(13, 12, -16, 2)]
    public void Tarneeb_ScoresTheBid(int bid, int took, int us, int them)
    {
        var rules = new TarneebRules();
        var board = Arrange(Dealt(rules, 4), t =>
        {
            SetHands(t, "AS", "2S", "3S", "4S");
            t.Stage = TrickRules.PlayStage; t.Turn = t.Leader = 0;
            t.Numbers[CardTable.Free] = 1; t.Numbers[CardTable.Free + 1] = bid; t.Numbers[CardTable.Free + 2] = 1;
            t.Numbers[CardTable.Free + 26] = took - 1; t.Numbers[CardTable.Free + 27] = 13 - took;
        });
        foreach (string c in new[] { "AS", "2S", "3S", "4S" }) PlayCard(rules, board, c);
        Assert.Equal((us, them), (Read(board).Score(0), Read(board).Score(1)));
    }

    [Fact]
    public void Tarneeb_TheEgyptianAuction_HasSuitsAndDoubles()
    {
        var rules = new TarneebRules();
        var board = Dealt(rules, 4, 2);
        Call(rules, board, TarneebRules.SuitBid + 7 * 5 + 2); // 7 hearts
        Assert.Throws<InvalidOperationException>(() => Call(rules, board, TarneebRules.SuitBid + 7 * 5 + 1)); // 7 diamonds is lower
        Call(rules, board, TarneebRules.Double);
        Call(rules, board, TarneebRules.Pass); Call(rules, board, TarneebRules.Pass);
        Assert.Equal(TarneebRules.BidStage, Read(board).Stage); // the bidder may still go higher
        Call(rules, board, TarneebRules.Pass);
        var t = Read(board);
        Assert.Equal((TrickRules.PlayStage, 1, 1), (t.Stage, t.Turn, rules.Trumps(t)));
    }

    [Fact]
    public void Tarneeb_TheBiddersMayRedouble_ForFourTimesTheStake()
    {
        var rules = new TarneebRules();
        var board = Dealt(rules, 4, 2);
        Call(rules, board, TarneebRules.SuitBid + 7 * 5 + 2);
        Call(rules, board, TarneebRules.Double);
        Assert.Throws<InvalidOperationException>(() => Call(rules, board, TarneebRules.Double));
        Call(rules, board, TarneebRules.Redouble); // the bidder's partner
        Call(rules, board, TarneebRules.Pass); Call(rules, board, TarneebRules.Pass); Call(rules, board, TarneebRules.Pass);
        var t = Read(board);
        Assert.Equal((TrickRules.PlayStage, 1, 4), (t.Stage, t.Turn, TarneebRules.Stakes(t)));
    }

    [Fact]
    public void Tarneeb_OneBidEach_LetsTheDealerTakeTheBidOver()
    {
        var rules = new TarneebRules();
        var board = Dealt(rules, 4, 3);
        Call(rules, board, 108); Call(rules, board, TarneebRules.Pass);
        Assert.Throws<InvalidOperationException>(() => Call(rules, board, 108));
        Call(rules, board, TarneebRules.Pass);
        Assert.Equal((TarneebRules.BidStage, 0), (Read(board).Stage, Read(board).Turn));
        Call(rules, board, 108);
        Assert.Equal((TarneebRules.TrumpStage, 0, 8), (Read(board).Stage, Read(board).Turn, TarneebRules.Bid(Read(board))));
    }

    // ── Briscola: partners' last cards, and five players ────────────

    [Fact]
    public void Briscola_PartnersSeeEachOthersLastCards_AndNobodyElse()
    {
        var rules = new BriscolaRules();
        var board = Arrange(Dealt(rules, 4), t =>
        {
            SetHands(t, "2S KD 5C", "AH 3D 4C", "6D 7D 4D", "5D 5S 5H");
            t.Numbers[CardTable.Free] = 1;
            t.Stock.Clear(); t.Stock.AddRange(Pack("6H 7H 2C"));
            t.Turned = C("7S");
            t.Turn = t.Leader = 1;
        });
        int partners = CardTable.HandCell(2, 0);
        bool Seen(int cell, Player viewer) => PieceVisibility.IsVisible(GameType.Briscola, cell, board[cell], board.GetPiece(cell), GameResult.InProgress, GameMode.Online, Player.X, viewer);
        Assert.False(Seen(partners, Player.X));
        PlayCard(rules, board, "4C"); PlayCard(rules, board, "4D"); PlayCard(rules, board, "5D"); PlayCard(rules, board, "2S");
        Assert.True(Seen(partners, Player.X));
        Assert.True(Seen(partners, (Player)3));
        Assert.False(Seen(partners, Player.O));
        Assert.False(Seen(partners, (Player)4));
        Assert.False(Seen(partners, Player.None));
    }

    [Fact]
    public void Briscola_Five_BidDownToACard_AndItsHolderIsTheSecretPartner()
    {
        var rules = new BriscolaRules();
        var board = Arrange(Dealt(rules, 5), t => SetHands(t, "2S", "3S", "AS", "4C", "5C"));
        Call(rules, board, BriscolaRules.BidRank + 9); // a 3
        Assert.Throws<InvalidOperationException>(() => Call(rules, board, BriscolaRules.BidRank + 10)); // an ace is higher
        Call(rules, board, BriscolaRules.BidRank + 1); // a 2
        Call(rules, board, BriscolaRules.BidPoints + 62);
        for (int k = 0; k < 4; k++) Call(rules, board, BriscolaRules.Pass);
        Assert.Equal((BriscolaRules.TrumpStage, 3), (Read(board).Stage, Read(board).Turn));
        Call(rules, board, BriscolaRules.NameTrumps);
        var t = Read(board);
        Assert.Equal((TrickRules.PlayStage, 1, C("2S"), -1), (t.Stage, t.Turn, BriscolaRules.Called(t), BriscolaRules.Partner(t)));
        Assert.Equal("calls 2 swords", CardWords.PlateText(t.Plates[3], BoardGames.App.Core.Services.Cards.Pack.Latin));
        Assert.DoesNotContain("secret", rules.DescribePhase(board, Player.O));
        PlayCard(rules, board, "3S"); PlayCard(rules, board, "AS"); PlayCard(rules, board, "4C"); PlayCard(rules, board, "5C");
        Assert.Contains("You are the secret partner", rules.DescribePhase(board, Player.X));
        PlayCard(rules, board, "2S");
        t = Read(board);
        Assert.Equal(0, BriscolaRules.Partner(t));
        // The other side took the only trick, so it counts double.
        Assert.Equal([-2, 2, 2, -4, 2], Enumerable.Range(0, 5).Select(t.Score));
    }

    [Fact]
    public void Briscola_Five_CallingYourOwnCard_IsPlayingAlone()
    {
        var rules = new BriscolaRules();
        var board = Arrange(Dealt(rules, 5), t =>
        {
            SetHands(t, "4C", "AS", "KD", "2D", "2H");
            t.Numbers[CardTable.Free + 26] = 1; // a trick to seat 0 before
            t.Numbers[CardTable.Free + 33] = 57;
        });
        Call(rules, board, BriscolaRules.BidRank + 10);
        for (int k = 0; k < 4; k++) Call(rules, board, BriscolaRules.Pass);
        Call(rules, board, BriscolaRules.NameTrumps);
        PlayCard(rules, board, "AS"); PlayCard(rules, board, "KD"); PlayCard(rules, board, "2D"); PlayCard(rules, board, "2H"); PlayCard(rules, board, "4C");
        Assert.Equal([-1, 4, -1, -1, -1], Enumerable.Range(0, 5).Select(Read(board).Score));
    }
}
