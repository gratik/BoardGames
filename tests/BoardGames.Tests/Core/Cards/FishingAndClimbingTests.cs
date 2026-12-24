using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services.Cards;
using static BoardGames.Tests.Core.Cards.CardTestKit;

namespace BoardGames.Tests.Core.Cards;

/// <summary>Scopa, Escoba, Chkobba, Casino, Durak, Zsírozás, Murlan, Tiến lên and Dou Dizhu.</summary>
public class FishingAndClimbingTests
{
    private static void Play(CardRules rules, Board board, int code) => Arrange(board, t => rules.Play(t, code));

    private static Board With(CardRules rules, int players, int variant, string table, params string[] hands) =>
        Arrange(Dealt(rules, players, variant), t =>
        {
            t.ClearTable();
            Array.Clear(t.Where);
            SetHands(t, hands);
            var cards = Pack(table);
            for (int k = 0; k < cards.Count; k++) t.Table[k] = cards[k];
        });

    private static string Text(IEnumerable<int> cards) => string.Join(" ", cards.Order().Select(c => $"{"A23456789TJQK"[Card.Rank(c) - 1]}{"SHDC"[Card.Suit(c)]}"));

    // ── Scopa, Escoba, Chkobba ──────────────────────────────────────

    [Fact]
    public void Scopa_ASingleCardGoesBeforeASum()
    {
        var rules = new ScopaRules();
        var t = Read(With(rules, 2, 0, "7S 3H 4D 2C", "AS", "7D 6H"));
        Assert.Equal([[C("7S")]], rules.Takes(t, C("7D")));
        Assert.Equal(["4D 2C", "AS"], rules.Takes(t, C("6H")).Select(Text).Append("AS"));
        Assert.DoesNotContain(C("7D"), rules.Moves(t)); // it must take if it can
    }

    [Fact]
    public void Scopa_ClearingTheTableIsASweep_ButNotWithTheLastCard()
    {
        var rules = new ScopaRules();
        var board = With(rules, 2, 0, "3H 4D", "AS", "7D");
        Play(rules, board, 100 + C("7D"));
        Assert.Equal(1, FishingRules.Sweeps(Read(board), 1));

        board = With(rules, 2, 0, "3H 4D", "", "7D");
        Arrange(board, t => t.Stock.Clear());
        Play(rules, board, 100 + C("7D"));
        Assert.Equal((CardRules.DealStage, 0), (Read(board).Stage, FishingRules.Sweeps(Read(board), 1)));
    }

    [Fact]
    public void Scopa_ThePrimieraNeedsEverySuit()
    {
        var t = new CardTable(2);
        foreach (int c in Pack("7S 6H AD KC")) t.Where[c] = 1;
        foreach (int c in Pack("7H 7D 7C")) t.Where[c] = 2;
        Assert.Equal((21 + 18 + 16 + 10, 0), (ScopaRules.Prime(t, 0), ScopaRules.Prime(t, 1)));
    }

    [Fact]
    public void Escoba_TakesFifteen_AndMayDecline()
    {
        var rules = new ScopaRules();
        var t = Read(With(rules, 2, 2, "KS 3H 5D", "AS", "2D"));
        Assert.Equal(["3H KS"], rules.Takes(t, C("2D")).Select(l => Text(l) == "KS 3H" ? "3H KS" : Text(l)));
        Assert.Equal(new[] { C("2D"), 100 + C("2D") }, rules.Moves(t).Order());
    }

    [Fact]
    public void Chkobba_TheJackIsWorthMoreThanTheQueen()
    {
        var rules = new ChkobbaRules();
        Assert.Equal((8, 9, 10), (rules.Number(C("QS")), rules.Number(C("JS")), rules.Number(C("KS"))));
    }

    // ── Casino ──────────────────────────────────────────────────────

    private static int CasinoCode(CasinoRules rules, CardTable t, string card, Func<CasinoRules.Act, bool> which) =>
        (rules.Acts(t, C(card)).FindIndex(a => which(a)) + 1) * 100 + C(card);

