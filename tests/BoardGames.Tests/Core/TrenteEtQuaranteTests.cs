using System;
using System.Collections.Generic;
using System.Linq;
using R = BoardGames.App.Core.Services.TrenteEtQuaranteRules;
using T = BoardGames.App.Core.Services.TrenteTable;

namespace BoardGames.Tests.Core;

/// <summary>Trente et quarante: the rows, the four chances, void and barred deals, the betting, the end and the computer.</summary>
public class TrenteEtQuaranteTests
{
    private const int Rouge = 0, Noir = 1, Couleur = 2, Inverse = 3;

    private static (R Rules, Board Board) NewGame(int players = 2, int variant = 0, int seed = 5)
    {
        var rules = new R(new Random(1));
        var board = new Board(new BoardConfiguration(R.Size, R.Size) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, R.DealFrom + seed, board.CellCount - 1, Player.X);
        return (rules, board);
    }

    /// <summary>Puts rows with these totals next in the shoe, the first card of all red or black.</summary>
    private static void Next(Board board, int black, int red, bool firstRed)
    {
        int at = R.Shoe + board.GetCount(7 * R.Size + 3);
        foreach (int total in new[] { black, red })
        {
            // Two tens and a card that leave the total at 30 or less, then one that takes it past.
            int last = total == 31 ? 5 : 10, third = total - 20 - last;
            foreach (int rank in new[] { 10, 10, third, last }) board.SetCount(at++, Card.Of(firstRed ? 1 : 0, rank) + 1);
        }
    }

    private static void Click(R rules, Board board, int chance) => rules.ExecuteMove(board, -1, R.Areas + chance, R.ToAct(board));
    private static void Press(R rules, Board board, int button) => rules.ExecuteMove(board, button, 0, R.ToAct(board));
    private static void Bet(R rules, Board board, params int[] chances) { foreach (int c in chances) Click(rules, board, c); Press(rules, board, R.DoneFrom); }
    private static int Purse(Board board, Player p) => board.GetCount(R.Cell(p, 0));

    [Fact]
    public void Insurance_ButtonAndPremium()
    {
        var (rules, board) = NewGame();
        Press(rules, board, R.ChipFrom + 2);
        Click(rules, board, Rouge);
        Assert.Contains(rules.GetActions(board, Player.X), a => a.From == R.InsureFrom && a.Label == "Insure for 1 and finish");

        var (rules90, board90) = NewGame(seed: 6);
        for (int k = 0; k < 9; k++) Click(rules90, board90, Rouge);
        Assert.DoesNotContain(rules90.GetActions(board90, Player.X), a => a.From == R.InsureFrom);

        var (rulesSplit, boardSplit) = NewGame(seed: 7);
        Press(rulesSplit, boardSplit, R.ChipFrom + 1);
        Click(rulesSplit, boardSplit, Rouge);
        Click(rulesSplit, boardSplit, Couleur);
        Assert.DoesNotContain(rulesSplit.GetActions(boardSplit, Player.X), a => a.From == R.InsureFrom);

        var (rulesEmpty, boardEmpty) = NewGame(seed: 8);
        Press(rulesEmpty, boardEmpty, R.ChipFrom + 2);
        Click(rulesEmpty, boardEmpty, Rouge);
        boardEmpty.SetCount(R.Cell(Player.X, 0), 0);
        Assert.DoesNotContain(rulesEmpty.GetActions(boardEmpty, Player.X), a => a.From == R.InsureFrom);

        var t = T.Open(2, 10, 0);
        t.Place(0, Rouge, 100);
        Assert.Equal(1, t.InsurancePremium(0));
        t.Bet[0, Rouge] = 110;
        Assert.Equal(2, t.InsurancePremium(0));
        t.Bet[0, Rouge] = 200;
        Assert.Equal(2, t.InsurancePremium(0));
        t.Bet[0, Rouge] = 100;
        t.Place(0, Couleur, 150);
        Assert.Equal(3, t.InsurancePremium(0));
    }

