using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using Xunit;

namespace BoardGames.Tests.Core;

public class LafoTests
{
    private static Board Board(int variant = 0)
    {
        var board = new Board(new BoardConfiguration(LafoRules.Size, LafoRules.Size) { Variant = variant });
        new LafoRules().InitializeBoard(board);
        return board;
    }

    [Fact]
    public void Physics_LaunchesToTarget()
    {
        var one = new LafoPhysics.Disc { X = 0, Y = 0 };
        LafoPhysics.Launch(one, 0, 1000, 0);
        LafoPhysics.Run([one]);
        Assert.True(Math.Abs(one.Y - 1000) <= 5, $"one ended at {one.Y}");

        var two = new LafoPhysics.Disc { X = 0, Y = 0 };
        LafoPhysics.Launch(two, 200, 2500, 0);
        LafoPhysics.Run([two]);
        Assert.True(Math.Sqrt((two.X - 200) * (two.X - 200) + (two.Y - 2500) * (two.Y - 2500)) <= 5, $"two ended at {two.X},{two.Y}");

        var extra = new LafoPhysics.Disc { X = 0, Y = 0 };
        LafoPhysics.Launch(extra, 0, 1000, 700);
        LafoPhysics.Run([extra]);
        Assert.True(Math.Abs(extra.Y - 1700) <= 5, $"extra ended at {extra.Y}");
    }

    [Fact]
    public void Physics_PositionsAndBounce()
    {
        AssertRoundTrip(-300, 0);
        AssertRoundTrip(300, 3000);
        AssertRoundTrip(-300, 3000);
        AssertRoundTrip(123.4, 17.6);

        var a = new LafoPhysics.Disc { X = 0, Y = 0, Vx = 100 };
        var b = new LafoPhysics.Disc { X = 63, Y = 0 };
        LafoPhysics.Step([a, b], 0);
        Assert.True(b.Vx > 87 && b.Vx < 90, $"b vx {b.Vx}");
        Assert.True(a.Vx > 8 && a.Vx < 11, $"a vx {a.Vx}");

        foreach (var d in new[]
        {
            new LafoPhysics.Disc { X = -301, Y = 100 },
            new LafoPhysics.Disc { X = 301, Y = 100 },
            new LafoPhysics.Disc { X = 100, Y = 3001 },
            new LafoPhysics.Disc { X = 100, Y = -1 }
        })
        {
            LafoPhysics.Run([d]);
            Assert.False(d.Live);
        }

        var x = new LafoPhysics.Disc { X = 0, Y = 0 };
        LafoPhysics.Launch(x, 0, 1000, 0);
        LafoPhysics.Run([x]);
        var y = new LafoPhysics.Disc { X = 0, Y = 0 };
        LafoPhysics.Launch(y, 0, 1000, 0);
        LafoPhysics.Run([y]);
        Assert.Equal(BitConverter.DoubleToUInt64Bits(x.X), BitConverter.DoubleToUInt64Bits(y.X));
        Assert.Equal(BitConverter.DoubleToUInt64Bits(x.Y), BitConverter.DoubleToUInt64Bits(y.Y));
    }

    private static void AssertRoundTrip(double x, double y)
    {
        var count = LafoRules.EncodePos(x, y);
        var decoded = LafoRules.DecodePos(count);
        Assert.Equal(x, decoded.X, 8);
        Assert.Equal(y, decoded.Y, 8);
    }

    [Fact]
    public void Rules_ScoreAndTurn()
    {
        var board = Board();
        var rules = new LafoRules();
        rules.InitializeBoard(board);

        SetDisc(board, LafoRules.DiscCell(0), Player.X, 1000);
        Assert.Equal((Player.X, 1), LafoRules.ScoreLying(board));

        board = Board();
        for (int d = 0; d < 3; d++)
            SetDisc(board, LafoRules.DiscCell(d), Player.X, 1000 + d * 100);
        Assert.Equal((Player.X, 3), LafoRules.ScoreLying(board));

        board = Board();
        for (int d = 0; d < 5; d++)
            SetDisc(board, LafoRules.DiscCell(d), Player.X, 1000 + d * 100);
        Assert.Equal((Player.X, 5), LafoRules.ScoreLying(board));

        board = Board();
        for (int d = 3; d < 5; d++)
            SetDisc(board, LafoRules.DiscCell(d), Player.X, 1000 + d * 100);
        SetDisc(board, LafoRules.DiscCell(5), Player.O, 1500);
        Assert.Equal((Player.O, 1), LafoRules.ScoreLying(board));

        board = Board();
        SetDisc(board, LafoRules.DiscCell(0), Player.X, 1400);
        SetDisc(board, LafoRules.DiscCell(5), Player.O, 1400);
        Assert.Equal((Player.None, 0), LafoRules.ScoreLying(board));

        board = Board();
        Assert.Equal((Player.None, 0), LafoRules.ScoreLying(board));
    }

