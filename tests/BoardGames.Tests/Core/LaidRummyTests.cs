using System;
using System.Collections.Generic;
using System.Linq;
using L = BoardGames.App.Core.Services.LaidRummyRules;

namespace BoardGames.Tests.Core;

/// <summary>Okey 101 and Remi etalat: opening, adding to sets, the discards, the jokers and the scores.</summary>
public class LaidRummyTests
{
    /// <summary>A tile from "k7", "r12"…; a second copy with a trailing '.'; "*" and "*." are the wild ones.</summary>
    private static int T(string s) => s[0] == '*' ? (s.Length > 1 ? 106 : 105) : "krbo".IndexOf(s[0]) * 26 + int.Parse(s[1..].TrimEnd('.')) + (s.EndsWith('.') ? 13 : 0);
    private static List<int> Ts(string s) => [.. s.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(T)];

    private static L Rules(bool okey) => okey ? new Okey101Rules(new Random(1)) : new RemiEtalatRules(new Random(1));

    private static (L Rules, Board Board) NewGame(bool okey, int players = 2, int variant = 0, int seed = 7)
    {
        var rules = Rules(okey);
        var board = new Board(new BoardConfiguration(L.Size, L.Size) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, L.DealFrom + seed, board.CellCount - 1, Player.X);
        return (rules, board);
    }

    private static void Put(Board board, int cell, int tile, Player p) { board.MakeMove(cell, p, PieceType.Mark); board.SetCount(cell, tile); }

    private static void Rack(Board board, Player p, string tiles)
    {
        var all = Ts(tiles);
        for (int k = 0; k < L.RackSize; k++) if (k < all.Count) Put(board, L.RackCell(p, k), all[k], p); else board.UndoMove(L.RackCell(p, k));
        board.SetCount(L.Plates + (int)p - 1, all.Count);
    }

    /// <summary>X to play with this rack and these sets on the table, one to a row.</summary>
    private static (L Rules, Board Board) With(bool okey, string rack, int opened, params string[] sets)
    {
        var (rules, board) = NewGame(okey);
        board.MakeMove(board.CellCount - 1, Player.X, PieceType.None);
        Rack(board, Player.X, rack);
        for (int r = 0; r < sets.Length; r++)
        {
            var set = Ts(sets[r]);
            for (int k = 0; k < set.Count; k++) { Put(board, r * L.Size + k, set[k], Player.None); board.SetCount(L.Before + r * L.Size + k, set[k]); }
        }
        board.SetCount(L.OpenCells, opened);
        return (rules, board);
    }

    private static (L Rules, Board Board) WithVariant(bool okey, int variant, string rack, int opened, params string[] sets)
    {
        var (rules, board) = NewGame(okey, variant: variant);
        board.MakeMove(board.CellCount - 1, Player.X, PieceType.None);
        Rack(board, Player.X, rack);
        for (int r = 0; r < sets.Length; r++)
        {
            var set = Ts(sets[r]);
            for (int k = 0; k < set.Count; k++) { Put(board, r * L.Size + k, set[k], Player.None); board.SetCount(L.Before + r * L.Size + k, set[k]); }
        }
        board.SetCount(L.OpenCells, opened);
        return (rules, board);
    }

    private static void Pick(L rules, Board board, string tiles)
    {
        foreach (int t in Ts(tiles)) rules.ExecuteMove(board, -1, Enumerable.Range(0, L.RackSize).Select(k => L.RackCell(Player.X, k)).First(c => board.GetCount(c) == t), Player.X);
    }

    private static string[] Buttons(L rules, Board board) => [.. rules.GetActions(board, Player.X).Select(a => a.Label)];

    private static void Press(L rules, Board board, string label)
    {
        var a = rules.GetActions(board, Player.X).First(a => a.Label.StartsWith(label));
        rules.ExecuteMove(board, a.From, a.To, Player.X);
    }

    [Theory]
    [InlineData(true, 21, 4), InlineData(false, 14, 3)]
    public void TheDeal_OneMoreForTheFirst_AndEveryTileOnce(bool okey, int each, int players)
    {
        var (_, board) = NewGame(okey, players);
        var racks = Enumerable.Range(1, players).Select(p => L.RackOf(board, (Player)p)).ToList();
        Assert.Equal(players * each + 1, racks.Sum(r => r.Count));
        Assert.Single(racks, r => r.Count == each + 1);
        Assert.Equal(105, Enumerable.Range(L.Wall, 105).Select(board.GetCount).Distinct().Count(t => t > 0));
    }

