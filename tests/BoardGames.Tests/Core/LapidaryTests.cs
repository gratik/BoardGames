using System;
using System.Linq;
using static BoardGames.App.Core.Services.GemShop;
using L = BoardGames.App.Core.Services.LapidaryRules;

namespace BoardGames.Tests.Core;

/// <summary>Lapidary: the shop, taking gems, buying, reserving, patrons, the last round and the computer.</summary>
public class LapidaryTests
{
    private static (L Rules, Board Board) NewGame(int players = 2, int seed = 7)
    {
        var rules = new L(new Random(1));
        var board = new Board(new BoardConfiguration(L.Size, L.Size) { Players = players });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, L.DealFrom + seed, board.CellCount - 1, Player.X);
        return (rules, board);
    }

    private static Player Other(Player p) => p == Player.X ? Player.O : Player.X;
    private static void Click(L rules, Board board, int cell) => rules.ExecuteMove(board, -1, cell, L.ToAct(board));
    private static void Press(L rules, Board board, int from) => rules.ExecuteMove(board, from, 0, L.ToAct(board));

    [Fact]
    public void TheCards_AreFairToEveryGem()
    {
        Assert.Equal([40, 30, 20], Enumerable.Range(0, 3).Select(l => GemShop.Cards.Count(c => c.Level == l)));
        Assert.Single(Enumerable.Range(0, Colours).Select(g => (GemShop.Cards.Where(c => c.Gem == g).Sum(c => c.Points), GemShop.Cards.Sum(c => c.Cost[g]), Patrons.Sum(p => p[g]))).Distinct());
        Assert.Equal(90, GemShop.Cards.Select(c => $"{c.Gem}:{string.Join(",", c.Cost)}").Distinct().Count());
    }

    [Theory, InlineData(2, 4), InlineData(3, 5), InlineData(4, 7)]
    public void TheShop(int players, int gems)
    {
        var (rules, board) = NewGame(players);
        var s = rules.Read(board);
        Assert.Equal([gems, gems, gems, gems, gems, 5], s.Bank);
        Assert.Equal((players + 1, 36, 26, 16), (s.Waiting.Count, s.Left[0], s.Left[1], s.Left[2]));
        Assert.True(rules.IsSecret(L.PackCells) && rules.IsSecret(L.PackCells + 89) && !rules.IsSecret(L.TableCell(0)));
    }

    [Fact]
    public void TakingGems_ThreeDifferentOrTwoAlikeFromFour()
    {
        var (rules, board) = NewGame();
        var p = L.ToAct(board);
        Click(rules, board, L.BankCells);
        Assert.Contains(L.BankCells, rules.GetValidDestinations(board, -1, p));
        Click(rules, board, L.BankCells + 1);
        Assert.DoesNotContain(L.BankCells, rules.GetValidDestinations(board, -1, p));
        Click(rules, board, L.BankCells + 2);
        Assert.Equal(Other(p), L.ToAct(board));
        Assert.Equal([1, 1, 1, 0, 0, 0], rules.Read(board).Held[(int)p - 1]);
        // Three are left of the garnets: no two of those now, but jet still has four.
        Click(rules, board, L.BankCells);
        Assert.DoesNotContain(L.BankCells, rules.GetValidDestinations(board, -1, Other(p)));
        Press(rules, board, L.BackFrom);
        Assert.Equal(3, board.GetCount(L.BankCells));
        Click(rules, board, L.BankCells + 4);
        Click(rules, board, L.BankCells + 4);
        Assert.Equal((p, 2), (L.ToAct(board), board.GetCount(L.HeldCell(Other(p), 4))));
    }

    [Fact]
    public void Buying_UsesJewelleryFirst_ThenGems_ThenGold()
    {
        var (rules, board) = NewGame();
        var p = L.ToAct(board);
        int card = Array.FindIndex(GemShop.Cards, c => c.Level == 1 && c.Gem == 0 && c.Points == 1 && c.Cost[1] == 3); // 3 jade, 2 lapis, 2 pearl
        board.SetCount(L.TableCell(4), card + 1);
        board.SetCount(L.MadeCell(p, 1), 1);
        foreach (var (gem, n) in new[] { (1, 2), (2, 2), (3, 1), (5, 1) }) board.SetCount(L.HeldCell(p, gem), n);
        Click(rules, board, L.TableCell(4));
        Press(rules, board, L.BuyFrom);
        var s = rules.Read(board);
        Assert.Equal((0, 1, 1, 1), (s.Held[(int)p - 1].Sum(), s.Made[(int)p - 1][0], s.Points[(int)p - 1], s.Bought[(int)p - 1]));
        Assert.Equal([4, 6, 6, 5, 4, 6], s.Bank);
        Assert.True(s.Table[4] >= 0 && s.Left[1] == 25);
    }

    [Fact]
    public void Reserving_GivesGold_AndAnUnseenCardStaysSecret_UpToThree()
    {
        var (rules, board) = NewGame();
        var p = L.ToAct(board);
        for (int k = 0; k < 3; k++)
        {
            Click(rules, board, k == 0 ? L.PackCell(2) : L.TableCell(k));
            Press(rules, board, L.ReserveFrom);
            Click(rules, board, L.BankCells + k);
            Press(rules, board, L.TakeFrom);
        }
        Assert.Equal(3, board.GetCount(L.HeldCell(p, Gold)));
        Assert.True(rules.IsPrivate(L.ReservedCell(p, 0), board.GetPiece(L.ReservedCell(p, 0))) && !rules.IsPrivate(L.ReservedCell(p, 1), board.GetPiece(L.ReservedCell(p, 1))));
        Click(rules, board, L.TableCell(3));
        Assert.DoesNotContain(L.ReserveFrom, rules.GetAvailableMoves(board, p));
        Assert.DoesNotContain(L.PackCell(0), rules.GetValidDestinations(board, -1, p));
    }

    [Fact]
    public void NoMoreThanTenGems()
    {
        var (rules, board) = NewGame();
        var p = L.ToAct(board);
        board.SetCount(L.HeldCell(p, 3), 9);
        foreach (int g in new[] { 0, 1, 2 }) Click(rules, board, L.BankCells + g);
        Assert.Equal(p, L.ToAct(board));
        Click(rules, board, L.HeldCell(p, 3));
        Click(rules, board, L.HeldCell(p, 0));
        Assert.Equal((Other(p), 10), (L.ToAct(board), rules.Read(board).Held[(int)p - 1].Sum()));
    }

    [Fact]
    public void APatronCallsByItself_AndTheRoundIsPlayedOut_FewestCardsWinTies()
    {
        var s = GemShop.Deal(2, new Random(5));
        (s.Turn, s.First) = (0, 0);
        s.Waiting = [0];                                   // four garnet and four jade
        s.Made[0] = [4, 3, 0, 0, 0];
        s.Points[0] = 12;
        s.Table[0] = Array.FindIndex(GemShop.Cards, c => c.Gem == 1 && c.Points == 0);
        s.Held[0] = [5, 5, 5, 5, 5, 5];
        s.Do(new(Kind.Buy, 0));
        s.EndTurn();
        Assert.Equal((15, 0, true, false), (s.Points[0], s.Waiting.Count, s.Last, s.Over));
        s.EndTurn();
        Assert.True(s.Over);
        (s.Points[1], s.Bought[0], s.Bought[1]) = (15, 9, 8);
        Assert.Equal([1], s.Winners());
    }

    [Fact]
    public void WithNothingToDo_OneOfEachGemGoesBack()
    {
        var (rules, board) = NewGame();
        var p = L.ToAct(board);
        for (int g = 0; g < Colours; g++) board.SetCount(L.BankCells + g, 0);
        for (int k = 0; k < 12; k++) board.SetCount(L.TableCell(k), Array.FindIndex(GemShop.Cards, c => c.Cost.Max() == 7) + 1);
        for (int k = 0; k < 3; k++) { board.MakeMove(L.ReservedCell(p, k), p, PieceType.Queen); board.SetCount(L.ReservedCell(p, k), 90); }
        board.SetCount(L.HeldCell(p, 0), 4);
        board.SetCount(L.HeldCell(p, 2), 1);
        Press(rules, board, L.PassFrom);
        var s = rules.Read(board);
        Assert.Equal([3, 0, 0, 0, 0, 0], s.Held[(int)p - 1]);
        Assert.Equal([1, 0, 1, 0, 0, 5], s.Bank);
        Assert.Equal(Other(p), L.ToAct(board));
    }

    [Theory, InlineData(2, Difficulty.Medium), InlineData(3, Difficulty.Easy), InlineData(4, Difficulty.Medium), InlineData(2, Difficulty.Hard)]
    public void TheComputersPlayAWholeGame(int players, Difficulty level)
    {
        for (int seed = 0; seed < (level == Difficulty.Hard ? 1 : 6); seed++)
        {
            var (rules, board) = NewGame(players, seed);
            for (int k = 0; k < 2000 && rules.CheckResult(board) == GameResult.InProgress; k++)
            {
                var p = L.ToAct(board);
                int move = rules.ChooseAiMove(board, p, level)!.Value;
                rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
                var s = rules.Read(board);
                Assert.True(s.Bank.All(n => n >= 0));
                for (int g = 0; g < 6; g++) Assert.Equal(g == 5 ? 5 : players switch { 2 => 4, 3 => 5, _ => 7 }, s.Bank[g] + s.Held.Sum(h => h[g]) + board.GetCount(L.PickedCells + g));
            }
            Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
        }
    }

    [Fact]
    public void ABuyer_MayPayGold_AndKeepAGem()
    {
        var (rules, board) = NewGame();
        var p = L.ToAct(board);
        int card = Array.FindIndex(GemShop.Cards, c => c.Level == 1 && c.Gem == 0 && c.Points == 1 && c.Cost[1] == 3); // 3 jade, 2 lapis, 2 pearl
        board.SetCount(L.TableCell(4), card + 1);
        foreach (var (gem, n) in new[] { (1, 3), (2, 2), (3, 1), (5, 2) }) board.SetCount(L.HeldCell(p, gem), n); // one pearl short, one gold over
        Click(rules, board, L.TableCell(4));
        Assert.Contains(rules.GetActions(board, p), a => a.Label == "Buy it, with 1 gold");
        Press(rules, board, L.SpareFrom + 1);
        Assert.Contains(rules.GetActions(board, p), a => a.Label == "Buy it, with 2 gold");
        Assert.DoesNotContain(rules.GetActions(board, p), a => a.From >= L.SpareFrom); // the gold is spent
        Press(rules, board, L.BuyFrom);
        Assert.Equal([0, 1, 0, 0, 0, 0], rules.Read(board).Held[(int)p - 1]);
        Assert.Equal(Other(p), L.ToAct(board));
    }

    [Fact]
    public void LettingTheCardGo_ForgetsTheGemsToKeep()
    {
        var (rules, board) = NewGame();
        var p = L.ToAct(board);
        int card = Array.FindIndex(GemShop.Cards, c => c.Level == 0 && c.Points == 0);
        board.SetCount(L.TableCell(0), card + 1);
        for (int g = 0; g < 6; g++) board.SetCount(L.HeldCell(p, g), g == 5 ? 2 : 1);
        Click(rules, board, L.TableCell(0));
        Press(rules, board, rules.GetActions(board, p).First(a => a.From >= L.SpareFrom).From);
        Press(rules, board, L.BackFrom);
        Click(rules, board, L.TableCell(0));
        Assert.Contains(rules.GetActions(board, p), a => a.Label == "Buy it");
    }

    [Fact]
    public void OfTwoPatrons_ThePlayerChooses()
    {
        var (rules, board) = NewGame();
        var p = L.ToAct(board);
        var first = rules.Read(board);
        int[] patrons = [first.Waiting[0], first.Waiting[1]];
        for (int g = 0; g < Colours; g++) board.SetCount(L.MadeCell(p, g), Math.Max(Patrons[patrons[0]][g], Patrons[patrons[1]][g]));
        board.SetCount(L.TableCell(0), Array.FindIndex(GemShop.Cards, c => c.Level == 0 && c.Points == 0) + 1);
        for (int g = 0; g < Colours; g++) board.SetCount(L.HeldCell(p, g), 2);
        Click(rules, board, L.TableCell(0));
        Press(rules, board, L.BuyFrom);
        Assert.Equal((p, 0), (L.ToAct(board), rules.ScoreOf(board, p)));
        Assert.True(rules.GetValidDestinations(board, -1, p) is var open && open.Contains(0) && open.Contains(1));
        Assert.InRange(rules.ChooseAiMove(board, p, Difficulty.Hard)!.Value, 0, 2);
        Click(rules, board, 1);
        var s = rules.Read(board);
        Assert.Equal((3, Other(p)), (rules.ScoreOf(board, p), L.ToAct(board)));
        Assert.Contains(patrons[0], s.Waiting);
        Assert.DoesNotContain(patrons[1], s.Waiting);
    }

    [Fact]
    public void WithOneKindOfGemLeft_TheComputerDoesntPickItUpAndPutItBackForEver()
    {
        var (rules, board) = NewGame();
        var p = L.ToAct(board);
        for (int g = 0; g < 6; g++) board.SetCount(L.BankCells + g, g == 1 ? 4 : 0);
        for (int k = 0; k < 3; k++) board.SetCount(L.ReservedCell(p, k), 80 + k);
        board.SetCount(L.HeldCell(p, 1), 3); // enough jade already: the options are one or two more
        for (int i = 0; i < 40 && L.ToAct(board) == p; i++)
        {
            int m = rules.ChooseAiMove(board, p, Difficulty.Easy)!.Value;
            rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
        }
        Assert.Equal(Other(p), L.ToAct(board));
    }
}
