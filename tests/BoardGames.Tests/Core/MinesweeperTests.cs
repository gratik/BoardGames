using System;
using System.Linq;
using M = BoardGames.App.Core.Services.MinesweeperRules;

namespace BoardGames.Tests.Core;

/// <summary>Minesweeper: the deal and its opening, numbers, flags, chords, losing, winning and the computer.</summary>
public class MinesweeperTests
{
    private static (M Rules, Board Board) NewGame(int variant = 0, int deal = 42)
    {
        var rules = new M(new Random(1));
        var board = new Board(new BoardConfiguration(M.Sizes[variant], 3) { Variant = variant });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, M.DealFrom + deal, M.DealCell(board.Size), Player.X);
        return (rules, board);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 40)]
    [InlineData(2, 99)]
    public void Deal_LaysTheMines_AndOpensASafeStart(int variant, int mines)
    {
        var (_, board) = NewGame(variant);
        Assert.Equal(mines, M.Field(board.Size).Count(c => M.IsMine(board, c)));
        Assert.Contains(M.Field(board.Size), c => M.IsOpen(board, c));
        Assert.DoesNotContain(M.Field(board.Size), c => M.IsOpen(board, c) && M.IsMine(board, c));
        Assert.All(M.Field(board.Size).Where(c => M.IsOpen(board, c)), c => Assert.Equal(M.Adjacent(board, c), board.GetCount(c)));
        Assert.True(M.IsSecret((board.Size - 1) * board.Size, board.Size));
    }

    [Fact]
    public void TheSameDeal_GivesTheSameField()
    {
        var (_, a) = NewGame(deal: 777);
        var (_, b) = NewGame(deal: 777);
        Assert.Equal(M.Field(a.Size).Where(c => M.IsMine(a, c)), M.Field(b.Size).Where(c => M.IsMine(b, c)));
    }

    [Fact]
    public void UncoveringAMine_Loses_AndShowsTheMines()
    {
        var (rules, board) = NewGame();
        int mine = M.Field(board.Size).First(c => M.IsMine(board, c));
        rules.ExecuteMove(board, -1, mine, Player.X);
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));
        Assert.All(M.Field(board.Size).Where(c => M.IsMine(board, c)), c => Assert.Equal(PieceType.Hit, board.GetPiece(c)));
        Assert.Empty(rules.GetValidDestinations(board, -1, Player.X));
    }

    [Fact]
    public void TheHint_CountsTheFlags_AlsoOneTooMany()
    {
        var (rules, board) = NewGame();
        string Hint() => rules.DescribePhase(board, Player.X)!;
        var covered = M.Field(board.Size).Where(c => M.IsCovered(board, c)).Take(11).ToList();
        foreach (int c in covered.Take(9)) rules.ExecuteMove(board, M.FlagFrom + 1, c, Player.X);
        Assert.Contains("1 mine not flagged", Hint());
        foreach (int c in covered.Skip(9)) rules.ExecuteMove(board, M.FlagFrom + 1, c, Player.X);
        Assert.Contains("You have 1 flag too many", Hint());
    }

    [Fact]
    public void Flags_ProtectASquare_AndChordsClearRoundANumber()
    {
        var (rules, board) = NewGame();
        int mine = M.Field(board.Size).First(c => M.IsMine(board, c) && M.Neighbours(c, board.Size).Any(n => M.IsOpen(board, n)));
        rules.ExecuteMove(board, M.FlagFrom, M.FlagModeCell(board.Size), Player.X);
        Assert.True(M.FlagMode(board));
        rules.ExecuteMove(board, -1, mine, Player.X);
        Assert.True(M.IsFlagged(board, mine));
        rules.ExecuteMove(board, M.FlagFrom, M.FlagModeCell(board.Size), Player.X);
        Assert.DoesNotContain(mine, rules.GetValidDestinations(board, -1, Player.X)); // a flag can't be uncovered by mistake
        // Flag every mine, then a chord on any number clears round it safely.
        foreach (int c in M.Field(board.Size).Where(c => M.IsMine(board, c) && !M.IsFlagged(board, c)).ToList())
            rules.ExecuteMove(board, M.FlagFrom + 1, c, Player.X);
        int number = M.Field(board.Size).FirstOrDefault(c => rules.GetValidDestinations(board, -1, Player.X).Contains(c) && M.IsOpen(board, c), -1);
        if (number >= 0)
        {
            rules.ExecuteMove(board, -1, number, Player.X);
            Assert.All(M.Neighbours(number, board.Size), n => Assert.True(M.IsOpen(board, n) || M.IsFlagged(board, n)));
        }
        Assert.NotEqual(GameResult.OWins, rules.CheckResult(board));
    }

    [Fact]
    public void UncoveringEverySafeSquare_Wins()
    {
        var (rules, board) = NewGame();
        foreach (int c in M.Field(board.Size).Where(c => !M.IsMine(board, c) && !M.IsOpen(board, c)).ToList())
            if (!M.IsOpen(board, c)) rules.ExecuteMove(board, -1, c, Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public void TheComputer_NeverFlagsASafeSquare_WhenItIsSure()
    {
        var (rules, board) = NewGame(deal: 9);
        var (mines, safe) = M.Deduce(board, pairs: true);
        Assert.All(mines, c => Assert.True(M.IsMine(board, c)));
        Assert.All(safe, c => Assert.False(M.IsMine(board, c)));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_PlaysAFieldToTheEnd(Difficulty difficulty)
    {
        var (rules, board) = NewGame(deal: 5);
        int moves = 0;
        while (rules.CheckResult(board) == GameResult.InProgress && moves++ < 500)
        {
            int code = rules.ChooseAiMove(board, Player.X, difficulty)!.Value;
            rules.ExecuteMove(board, code / 10000 - 1, code % 10000, Player.X);
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
    }

    [Fact]
    public void DailyDeal_IsTheSameAllDay_AndChangesEachDay()
    {
        var day = new DateOnly(2026, 12, 20);
        Assert.Equal(M.DailyDeal(day), M.DailyDeal(day));
        Assert.Equal(M.DailyDeal(day) + 1, M.DailyDeal(day.AddDays(1)));
    }
}