    [Theory]
    [InlineData("k13", "k1"), InlineData("r5", "r6")]
    public void TheOkey_IsTheNumberAfterTheOneTurnedUp(string up, string okey) => Assert.Equal(T(okey), Okey101Rules.OkeyOf(T(up)));

    [Theory]
    [InlineData(true, "k12 k13 k1", 0), InlineData(false, "k12 k13 k1", 30), InlineData(false, "k1 k2 k3", 15), InlineData(false, "k1 r1 b1", 75)]
    [InlineData(true, "r9 b9 o9 k9", 36), InlineData(false, "r9 b9 o9 k9", 20), InlineData(false, "k3 * *.", 0), InlineData(true, "k3 * *.", 9), InlineData(false, "* k13 k1", 30)]
    public void WhatSetsAreWorth(bool okey, string tiles, int value) => Assert.Equal(value, Rules(okey) is var r && r.Order(Ts(tiles)) is { } set ? r.Value(set) : 0);

    [Fact]
    public void Okey_OpensWith101_NotLess()
    {
        var (rules, board) = With(true, "k11 k12 k13 r11 r12 r13 b10 b11 b12 o3 o7", 0);
        Pick(rules, board, "k11 k12 k13"); Press(rules, board, "Lay the run");
        Pick(rules, board, "r11 r12 r13"); Press(rules, board, "Lay the run");
        Pick(rules, board, "o3");
        Assert.DoesNotContain(Buttons(rules, board), b => b.StartsWith("Discard")); // 72 is too little
        Pick(rules, board, "o3 b10 b11 b12"); Press(rules, board, "Lay the run");
        Pick(rules, board, "o3"); Press(rules, board, "Discard");
        Assert.Equal(L.WithSets, L.Opened(board, Player.X));
        Assert.Equal(Ts("o7"), L.RackOf(board, Player.X));
    }

    [Fact]
    public void Okey_FivePairsOpen_AndSetsMayNotFollow()
    {
        var (rules, board) = With(true, "k1 k1. k2 k2. k3 k3. r4 r4. r5 r5. b6 b7 b8 o1", 0);
        foreach (string pair in new[] { "k1 k1.", "k2 k2.", "k3 k3.", "r4 r4.", "r5 r5." }) { Pick(rules, board, pair); Press(rules, board, "Lay the pair"); }
        Pick(rules, board, "b6 b7 b8");
        Assert.DoesNotContain(Buttons(rules, board), b => b.StartsWith("Lay the run"));
        Pick(rules, board, "b6 b7 b8 o1"); Press(rules, board, "Discard");
        Assert.Equal(L.WithPairs, L.Opened(board, Player.X));
    }

    [Fact]
    public void Okey_ADiscardThatFits_Costs101_ButNotTheLast()
    {
        var (rules, board) = With(true, "k7 o1", L.WithSets, "k4 k5 k6");
        Pick(rules, board, "k7");
        Assert.Contains("Discard the black 7 (costs 101)", Buttons(rules, board));
        rules.ExecuteMove(board, -1, 0, Player.X); // added to the run instead
        Pick(rules, board, "o1"); Press(rules, board, "Discard the orange 1 and go out");
        Assert.True((L.StageOf(board) == L.Stage.Over));
        Assert.Equal(101, rules.ScoreOf(board, Player.X));
        Assert.Equal(-202, rules.ScoreOf(board, Player.O));
    }

    [Fact]
    public void Remi_FirstSetsNeed50_AndARun()
    {
        var (rules, board) = With(false, "k1 r1 b1 k2 k3 k4 o9", 0);
        Pick(rules, board, "k1 r1 b1"); Press(rules, board, "Lay the group"); // 75, but no run
        Pick(rules, board, "o9");
        Assert.DoesNotContain(Buttons(rules, board), b => b.StartsWith("Discard"));
        Pick(rules, board, "o9 k2 k3 k4"); Press(rules, board, "Lay the run");
        Pick(rules, board, "o9");
        Assert.Contains("Discard the orange 9 and go out", Buttons(rules, board));
    }

