using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Cards;
using static BoardGames.Tests.Core.Cards.CardTestKit;

namespace BoardGames.Tests.Core.Cards;

/// <summary>The other tables and rule sets of Skat, Zole, Mariáš, Jass, Five Hundred and Tarok.</summary>
public class SoloVariantsTests
{
    private static void Call(CardRules rules, Board board, params int[] codes)
    {
        foreach (int code in codes) rules.ExecuteMove(board, CardRules.CodeFrom + code, 0, (Player)(Read(board).Person(Read(board).Turn) + 1));
    }

    private static void PlayCards(CardRules rules, Board board, params string[] cards)
    {
        foreach (string card in cards)
        {
            var t = Read(board);
            rules.ExecuteMove(board, CardTable.HandCell(t.Turn, t.Hands[t.Turn].IndexOf(C(card))), CardTable.TableCell(t.Turn), (Player)(t.Person(t.Turn) + 1));
        }
    }

    private static void Bury(CardRules rules, Board board)
    {
        while (Read(board) is { Stage: SoloRules.BuryStage } t)
        {
            int card = rules.Moves(t).Select(m => m - SoloRules.Bury).First(c => Card.Rank(c) is not (1 or 10));
            rules.ExecuteMove(board, CardTable.HandCell(t.Turn, t.Hands[t.Turn].IndexOf(card)), CardTable.StockCell, (Player)(t.Person(t.Turn) + 1));
        }
    }

    private static int[] Scores(Board board) => [.. Enumerable.Range(0, Read(board).Players).Select(Read(board).Score)];

    // ── Skat and Zole ───────────────────────────────────────────────

    [Fact]
    public void Skat_TheBidderMayJump_ButNotPastTheLimit()
    {
        var rules = new SkatRules();
        var board = Dealt(rules, 3);
        Call(rules, board, SkatRules.Jump + 2); // 18, 20, 22
        Assert.Equal(22, SkatRules.Bid(Read(board)));
        Assert.Throws<InvalidOperationException>(() => Call(rules, board, SkatRules.Jump + 1)); // forehand only answers
        Call(rules, board, SkatRules.Yes);
        Assert.DoesNotContain(SkatRules.Jump + SkatRules.Furthest + 1, rules.Moves(Read(board)));
    }

    [Fact]
    public void WithFour_TheDealerSitsOut()
    {
        foreach (var (rules, cards) in new (CardRules, int)[] { (new SkatRules(), 10), (new ZoleRules(), 8) })
        {
            var t = Read(Dealt(rules, 4));
            Assert.Equal([0, cards, cards, cards], t.Hands.Take(4).Select(h => h.Count));
            Assert.Equal(1, t.Next(3));
        }
    }

    [Fact]
    public void Zole_TheLonePlayerMayGiveUp()
    {
        var rules = new ZoleRules();
        var board = Dealt(rules, 3);
        Call(rules, board, SoloRules.Pass + ZoleRules.Ordinary, SoloRules.Pass, SoloRules.Pass);
        Bury(rules, board);
        Call(rules, board, SoloRules.Concede);
        Assert.Equal(CardRules.DealStage, Read(board).Stage);
        Assert.Equal([2, -4, 2], Scores(board));
    }

    [Fact]
    public void Zole_AnOpponentsOffer_IsForTheLonePlayerToAccept()
    {
        var rules = new ZoleRules();
        var board = Dealt(rules, 3);
        Call(rules, board, SoloRules.Pass, SoloRules.Pass + ZoleRules.Ordinary, SoloRules.Pass);
        Bury(rules, board);
        Call(rules, board, SoloRules.Offer);
        Assert.Equal((ZoleRules.AnswerStage, 2), (Read(board).Stage, Read(board).Turn));
        var refused = board.Clone();
        Call(rules, refused, ZoleRules.Refuse);
        Assert.Equal((TrickRules.PlayStage, 1), (Read(refused).Stage, Read(refused).Turn));
        Assert.DoesNotContain(SoloRules.Offer, rules.Moves(Read(refused)));
        Call(rules, board, ZoleRules.Accept);
        Assert.Equal([-1, -1, 2], Scores(board));
    }