    [Fact]
    public void Casino_ACardTakesItsNumberAndEverySum()
    {
        var rules = new CasinoRules();
        var t = Read(With(rules, 2, 0, "8S 3H 5D KC", "AS", "8D KS"));
        Assert.Equal([3], rules.Acts(t, C("8D")).Select(a => a.Cards.Count));
        Assert.Equal([1], rules.Acts(t, C("KS")).Select(a => a.Cards.Count));
    }

    [Fact]
    public void Casino_ABuildIsTakenWhole_ByWhoeverHasTheCard()
    {
        var rules = new CasinoRules();
        var board = With(rules, 2, 0, "3H 5D", "8C 4S", "5S 8D 2C");
        Play(rules, board, CasinoCode(rules, Read(board), "5S", a => a.Into >= 0 && a.Cards.SequenceEqual(Pack("3H"))));
        var t = Read(board);
        Assert.Equal((8, 0), (CasinoRules.BuildValue(t, 0), t.Turn));
        Play(rules, board, CasinoCode(rules, t, "8C", a => a.Into < 0));
        t = Read(board);
        Assert.Equal((3, 0), (t.Piles[0], CasinoRules.BuildValue(t, 0)));
    }

    [Fact]
    public void Casino_TheBuilderMustNotLayACardDown_NorGiveUpTheCardForIt()
    {
        var rules = new CasinoRules();
        var board = With(rules, 2, 0, "3H 9D", "2S 4S", "5S 8D 2C 9S");
        Play(rules, board, CasinoCode(rules, Read(board), "5S", a => a.Into >= 0 && a.Value == 8));
        Play(rules, board, C("4S"));
        var moves = rules.Moves(Read(board));
        Assert.All(moves, m => Assert.True(m >= 100));
        Assert.Contains(moves, m => m % 100 == C("9S")); // taking the nine leaves the eight in hand
    }

    // ── Durak ───────────────────────────────────────────────────────

    private static Board Bout(DurakRules rules, int players, int variant, params string[] hands)
    {
        var board = Dealt(rules, players, variant);
        return Arrange(board, t =>
        {
            t.Stock.Clear();
            t.Turned = -1;
            t.Numbers[CardTable.Free] = 0; // spades are trumps
            t.Numbers[CardTable.Free + 1] = 0;
            t.Numbers[CardTable.Free + 2] = 1;
            t.Numbers[CardTable.Free + 3] = Math.Min(6, Pack(hands[1]).Count);
            t.Turn = 0;
            t.Stage = DurakRules.AttackStage;
            SetHands(t, hands);
        });
    }

    [Fact]
    public void Durak_ADefenderWhoBeatsEverythingAttacksNext()
    {
        var rules = new DurakRules();
        var board = Bout(rules, 2, 0, "7H 7D KC", "9H 6S 8C");
        Play(rules, board, C("7H"));
        Assert.Equal(new[] { DurakRules.TakeUp, 100 + C("9H"), 100 + C("6S") }.Order(), rules.Moves(Read(board)).Order());
        Play(rules, board, 100 + C("9H"));
        Assert.Equal(new[] { C("7D"), DurakRules.Done }.Order(), rules.Moves(Read(board)).Order());
        Play(rules, board, DurakRules.Done);
        var t = Read(board);
        Assert.Equal((DurakRules.AttackStage, 1, 0), (t.Stage, t.Turn, DurakRules.Defender(t)));
    }

    [Fact]
    public void Durak_ADefenderWhoTakesMissesTheTurn()
    {
        var rules = new DurakRules();
        var board = Bout(rules, 3, 0, "7H KC", "9D 8C", "TD 7D");
        Play(rules, board, C("7H"));
        Play(rules, board, DurakRules.TakeUp);
        Assert.Equal(2, Read(board).Turn); // the player beyond may add a seven
        Play(rules, board, C("7D"));
        var t = Read(board);
        Assert.Equal((DurakRules.AttackStage, 2, 4), (t.Stage, t.Turn, t.Hands[1].Count));
    }