    [Fact]
    public void Remi_AFreedJoker_MustGoDownWithTwoOfYourOwn()
    {
        var (rules, board) = With(false, "k5 r8 r9 o1 o3", L.WithSets, "k4 * k6");
        Pick(rules, board, "k5"); rules.ExecuteMove(board, -1, 1, Player.X);
        Assert.Contains(105, L.RackOf(board, Player.X));
        Pick(rules, board, "o1");
        Assert.DoesNotContain(Buttons(rules, board), b => b.StartsWith("Discard"));
        Pick(rules, board, "o1 r8 r9 *"); Press(rules, board, "Lay the run");
        Pick(rules, board, "o1");
        Assert.Contains(Buttons(rules, board), b => b.StartsWith("Discard"));
    }

    [Fact]
    public void Remi_ADiscardIsTakenWithThoseAfterIt_AndMustGoDown()
    {
        var (rules, board) = With(false, "k5 k6 o1", L.WithSets);
        foreach (var (t, k) in Ts("r2 k7 b9").Select((t, k) => (t, k))) Put(board, L.Discards + k, t, Player.None);
        board.SetCount(L.ThrownCell, 3);
        board.SetCount(L.StageCell, L.DrawStage);
        rules.ExecuteMove(board, -1, L.Discards + 1, Player.X);
        Assert.Equal(Ts("k5 k6 k7 b9 o1").Order(), L.RackOf(board, Player.X).Order());
        Pick(rules, board, "o1");
        Assert.DoesNotContain(Buttons(rules, board), b => b.StartsWith("Discard"));
        Pick(rules, board, "o1 k5 k6 k7"); Press(rules, board, "Lay the run");
        Pick(rules, board, "b9"); Press(rules, board, "Discard");
        Assert.Equal(Ts("r2 b9"), [L.DiscardAt(board, 0), L.DiscardAt(board, 1)]);
    }

    [Theory]
    [InlineData(false, true), InlineData(true, false)]
    public void AnEmptyWall_IsMixedAgainInRemi_AndEndsTheDealInOkey(bool okey, bool mixed)
    {
        var (rules, board) = With(okey, "k5 r6 o1", 0);
        foreach (var (t, k) in Ts("r2 k7 b9").Select((t, k) => (t, k))) Put(board, L.Discards + k, t, Player.None);
        board.SetCount(L.ThrownCell, 3);
        board.SetCount(L.StageCell, L.DrawStage);
        board.SetCount(L.DrawnCell, 105);
        rules.ExecuteMove(board, L.DrawFrom, 0, Player.X);
        Assert.Equal(mixed ? 4 : 3, L.RackOf(board, Player.X).Count);
        Assert.Equal(mixed, board.GetCount(L.PauseCell) == 0);
        if (mixed) Assert.Equal((1, 1), (L.InWall(board), board.GetCount(L.ThrownCell)));
    }

    [Theory]
    [InlineData(3, "k11 k12 k13 r10 b10 o10 o9", true)]
    [InlineData(3, "k9 k10 k11 r2 b2 o2 o9", false)]
    [InlineData(0, "k11 k12 k13 r10 b10 o10 o9", false)]
    public void Remi_New45OpenOnlyInNewSets(int variant, string rack, bool opens)
    {
        var sets = rack.Contains("k11 k12 k13")
            ? new[] { "k11 k12 k13", "r10 b10 o10" }
            : new[] { "k9 k10 k11", "r2 b2 o2" };
        var (rules, board) = WithVariant(false, variant, "o9", 0, sets);
        for (int r = 0; r < L.TableRows; r++)
            for (int c = 0; c < L.TableCols; c++) board.SetCount(L.Before + r * L.Size + c, 0);
        if (opens) { Pick(rules, board, "o9"); Press(rules, board, "Discard"); }
        else Assert.DoesNotContain(Buttons(rules, board), b => b.StartsWith("Discard"));
        if (opens) Assert.True(L.Opened(board, Player.X) == L.WithSets);
        else Assert.Equal(0, L.Opened(board, Player.X));
    }