    [Fact]
    public void ThirtyOneAndInsuredBet_ReturnsOneHundredAndBarsTen()
    {
        var (rules, board) = NewGame();
        Next(board, 31, 31, true);
        Press(rules, board, R.ChipFrom + 2);
        Click(rules, board, Rouge);
        Press(rules, board, R.ChipFrom);
        Click(rules, board, Inverse);
        Press(rules, board, R.InsureFrom);
        Click(rules, board, Noir);
        Press(rules, board, R.DoneFrom);

        Assert.Equal(0, board.GetCount(R.Cell(Player.X, 5)));
        Assert.Equal(10, board.GetCount(R.Cell(Player.X, 8)));
        Assert.Contains(rules.GetActions(board, Player.X), a => a.From == R.DivideFrom || a.From == R.WaitFrom);
    }

    [Fact]
    public void OnlyInsuredBetters_OnThirtyOneNobodyIsAskedAndOpenerMoves()
    {
        var (rules, board) = NewGame();
        Next(board, 31, 31, true);
        Press(rules, board, R.ChipFrom + 2);
        Click(rules, board, Rouge);
        Press(rules, board, R.InsureFrom);
        Press(rules, board, R.ChipFrom + 2);
        Click(rules, board, Noir);
        Press(rules, board, R.InsureFrom);
        Assert.Equal(Player.O, R.ToAct(board));
        Assert.DoesNotContain(rules.GetActions(board, Player.O), a => a.From == R.DivideFrom || a.From == R.WaitFrom);
        Assert.Equal(0, board.GetCount(7 * R.Size));
    }

    [Fact]
    public void EarlierBarredBet_RemainsBarredWhenANewBetIsInsured()
    {
        var (rules, board) = NewGame();
        Next(board, 31, 31, true);
        Bet(rules, board, Rouge);
        Bet(rules, board, Noir);
        Press(rules, board, R.WaitFrom);
        Press(rules, board, R.WaitFrom);

        Next(board, 31, 31, true);
        Press(rules, board, R.ChipFrom + 2);
        Click(rules, board, Rouge);
        Press(rules, board, R.InsureFrom);
        Press(rules, board, R.ChipFrom + 2);
        Click(rules, board, Noir);
        Press(rules, board, R.InsureFrom);

        Assert.Equal(10, board.GetCount(R.Cell(Player.X, 5)));
        Assert.Equal(10, board.GetCount(R.Cell(Player.O, 6)));
    }

    [Fact]
    public void WinLossAndVoid_PremiumIsChargedAndChangeIncludesIt()
    {
        var win = NewGame(seed: 9);
        var (winRules, winBoard) = win;
        winBoard.SetCount(R.Cell(Player.X, 0), 350);
        Next(winBoard, 40, 35, true);
        Press(winRules, winBoard, R.ChipFrom + 2);
        Click(winRules, winBoard, Rouge);
        Click(winRules, winBoard, Rouge);
        Press(winRules, winBoard, R.InsureFrom);
        Click(winRules, winBoard, Noir);
        Press(winRules, winBoard, R.DoneFrom);
        Assert.Equal(198, winRules.Read(winBoard).Change[0]);

        var loss = NewGame(seed: 10);
        var (lossRules, lossBoard) = loss;
        lossBoard.SetCount(R.Cell(Player.X, 0), 350);
        Next(lossBoard, 35, 40, true);
        Press(lossRules, lossBoard, R.ChipFrom + 2);
        Click(lossRules, lossBoard, Rouge);
        Click(lossRules, lossBoard, Rouge);
        Press(lossRules, lossBoard, R.InsureFrom);
        Click(lossRules, lossBoard, Noir);
        Press(lossRules, lossBoard, R.DoneFrom);
        Assert.Equal(-202, lossRules.Read(lossBoard).Change[0]);

        var voidDeal = NewGame(seed: 11);
        var (voidRules, voidBoard) = voidDeal;
        voidBoard.SetCount(R.Cell(Player.X, 0), 350);
        Next(voidBoard, 36, 36, true);
        Press(voidRules, voidBoard, R.ChipFrom + 2);
        Click(voidRules, voidBoard, Rouge);
        Click(voidRules, voidBoard, Rouge);
        Press(voidRules, voidBoard, R.InsureFrom);
        Click(voidRules, voidBoard, Noir);
        Press(voidRules, voidBoard, R.DoneFrom);
        Assert.Equal(-2, voidRules.Read(voidBoard).Change[0]);
    }