    [Fact]
    public void Durak_AnAttackMayBePassedOn()
    {
        var rules = new DurakRules();
        var board = Bout(rules, 3, 1, "7H KC", "7D 8C", "TD TH JS");
        Play(rules, board, C("7H"));
        Play(rules, board, DurakRules.PassOn + C("7D"));
        var t = Read(board);
        Assert.Equal((2, 2), (t.Turn, DurakRules.Defender(t)));
        Play(rules, board, 100 + C("TH"));
        Play(rules, board, 200 + C("TD"));
        Assert.DoesNotContain(Read(board).Table, c => c >= 0); // nobody could add, so the round is over
    }

    [Fact]
    public void Durak_TheLastWithCardsIsTheFool()
    {
        var rules = new DurakRules();
        var board = Bout(rules, 2, 0, "KH", "9H 8C");
        Play(rules, board, C("KH"));
        Play(rules, board, DurakRules.TakeUp);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Contains("O is the fool", rules.DescribeResult(board, p => p.ToString()));
    }

    // ── Zsírozás ────────────────────────────────────────────────────

    [Fact]
    public void Zsir_TheLastMatchingCardOrSevenTakes_AndTheLeaderMayGoOn()
    {
        var rules = new ZsirRules();
        var board = Dealt(rules, 2);
        Arrange(board, t => { t.Stock.Clear(); SetHands(t, "7S AH 9C", "TD TH 9D"); });
        Play(rules, board, C("TD"));
        Play(rules, board, C("7S"));
        var t = Read(board);
        Assert.Equal((1, 2), (t.Turn, rules.Moves(t).Count)); // the ten of hearts, or stop
        Play(rules, board, C("TH"));
        Play(rules, board, C("AH"));
        t = Read(board);
        Assert.Equal((30, 0), (ZsirRules.Points(t, 1), ZsirRules.Points(t, 0)));
    }

    // ── Climbing ────────────────────────────────────────────────────

    private static bool Has(ClimbingRules rules, string hand, Combo kind, int length = 1) => rules.Plays(Pack(hand), null).Any(m => m.Kind == kind && m.Length == length);

    [Fact]
    public void Runs_NeedTheRightLength_AndStopAtTheAce()
    {
        Assert.False(Has(new MurlanRules(), "3S 4S 5S 6S", Combo.Run, 4));
        Assert.True(Has(new MurlanRules(), "TS JS QS KS AS", Combo.Run, 5));
        Assert.False(Has(new MurlanRules(), "JS QS KS AS 2S", Combo.Run, 5));
        Assert.True(Has(new TienLenRules(), "3S 4H 5S", Combo.Run, 3));
        Assert.True(Has(new TienLenRules(), "3S 3H 4S 4H 5S 5H", Combo.PairRun, 3));
        Assert.True(Has(new DouDizhuRules(), "3S 3H 3D 4S 4H 4D 7S 8S", Combo.TripleAndSingle, 2));
        Assert.True(Has(new DouDizhuRules(), "3S 3H 3D 3C 7S 8S", Combo.FourAndSingles));
        Assert.False(Has(new DouDizhuRules(), "2S 2H 2D AS AH AD", Combo.TripleRun, 2));
    }

    [Fact]
    public void Bombs_BeatOtherPlays_ButOnlyTwosInTienLen()
    {
        var four = Pack("4S 4H 4D 4C");
        var king = new ClimbingRules.Made(Combo.Single, 1, 10);
        Assert.Contains(new MurlanRules().Plays(four, king), m => m.Kind == Combo.Four);
        var rules = new TienLenRules();
        Assert.DoesNotContain(rules.Plays(four, new ClimbingRules.Made(Combo.Single, 1, 10 * 4 + 3)), m => m.Kind == Combo.Four);
        Assert.Contains(rules.Plays(four, new ClimbingRules.Made(Combo.Single, 1, 12 * 4)), m => m.Kind == Combo.Four);
        Assert.Contains(rules.Plays(Pack("3S 3H 4S 4H 5S 5H 6S 6H"), new ClimbingRules.Made(Combo.Pair, 1, 12 * 4 + 1)), m => m is { Kind: Combo.PairRun, Length: 4 });
    }