    [Fact]
    public void Zole_ALostGame_OwesAPool_WhileThereIsOne()
    {
        var rules = new ZoleRules();
        var board = Dealt(rules, 3, variant: 4);
        Call(rules, board, SoloRules.Pass, SoloRules.Pass, SoloRules.Pass);
        Assert.Equal((CardRules.DealStage, 1), (Read(board).Stage, ZoleRules.Pools(Read(board), -1)));
        Assert.Equal([0, 0, 0], Scores(board));
        rules.ExecuteMove(board, CardRules.DealFrom + 5, CardTable.StockCell, (Player)(Read(board).Turn + 1));
        int alone = Read(board).Turn;
        Call(rules, board, SoloRules.Pass + ZoleRules.Ordinary, SoloRules.Pass, SoloRules.Pass);
        Bury(rules, board);
        Call(rules, board, SoloRules.Concede);
        Assert.Equal((1, 1), (ZoleRules.Pools(Read(board), -1), ZoleRules.Pools(Read(board), alone)));
    }

    // ── Mariáš ──────────────────────────────────────────────────────

    /// <summary>The last trick of a game in hearts that O (seat 1) plays alone and leads to.</summary>
    private static Board LastTrick(MariasRules rules, int against, params string[] hands) => Arrange(Dealt(rules, 3), t =>
    {
        SetHands(t, hands);
        t.Stock.Clear();
        t.Stage = TrickRules.PlayStage; t.Turn = t.Leader = 1;
        t.Numbers[CardTable.Free] = 2; t.Numbers[CardTable.Free + 1] = MariasRules.Suit; t.Numbers[CardTable.Free + 3] = 2;
        t.Numbers[CardTable.Free + 15] = against;
    });

    [Fact]
    public void Marias_AQuietSevenThatIsBeaten_Costs()
    {
        var rules = new MariasRules();
        var board = LastTrick(rules, 0, "7D", "7H", "8H");
        PlayCards(rules, board, "7H", "8H", "7D");
        Assert.Equal([4, -8, 4], Scores(board)); // the game 1 and the seven 1, twice for hearts
    }

    [Fact]
    public void Marias_TheSevenAgainst_PaysTheOthers()
    {
        var rules = new MariasRules();
        var board = LastTrick(rules, 1, "8D", "9D", "7H");
        PlayCards(rules, board, "9D", "7H", "8D");
        Assert.Equal([6, -12, 6], Scores(board)); // the game 1 and the seven 2, twice for hearts
    }

    [Fact]
    public void Marias_APlainGame_NeedNotBePlayed_UnlessItIsDoubled()
    {
        var rules = new MariasRules();
        var board = Dealt(rules, 3, variant: 3);
        Call(rules, board, MariasRules.FromThePeople);
        Bury(rules, board);
        Call(rules, board, MariasRules.Announce + MariasRules.Suit * 4, MariasRules.Good, MariasRules.Good, MariasRules.Good, MariasRules.Good);
        Assert.Equal(MariasRules.FlekStage, Read(board).Stage);
        var doubled = board.Clone();
        Call(rules, board, MariasRules.Good, MariasRules.Good);
        Assert.Equal(CardRules.DealStage, Read(board).Stage);
        Assert.Contains(Read(board).Score(1), new[] { 2, 4 });
        Call(rules, doubled, MariasRules.Flek, MariasRules.Good); // nobody else has anything to double
        Assert.Equal((TrickRules.PlayStage, 1), (Read(doubled).Stage, MariasRules.Fleks(Read(doubled), MariasRules.Main)));
    }

    // ── Jass ────────────────────────────────────────────────────────

    /// <summary>One trick in spades is left, which O (seat 1) leads to and wins with the ace of diamonds, for 16 points.</summary>
    private static void PlayLast(JassRules rules, Board board)
    {
        Arrange(board, t => { SetHands(t, "6D", "AD", "7D", "8D"); t.Numbers[CardTable.Free] = 1; });
        PlayCards(rules, board, "AD", "7D", "8D", "6D");
    }