    [Fact]
    public void InsuranceLastsOneDeal()
    {
        var (rules, board) = NewGame();
        Next(board, 31, 31, true);
        Press(rules, board, R.ChipFrom + 2);
        Click(rules, board, Rouge);
        Press(rules, board, R.InsureFrom);
        Press(rules, board, R.ChipFrom + 2);
        Click(rules, board, Noir);
        Press(rules, board, R.InsureFrom);
        Assert.Equal(0, board.GetCount(R.Cell(Player.X, 12)));

        Next(board, 31, 31, true);
        Press(rules, board, R.ChipFrom);
        Click(rules, board, Rouge);
        Press(rules, board, R.DoneFrom);
        Press(rules, board, R.ChipFrom);
        Click(rules, board, Noir);
        Press(rules, board, R.DoneFrom);
        Assert.Equal(10, board.GetCount(R.Cell(Player.O, 5)));
    }

    [Fact]
    public void InsuredBetIsReturnedInTheLastDeal()
    {
        var (rules, board) = NewGame(variant: 0);
        board.SetCount(R.Cell(Player.X, 0), 350);
        for (int deal = 1; deal <= 9; deal++)
        {
            Next(board, 35, 36, true);
            Bet(rules, board, Rouge);
            Bet(rules, board, Noir);
        }
        Next(board, 31, 31, true);
        Press(rules, board, R.ChipFrom + 2);
        Click(rules, board, Rouge);
        Click(rules, board, Rouge);
        Press(rules, board, R.InsureFrom);
        Click(rules, board, Noir);
        Press(rules, board, R.DoneFrom);
        Assert.Equal(0, board.GetCount(R.Cell(Player.X, 5)));
    }

    [Fact]
    public void TheComputer_InsuresOnlyWhenItCostsAHundredth()
    {
        var exactly = T.Open(2, 10, 0);
        exactly.Place(0, Rouge, 100);
        Assert.True(R.ShouldInsure(exactly, 0));

        var partial = T.Open(2, 10, 0);
        partial.Place(0, Rouge, 110);
        Assert.False(R.ShouldInsure(partial, 0));
    }

    [Theory]
    [InlineData(37, 33, true, Rouge, Couleur)]
    [InlineData(37, 33, false, Rouge, Inverse)] // Red wins, though the first card of all is black
    [InlineData(32, 40, false, Noir, Couleur)]
    [InlineData(32, 40, true, Noir, Inverse)]
    public void TheLowerRowWins_AndTheVeryFirstCardDecidesCouleur(int black, int red, bool firstRed, int grand, int petit)
    {
        var (rules, board) = NewGame();
        Next(board, black, red, firstRed);
        Bet(rules, board, grand, petit);
        Bet(rules, board, grand ^ 1, petit ^ 1);
        Assert.Equal((black, red), (board.GetCount(R.Totals), board.GetCount(R.Totals + 1)));
        Assert.Equal((220, 180), (Purse(board, Player.X), Purse(board, Player.O)));
        Assert.Contains($"{R.Names[grand]} and {R.Names[petit]} win", R.Announce(board));
        Assert.Equal(Player.O, R.ToAct(board)); // the opening goes round
    }

