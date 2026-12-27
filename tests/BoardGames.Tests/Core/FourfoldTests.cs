using System;
using System.Diagnostics;
using System.Linq;
using Q = BoardGames.App.Core.Services.FourfoldRules;

namespace BoardGames.Tests.Core;

/// <summary>Fourfold: choosing and placing, shared traits, squares, draws, and the computer.</summary>
public class FourfoldTests
{
    private static (Q Rules, Board Board) NewGame(int variant = 0, int seed = 1)
    {
        var rules = new Q(new Random(seed));
        var board = new Board(new BoardConfiguration(Q.Size, Q.Size) { Variant = variant });
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>Gives <paramref name="piece"/> and places it on <paramref name="square"/> (0–15), alternating as the game does.</summary>
    private static Player Play(Q rules, Board board, Player giver, int piece, int square)
    {
        rules.ExecuteMove(board, -1, Q.PoolCell(piece), giver);
        var placer = giver == Player.X ? Player.O : Player.X;
        rules.ExecuteMove(board, -1, Q.BoardCell(square), placer);
        return placer; // who gives next
    }

    [Fact]
    public void TheFirstPlayerChooses_ThenTheSecondPlaces()
    {
        var (rules, board) = NewGame();
        Assert.Equal(16, rules.GetValidDestinations(board, -1, Player.X).Count);
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
        var before = board.Clone();
        rules.ExecuteMove(board, -1, Q.PoolCell(Q.Tall | Q.Hollow), Player.X);
        Assert.Equal("Gave tall light round hollow", rules.Describe(before, board, -1, Q.PoolCell(9), Player.X));
        Assert.Equal(Player.O, Q.Placer(board));
        Assert.Empty(rules.GetAvailableMoves(board, Player.X));
        Assert.Equal(16, rules.GetValidDestinations(board, -1, Player.O).Count);
        rules.ExecuteMove(board, -1, Q.BoardCell(5), Player.O);
        Assert.Equal(Player.O, Q.Giver(board));
        Assert.Equal(15, rules.GetValidDestinations(board, -1, Player.O).Count);
        Assert.DoesNotContain(Q.PoolCell(9), rules.GetValidDestinations(board, -1, Player.O));
    }

    [Fact]
    public void FourSharingATrait_WinsForWhoeverPlacedTheLast()
    {
        var (rules, board) = NewGame();
        var giver = Player.X;
        // Four tall pieces along the top row, each otherwise different.
        giver = Play(rules, board, giver, 1, 0);
        giver = Play(rules, board, giver, 3, 1);
        giver = Play(rules, board, giver, 5, 2);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        var last = giver == Player.X ? Player.O : Player.X;
        Play(rules, board, giver, 15, 3);
        Assert.Equal(last.WinFor(), rules.CheckResult(board));
        Assert.Equal([0, 1, 2, 3], rules.GetWinningLine(board)!);
    }

    [Fact]
    public void FourWithNothingInCommon_IsNoWin_ButASquareCountsInThatGame()
    {
        foreach (int variant in new[] { 0, 1 })
        {
            var (rules, board) = NewGame(variant);
            var giver = Player.X;
            // 0000, 1111, 0011, 1100 share nothing.
            giver = Play(rules, board, giver, 0, 0);
            giver = Play(rules, board, giver, 15, 1);
            giver = Play(rules, board, giver, 3, 2);
            giver = Play(rules, board, giver, 12, 3);
            Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
            // A 2×2 square of short pieces (2, 4, 6, 8 are all short), not in a line.
            var (r2, b2) = NewGame(variant);
            var g = Player.X;
            g = Play(r2, b2, g, 2, 0);
            g = Play(r2, b2, g, 4, 1);
            g = Play(r2, b2, g, 6, 4);
            g = Play(r2, b2, g, 8, 5);
            if (variant == 1) Assert.NotEqual(GameResult.InProgress, r2.CheckResult(b2));
            else Assert.Equal(GameResult.InProgress, r2.CheckResult(b2));
        }
    }

    [Fact]
    public void TheComputer_NeverGivesAWinningPiece_WhenItHasASafeOne()
    {
        var (rules, board) = NewGame(0, 3);
        var giver = Player.X;
        giver = Play(rules, board, giver, 1, 0);
        giver = Play(rules, board, giver, 3, 1);
        giver = Play(rules, board, giver, 5, 2); // three tall pieces in the top row: any tall piece wins at square 3
        foreach (var d in new[] { Difficulty.Medium, Difficulty.Hard })
        {
            int move = rules.ChooseAiMove(board, giver, d)!.Value;
            int piece = Q.PieceAt(board, move);
            Assert.Equal(0, piece & Q.Tall);
        }
    }

    [Fact]
    public void TheComputer_TakesAWin()
    {
        var (rules, board) = NewGame(0, 3);
        var giver = Player.X;
        giver = Play(rules, board, giver, 1, 0);
        giver = Play(rules, board, giver, 3, 1);
        giver = Play(rules, board, giver, 5, 2);
        rules.ExecuteMove(board, -1, Q.PoolCell(7), giver);
        var placer = giver == Player.X ? Player.O : Player.X;
        Assert.Equal(Q.BoardCell(3), rules.ChooseAiMove(board, placer, Difficulty.Medium));
    }

    [Fact]
    public void HardBeatsEasy_Quickly()
    {
        long slowest = 0;
        int hardWins = 0, hardLosses = 0;
        Timing.Within(TimeSpan.FromMilliseconds(4000), () =>
        {
            hardWins = hardLosses = 0;
            slowest = 0;
            for (int seed = 0; seed < 10; seed++)
            {
                var (rules, board) = NewGame(0, seed);
                var hard = seed % 2 == 0 ? Player.X : Player.O;
                var toMove = Player.X;
                for (int ply = 0; ply < 40 && rules.CheckResult(board) == GameResult.InProgress; ply++)
                {
                    if (rules.GetAvailableMoves(board, toMove).Count == 0) toMove = toMove == Player.X ? Player.O : Player.X;
                    var sw = Stopwatch.StartNew();
                    int move = rules.ChooseAiMove(board, toMove, toMove == hard ? Difficulty.Hard : Difficulty.Easy)!.Value;
                    slowest = Math.Max(slowest, sw.ElapsedMilliseconds);
                    rules.ExecuteMove(board, -1, move, toMove);
                }
                var r = rules.CheckResult(board);
                if (r == hard.WinFor()) hardWins++;
                else if (r != GameResult.Draw) hardLosses++;
            }
            return TimeSpan.FromMilliseconds(slowest);
        });
        Assert.True(hardWins >= 7 && hardLosses == 0, $"Hard won {hardWins}, lost {hardLosses} of 10");
        Assert.True(slowest < 4000, $"slowest move {slowest} ms");
    }
}