    [Fact]
    public void Jass_Schieber_StopsWhenTheTargetIsReached()
    {
        var rules = new JassRules();
        var board = Dealt(rules, 4);
        Call(rules, board, JassRules.NameGame);
        Arrange(board, t => { SetHands(t, "6D 6C", "AD 7C", "7D 8C", "8D 9C"); t.SetScore(1, 2990); t.SetScore(0, 100); });
        PlayCards(rules, board, "AD", "7D", "8D", "6D");
        Assert.Equal((CardRules.DealStage, 3001), (Read(board).Stage, Read(board).Score(1)));
    }

    [Fact]
    public void Jass_Differenzler_ChargesTheDifference()
    {
        var rules = new JassRules();
        var board = Dealt(rules, 4, JassRules.Differenzler);
        for (int k = 0; k < 4; k++) Call(rules, board, JassRules.Tens + 3, JassRules.Units + 4);
        Assert.Equal((TrickRules.PlayStage, 34), (Read(board).Stage, JassRules.Said(Read(board), 2)));
        PlayLast(rules, board);
        Assert.Equal([-34, -18, -34, -34], Scores(board));
    }

    [Fact]
    public void Jass_Coiffeur_CountsAContractOnce_ByItsPlace()
    {
        var rules = new JassRules();
        var board = Dealt(rules, 4, JassRules.Coiffeur);
        Call(rules, board, JassRules.Joker + 10); // spades, eight times
        PlayLast(rules, board);
        var t = Read(board);
        Assert.Equal((0, 8), (t.Score(0), t.Score(1)));
        rules.ExecuteMove(board, CardRules.DealFrom + 5, CardTable.StockCell, (Player)(t.Person(t.Turn) + 1));
        Assert.Contains(JassRules.Joker + 10, rules.Moves(Read(board))); // the other side still has it
        Call(rules, board, JassRules.Push);
        Assert.DoesNotContain(JassRules.Joker + 10, rules.Moves(Read(board)));
        Assert.Contains(JassRules.Joker, rules.Moves(Read(board)));
    }

    [Theory]
    [InlineData(false, 40)]
    [InlineData(true, 80)]
    public void Jass_Sidi_ABidThatFails_GoesToTheOthers(bool doubled, int theirs)
    {
        var rules = new JassRules();
        var board = Dealt(rules, 4, JassRules.Sidi);
        Call(rules, board, JassRules.Bid);
        Call(rules, board, doubled ? [JassRules.Double] : [SoloRules.Pass, SoloRules.Pass, SoloRules.Pass]);
        Assert.Equal((JassRules.NameStage, 1), (Read(board).Stage, Read(board).Turn));
        Call(rules, board, JassRules.NameGame);
        Arrange(board, t => { t.SetScore(0, 0); t.SetScore(1, 0); }); // without the Weis
        PlayLast(rules, board);
        Assert.Equal((theirs, 16), (Read(board).Score(0), Read(board).Score(1)));
    }

    // ── Five Hundred ────────────────────────────────────────────────

    [Theory]
    [InlineData(3, 33)]
    [InlineData(4, 43)]
    [InlineData(5, 53)]
    [InlineData(6, 63)]
    public void FiveHundred_DealsTenEach_AndAKittyOfThree(int players, int cards)
    {
        var t = Read(Dealt(new FiveHundredRules(), players));
        Assert.All(t.Hands.Take(players), h => Assert.Equal(10, h.Count));
        Assert.Equal((3, cards), (t.Stock.Count, t.Hands.Sum(h => h.Count) + t.Stock.Count));
    }

    [Fact]
    public void FiveHundred_Five_TheCardCalledMakesASecretPartner_WhoSharesTheBid()
    {
        var rules = new FiveHundredRules();
        var board = Dealt(rules, 5);
        Call(rules, board, FiveHundredRules.SuitBid + 30, SoloRules.Pass, SoloRules.Pass, SoloRules.Pass, SoloRules.Pass); // six spades
        Bury(rules, board);
        Assert.Equal(FiveHundredRules.CallStage, Read(board).Stage);
        Arrange(board, t => { SetHands(t, "5C", "KS", "AS", "6C", "7C"); t.Stock.Clear(); });
        Call(rules, board, FiveHundredRules.CallCard + C("AS"));
        Assert.Equal(-1, FiveHundredRules.Partner(Read(board)));
        PlayCards(rules, board, "KS", "AS", "6C", "7C", "5C");
        Assert.Equal(2, FiveHundredRules.Partner(Read(board)));
        Assert.Equal([0, -20, -20, 0, 0], Scores(board));
    }

