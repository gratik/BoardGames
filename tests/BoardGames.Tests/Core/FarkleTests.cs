using System;
using System.Linq;
using F = BoardGames.App.Core.Services.FarkleRules;

namespace BoardGames.Tests.Core;

/// <summary>Farkle: scoring, setting dice aside, banking, farkles, hot dice, the last round and the computer.</summary>
public class FarkleTests
{
    private static (F Rules, Board Board) NewGame(int players = 2, int variant = 0, int seed = 1)
    {
        var rules = new F(new Random(seed));
        var board = new Board(new BoardConfiguration(F.Size, 3) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static int S(params int[] dice) => F.Score(F.Counts(dice));

    [Fact]
    public void Scoring()
    {
        Assert.Equal(100, S(1));
        Assert.Equal(50, S(5));
        Assert.Equal(150, S(1, 5));
        Assert.Equal(0, S(1, 2)); // the 2 doesn't score
        Assert.Equal(1000, S(1, 1, 1));
        Assert.Equal(200, S(2, 2, 2));
        Assert.Equal(1100, S(1, 1, 1, 5, 5));
        Assert.Equal(2000, S(1, 1, 1, 1)); // four 1s double three
        Assert.Equal(2400, S(3, 3, 3, 3, 3, 3));
        Assert.Equal(1500, S(1, 2, 3, 4, 5, 6));
        Assert.Equal(1000, S(2, 2, 3, 3, 4, 4));
        Assert.Equal(1000, S(1, 1, 5, 5, 6, 6)); // three pairs beats 300
        Assert.Equal(600, S(6, 6, 6));
    }

    private static void Roll(F rules, Board board, Player p, params int[] faces) =>
        rules.ExecuteMove(board, F.RollCode(faces), F.CupCell, p);

    [Fact]
    public void PickScorers_ThenBank()
    {
        var (rules, board) = NewGame();
        Roll(rules, board, Player.X, 1, 2, 3, 4, 6, 6);
        Assert.True(F.HasRolled(board));
        Assert.Equal(Enumerable.Range(0, 6), rules.GetValidDestinations(board, -1, Player.X)); // the dice; the cup once a pick scores
        Assert.Empty(rules.GetValidDestinations(board, F.BankFrom, Player.X)); // nothing picked yet
        rules.ExecuteMove(board, -1, 0, Player.X); // the 1
        Assert.Equal(100, F.PickedScore(board));
        var before = board.Clone();
        rules.ExecuteMove(board, F.BankFrom, F.CupCell, Player.X);
        Assert.Equal(100, F.ScoreOf(board, Player.X));
        Assert.Equal(Player.O, F.ToAct(board));
        Assert.Equal("Banked 100, now 100", rules.Describe(before, board, F.BankFrom, F.CupCell, Player.X));
    }

    [Fact]
    public void ANonScoringPick_CantBeBankedOrRolled()
    {
        var (rules, board) = NewGame();
        Roll(rules, board, Player.X, 1, 2, 3, 4, 6, 6);
        rules.ExecuteMove(board, -1, 1, Player.X); // the 2
        Assert.Equal(0, F.PickedScore(board));
        Assert.Empty(rules.GetActions(board, Player.X));
        Assert.Contains("don't", rules.DescribePhase(board, Player.X));
    }

    [Fact]
    public void RollingOn_SetsAsideAndAdds_AndAFarkleLosesTheTurn()
    {
        var (rules, board) = NewGame();
        Roll(rules, board, Player.X, 1, 5, 2, 3, 4, 6);
        rules.ExecuteMove(board, -1, 0, Player.X);
        rules.ExecuteMove(board, -1, 1, Player.X);
        Roll(rules, board, Player.X, 1, 1, 5, 2, 3, 4); // the first two faces are ignored: those dice are set aside
        Assert.True(F.IsAside(board, 0) && F.IsAside(board, 1));
        Assert.Equal(5, F.Face(board, 1));
        Assert.Equal(150, F.TurnPoints(board));
        Assert.Empty(rules.GetValidDestinations(board, -1, Player.X).Intersect([0, 1]));
        rules.ExecuteMove(board, -1, 2, Player.X); // the new 5
        Assert.Equal(3, F.DiceToRoll(board));
        rules.ExecuteMove(board, F.BankFrom, F.CupCell, Player.X);
        Assert.Equal(200, F.ScoreOf(board, Player.X));
    }

    [Fact]
    public void AFarkle_PassesTheTurn_AndLosesThePoints()
    {
        var (rules, board) = NewGame();
        Roll(rules, board, Player.X, 1, 5, 2, 3, 4, 6);
        rules.ExecuteMove(board, -1, 0, Player.X);
        var before = board.Clone();
        Roll(rules, board, Player.X, 1, 2, 2, 3, 4, 6); // free dice 2 2 3 4 6: nothing scores
        Assert.Equal(Player.O, F.ToAct(board));
        Assert.Equal(0, F.ScoreOf(board, Player.X));
        Assert.Equal(0, F.TurnPoints(board));
        Assert.Contains("farkle, lost 100", rules.Describe(before, board, F.RollCode([1, 2, 2, 3, 4, 6]), F.CupCell, Player.X));
        Assert.StartsWith("X farkled, losing 100", rules.DescribePhase(board, Player.O, p => p.ToString()));
    }

    [Fact]
    public void HotDice_RollAllSixAgain()
    {
        var (rules, board) = NewGame();
        Roll(rules, board, Player.X, 1, 2, 3, 4, 5, 6);
        for (int d = 0; d < 6; d++) rules.ExecuteMove(board, -1, d, Player.X);
        Assert.Equal(1500, F.PickedScore(board));
        Assert.Contains(rules.GetActions(board, Player.X), a => a.Label.Contains("Hot dice"));
        Roll(rules, board, Player.X, 5, 2, 2, 3, 4, 6);
        Assert.Equal(1500, F.TurnPoints(board));
        Assert.True(Enumerable.Range(0, 6).All(d => F.IsFree(board, d)));
        rules.ExecuteMove(board, -1, 0, Player.X);
        rules.ExecuteMove(board, F.BankFrom, F.CupCell, Player.X);
        Assert.Equal(1550, F.ScoreOf(board, Player.X));
    }

    [Fact]
    public void ReachingTheTarget_GivesEveryoneElseALastTurn()
    {
        var (rules, board) = NewGame(players: 3, variant: 1); // to 5,000
        board.SetCount((int)Player.X * F.Size, 4900);
        Roll(rules, board, Player.X, 1, 1, 1, 2, 3, 4);
        foreach (int d in new[] { 0, 1, 2 }) rules.ExecuteMove(board, -1, d, Player.X);
        rules.ExecuteMove(board, F.BankFrom, F.CupCell, Player.X);
        Assert.Equal(5900, F.ScoreOf(board, Player.X));
        Assert.Equal(Player.X, F.Trigger(board));
        Assert.Contains("last turn", rules.DescribePhase(board, Player.O, p => p.ToString()));
        foreach (var p in new[] { Player.O, (Player)3 })
        {
            Roll(rules, board, p, 5, 2, 2, 3, 4, 6);
            rules.ExecuteMove(board, -1, 0, p);
            rules.ExecuteMove(board, F.BankFrom, F.CupCell, p);
        }
        Assert.Equal(Player.None, F.ToAct(board));
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.StartsWith("Scores: X 5,900", rules.DescribeResult(board, p => p.ToString()));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void TheComputer_PlaysAWholeGame(Difficulty level)
    {
        var (rules, board) = NewGame(players: 3, variant: 1, seed: 5);
        for (int k = 0; k < 20000 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            var p = F.ToAct(board);
            int code = rules.ChooseAiMove(board, p, level)!.Value;
            int from = code / 10000 - 1, to = code % 10000;
            Assert.Contains(to, rules.GetValidDestinations(board, from, p));
            rules.ExecuteMove(board, from, to, p);
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
    }

    [Fact]
    public void Hard_KeepsJustTheOne_FromABigRollOfSingles()
    {
        var (rules, board) = NewGame();
        Roll(rules, board, Player.X, 1, 5, 2, 3, 6, 6);
        int code = rules.ChooseAiMove(board, Player.X, Difficulty.Hard)!.Value;
        Assert.Equal(F.PickFrom + 1, code / 10000 - 1); // only die 0, the 1
    }
}
