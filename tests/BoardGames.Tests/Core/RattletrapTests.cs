using System;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using Phys = BoardGames.App.Core.Services.RattletrapPhysics;
using Trap = BoardGames.App.Core.Services.RattletrapRules;

namespace BoardGames.Tests.Core;

/// <summary>Rattletrap: the marble's physics, the rules and the computer.</summary>
public class RattletrapTests
{
    private readonly Trap _rules = new(new Random(5));

    private Board NewGame(int players = 2, int variant = 0, int seed = 7)
    {
        var board = new Board(new BoardConfiguration(Trap.Size, Trap.Size) { Players = players, Variant = variant });
        _rules.InitializeBoard(board);
        _rules.ExecuteMove(board, TableGame.DealFrom + seed, board.CellCount - 1, Player.X);
        return board;
    }

    private void Do(Board board, int from, int to) => _rules.ExecuteMove(board, from, to, TableGame.ToAct(board));
    private static void Mouse(Board board, Player p, int at, int carries) => board.SetCount(Trap.MouseCell(p), at + 20 * carries);

    /// <summary>A bare wall, wound up, X to use it: a marble falls straight down from any hatch.</summary>
    private Board BareWall(int players = 2)
    {
        var board = NewGame(players);
        for (int p = 0; p < Phys.Places; p++) board.UndoMove(Trap.WallCells + p);
        board.SetCount(Trap.WoundCell, players);
        board.SetCount(Trap.PhaseCell, 1);
        board.MakeMove(board.CellCount - 1, Player.X, PieceType.None);
        return board;
    }

    [Fact]
    public void AMarbleFallsStraight_DownABareWall()
    {
        for (int h = 1; h < Phys.Hatches - 1; h++) Assert.Equal([h], Phys.RunAll(new int[Phys.Places], h + 0.5).Cups);
    }

    [Fact]
    public void APlankSendsAMarble_TheWayItSlopes()
    {
        var wall = new int[Phys.Places];
        wall[1] = 10; // x 3.5, down to the left
        Assert.True(Phys.RunAll(wall, 3.5).Cups[0] < 3);
        wall[1] = 11;
        Assert.True(Phys.RunAll(wall, 3.5).Cups[0] > 3);
    }

    [Fact]
    public void PartsDoTheirWork()
    {
        var wall = new int[Phys.Places];
        wall[1] = 70;
        Assert.Equal(1, Phys.RunAll(wall, 3.45).Bells);
        wall[1] = 60;
        Assert.Equal(2, Phys.RunAll(wall, 3.45).Cups.Count);
        wall[1] = 20; // a seesaw with its left end down, hit on the right, tips over
        Assert.Equal(21, Phys.RunAll(wall, 4.05).Wall[1]);
    }

    /// <summary>Worked out by rattletrapPhysics.js in Node (see the end of docs/3d-rendering.md's Rattletrap section): the two must agree, or the board would replay a different run.</summary>
    [Fact]
    public void TheBrowsersPhysics_AgreesWithThis()
    {
        uint seed = 12345;
        int Next(int n) { seed = seed * 1664525 + 1013904223; return (int)(seed >> 8) % n; }
        ulong hash = 14695981039346656037;
        for (int g = 0; g < 200; g++)
        {
            var wall = Enumerable.Range(0, Phys.Places).Select(_ => { int kind = Next(8); int way = Next(2); return kind * 10 + (kind is 1 or 2 or 5 ? way : 0); }).ToArray();
            var run = Phys.RunAll(wall, (400 + Next(8200)) / 1000.0);
            foreach (int v in run.Cups.Concat(run.Wall).Append(run.Bells).Append(run.Steps)) hash = (hash ^ (uint)v) * 1099511628211;
        }
        Assert.Equal(JsHash, hash);
    }

    private const ulong JsHash = 11660188121798611344UL;

    [Fact]
    public void AMouseGathersCheese_AndTakesItHome()
    {
        var board = NewGame();
        var p = TableGame.ToAct(board);
        int there = board.GetCount(3);
        Do(board, -1, 3);
        Assert.Equal((3, there, 0), (Trap.At(board, p), Trap.Carries(board, p), board.GetCount(3)));
        Assert.Equal(p, TableGame.ToAct(board)); // still to tinker

        Do(board, -1, Trap.ToolCells);
        Do(board, -1, Trap.WallCells + 4);
        Assert.NotEqual(p, TableGame.ToAct(board));
        Assert.Equal(1, board.GetCount(Trap.WoundCell));
        Do(board, -1, 0);
        Do(board, -1, Trap.ToolCells);
        Do(board, -1, Trap.WallCells + 5);
        Do(board, -1, 0);
        Assert.Equal((there, 0), (_rules.ScoreOf(board, p), Trap.Carries(board, p)));
    }

    [Fact]
    public void TheHolesAreJoined() => Assert.Equal([0, 1, 2, 3, 7, 8, 9, 10], Trap.Reach(0));

    [Fact]
    public void AMarbleNeedsAWoundWall()
    {
        var board = BareWall();
        board.SetCount(Trap.WoundCell, 1);
        Assert.DoesNotContain(Trap.HatchCells, _rules.GetValidDestinations(board, -1, Player.X));
        board.SetCount(Trap.WoundCell, 2);
        Assert.Contains(Trap.HatchCells, _rules.GetValidDestinations(board, -1, Player.X));
    }

    [Fact]
    public void ACatch_TakesWhatTheMouseCarried_AndOneMore()
    {
        var board = BareWall();
        Mouse(board, Player.X, 2, 3);
        Mouse(board, Player.O, 5, 4);
        Do(board, -1, Trap.HatchCells + 4);
        Do(board, Trap.LetGoFrom + Trap.Dead, Trap.HatchCells + 4);
        Assert.Equal(5, _rules.ScoreOf(board, Player.X));
        Assert.Equal((0, 0), (Trap.At(board, Player.O), Trap.Carries(board, Player.O)));
        Assert.Equal((2, 3), (Trap.At(board, Player.X), Trap.Carries(board, Player.X)));
        Assert.Equal((0, Player.O), (board.GetCount(Trap.WoundCell), TableGame.ToAct(board)));
    }

    [Fact]
    public void YourOwnMouse_DropsItsCheese()
    {
        var board = BareWall();
        Mouse(board, Player.X, 5, 4);
        int there = board.GetCount(5);
        Do(board, -1, Trap.HatchCells + 4);
        Do(board, Trap.LetGoFrom + Trap.Dead, Trap.HatchCells + 4);
        Assert.Equal(0, _rules.ScoreOf(board, Player.X));
        Assert.Equal(0, Trap.At(board, Player.X));
        Assert.True(board.GetCount(5) >= there + 4);
    }

    [Fact]
    public void CheeseHome_WinsAtOnce()
    {
        var board = NewGame();
        var p = TableGame.ToAct(board);
        Mouse(board, p, 2, 20);
        Do(board, -1, 0);
        Assert.Equal(p.WinFor(), _rules.CheckResult(board));
    }

    [Theory]
    [InlineData(2, 0, Difficulty.Hard), InlineData(3, 1, Difficulty.Medium), InlineData(4, 2, Difficulty.Easy)]
    public void TheComputersPlayAWholeGame(int players, int variant, Difficulty level)
    {
        var board = NewGame(players, variant);
        for (int k = 0; k < 2000 && _rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            var p = TableGame.ToAct(board);
            int move = _rules.ChooseAiMove(board, p, level)!.Value;
            _rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
        }
        Assert.NotEqual(GameResult.InProgress, _rules.CheckResult(board));
    }
}
