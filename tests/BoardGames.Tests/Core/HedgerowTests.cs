using System;
using System.Diagnostics;
using System.Linq;
using H = BoardGames.App.Core.Services.HedgerowRules;

namespace BoardGames.Tests.Core;

/// <summary>Hedgerow: steps, jumps, hedges and their limits, winning, and the computer.</summary>
public class HedgerowTests
{
    private static (H Rules, Board Board) NewGame(int seed = 1)
    {
        var rules = new H(new Random(seed));
        var board = new Board(new BoardConfiguration(H.Size, H.Size));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static int Sq(int row, int col) => H.Cell(2 * row, 2 * col);

    private static void MovePawn(Board board, int from, int to)
    {
        var (p, n) = (board[from], board.GetCount(from));
        board.UndoMove(from);
        board.MakeMove(to, p, PieceType.Pawn);
        board.SetCount(to, n);
    }

    [Fact]
    public void ThePawnsStartMidEdge_WithTenHedges()
    {
        var (rules, board) = NewGame();
        Assert.Equal(Player.X, board[Sq(8, 4)]);
        Assert.Equal(Player.O, board[Sq(0, 4)]);
        Assert.Equal(10, H.HedgesLeft(board, Player.X));
        Assert.Equal("e1", H.SquareName(Sq(8, 4)));
        var dests = rules.GetValidDestinations(board, -1, Player.X);
        Assert.Contains(Sq(7, 4), dests); Assert.Contains(Sq(8, 3), dests); Assert.Contains(Sq(8, 5), dests);
        Assert.DoesNotContain(Sq(6, 4), dests);
    }

    [Fact]
    public void AHedge_BlocksTheStep_AndCostsOne()
    {
        var (rules, board) = NewGame();
        int gap = H.Cell(15, 8); // across, between rows 7 and 8, under e2 and f2
        var before = board.Clone();
        rules.ExecuteMove(board, -1, gap, Player.X);
        Assert.Equal("Hedge above e1 and f1", rules.Describe(before, board, -1, gap, Player.X));
        Assert.Equal(9, H.HedgesLeft(board, Player.X));
        Assert.Equal(Player.X, board[H.Cell(15, 9)]);
        Assert.Equal(H.Across, board.GetCount(H.Cell(15, 9)));
        var dests = rules.GetValidDestinations(board, -1, Player.X);
        Assert.DoesNotContain(Sq(7, 4), dests);
        // Overlapping or crossing it is not allowed.
        Assert.DoesNotContain(H.Cell(15, 10), dests);
        Assert.DoesNotContain(H.Cell(14, 9), dests);
        Assert.Contains(H.Cell(15, 12), dests);
    }

    [Fact]
    public void Jumping_StraightOver_OrToTheSide()
    {
        var (rules, board) = NewGame();
        MovePawn(board, Sq(0, 4), Sq(7, 4));
        var dests = rules.GetValidDestinations(board, -1, Player.X);
        Assert.Contains(Sq(6, 4), dests);
        Assert.DoesNotContain(Sq(7, 4), dests);
        // A hedge behind the other pawn: sideways instead.
        rules.ExecuteMove(board, -1, H.Cell(13, 8), Player.O);
        dests = rules.GetValidDestinations(board, -1, Player.X);
        Assert.DoesNotContain(Sq(6, 4), dests);
        Assert.Contains(Sq(7, 3), dests); Assert.Contains(Sq(7, 5), dests);
    }

    [Fact]
    public void AHedgeMayNotShutAPawnIn()
    {
        var (rules, board) = NewGame();
        // X in the corner, a hedge across above a1 and b1: a hedge right of b1 and b2 would box it in.
        MovePawn(board, Sq(8, 4), Sq(8, 0));
        rules.ExecuteMove(board, -1, H.Cell(15, 0), Player.O); // above a1 and b1
        var dests = rules.GetValidDestinations(board, -1, Player.O);
        Assert.DoesNotContain(H.Cell(14, 1), dests); // down beside a2 and a1 would cross it
        // A vertical hedge right of b1, from the last row upwards, would close the box: refused.
        Assert.DoesNotContain(H.Cell(16, 3), dests);
        Assert.Contains(H.Cell(16, 5), dests);
    }

    [Fact]
    public void ReachingTheFarEdge_Wins()
    {
        var (rules, board) = NewGame();
        MovePawn(board, Sq(8, 4), Sq(1, 4));
        rules.ExecuteMove(board, -1, Sq(0, 3), Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void TheComputer_IsQuick_AndHardBeatsEasy()
    {
        long slowest = 0;
        int hardWins = 0;
        Timing.Within(TimeSpan.FromMilliseconds(3000), () =>
        {
            hardWins = 0;
            slowest = 0;
            for (int seed = 0; seed < 6; seed++)
            {
                var (rules, board) = NewGame(seed);
                var hard = seed % 2 == 0 ? Player.X : Player.O;
                var toMove = Player.X;
                for (int ply = 0; ply < 300 && rules.CheckResult(board) == GameResult.InProgress; ply++)
                {
                    var sw = Stopwatch.StartNew();
                    var move = rules.ChooseAiMove(board, toMove, toMove == hard ? Difficulty.Hard : Difficulty.Easy);
                    slowest = Math.Max(slowest, sw.ElapsedMilliseconds);
                    Assert.NotNull(move);
                    rules.ExecuteMove(board, -1, move.Value, toMove);
                    toMove = toMove == Player.X ? Player.O : Player.X;
                }
                if (rules.CheckResult(board) == hard.WinFor()) hardWins++;
            }
            return TimeSpan.FromMilliseconds(slowest);
        });
        Assert.True(hardWins >= 5, $"Hard won {hardWins} of 6");
        Assert.True(slowest < 3000, $"slowest move {slowest} ms");
    }
}
