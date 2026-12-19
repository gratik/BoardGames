using System;
using System.Linq;
using N = BoardGames.App.Core.Services.NimRules;

namespace BoardGames.Tests.Core;

/// <summary>Nim: heaps, taking, the misère and normal endings, and Bouton's formula.</summary>
public class NimTests
{
    private static (N Rules, Board Board) NewGame(int variant = 0, int seed = 1)
    {
        var rules = new N(new Random(seed));
        var board = new Board(new BoardConfiguration(N.Size, N.Size) { Variant = variant });
        rules.InitializeBoard(board);
        return (rules, board);
    }

    [Fact]
    public void TheStarts()
    {
        Assert.Equal([1, 3, 5, 7], N.Heaps(NewGame(0).Board));
        Assert.Equal([3, 4, 5], N.Heaps(NewGame(1).Board));
        Assert.True(N.Misere(NewGame(1).Board));
        Assert.False(N.Misere(NewGame(2).Board));
    }

    [Fact]
    public void ClickingAMatch_TakesItAndThoseToItsRight()
    {
        var (rules, board) = NewGame();
        var before = board.Clone();
        rules.ExecuteMove(board, -1, 3 * N.Size + 2, Player.X);
        Assert.Equal([1, 3, 5, 2], N.Heaps(board));
        Assert.Equal("Took 5 from heap 4, leaving 2", rules.Describe(before, board, -1, 3 * N.Size + 2, Player.X));
        Assert.DoesNotContain(3 * N.Size + 2, rules.GetValidDestinations(board, -1, Player.O));
    }

    [Theory]
    [InlineData(1, Player.O)] // last match loses: X took it, so O wins
    [InlineData(2, Player.X)] // last match wins
    public void TakingTheLastMatch(int variant, Player winner)
    {
        var (rules, board) = NewGame(variant);
        rules.ExecuteMove(board, -1, 0, Player.X);
        rules.ExecuteMove(board, -1, N.Size, Player.O);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        rules.ExecuteMove(board, -1, 2 * N.Size, Player.X);
        Assert.Equal(winner.WinFor(), rules.CheckResult(board));
    }

    [Fact]
    public void TheFormula()
    {
        Assert.Equal(0, N.NimSum([1, 3, 5, 7]));
        Assert.Null(N.WinningMove([1, 3, 5, 7], misere: true));
        Assert.Equal((0, 1), N.WinningMove([3, 4, 5], misere: false)); // 3^4^5 = 2, and 3^2 = 1: leave 1 in the first heap
        // Misère endgame: leave an odd number of single matches.
        Assert.Equal((0, 0), N.WinningMove([1, 1, 0, 0], misere: true));
        Assert.Equal((1, 1), N.WinningMove([1, 4, 1], misere: true)); // cut the big heap to one: three singles
        Assert.Equal((1, 0), N.WinningMove([1, 4], misere: true));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Hard_WinsFromAWinningStart_EveryTime(int variant)
    {
        // 3-4-5 is a first-player win: Hard moving first beats Easy, whatever Easy does.
        for (int seed = 0; seed < 30; seed++)
        {
            var (rules, board) = NewGame(variant, seed);
            var p = Player.X;
            while (rules.CheckResult(board) == GameResult.InProgress)
            {
                int move = rules.ChooseAiMove(board, p, p == Player.X ? Difficulty.Hard : Difficulty.Easy)!.Value;
                rules.ExecuteMove(board, -1, move % 10000, p);
                p = p == Player.X ? Player.O : Player.X;
            }
            Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        }
    }
}