    [Fact]
    public void FiveHundred_Six_TheExtraCardsRankBetweenTheTenAndTheJack()
    {
        var rules = new FiveHundredRules();
        var board = Dealt(rules, 6);
        Call(rules, board, FiveHundredRules.SuitBid + 30); // spades
        var t = Read(board);
        int thirteen = Enumerable.Range(CardWords.FirstEleven, 10).First(c => CardWords.ExtraRank(c) == 13 && CardWords.ExtraSuit(c) == 2);
        Assert.True(rules.Beats(t, thirteen, C("TD")));
        Assert.True(rules.Beats(t, C("JD"), thirteen));
        Assert.True(rules.Beats(t, C("QD"), C("JD")));
        Assert.True(rules.Beats(t, C("JC"), C("AS"))); // the left bower
    }

    // ── Tarok ───────────────────────────────────────────────────────

    [Fact]
    public void Tarok_Four_TheFirstPlayerBidsLast_AndAloneMayBidThree()
    {
        var rules = new TarokRules();
        var board = Dealt(rules, 4);
        var t = Read(board);
        Assert.Equal((2, 6), (t.Turn, t.Stock.Count));
        Assert.All(t.Hands.Take(4), h => Assert.Equal(12, h.Count));
        Assert.DoesNotContain(SoloRules.Pass + TarokRules.Three, rules.Moves(t));
        Call(rules, board, SoloRules.Pass, SoloRules.Pass, SoloRules.Pass);
        Assert.Equal(1, Read(board).Turn);
        Assert.Contains(SoloRules.Pass + TarokRules.Three, rules.Moves(Read(board)));
    }

    /// <summary>Seat 2 has bid two and called the king of hearts, which seat 1 holds; it's time to announce.</summary>
    private static Board CalledKing(TarokRules rules)
    {
        var board = Arrange(Dealt(rules, 4), t =>
        {
            SetHands(t, "3H", "KH", "AH", "2H");
            t.Stock.Clear();
            t.Stock.AddRange(Pack("7C 8C 9C 7S 8S 9S"));
        });
        Call(rules, board, SoloRules.Pass + TarokRules.Two, SoloRules.Pass, SoloRules.Pass, SoloRules.Pass, TarokRules.CallKing + 1, TarokRules.PickSet);
        Bury(rules, board);
        Assert.Equal((TarokRules.AnnounceStage, 2), (Read(board).Stage, Read(board).Turn));
        return Arrange(board, t => { SetHands(t, "3H", "KH", "AH", "2H"); });
    }

    [Fact]
    public void Tarok_Four_TheHolderOfTheCalledKing_SharesTheResult()
    {
        var rules = new TarokRules();
        var board = CalledKing(rules);
        Assert.Equal(1, TarokRules.Partner(Read(board)));
        Assert.DoesNotContain("secret partner", rules.DescribePhase(board, Player.O));
        Call(rules, board, TarokRules.Done, TarokRules.Done, TarokRules.Done);
        Assert.Contains("secret partner", rules.DescribePhase(board, Player.O));
        Call(rules, board, TarokRules.Done);
        PlayCards(rules, board, "KH", "AH", "2H", "3H");
        // 6 points: the bid of 20 and 30 for the difference are lost, and the king in the last trick wins 10.
        Assert.Equal([0, -40, -40, 0], Scores(board));
    }

