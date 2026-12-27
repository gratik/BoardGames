using System;
using System.Diagnostics;
using System.Linq;
using static BoardGames.App.Core.Services.OverboardRules;

namespace BoardGames.Tests.Core;

/// <summary>Overboard: the hexagonal tray, rows that move along and sideways, shoving, and pushing off.</summary>
public class OverboardTests
{
    private readonly OverboardRules _rules = new(new Random(1));

    private static int H(string name) => Parse(name);

    private static Board Empty() => new(new BoardConfiguration(Size, Size));

    private Board NewGame()
    {
        var board = Empty();
        _rules.InitializeBoard(board);
        return board;
    }

    private static void Put(Board board, Player p, params string[] holes)
    {
        foreach (var h in holes) board.MakeMove(H(h), p, PieceType.Mark);
    }

    private void Move(Board board, string from, string to, Player p) => _rules.ExecuteMove(board, H(from), H(to), p);

    [Fact]
    public void TheTray_Has61Holes_FiveToASide_Named_a1ToI9()
    {
        Assert.Equal(61, AllHoles.Count);
        Assert.True(IsHole(H("a1")) && IsHole(H("a5")) && IsHole(H("e1")) && IsHole(H("e9")) && IsHole(H("i5")) && IsHole(H("i9")));
        Assert.False(IsHole(H("a6")));
        Assert.False(IsHole(H("i4")));
        Assert.Equal("e5", HoleName(H("e5")));
    }

    [Fact]
    public void EachSide_Starts_With12MarblesInAWedge_AtItsEnd()
    {
        var board = NewGame();
        Assert.Equal(MarblesEach, AllHoles.Count(h => board[h] == Player.X));
        Assert.Equal(MarblesEach, AllHoles.Count(h => board[h] == Player.O));
        Assert.All(new[] { "a1", "a5", "b2", "b5", "c3", "c5" }, h => Assert.Equal(Player.X, board[H(h)]));
        Assert.All(new[] { "i5", "i9", "h5", "h8", "g5", "g7" }, h => Assert.Equal(Player.O, board[H(h)]));
        Assert.Equal(Player.None, board[H("c2")]);
        Assert.Equal(GameResult.InProgress, _rules.CheckResult(board, Player.X));
    }

    [Fact]
    public void AMarble_StepsToAnyEmptyNeighbour_ButNeverOffTheTray()
    {
        var board = Empty();
        Put(board, Player.X, "e5");
        Put(board, Player.O, "i9");
        Assert.Equal(6, _rules.GetValidDestinations(board, H("e5"), Player.X).Count);
        var corner = Empty();
        Put(corner, Player.X, "a1");
        Put(corner, Player.O, "i9");
        Assert.Equal(3, _rules.GetValidDestinations(corner, H("a1"), Player.X).Count);
    }

    [Fact]
    public void ARowOfThree_MovesAlongItself_FromItsBackMarble()
    {
        var board = Empty();
        Put(board, Player.X, "c3", "d4", "e5");
        Put(board, Player.O, "i9");
        Assert.Contains(H("f6"), _rules.GetValidDestinations(board, H("c3"), Player.X));
        Move(board, "c3", "f6", Player.X);
        Assert.Equal(Player.None, board[H("c3")]);
        Assert.All(new[] { "d4", "e5", "f6" }, h => Assert.Equal(Player.X, board[H(h)]));
    }

    [Fact]
    public void ARowOfFour_CantMoveAlongItself()
    {
        var board = Empty();
        Put(board, Player.X, "e2", "e3", "e4", "e5");
        Put(board, Player.O, "i9");
        Assert.DoesNotContain(H("e6"), _rules.GetValidDestinations(board, H("e2"), Player.X));
    }

    [Fact]
    public void ARow_StepsSideways_IntoEmptyHolesOnly()
    {
        var board = Empty();
        Put(board, Player.X, "e3", "e4", "e5");
        Put(board, Player.O, "i9");
        // The row e3–e5 steps up to f4–f6: one end, then where the other end goes.
        var to = _rules.GetValidDestinations(board, H("e3"), Player.X);
        Assert.Contains(H("f6"), to);
        Move(board, "e3", "f6", Player.X);
        Assert.All(new[] { "f4", "f5", "f6" }, h => Assert.Equal(Player.X, board[H(h)]));
        Assert.All(new[] { "e3", "e4", "e5" }, h => Assert.Equal(Player.None, board[H(h)]));

        var blocked = Empty();
        Put(blocked, Player.X, "e3", "e4", "e5");
        Put(blocked, Player.O, "f5", "i9");
        Assert.DoesNotContain(H("f6"), _rules.GetValidDestinations(blocked, H("e3"), Player.X));
    }

    [Fact]
    public void TwoClicks_NeverMeanTwoMoves()
    {
        var rules = new OverboardRules(new Random(4));
        var board = NewGame();
        var p = Player.X;
        for (int ply = 0; ply < 40 && rules.CheckResult(board, p) == GameResult.InProgress; ply++)
        {
            var clicks = rules.GetAvailableMoves(board, p).SelectMany(f => rules.GetValidDestinations(board, f, p).Select(t => (f, t))).ToList();
            Assert.Equal(clicks.Count, clicks.Distinct().Count());
            int move = rules.ChooseAiMove(board, p, Difficulty.Easy)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
            Assert.Equal(MarblesEach - Lost(board, Player.X), AllHoles.Count(h => board[h] == Player.X));
            Assert.Equal(MarblesEach - Lost(board, Player.O), AllHoles.Count(h => board[h] == Player.O));
            p = p == Player.X ? Player.O : Player.X;
        }
    }