    [Fact]
    public void Values_AndEveryRowOfAShoe_StopsAsSoonAsItIsOverThirty()
    {
        Assert.Equal([1, 9, 10, 10, 10, 10], new[] { 1, 9, 10, 11, 12, 13 }.Select(r => R.ValueOf(Card.Of(2, r))));
        var (rules, board) = NewGame(variant: 1);
        Assert.All(Enumerable.Range(0, 52), c => Assert.Equal(6, Enumerable.Range(R.Shoe, R.Cards).Count(k => board.GetCount(k) == c + 1)));
        for (int deal = 0; deal < 20; deal++)
        {
            for (int k = 0; k < 2; k++) if (board.GetCount(7 * R.Size) == 0) Bet(rules, board, k);
            for (int row = 0; row < 2; row++)
            {
                var cards = Enumerable.Range(row * R.Size, R.Size).Select(board.GetCount).TakeWhile(c => c > 0).Select(c => R.ValueOf(c - 1)).ToList();
                Assert.Equal(board.GetCount(R.Totals + row), cards.Sum());
                Assert.InRange(cards.Sum(), 31, 40);
                Assert.True(cards.SkipLast(1).Sum() <= 30);
            }
            while (board.GetCount(7 * R.Size) == 1) Press(rules, board, R.DivideFrom);
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
    }

    [Fact]
    public void EqualTotals_GiveTheBetsBack()
    {
        var (rules, board) = NewGame();
        Next(board, 34, 34, true);
        Bet(rules, board, Rouge);
        Bet(rules, board, Noir, Noir);
        Assert.Equal((200, 200), (Purse(board, Player.X), Purse(board, Player.O)));
        Assert.StartsWith("Quatre après", R.Announce(board));
    }

    [Fact]
    public void ThirtyOneTwice_BarsEveryBet_ToBeDividedOrToWait()
    {
        var (rules, board) = NewGame();
        Next(board, 31, 31, true);
        Bet(rules, board, Rouge, Couleur);
        Bet(rules, board, Noir);
        Assert.Equal([R.DivideFrom, R.WaitFrom], rules.GetActions(board, Player.X).Select(a => a.From));
        Press(rules, board, R.WaitFrom);
        Press(rules, board, R.DivideFrom);
        Assert.Equal((180, 195), (Purse(board, Player.X), Purse(board, Player.O)));
        // With a barred bet a player need not bet again; without one, they must.
        Assert.Equal(Player.O, R.ToAct(board));
        Assert.DoesNotContain(rules.GetActions(board, Player.O), a => a.From == R.DoneFrom);
        Next(board, 40, 35, false); // Rouge and Inverse
        Bet(rules, board, Noir);
        Press(rules, board, R.DoneFrom);
        Assert.Equal((190, 185), (Purse(board, Player.X), Purse(board, Player.O))); // Rouge is freed without winnings, Couleur is lost
        Assert.Equal(190, rules.ScoreOf(board, Player.X));
    }

    [Fact]
    public void ABarredBet_StaysThroughAVoidDeal_AndMayBeDividedAtTheNextThirtyOne()
    {
        var (rules, board) = NewGame();
        Next(board, 31, 31, true);
        Bet(rules, board, Rouge, Rouge);
        Bet(rules, board, Noir);
        Press(rules, board, R.WaitFrom);
        Press(rules, board, R.WaitFrom);
        Next(board, 36, 36, true);
        Press(rules, board, R.DoneFrom);
        Press(rules, board, R.DoneFrom);
        Assert.Equal((20, 10), (board.GetCount(R.Cell(Player.X, 5)), board.GetCount(R.Cell(Player.O, 6))));
        Next(board, 31, 31, true);
        Bet(rules, board, Rouge); // a new bet of the third deal is barred with the old one
        Press(rules, board, R.DoneFrom);
        Assert.Equal(30, board.GetCount(R.Cell(Player.X, 5)));
        Press(rules, board, R.DivideFrom);
        Assert.Equal((185, 0), (Purse(board, Player.X), board.GetCount(R.Cell(Player.X, 5))));
    }

    [Fact]
    public void Betting_HasItsLimits()
    {
        var (rules, board) = NewGame();
        Assert.DoesNotContain(rules.GetActions(board, Player.X), a => a.From == R.DoneFrom); // at least ten
        Press(rules, board, R.ChipFrom + 1);
        Click(rules, board, Rouge);
        Assert.DoesNotContain(R.Areas + Noir, rules.GetValidDestinations(board, -1, Player.X)); // not both of a pair
        Assert.Contains(R.Areas + Inverse, rules.GetValidDestinations(board, -1, Player.X));
        Press(rules, board, R.BackFrom);
        Assert.Equal(200, Purse(board, Player.X));
        Assert.Contains(R.Areas + Noir, rules.GetValidDestinations(board, -1, Player.X));
        var t = T.Open(2, 10, 0);
        t.Purse[0] = 500;
        t.Place(0, Rouge, 100);
        t.Place(0, Rouge, 100);
        Assert.False(t.CanBet(0, Rouge, 10)); // two hundred on a chance
        Assert.True(t.CanBet(0, Couleur, 100));
        t.Chip[0] = 2;
        t.Place(0, Couleur, 100);
        t.Purse[0] = 60;
        t.Place(0, Couleur, 10);
        Assert.Equal(1, t.Chip[0]); // a hundred no longer fits in the purse
    }

    [Theory, InlineData(0, 10), InlineData(1, 20)]
    public void TheGameEnds_AfterItsDeals_WithBarredBetsDivided(int variant, int deals)
    {
        var (rules, board) = NewGame(3, variant);
        for (int deal = 1; deal <= deals; deal++)
        {
            Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
            Next(board, deal == deals ? 31 : 35, deal == deals ? 31 : 35, true);
            for (int p = 0; p < 3; p++) Bet(rules, board, p);
        }
        Assert.Equal(GameResult.Draw, rules.CheckResult(board));
        Assert.Equal(195, rules.ScoreOf(board, Player.P3));
    }

    [Fact]
    public void WhoeverHasNoCountersIsPassedOver_AndTheLastOneLeftWins()
    {
        T.Coup rouge = new(40, 35, true);
        var t = T.Open(3, 20, 0);
        t.Purse[1] = 5;
        t.Place(0, Rouge, 10);
        t.Stop(() => rouge);
        Assert.Equal(2, t.Turn);
        t.Purse[2] = 0;
        t.Bet[2, Noir] = 10;
        t.Stop(() => rouge);
        Assert.True(t.Over);
        Assert.Equal([210, 5, 0], t.Purse);
    }

    [Fact]
    public void TheShoeIsShuffledAgain_WhenItRunsLow()
    {
        var (rules, board) = NewGame();
        board.SetCount(7 * R.Size + 3, R.Cards - R.Enough + 1);
        Bet(rules, board, Rouge);
        Bet(rules, board, Noir);
        Assert.InRange(board.GetCount(7 * R.Size + 3), 7, 30);
        Assert.All(Enumerable.Range(0, 52), c => Assert.Equal(6, Enumerable.Range(R.Shoe, R.Cards).Count(k => board.GetCount(k) == c + 1)));
    }

    [Fact]
    public void EveryGameHasItsOwnCards()
    {
        static string Cards(int seed) { var (_, b) = NewGame(seed: seed); return string.Join(",", Enumerable.Range(R.Shoe, 20).Select(b.GetCount)); }
        Assert.Equal(10, Enumerable.Range(0, 10).Select(Cards).Distinct().Count());
    }

    [Theory, InlineData(Difficulty.Medium), InlineData(Difficulty.Hard)]
    public void TheComputer_DoesNotLookIntoTheShoe(Difficulty level)
    {
        for (int seed = 0; seed < 4; seed++)
        {
            var (_, board) = NewGame(3, seed: seed);
            var other = board.Clone();
            int[] cards = [.. Enumerable.Range(R.Shoe, R.Cards).Select(board.GetCount).Reverse()];
            for (int k = 0; k < cards.Length; k++) other.SetCount(R.Shoe + k, cards[k]);
            Assert.Equal(new R(new Random(seed)).ChooseAiMove(board, Player.X, level), new R(new Random(seed)).ChooseAiMove(other, Player.X, level));
        }
    }

    [Theory]
    [InlineData(2, Difficulty.Easy, 0), InlineData(3, Difficulty.Easy, 1), InlineData(4, Difficulty.Medium, 0), InlineData(2, Difficulty.Medium, 1)]
    [InlineData(2, Difficulty.Hard, 0), InlineData(4, Difficulty.Hard, 0), InlineData(3, Difficulty.Hard, 1)]
    public void TheComputersPlayAWholeGame_WhichReplaysTheSame(int players, Difficulty level, int variant)
    {
        bool includedInsurance = false;
        for (int seed = 0; seed < (level == Difficulty.Hard ? 2 : 30); seed++)
        {
            var (rules, board) = NewGame(players, variant, seed);
            var again = NewGame(players, variant, seed).Board;
            int k = 0;
            for (; k < 1000 && rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                var p = R.ToAct(board);
                int move = rules.ChooseAiMove(board, p, level)!.Value, from = move / 10000 - 1, to = move % 10000;
                if (from == R.InsureFrom) includedInsurance = true;
                var before = board.Clone();
                rules.ExecuteMove(board, from, to, p);
                new R(new Random(99)).ExecuteMove(again, from, to, p);
                Assert.False(string.IsNullOrEmpty(rules.Describe(before, board, from, to, p)));
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
            Assert.All(Enumerable.Range(0, board.CellCount), i => Assert.Equal((board[i], board.GetCount(i)), (again[i], again.GetCount(i))));
        }
        Assert.Equal(level != Difficulty.Easy, includedInsurance);
    }
}