    [Fact]
    public void Tarok_AnAnnouncementCountsTwice_AndKontraDoublesTheGame()
    {
        var rules = new TarokRules();
        var board = CalledKing(rules);
        Call(rules, board, TarokRules.Done, TarokRules.Kontra + TarokRules.Game, TarokRules.Done, TarokRules.Done);
        Assert.Equal(1, Read(board).Turn);
        Call(rules, board, TarokRules.Say + TarokRules.KingLast, TarokRules.Done, TarokRules.Done, TarokRules.Done, TarokRules.Done);
        Assert.Equal((TrickRules.PlayStage, 1), (Read(board).Stage, TarokRules.Level(Read(board), TarokRules.Game)));
        PlayCards(rules, board, "KH", "AH", "2H", "3H");
        Assert.Equal([0, -80, -80, 0], Scores(board));
    }

    [Fact]
    public void Tarok_AKlop_LeavesEveryoneOwingARadl()
    {
        var rules = new TarokRules();
        var board = Dealt(rules, 4, variant: 3);
        Call(rules, board, SoloRules.Pass, SoloRules.Pass, SoloRules.Pass, SoloRules.Pass);
        Assert.Equal((TrickRules.PlayStage, 1), (Read(board).Stage, Read(board).Turn));
        Arrange(board, t => { SetHands(t, "3H", "KH", "AH", "2H"); t.Stock.Clear(); });
        PlayCards(rules, board, "KH", "AH", "2H", "3H");
        Assert.Equal([70, 0, 70, 70], Scores(board));
        Assert.All(Enumerable.Range(0, 4), s => Assert.Equal(1, TarokRules.Radli(Read(board), s)));
        Assert.Contains("Radli", rules.DescribePhase(board, (Player)(Read(board).Turn + 1)));
    }

    [Fact]
    public void Tarok_AScoreOfZero_BringsACompulsoryKlop()
    {
        var rules = new TarokRules();
        var board = Dealt(rules, 4, variant: 5);
        Call(rules, board, SoloRules.Pass, SoloRules.Pass, SoloRules.Pass, SoloRules.Pass);
        Arrange(board, t => { SetHands(t, "3H", "KH", "AH", "2H"); t.Stock.Clear(); t.SetScore(0, -70); });
        PlayCards(rules, board, "KH", "AH", "2H", "3H");
        Assert.Equal([0, 0, 70, 70], Scores(board));
        rules.ExecuteMove(board, CardRules.DealFrom + 5, CardTable.StockCell, (Player)(Read(board).Turn + 1));
        Assert.True(TarokRules.Compulsory(Read(board)));
        Assert.Equal(1, TarokRules.Radli(Read(board), 0));
        Assert.DoesNotContain(SoloRules.Pass + TarokRules.Beggar, rules.Moves(Read(board)));
    }

    [Fact]
    public void Tarok_TheWinnerOfTheBidding_MayNameAHigherGame()
    {
        var rules = new TarokRules();
        var board = Dealt(rules, 4, variant: 5);
        Call(rules, board, SoloRules.Pass + TarokRules.Two, SoloRules.Pass, SoloRules.Pass, SoloRules.Pass);
        Assert.Equal((TarokRules.RaiseStage, 2), (Read(board).Stage, Read(board).Turn));
        Assert.DoesNotContain(SoloRules.Pass + TarokRules.Two, rules.Moves(Read(board)));
        var asBid = board.Clone();
        Call(rules, asBid, TarokRules.Done);
        Assert.Equal((TarokRules.KingStage, TarokRules.Two), (Read(asBid).Stage, SoloRules.Contract(Read(asBid))));
        Call(rules, board, SoloRules.Pass + TarokRules.SoloOne);
        Assert.Equal((TarokRules.PickStage, TarokRules.SoloOne), (Read(board).Stage, SoloRules.Contract(Read(board))));
    }

    // ── Five Hundred for two ────────────────────────────────────────