    [Fact]
    public void TienLen_SuitsBreakTies()
    {
        var rules = new TienLenRules();
        var last = rules.Plays(Pack("9D"), null)[0];
        Assert.DoesNotContain(rules.Plays(Pack("9C 9S"), last), m => m.Kind == Combo.Single);
        Assert.Single(rules.Plays(Pack("9H"), last));
    }

    [Fact]
    public void PickedCards_ArePlayed_WhenTheyMakeTheCombination()
    {
        var rules = new DouDizhuRules();
        var t = new CardTable(3) { Stage = ClimbingRules.PlayStage };
        SetHands(t, "9S 9H 9D 3C KS", "4S 5S", "6S 7S");
        foreach (int c in Pack("9S 9H 9D KS")) t.Picked.Add(c);
        rules.Play(t, new ClimbingRules.Made(Combo.TripleAndSingle, 1, 6).Code);
        Assert.Equal([C("3C")], t.Hands[0]);
    }

    [Fact]
    public void EverythingAHandCanPlay_IsWhatItSays()
    {
        var rng = new Random(4);
        foreach (ClimbingRules rules in new ClimbingRules[] { new MurlanRules(), new TienLenRules(), new DouDizhuRules() })
            for (int k = 0; k < 60; k++)
            {
                var hand = CardRules.Shuffle(Enumerable.Range(0, rules is TienLenRules ? 52 : 54), rng).Take(18).ToList();
                foreach (var made in rules.Plays(hand, null))
                {
                    var cards = rules.CardsFor(hand, made);
                    Assert.Equal(cards.Count, cards.Distinct().Count());
                    Assert.True(rules.IsMade(cards, made), $"{rules.Type} {made}: {string.Join(' ', cards)}");
                    Assert.Equal(made, ClimbingRules.Made.From(made.Code));
                }
            }
    }

    [Fact]
    public void DouDizhu_BombsAndASpringDoubleTheStake()
    {
        var rules = new DouDizhuRules();
        var board = Dealt(rules, 3);
        Play(rules, board, DouDizhuRules.Bid + 3);
        var t = Read(board);
        Assert.Equal((1, 20), (DouDizhuRules.Landlord(t), t.Hands[1].Count));
        Arrange(board, x => SetHands(x, "3S", "4S 4H 4D 4C", "5S"));
        Play(rules, board, new ClimbingRules.Made(Combo.Four, 1, 1).Code);
        t = Read(board);
        Assert.Equal((-12, 24, -12), (t.Score(0), t.Score(1), t.Score(2)));
    }

    [Fact]
    public void Murlan_TheLastGivesTheirBestCard()
    {
        var rules = new MurlanRules();
        var board = Dealt(rules, 4);
        Arrange(board, t =>
        {
            t.Numbers[CardTable.Free + 10] = 0;
            t.Turn = 0;
            SetHands(t, "3S", "4S", "5S", "6S");
        });
        Play(rules, board, new ClimbingRules.Made(Combo.Single, 1, 0).Code);
        Play(rules, board, new ClimbingRules.Made(Combo.Single, 1, 1).Code);
        Play(rules, board, new ClimbingRules.Made(Combo.Single, 1, 2).Code);
        var t = Read(board);
        Assert.Equal((3, 2, 1, 0), (t.Score(0), t.Score(1), t.Score(2), t.Score(3)));
        rules.ExecuteMove(board, CardRules.DealFrom + 3, CardTable.StockCell, (Player)(t.Turn + 1));
        t = Read(board);
        Assert.Equal((MurlanRules.GiveStage, 0), (t.Stage, t.Turn));
        Assert.All(rules.Moves(t), m => Assert.InRange(ClimbingRules.RankOf(m - MurlanRules.Give), 0, 7));
    }
}