    [Fact]
    public void Remi_AtuTwinGoesToThePlayerWhoLaysIt()
    {
        var (rules, board) = WithVariant(false, 3, "r5 r6 r7 k2 o9", L.WithSets);
        board.SetCount(L.TurnedCell, T("r7"));
        Pick(rules, board, "r5 r6 r7"); Press(rules, board, "Lay");
        Assert.Equal(0, board.GetCount(L.AtuCell));
        Pick(rules, board, "o9"); Press(rules, board, "Discard");
        Assert.Equal((int)Player.X, board.GetCount(L.AtuCell));
    }

    [Theory]
    [InlineData("k1", 230)] // 15 laid, 50 for the atu and 50 for going out, all twice
    [InlineData("k4", 115)]
    public void Remi_TakingTheAtuToGoOutKeepsTheDealDouble(string atu, int score)
    {
        var (rules, board) = WithVariant(false, 3, "k2 k3 o9", L.WithSets);
        board.SetCount(L.TurnedCell, T(atu));
        Press(rules, board, "Take");
        Assert.Equal(score, rules.ScoreOf(board, Player.X));
        Assert.Equal(-200, rules.ScoreOf(board, Player.O));
    }

    [Fact]
    public void Remi_HoldingTheAtuTwinDoesNotEarnIt()
    {
        var (rules, board) = WithVariant(false, 3, "r7 o1", L.WithSets);
        board.SetCount(L.TurnedCell, T("r7"));
        Pick(rules, board, "r7"); Press(rules, board, "Discard");
        Assert.Equal(0, board.GetCount(L.AtuCell));
    }

    [Theory]
    [InlineData(105, 200)]
    [InlineData(106, 200)]
    public void Remi_TurnedJokerDoublesTheAtu(int turned, int winnerScore)
    {
        var (rules, board) = NewGame(false, 2, 3);
        board.MakeMove(board.CellCount - 1, Player.X, PieceType.None);
        Rack(board, Player.X, "o1");
        board.SetCount(L.TurnedCell, turned);
        board.SetCount(L.OpenCells, L.WithSets);
        board.SetCount(L.OpenCells + 1, L.WithSets);
        board.SetCount(L.AtuCell, (int)Player.X);
        Pick(rules, board, "o1"); Press(rules, board, "Discard");
        Assert.Equal(winnerScore, rules.ScoreOf(board, Player.X));
    }

    [Fact]
    public void Remi_TurnedOneDoublesOnlyTheNamedParts()
    {
        var (rules, board) = NewGame(false, 2, 3);
        board.MakeMove(board.CellCount - 1, Player.X, PieceType.None);
        Rack(board, Player.X, "o1");
        board.SetCount(L.TurnedCell, T("k1"));
        board.SetCount(L.OpenCells, L.WithSets);
        board.SetCount(L.ExtraCells, 100);
        board.SetCount(L.AtuCell, (int)Player.X);
        Pick(rules, board, "o1"); Press(rules, board, "Discard");
        Assert.Equal(400, rules.ScoreOf(board, Player.X));
        Assert.Equal(-200, rules.ScoreOf(board, Player.O));
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(3, 50)]
    public void Remi_GoingOutEarnsOldOrNewBonus(int variant, int score)
    {
        var (rules, board) = NewGame(false, 2, variant);
        board.MakeMove(board.CellCount - 1, Player.X, PieceType.None);
        Rack(board, Player.X, "o1");
        board.SetCount(L.OpenCells, L.WithSets);
        board.SetCount(L.OpenCells + 1, L.WithSets);
        Pick(rules, board, "o1"); Press(rules, board, "Discard");
        Assert.Equal(score, rules.ScoreOf(board, Player.X));
    }

    [Fact]
    public void Remi_DoubleAtOnceOutKeepsAtOnceBonusAt100()
    {
        var (rules, board) = NewGame(false, 2, 3);
        board.MakeMove(board.CellCount - 1, Player.X, PieceType.None);
        Rack(board, Player.X, "o1");
        board.SetCount(L.TurnedCell, T("k1"));
        Pick(rules, board, "o1"); Press(rules, board, "Discard");
        Assert.Equal(200, rules.ScoreOf(board, Player.X));
        Assert.Equal(-200, rules.ScoreOf(board, Player.O));
    }

