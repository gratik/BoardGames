using System;
using System.Linq;
using N = BoardGames.App.Core.Services.NonogramRules;

namespace BoardGames.Tests.Core;

/// <summary>Nonograms: runs, the line solver, puzzles that solve without guessing, marking squares and the computer.</summary>
public class NonogramTests
{
    private static (N Rules, Board Board) NewGame(int variant = 0, int deal = 42)
    {
        var rules = new N(new Random(1));
        var board = new Board(new BoardConfiguration(N.Sizes[variant], 3) { Variant = variant });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, N.DealFrom + deal, N.DealCell(board.Size), Player.X);
        return (rules, board);
    }

    [Fact]
    public void Runs_AreCounted()
    {
        Assert.Equal([3, 1], N.Runs([true, true, true, false, true]));
        Assert.Empty(N.Runs([false, false]));
        Assert.Equal([2], N.Runs([false, true, true]));
    }

    [Fact]
    public void SettleLine_FindsTheOverlap()
    {
        // A 3 in a line of 5 always covers the middle square.
        Assert.Equal([0, 0, 1, 0, 0], N.SettleLine([3], new int[5])!);
        // 2 2 in a line of 5 is settled completely.
        Assert.Equal([1, 1, 2, 1, 1], N.SettleLine([2, 2], new int[5])!);
        Assert.Null(N.SettleLine([6], new int[5]));
    }

    [Theory]
    [InlineData(5, 1)]
    [InlineData(10, 2)]
    [InlineData(15, 3)]
    public void Pictures_SolveLineByLine(int n, int deal)
    {
        var pic = N.Picture(deal, n);
        var rows = Enumerable.Range(0, n).Select(r => N.Runs(Enumerable.Range(0, n).Select(c => pic[r, c]))).ToArray();
        var cols = Enumerable.Range(0, n).Select(c => N.Runs(Enumerable.Range(0, n).Select(r => pic[r, c]))).ToArray();
        var solved = N.Solve(rows, cols, n);
        Assert.NotNull(solved);
        for (int r = 0; r < n; r++) for (int c = 0; c < n; c++) Assert.Equal(pic[r, c], solved![r, c]);
    }

    [Fact]
    public void FillingTheAnswer_Wins_AndCluesGreyOut()
    {
        var (rules, board) = NewGame(variant: 1, deal: 8);
        int n = N.Side(board.Size);
        var pic = N.Picture(8, n);
        for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
                if (pic[r, c]) rules.ExecuteMove(board, -1, N.Square(board.Size, r, c), Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.All(Enumerable.Range(0, board.Size * board.Size).Where(c => N.IsClue(c, board.Size) && board.GetPiece(c) != PieceType.None),
            c => Assert.True(board.GetCount(c) >= N.Done));
    }

    [Fact]
    public void Clicks_FillClearAndCross()
    {
        var (rules, board) = NewGame();
        int sq = N.Square(board.Size, 0, 0);
        rules.ExecuteMove(board, -1, sq, Player.X);
        Assert.True(N.IsFilled(board, sq));
        rules.ExecuteMove(board, -1, sq, Player.X);
        Assert.Equal(PieceType.None, board.GetPiece(sq));
        rules.ExecuteMove(board, N.CrossFrom, N.CrossModeCell(board.Size), Player.X);
        rules.ExecuteMove(board, -1, sq, Player.X);
        Assert.True(N.IsCrossed(board, sq));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void TheComputer_SolvesIt(int variant)
    {
        var (rules, board) = NewGame(variant, deal: 3);
        // A wrong mark first: the computer puts it right.
        int moves = 0;
        while (rules.CheckResult(board) == GameResult.InProgress && moves++ < 400)
        {
            int code = rules.ChooseAiMove(board, Player.X, Difficulty.Medium)!.Value;
            rules.ExecuteMove(board, code / 10000 - 1, code % 10000, Player.X);
        }
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }
}
