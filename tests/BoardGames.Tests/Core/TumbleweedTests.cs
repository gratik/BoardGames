using System;
using System.Linq;
using T = BoardGames.App.Core.Services.TumbleweedRules;

namespace BoardGames.Tests.Core;

/// <summary>Tumbleweed: the opening and the swap, lines of sight, taking lower stacks, passing and the count.</summary>
public class TumbleweedTests
{
    private const int N = 12; // 6 hexes a side
    private static readonly int M = T.Middle(N);

    private static (T Rules, Board Board) NewGame(int size = N)
    {
        var rules = new T(new Random(1));
        var board = new Board(new BoardConfiguration(size, size));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static void Stack(Board board, int cell, Player p, int height)
    {
        board.MakeMove(cell, p, PieceType.Mark);
        board.SetCount(cell, height);
    }

    [Theory, InlineData(12, 91), InlineData(16, 169), InlineData(22, 331)]
    public void TheBoardIsAHexagon(int size, int hexes) =>
        Assert.Equal(hexes, Enumerable.Range(0, size * size).Count(c => T.IsHex(c, size)));

    [Fact]
    public void BluePlacesBothStacks_AndRedMaySwapThem()
    {
        var (rules, board) = NewGame();
        Assert.Empty(rules.GetActions(board, Player.X));
        Assert.Equal(90, rules.GetValidDestinations(board, -1, Player.X).Count);
        rules.ExecuteMove(board, -1, M - 3, Player.X);
        rules.ExecuteMove(board, -1, M + 3, Player.X);
        Assert.Equal(Player.O, board[M + 3]);
        Assert.Empty(rules.GetAvailableMoves(board, Player.X));
        Assert.Contains(rules.GetActions(board, Player.O), a => a.From == T.SwapFrom);
        rules.ExecuteMove(board, T.SwapFrom, 0, Player.O);
        Assert.Equal(Player.X, board[M + 3]);
        Assert.Equal(Player.O, board[M - 3]);
        rules.ExecuteMove(board, -1, M + 4, Player.X);
        Assert.DoesNotContain(rules.GetActions(board, Player.O), a => a.From == T.SwapFrom);
    }

    [Fact]
    public void AStackIsAsHighAsTheNumberThatSeeIt_AndTakesOnlyLowerOnes()
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, -1, M - 1, Player.X);
        rules.ExecuteMove(board, -1, M + 4, Player.X);
        rules.ExecuteMove(board, T.PassFrom, 0, Player.O);
        Assert.DoesNotContain(M, rules.GetValidDestinations(board, -1, Player.X)); // one sees the grey two
        Assert.DoesNotContain(M + 1, rules.GetValidDestinations(board, -1, Player.X)); // hidden behind it
        Stack(board, M - N, Player.X, 1);
        Assert.DoesNotContain(M, rules.GetValidDestinations(board, -1, Player.X)); // two isn't higher than two
        Stack(board, M + N, Player.X, 1);
        Assert.Contains(M, rules.GetValidDestinations(board, -1, Player.X));
        rules.ExecuteMove(board, -1, M, Player.X);
        Assert.Equal((Player.X, 3), (board[M], board.GetCount(M)));
        Assert.Equal(0, T.Passes(board));
    }

    [Fact]
    public void TwoPassesEndIt_AndSeenHexesCount()
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, -1, M - 1, Player.X); // sees six ways
        rules.ExecuteMove(board, -1, 5, Player.X); // a corner, for Red
        Assert.True(T.Score(board, Player.X) > T.Score(board, Player.O));
        rules.ExecuteMove(board, T.PassFrom, 0, Player.O);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        rules.ExecuteMove(board, T.PassFrom, 0, Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
        Assert.Contains("hexes", rules.DescribeResult(board, p => $"{p}"));
    }

    [Fact]
    public void TheComputerPlaysAWholeGame()
    {
        var (rules, board) = NewGame();
        var p = Player.X;
        int moves = 0;
        for (; rules.CheckResult(board) == GameResult.InProgress && moves < 400; moves++)
        {
            if (rules.GetAvailableMoves(board, p).Count == 0) p = p == Player.X ? Player.O : Player.X;
            int move = rules.ChooseAiMove(board, p, Difficulty.Medium)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
            p = p == Player.X ? Player.O : Player.X;
        }
        Assert.InRange(moves, 20, 399);
        Assert.True(T.Score(board, Player.X) + T.Score(board, Player.O) > 60);
    }

    [Fact]
    public void WithNowhereToPlace_ASideCanStillPass()
    {
        // The turn used to go back to the other side, who could do nothing, and the game stopped.
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, -1, M - 3, Player.X);
        rules.ExecuteMove(board, -1, M + 3, Player.X);
        rules.ExecuteMove(board, T.PassFrom, 0, Player.O);
        rules.ExecuteMove(board, T.PassFrom, 0, Player.X);
        board.SetCount(N * N - 1, 0);
        board.MakeMove(N * N - 1, Player.O, PieceType.None);
        foreach (int c in Enumerable.Range(0, N * N).Where(c => T.IsHex(c, N))) Stack(board, c, Player.X, 6);
        Assert.Empty(rules.GetValidDestinations(board, -1, Player.O));
        Assert.Equal([T.PassFrom], rules.GetAvailableMoves(board, Player.O));
        Assert.Equal(T.PassFrom, rules.ChooseAiMove(board, Player.O, Difficulty.Hard) / 10000 - 1);
    }
}