    [Theory]
    [InlineData(true, 2), InlineData(true, 4), InlineData(false, 2), InlineData(false, 3), InlineData(false, 3, 3), InlineData(false, 3, 4)]
    public void ComputersPlayToTheEnd_AndNoTileIsLost(bool okey, int players, int variant = 2)
    {
        var (rules, board) = NewGame(okey, players, okey ? 0 : variant);
        for (int n = 0; n < 3000 && !(L.StageOf(board) == L.Stage.Over); n++)
        {
            int move = rules.ChooseAiMove(board, L.ToAct(board), Difficulty.Medium)!.Value;
            var (from, to) = (move / 10000 - 1, move % 10000);
            rules.ExecuteMove(board, from, to, L.ToAct(board));
            var seen = Enumerable.Range(1, players).SelectMany(p => L.RackOf(board, (Player)p)).Concat(L.Sets(board).SelectMany(s => s.Tiles))
                .Concat(Enumerable.Range(0, board.GetCount(L.ThrownCell)).Select(k => L.DiscardAt(board, k))).ToList();
            Assert.Equal(seen.Count, seen.Distinct().Count());
            Assert.Equal(106, seen.Count + L.InWall(board) + (board.GetCount(L.TurnedCell) > 0 ? 1 : 0));
        }
        Assert.True((L.StageOf(board) == L.Stage.Over));
    }

    [Fact]
    public void Okey_InPairs_GoingOutSavesYourPartner_AndBothWin()
    {
        var (rules, board) = NewGame(true, 4, variant: 3);
        board.MakeMove(board.CellCount - 1, Player.X, PieceType.None);
        Rack(board, Player.X, "o1");
        board.SetCount(L.OpenCells, L.WithSets);
        Pick(rules, board, "o1"); Press(rules, board, "Discard the orange 1 and go out");
        Assert.Equal([101, -404, 101, -404], Enumerable.Range(1, 4).Select(p => rules.ScoreOf(board, (Player)p)));
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.True(rules.ArePartners(board, Player.X, (Player)3) && !rules.ArePartners(board, Player.X, Player.O));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HardIgnoresTheOtherRackAndWall(bool okey)
    {
        var (rules, board) = NewGame(okey);
        var player = L.ToAct(board);
        var other = player == Player.X ? Player.O : Player.X;
        int hidden = L.RackCell(other, 0), next = L.Wall + board.GetCount(L.DrawnCell);
        var choice = rules.ChooseAiMove(board, player, Difficulty.Hard);
        int tile = board.GetCount(hidden);
        board.SetCount(hidden, board.GetCount(next));
        board.SetCount(next, tile);
        Assert.Equal(choice, Rules(okey).ChooseAiMove(board, player, Difficulty.Hard));
    }

    [Fact]
    public void HardOkeyWaitsWithAnOpeningButTakesTheWin()
    {
        const string runs = "k11 k12 k13 r11 r12 r13 b10 b11 b12";
        var (rules, board) = With(true, runs + " o3 o7", 0);
        int From() => rules.ChooseAiMove(board, Player.X, Difficulty.Hard)!.Value / 10000 - 1;
        Assert.InRange(From(), L.ComputerThrow + 9, L.ComputerThrow + 10);
        Rack(board, Player.X, runs + " o3");
        Assert.Equal(L.HelpFrom, From());
    }

    [Theory]
    [InlineData(0, 165, 630)]
    [InlineData(1, 1065, 1000)]
    [InlineData(2, 80, 260)]
    public void Remi_OldSeededWholeGameScoresStayTheSame(int variant, int x, int o)
    {
        var (rules, board) = NewGame(false, 2, variant);
        for (int n = 0; n < 3000 && L.StageOf(board) != L.Stage.Over; n++)
        {
            int move = rules.ChooseAiMove(board, L.ToAct(board), Difficulty.Medium)!.Value;
            var (from, to) = (move / 10000 - 1, move % 10000);
            rules.ExecuteMove(board, from, to, L.ToAct(board));
        }
        Assert.True(L.StageOf(board) == L.Stage.Over);
        Assert.Equal((x, o), (rules.ScoreOf(board, Player.X), rules.ScoreOf(board, Player.O)));
    }
}