    [Fact]
    public void TwoShoveOne_AndThreeShoveTwo_ButNotEvenNumbers()
    {
        var board = Empty();
        Put(board, Player.X, "e3", "e4");
        Put(board, Player.O, "e5");
        Assert.Contains(H("e5"), _rules.GetValidDestinations(board, H("e3"), Player.X));
        Move(board, "e3", "e5", Player.X);
        Assert.Equal(Player.O, board[H("e6")]);
        Assert.Equal(Player.X, board[H("e5")]);

        var even = Empty();
        Put(even, Player.X, "e3", "e4");
        Put(even, Player.O, "e5", "e6");
        Assert.DoesNotContain(H("e5"), _rules.GetValidDestinations(even, H("e3"), Player.X));

        var three = Empty();
        Put(three, Player.X, "e2", "e3", "e4");
        Put(three, Player.O, "e5", "e6");
        Move(three, "e2", "e5", Player.X);
        Assert.Equal(Player.O, three[H("e6")]);
        Assert.Equal(Player.O, three[H("e7")]);
    }

    [Fact]
    public void AShove_IsBlockedByAnyMarbleBehind()
    {
        var board = Empty();
        Put(board, Player.X, "e3", "e4", "e6");
        Put(board, Player.O, "e5");
        Assert.DoesNotContain(H("e5"), _rules.GetValidDestinations(board, H("e3"), Player.X));
    }

    [Fact]
    public void AMarbleShovedOverTheEdge_IsOff_AndFiveOffWins()
    {
        var board = Empty();
        Put(board, Player.X, "e7", "e8");
        Put(board, Player.O, "e9", "a1");
        Move(board, "e7", "e9", Player.X);
        Assert.Equal(1, Lost(board, Player.O));
        Assert.Equal(Player.X, board[H("e9")]);
        Assert.Equal(0, board.GetCount(QuietCell));
        board.SetCount(OffO, ToWin);
        Assert.Equal(GameResult.XWins, _rules.CheckResult(board, Player.O));
    }

    [Fact]
    public void ManyMovesWithNothingPushedOff_GoesToWhoeverPushedMoreOff()
    {
        var board = NewGame();
        board.SetCount(QuietCell, QuietLimit - 1);
        Move(board, "c3", "d4", Player.X);
        Assert.Equal(GameResult.Draw, _rules.CheckResult(board, Player.O)); // level, none off

        var ahead = NewGame();
        ahead.SetCount(OffX, 1);
        ahead.SetCount(QuietCell, QuietLimit);
        Assert.Equal(GameResult.OWins, _rules.CheckResult(ahead, Player.X));
    }

    [Fact]
    public void Notation_SaysHowTheRowMoved()
    {
        var board = Empty();
        Put(board, Player.X, "e3", "e4", "c1");
        Put(board, Player.O, "e5", "i9");
        Assert.Equal("e3-e5, shoves", _rules.Describe(board, board, H("e3"), H("e5"), Player.X));
        Assert.Equal("e3-f5 (sideways)", _rules.Describe(board, board, H("e3"), H("f5"), Player.X));
        Assert.Equal("c1-c2", _rules.Describe(board, board, H("c1"), H("c2"), Player.X));
    }

    [Fact]
    public void AScreenReader_NamesHoles()
    {
        var board = NewGame();
        string Read(int cell) => CellDescription.Describe(GameType.Overboard, cell, Size, board[cell], board.GetPiece(cell), board.GetCount(cell));
        Assert.Equal("a1, Copper marble", Read(H("a1")));
        Assert.Equal("i9, Steel marble", Read(H("i9")));
        Assert.Equal("e5, empty", Read(H("e5")));
        Assert.Equal("Not a hole", Read(0));
    }

    [Fact]
    public void TheComputer_PushesAMarbleOffWhenItCan()
    {
        var board = Empty();
        Put(board, Player.X, "e7", "e8", "a1");
        Put(board, Player.O, "e9", "i5", "c1");
        int move = _rules.ChooseAiMove(board, Player.X, Difficulty.Medium)!.Value;
        _rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.X);
        Assert.Equal(1, Lost(board, Player.O));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_PlaysLegalMoves_Quickly(Difficulty difficulty)
    {
        var slowest = TimeSpan.Zero;
        Timing.Within(TimeSpan.FromSeconds(5), () =>
        {
            var board = NewGame();
            var p = Player.X;
            slowest = TimeSpan.Zero;
            for (int ply = 0; ply < 40 && _rules.CheckResult(board, p) == GameResult.InProgress; ply++)
            {
                var watch = Stopwatch.StartNew();
                int move = _rules.ChooseAiMove(board, p, difficulty)!.Value;
                slowest = watch.Elapsed > slowest ? watch.Elapsed : slowest;
                int from = move / 10000 - 1, to = move % 10000;
                Assert.Contains(to, _rules.GetValidDestinations(board, from, p));
                _rules.ExecuteMove(board, from, to, p);
                p = p == Player.X ? Player.O : Player.X;
            }
            return slowest;
        });
        Assert.True(slowest < TimeSpan.FromSeconds(5), $"slowest move {slowest.TotalSeconds:0.0}s");
    }
}