    [Fact]
    public void FiveHundred_Two_EachHasAHandAndFiveFaceUpCardsOnFiveOthers()
    {
        var rules = new FiveHundredRules();
        var board = Dealt(rules, 2);
        var t = Read(board);
        Assert.Equal([10, 10, 5, 5], t.Hands.Select(h => h.Count));
        Assert.Equal((3, 10, 1), (t.Stock.Count, t.Covering.Count, t.Turn));
        Assert.True(t.Sees(0, 2) && t.Sees(0, 3) && !t.Sees(2, 1));
        Assert.True(!rules.IsPrivate(CardTable.HandCell(2, 0), board.GetPiece(CardTable.HandCell(2, 0))) && rules.IsPrivate(CardTable.HandCell(0, 0), PieceType.Pawn));
        Assert.Equal(10, Enumerable.Range(0, CardTable.NumberCount).Count(n => rules.IsSecret(CardTable.NumberStart + n) && board.GetCount(CardTable.NumberStart + n) > 0));
        Assert.Contains(FiveHundredRules.Misere, rules.Moves(t));
        Assert.DoesNotContain(FiveHundredRules.OpenMisere, rules.Moves(t));
        Assert.Equal(Player.O, board[CardTable.HandCell(3, 0)]);
    }

    [Theory]
    [InlineData(0, new[] { 0, 1, 2, 3 })]
    [InlineData(1, new[] { 1, 0, 3, 2 })]
    [InlineData(2, new[] { 2, 3, 0, 1 })]
    [InlineData(3, new[] { 3, 2, 1, 0 })]
    public void FiveHundred_Two_TheOtherPlayerFollowsFromTheSameKindOfCards(int leader, int[] order)
    {
        var t = new CardTable(4) { Doubled = true, Leader = leader };
        var seats = new List<int> { leader };
        while (seats.Count < 4) seats.Add(t.Next(seats[^1]));
        Assert.Equal(order, seats);
    }

    [Fact]
    public void FiveHundred_Two_ACardPlayedFromTheTableUncoversTheOneBelow_AndItsWinnerLeadsFromThere()
    {
        var rules = new FiveHundredRules();
        var board = Dealt(rules, 2);
        Call(rules, board, FiveHundredRules.SuitBid + 30, SoloRules.Pass); // six spades, by O
        Bury(rules, board);
        Assert.Equal((TrickRules.PlayStage, 1), (Read(board).Stage, Read(board).Turn));
        Assert.True(Enumerable.Range(0, 4).All(_ =>
        {
            var before = Read(board);
            int code = rules.Moves(before)[0];
            rules.ExecuteMove(board, code < 100 ? CardTable.HandCell(before.Turn, before.Hands[before.Turn].IndexOf(code)) : CardRules.CodeFrom + code, code < 100 ? CardTable.TableCell(before.Turn) : 0, (Player)(before.Person(before.Turn) + 1));
            return true;
        }));
        var t = Read(board);
        Assert.Equal([9, 9, 5, 5], t.Hands.Select(h => h.Count));
        Assert.Equal((8, 1, 0), (t.Covering.Count, t.Piles[0] + t.Piles[1], t.Piles[2] + t.Piles[3]));
        Assert.Equal(1, TrickRules.TricksOf(t, t.Turn));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void FiveHundred_Two_TheComputersPlayHandsOut_AndNoCardIsLost(Difficulty level)
    {
        var rules = new FiveHundredRules(new Random(5));
        var board = Dealt(rules, 2);
        for (int k = 0; k < (level == Difficulty.Hard ? 60 : 2000) && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            var t = Read(board);
            var p = (Player)(t.Person(t.Turn) + 1);
            Assert.Empty(rules.GetAvailableMoves(board, p == Player.X ? Player.O : Player.X));
            int move = rules.ChooseAiMove(board, p, level)!.Value;
            Assert.Contains(move % 10000, rules.GetValidDestinations(board, move / 10000 - 1, p));
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
            t = Read(board);
            if (t.Stage != TrickRules.PlayStage) continue;
            var seen = t.Hands.SelectMany(h => h).Concat(t.Stock).ToList();
            Assert.Equal(seen.Count, seen.Distinct().Count());
            int under = Enumerable.Range(0, CardTable.NumberCount).Count(n => rules.IsSecret(CardTable.NumberStart + n) && t.Numbers[n] > 0);
            Assert.Equal(43, seen.Count + under + Enumerable.Range(0, 100).Count(c => t.Where[c] is > 0 and < CardTable.InHand));
        }
    }
}