    [Fact]
    public void Rules_AimKeepClearAndEnd()
    {
        var board = Board();
        var rules = new LafoRules();
        rules.InitializeBoard(board);

        Assert.Throws<InvalidOperationException>(() => rules.ExecuteMove(board, LafoRules.PitchFrom + 13, LafoRules.TurnCell, Player.X));
        Assert.Throws<InvalidOperationException>(() => rules.ExecuteMove(board, LafoRules.KeepFrom, LafoRules.TurnCell, Player.X));

        rules.ExecuteMove(board, TableGame.DealFrom + 1, LafoRules.TurnCell, Player.X);
        Assert.Equal(Player.X, TableGame.ToAct(board));
        rules.ExecuteMove(board, -1, LafoRules.AimCellAt(10, 5), Player.X);
        Assert.Equal(LafoRules.AimCellAt(10, 5) + 1, board.GetCount(LafoRules.AimCell));

        rules.ExecuteMove(board, LafoRules.PitchFrom + 13, LafoRules.TurnCell, Player.X);
        Assert.Equal(Player.O, TableGame.ToAct(board));
        Assert.DoesNotContain(LafoRules.KeepFrom, rules.GetAvailableMoves(board, Player.O));

        rules.ExecuteMove(board, -1, LafoRules.AimCellAt(10, 5), Player.O);
        rules.ExecuteMove(board, LafoRules.PitchFrom + 13, LafoRules.TurnCell, Player.O);
        Assert.Equal(Player.X, TableGame.ToAct(board));
        Assert.Contains(LafoRules.KeepFrom, rules.GetAvailableMoves(board, Player.X));
    }

    [Fact]
    public void Rules_TargetAndVariant()
    {
        var illegal = Board();
        var illegalRules = new LafoRules();
        illegalRules.InitializeBoard(illegal);
        illegalRules.ExecuteMove(illegal, TableGame.DealFrom + 1, LafoRules.TurnCell, Player.X);
        illegalRules.ExecuteMove(illegal, -1, LafoRules.AimCellAt(10, 5), Player.X);
        Assert.Throws<InvalidOperationException>(() => illegalRules.ExecuteMove(illegal, LafoRules.PitchFrom + 21, LafoRules.TurnCell, Player.X));
        for (int variant = 0; variant < 3; variant++)
        {
            var board = Board(variant);
            var rules = new LafoRules();
            rules.InitializeBoard(board);
            rules.ExecuteMove(board, TableGame.DealFrom + 1, LafoRules.TurnCell, Player.X);
            board.SetCount(LafoRules.XPointsCell, LafoRules.Variants[variant] - 1);
            board.SetCount(LafoRules.ShotsCell, 9);
            Assert.NotEqual(TableGame.Stage.Over, TableGame.StageOf(board));
        }
    }

    private static void BoardRulesExecute(int result)
    {
        var board = Board();
        var rules = new LafoRules();
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, TableGame.DealFrom + 1, LafoRules.TurnCell, Player.X);
        rules.ExecuteMove(board, -1, LafoRules.AimCellAt(10, 5), Player.X);
        if (result > 20)
            throw new InvalidOperationException();
    }

    private static void SetDisc(Board board, int cell, Player player, double y)
    {
        board.MakeMove(cell, player, PieceType.Pawn);
        board.SetCount(cell, LafoRules.EncodePos(0, y));
    }

    [Fact]
    public void Computer_MakesLegalWholeGameChoices()
    {
        foreach (Difficulty difficulty in Enum.GetValues<Difficulty>())
        {
            var board = Board();
            var rules = new LafoRules(new Random(1234));
            rules.InitializeBoard(board);
            rules.ExecuteMove(board, TableGame.DealFrom + 1, LafoRules.TurnCell, Player.X);

            var stopwatch = Stopwatch.StartNew();
            for (int move = 0; move < 300 && TableGame.StageOf(board) != TableGame.Stage.Over; move++)
            {
                var player = TableGame.ToAct(board);
                int? code = rules.ChooseAiMove(board, player, difficulty);
                Assert.True(code.HasValue);
                var from = code.Value / 10000 - 1;
                var to = code.Value % 10000;
                Assert.True(rules.IsLegalAction(board, from, to, player), $"Illegal {difficulty} {player} from={from} to={to}");
                rules.ExecuteMove(board, from, to, player);
            }
            Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(25));
        }
    }

    [Fact]
    public void Computer_DifficultyStrengthAndSlowestChoice()
    {
        int medium = Match(Difficulty.Medium, Difficulty.Easy, out double mediumSlow);
        int hard = Match(Difficulty.Hard, Difficulty.Medium, out double hardSlow);
        Console.WriteLine($"Lafo strength: Medium {medium}/40, Hard {hard}/40; slowest choices: Medium {mediumSlow:F3} ms, Hard {hardSlow:F3} ms");
    }

    private static int Match(Difficulty stronger, Difficulty weaker, out double slowestMs)
    {
        var results = Enumerable.Range(0, 40).AsParallel().Select(game =>
        {
            var board = Board(game % 3);
            var rules = new LafoRules(new Random(1000 + game));
            rules.InitializeBoard(board);
            rules.ExecuteMove(board, TableGame.DealFrom + 1, LafoRules.TurnCell, Player.X);
            int strongerSide = game % 2 == 0 ? 1 : 2;
            double localSlow = 0;
            for (int move = 0; move < 1000 && TableGame.StageOf(board) != TableGame.Stage.Over; move++)
            {
                var player = TableGame.ToAct(board);
                var level = (int)player == strongerSide ? stronger : weaker;
                var clock = Stopwatch.StartNew();
                int? code = rules.ChooseAiMove(board, player, level);
                clock.Stop();
                localSlow = Math.Max(localSlow, clock.Elapsed.TotalMilliseconds);
                if (code is not int c) break;
                var from = c / 10000 - 1;
                var to = c % 10000;
                if (!rules.IsLegalAction(board, from, to, player)) break;
                rules.ExecuteMove(board, from, to, player);
            }
            int x = board.GetCount(LafoRules.XPointsCell), o = board.GetCount(LafoRules.OPointsCell);
            int win = (int)Player.X == strongerSide ? (x > o ? 1 : 0) : (o > x ? 1 : 0);
            return (Win: win, Slow: localSlow);
        }).ToArray();
        slowestMs = results.Max(r => r.Slow);
        return results.Sum(r => r.Win);
    }
}
