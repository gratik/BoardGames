using System;
using System.Linq;

namespace BoardGames.Tests.Core;

/// <summary>Gomoku's "With captures" variant (Ninuki-renju's capture rule).</summary>
public class GomokuCaptureTests
{
    private const int N = GomokuRules.Size;

    private static int At(int row, int col) => row * N + col;

    private static (GomokuRules Rules, Board Board) NewGame(int variant = GomokuRules.Captures)
    {
        var rules = new GomokuRules();
        var board = new Board(new BoardConfiguration(N, N) { Variant = variant });
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static void Place(GomokuRules rules, Board board, Player p, params int[] cells)
    {
        foreach (var c in cells) rules.ExecuteMove(board, -1, c, p);
    }

    [Fact]
    public void FlankingAPair_TakesIt()
    {
        var (rules, board) = NewGame();
        Place(rules, board, Player.X, At(7, 4));
        Place(rules, board, Player.O, At(7, 5), At(7, 6));
        Place(rules, board, Player.X, At(7, 7));
        Assert.Equal(Player.None, board[At(7, 5)]);
        Assert.Equal(Player.None, board[At(7, 6)]);
        Assert.Equal(1, GomokuRules.Pairs(board, Player.X));
        Assert.Equal(0, GomokuRules.Pairs(board, Player.O));
    }

    [Fact]
    public void DiagonalPairs_AndSeveralAtOnce()
    {
        var (rules, board) = NewGame();
        Place(rules, board, Player.O, At(6, 6), At(5, 5), At(6, 8), At(5, 9));
        Place(rules, board, Player.X, At(4, 4), At(4, 10));
        Place(rules, board, Player.X, At(7, 7)); // flanks both diagonals
        Assert.Equal(2, GomokuRules.Pairs(board, Player.X));
        Assert.All(new[] { At(6, 6), At(5, 5), At(6, 8), At(5, 9) }, c => Assert.Equal(Player.None, board[c]));
    }

    [Fact]
    public void OneOrThreeStones_AndPlayingIntoAFlank_AreSafe()
    {
        var (rules, board) = NewGame();
        // One stone between: not a pair.
        Place(rules, board, Player.O, At(2, 2));
        Place(rules, board, Player.X, At(2, 1), At(2, 3));
        Assert.Equal(Player.O, board[At(2, 2)]);
        // Three in a row: not a pair.
        Place(rules, board, Player.O, At(9, 2), At(9, 3), At(9, 4));
        Place(rules, board, Player.X, At(9, 1), At(9, 5));
        Assert.Equal(Player.O, board[At(9, 3)]);
        // White plays into X _ O ... X: completing the pair itself doesn't get it taken.
        Place(rules, board, Player.X, At(12, 1), At(12, 4));
        Place(rules, board, Player.O, At(12, 2), At(12, 3));
        Assert.Equal(Player.O, board[At(12, 2)]);
        Assert.Equal(0, GomokuRules.Pairs(board, Player.X));
    }

    [Fact]
    public void FivePairs_Wins()
    {
        var (rules, board) = NewGame();
        for (int k = 0; k < 5; k++)
        {
            Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
            int row = k * 3;
            Place(rules, board, Player.X, At(row, 0));
            Place(rules, board, Player.O, At(row, 1), At(row, 2));
            Place(rules, board, Player.X, At(row, 3));
        }
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Null(rules.DescribePhase(board, Player.O));
    }

    [Fact]
    public void FiveInARow_StillWins()
    {
        var (rules, board) = NewGame();
        Place(rules, board, Player.O, Enumerable.Range(3, 5).Select(c => At(7, c)).ToArray());
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));
    }

    [Fact]
    public void WithoutTheVariant_NothingIsTaken()
    {
        var (rules, board) = NewGame(variant: 0);
        Place(rules, board, Player.X, At(7, 4));
        Place(rules, board, Player.O, At(7, 5), At(7, 6));
        Place(rules, board, Player.X, At(7, 7));
        Assert.Equal(Player.O, board[At(7, 5)]);
        Assert.Null(rules.DescribePhase(board, Player.O));
    }

    [Fact]
    public void DescribePhase_ShowsThePairs()
    {
        var (rules, board) = NewGame();
        Place(rules, board, Player.X, At(7, 4));
        Place(rules, board, Player.O, At(7, 5), At(7, 6));
        Place(rules, board, Player.X, At(7, 7));
        Assert.Contains("Black 1, White 0", rules.DescribePhase(board, Player.O));
    }

    [Fact]
    public void TheComputer_TakesAPairWhenItCan()
    {
        var (rules, board) = NewGame();
        Place(rules, board, Player.X, At(7, 4), At(0, 14));
        Place(rules, board, Player.O, At(7, 5), At(7, 6), At(14, 0));
        var minimax = new MinimaxStrategy();
        int move = minimax.ChooseMove(board, Player.X, rules);
        Assert.Equal(At(7, 7), move % 10000);
    }
}
