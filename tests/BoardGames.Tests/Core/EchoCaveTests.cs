using System.Diagnostics;
using BoardGames.App.Core.Interfaces;
using Xunit.Abstractions;
using E = BoardGames.App.Core.Services.EchoCaveRules;

namespace BoardGames.Tests.Core;

/// <summary>Echo Cave: how a call travels, what calls and guesses cost, winning and losing, and the computer.</summary>
public class EchoCaveTests(ITestOutputHelper output)
{
    private static Board NewBoard(int variant = 0) => new(new BoardConfiguration(E.Size, E.Size) { Variant = variant });

    private static (E Rules, Board Board) Dealt(int variant = 0, int deal = 42)
    {
        var (rules, board) = (new E(new Random(1)), NewBoard(variant));
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, E.DealFrom + deal, E.DealCell, Player.X);
        return (rules, board);
    }

    /// <summary>A dealt cave with the crystals moved where a test wants them.</summary>
    private static (E Rules, Board Board) With(params int[] crystals)
    {
        var (rules, board) = Dealt(crystals.Length switch { 3 => 1, 5 => 2, _ => 0 });
        for (int k = 0; k < E.MostCrystals; k++) board.SetCount(E.CrystalCells + k, k < crystals.Length ? crystals[k] + 1 : 0);
        return (rules, board);
    }

    /// <summary>The square in a row (1 at the top) and a column (1 on the left).</summary>
    private static int At(int row, int col) => row * E.Size + col;

    private static void Click(E rules, Board board, int cell) => rules.ExecuteMove(board, -1, cell, Player.X);
    private static void Light(E rules, Board board) => rules.ExecuteMove(board, E.LightFrom, E.LitCell, Player.X);
    private static int Trace(int opening, params int[] crystals) => E.Trace(E.MaskOf(crystals), opening);

    // Opening 2 is above column 3. Openings along the bottom count from the right, along the left from the bottom.

    [Fact]
    public void ACall_GoesStraightThroughAnEmptyCave()
    {
        Assert.Equal(21, Trace(2));  // down column 3, out below it: 16 is column 8, so 21 is column 3
        Assert.Equal(28, Trace(11)); // in from the right at row 4, out on the left: 24 is row 8, so 28 is row 4
    }

    [Fact]
    public void ACrystalAhead_SwallowsTheCall_WhateverIsBesideIt()
    {
        Assert.Equal(-1, Trace(2, At(5, 3)));
        Assert.Equal(-1, Trace(2, At(5, 3), At(5, 4)));
    }

    [Fact]
    public void ACrystalDiagonallyAhead_TurnsTheCallAway() =>
        // At row 4 it sees the crystal to its left-hand front (row 5, column 4) and turns west, out at row 4.
        Assert.Equal(28, Trace(2, At(5, 4)));

    [Fact]
    public void ASecondCrystal_TurnsItAgain() =>
        // West along row 4 until column 2, where the crystal at row 3, column 1 turns it south, out below column 2.
        Assert.Equal(22, Trace(2, At(5, 4), At(3, 1)));

    [Fact]
    public void CrystalsAtBothSides_SendTheCallBack() => Assert.Equal(2, Trace(2, At(5, 2), At(5, 4)));

    [Fact]
    public void AtTheEdge_ACrystalBesideTheWayIn_IsAnEcho_AndOneAheadSwallows()
    {
        Assert.Equal(2, Trace(2, At(1, 4)));
        Assert.Equal(2, Trace(2, At(1, 2)));
        Assert.Equal(-1, Trace(2, At(1, 3), At(1, 4)));
        Assert.Equal(0, Trace(0, At(1, 2))); // a corner opening has only one square beside its way in
    }

    [Fact]
    public void ACall_ComesBackTheWayItWent()
    {
        for (int deal = 1; deal <= 200; deal++)
        {
            var (_, board) = Dealt(deal % 3, deal);
            ulong crystals = E.MaskOf(Hidden(board));
            for (int o = 0; o < E.Openings; o++)
                if (E.Trace(crystals, o) is >= 0 and var exit) Assert.Equal(o, E.Trace(crystals, exit));
        }
    }

    private static List<int> Hidden(Board board) =>
        [.. Enumerable.Range(E.CrystalCells, E.MostCrystals).Select(c => board.GetCount(c) - 1).Where(c => c >= 0)];

    [Theory]
    [InlineData(0, 4)]
    [InlineData(1, 3)]
    [InlineData(2, 5)]
    public void ADeal_HidesTheRightNumberOfCrystals_TheSameEachTime(int variant, int crystals)
    {
        var hidden = Hidden(Dealt(variant, 777).Board);
        Assert.Equal(crystals, hidden.Distinct().Count());
        Assert.All(hidden, c => Assert.True(E.InCave(c)));
        Assert.Equal(hidden, Hidden(Dealt(variant, 777).Board));
        Assert.NotEqual(hidden, Hidden(Dealt(variant, 778).Board));
    }

    [Fact]
    public void Calls_AreMarkedAndCosted()
    {
        var (rules, board) = With(At(5, 4), At(1, 8), At(8, 8), At(8, 6));
        Click(rules, board, E.OpeningCell(2)); // turned away, out on the left at row 4
        Assert.Equal(2, E.Cost(board));
        Assert.Equal(E.FirstPair + 1, board.GetCount(E.OpeningCell(2)));
        Assert.Equal(E.FirstPair + 1, board.GetCount(E.OpeningCell(28)));
        Click(rules, board, E.OpeningCell(3)); // column 4: swallowed
        Assert.Equal(3, E.Cost(board));
        Assert.Equal(E.Swallowed, board.GetCount(E.OpeningCell(3)));
        Click(rules, board, E.OpeningCell(6)); // column 7, beside the crystal at row 1, column 8
        Assert.Equal(4, E.Cost(board));
        Assert.Equal(E.Echo, board.GetCount(E.OpeningCell(6)));
        // Neither end of a call can be used again.
        var open = rules.GetValidDestinations(board, -1, Player.X);
        foreach (int used in new[] { 2, 28, 3, 6 }) Assert.DoesNotContain(E.OpeningCell(used), open);
        Assert.Throws<InvalidOperationException>(() => Click(rules, board, E.OpeningCell(28)));
    }

    [Fact]
    public void NoMoreMarksThanCrystals_AndMarksCanBeLifted()
    {
        var (rules, board) = With(At(5, 4), At(1, 8), At(8, 8));
        Assert.Empty(rules.GetActions(board, Player.X));
        foreach (int col in new[] { 1, 2, 3 }) Click(rules, board, At(4, col));
        Assert.DoesNotContain(At(4, 4), rules.GetValidDestinations(board, -1, Player.X));
        Assert.Throws<InvalidOperationException>(() => Click(rules, board, At(4, 4)));
        Assert.Equal(E.LightFrom, Assert.Single(rules.GetActions(board, Player.X)).From);
        Click(rules, board, At(4, 3));
        Assert.Equal(PieceType.None, board.GetPiece(At(4, 3)));
        Assert.Empty(rules.GetActions(board, Player.X));
        Assert.Throws<InvalidOperationException>(() => Light(rules, board));
        Assert.Contains(At(4, 4), rules.GetValidDestinations(board, -1, Player.X));
    }

    [Fact]
    public void EveryCrystalFound_Wins()
    {
        int[] crystals = [At(5, 4), At(1, 8), At(8, 8)];
        var (rules, board) = With(crystals);
        foreach (int c in crystals) Click(rules, board, c);
        Light(rules, board);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Equal(0, E.Cost(board));
        Assert.All(crystals, c => Assert.Equal(PieceType.King, board.GetPiece(c)));
        Assert.Empty(rules.GetAvailableMoves(board, Player.X));
        Assert.Equal("Every crystal found, at a cost of 0.", ((IPhaseDescriber)rules).DescribeResult(board, p => "You"));
    }

    [Fact]
    public void AWrongMark_CostsFive_AndLoses()
    {
        var (rules, board) = With(At(5, 4), At(1, 8), At(8, 8));
        foreach (int c in new[] { At(5, 4), At(1, 8), At(3, 3) }) Click(rules, board, c);
        Light(rules, board);
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));
        Assert.Equal(E.WrongGuessCost, E.Cost(board));
        Assert.Equal(PieceType.Miss, board.GetPiece(At(3, 3)));
        Assert.Equal(PieceType.Hit, board.GetPiece(At(8, 8)));
        Assert.Equal(Player.O, board[At(8, 8)]);
    }

    [Fact]
    public void MarksThatWouldAnswerEveryCallAlike_WinToo()
    {
        // A crystal walled in by others can't be told from its neighbour. Search five crystals for such a twin.
        var rng = new Random(3);
        for (int tries = 0; tries < 200_000; tries++)
        {
            // Four crystals round a corner hide what is in it, so start from those and move only the fifth.
            int[] wall = [.. E.Cave.OrderBy(_ => rng.Next()).Take(4)];
            var free = E.Cave.Except(wall).ToArray();
            var alike = free.GroupBy(f => string.Join(",", Enumerable.Range(0, E.Openings).Select(o => Trace(o, [.. wall, f])))).FirstOrDefault(g => g.Count() > 1);
            if (alike is null) continue;
            var (real, guess) = (alike.First(), alike.Last());
            var (rules, board) = With([.. wall, real]);
            foreach (int c in wall.Append(guess)) Click(rules, board, c);
            Light(rules, board);
            Assert.Equal(GameResult.XWins, rules.CheckResult(board));
            Assert.Equal(0, E.Cost(board));
            Assert.Contains("just as the real ones do", rules.DescribeResult(board, p => "You"));
            return;
        }
        Assert.Fail("No pair of caves that answer alike was found.");
    }

    [Fact]
    public void TheCrystals_AreSecret()
    {
        ICellLook look = new E();
        for (int cell = 0; cell < E.Size * E.Size; cell++) Assert.Equal(cell >= E.CrystalCells, look.IsSecret(cell));
        Assert.True(look.Rows(E.Size) * E.Size <= E.CrystalCells);
    }

    [Fact]
    public void Moves_AreWrittenInWords()
    {
        var (rules, board) = With(At(5, 4), At(1, 8), At(8, 8), At(8, 6));
        string? Play(int to)
        {
            var before = board.Clone();
            Click(rules, board, to);
            return rules.Describe(before, board, -1, to, Player.X);
        }
        Assert.Equal("Call top c: out at left 5", Play(E.OpeningCell(2)));
        Assert.Equal("Call top d: swallowed", Play(E.OpeningCell(3)));
        Assert.Equal("Call top g: echo", Play(E.OpeningCell(6)));
        Assert.Equal("Marked d4", Play(At(5, 4)));
        Assert.Equal("Unmarked d4", Play(At(5, 4)));
    }

    // ── The computer ────────────────────────────────────────────────

    private static (bool Won, int Cost, double Slowest) PlayOut(int variant, int deal, Difficulty difficulty)
    {
        var (rules, board) = Dealt(variant, deal);
        double slowest = 0;
        for (int moves = 0; rules.CheckResult(board) == GameResult.InProgress; moves++)
        {
            Assert.True(moves < 60, "The computer doesn't finish.");
            long start = Stopwatch.GetTimestamp();
            int move = rules.ChooseAiMove(board, Player.X, difficulty)!.Value;
            slowest = Math.Max(slowest, Stopwatch.GetElapsedTime(start).TotalSeconds);
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.X);
        }
        return (rules.CheckResult(board) == GameResult.XWins, E.Cost(board), slowest);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void TheComputer_FinishesEveryCave_AndStrongerLevelsFindMore(int variant)
    {
        const int Caves = 20;
        List<List<(bool Won, int Cost, double Slowest)>> results = [];
        Timing.Within(TimeSpan.FromSeconds(2), () =>
        {
            results = new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard }
                .Select(d => Enumerable.Range(1, Caves).AsParallel().Select(n => PlayOut(variant, n, d)).ToList()).ToList();
            return TimeSpan.FromSeconds(results.Max(r => r.Max(x => x.Slowest)));
        });
        var won = results.Select(r => r.Count(x => x.Won)).ToList();
        string found = $"won {string.Join("/", won)}, cost {string.Join("/", results.Select(r => r.Average(x => x.Cost)))}, slowest {results.Max(r => r.Max(x => x.Slowest)):0.00} s";
        output.WriteLine(found);
        Assert.True(won[1] >= won[0] + 4, found);
        Assert.True(won[2] >= won[1], found);
        Assert.True(won[2] >= Caves * 3 / 4, found);
        Assert.True(results.Max(r => r.Max(x => x.Slowest)) < 2, found);
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_NeverLooksAtTheCrystals(Difficulty difficulty)
    {
        var (rules, board) = Dealt(0, 9);
        for (int k = 0; k < 4; k++)
        {
            int move = rules.ChooseAiMove(board, Player.X, Difficulty.Hard)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.X);
        }
        var other = board.Clone();
        for (int k = 0; k < E.MostCrystals; k++) other.SetCount(E.CrystalCells + k, 0);
        Assert.Equal(new E(new Random(5)).ChooseAiMove(board, Player.X, difficulty), new E(new Random(5)).ChooseAiMove(other, Player.X, difficulty));
    }
}
