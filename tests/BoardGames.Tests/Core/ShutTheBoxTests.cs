using System;
using System.Collections.Generic;
using System.Linq;
using S = BoardGames.App.Core.Services.ShutTheBoxRules;

namespace BoardGames.Tests.Core;

/// <summary>Shut the Box: rolling, picking tiles, the one-die rule, scoring, shutting the box and the computer.</summary>
public class ShutTheBoxTests
{
    private static (S Rules, Board Board) NewGame(int players = 2, int variant = 0, int seed = 1)
    {
        var rules = new S(new Random(seed));
        int size = S.SizeFor(variant);
        var board = new Board(new BoardConfiguration(size, size) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static void Roll(S rules, Board board, Player p, int d1, int d2) =>
        rules.ExecuteMove(board, S.RollFrom + 10 * d1 + d2, S.TurnCell(board), p);

    private static void Click(S rules, Board board, Player p, int tile) => rules.ExecuteMove(board, -1, S.TileCell(tile), p);

    [Fact]
    public void TheBox_StartsWithEveryTileOpen()
    {
        var (_, board) = NewGame();
        Assert.Equal(9, S.Tiles(board));
        Assert.Equal(45, S.SumOf(S.OpenMask(board)));
        Assert.Equal(Player.X, S.ToAct(board));
        var (_, twelve) = NewGame(variant: 1);
        Assert.Equal(78, S.SumOf(S.OpenMask(twelve)));
    }

    [Fact]
    public void PickingTiles_ShutsThemWhenTheyMakeTheRoll()
    {
        var (rules, board) = NewGame();
        Roll(rules, board, Player.X, 4, 5);
        Assert.True(S.IsChoosing(board));
        Assert.Equal(9, S.RollTotal(board));
        Assert.Empty(rules.GetActions(board, Player.X)); // no rolling until the tiles are shut

        Click(rules, board, Player.X, 4);
        Assert.Equal(S.Picked, S.TileState(board, 4));
        // With the 4 picked, only the 5 (or 1 + 4… taken; 2 + 3) can finish 9: the 9 and 8 can't be picked now.
        var choices = rules.GetValidDestinations(board, -1, Player.X);
        Assert.DoesNotContain(S.TileCell(9), choices);
        Assert.Contains(S.TileCell(5), choices);
        Assert.Contains(S.TileCell(2), choices);
        Click(rules, board, Player.X, 5);
        Assert.Equal(S.Shut, S.TileState(board, 4));
        Assert.Equal(S.Shut, S.TileState(board, 5));
        Assert.False(S.IsChoosing(board));
        Assert.Equal(Player.X, S.ToAct(board));
        Assert.Equal(36, S.SumOf(S.OpenMask(board)));
    }

    [Fact]
    public void AStuckRoll_ScoresTheOpenTiles_AndPassesTheBox()
    {
        var (rules, board) = NewGame();
        Roll(rules, board, Player.X, 6, 6);
        rules.ExecuteMove(board, S.ShutFrom + (1 << 8 | 1 << 2), S.TurnCell(board), Player.X); // 9 + 3
        Roll(rules, board, Player.X, 6, 6);
        rules.ExecuteMove(board, S.ShutFrom + (1 << 7 | 1 << 3), S.TurnCell(board), Player.X); // 8 + 4
        Roll(rules, board, Player.X, 6, 6);
        rules.ExecuteMove(board, S.ShutFrom + (1 << 6 | 1 << 4), S.TurnCell(board), Player.X); // 7 + 5
        // Left: 1, 2, 6. A 12 can't be made.
        Roll(rules, board, Player.X, 6, 6);
        Assert.Equal(9, S.ScoreOf(board, Player.X));
        Assert.Equal(Player.O, S.ToAct(board));
        Assert.Equal(45, S.SumOf(S.OpenMask(board))); // all open again for O
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
    }

    [Fact]
    public void OneDie_OnlyOnceTheSevenAndUpAreShut()
    {
        var (rules, board) = NewGame();
        Assert.Single(rules.GetActions(board, Player.X));
        Assert.Empty(rules.GetValidDestinations(board, S.RollFrom + 30, Player.X));
        for (int n = 7; n <= 9; n++) board.SetCount(S.TileCell(n), S.Shut);
        Assert.Equal(2, rules.GetActions(board, Player.X).Count);
        rules.ExecuteMove(board, S.RollFrom + 30, S.TurnCell(board), Player.X);
        Assert.Equal(3, S.RollTotal(board));
    }

    [Fact]
    public void ShuttingTheBox_WinsAtOnce()
    {
        var (rules, board) = NewGame(players: 3);
        for (int n = 2; n <= 9; n++) board.SetCount(S.TileCell(n), S.Shut);
        board.SetCount(S.TileCell(1), S.Open);
        for (int n = 7; n <= 9; n++) Assert.Equal(S.Shut, S.TileState(board, n));
        rules.ExecuteMove(board, S.RollFrom + 10, S.TurnCell(board), Player.X); // one die: a 1
        Click(rules, board, Player.X, 1);
        Assert.Equal(0, S.ScoreOf(board, Player.X));
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Equal("X shut the box", rules.DescribeResult(board, p => p.ToString()));
    }

    [Fact]
    public void AfterEveryTurn_TheLowestScoreWins()
    {
        var (rules, board) = NewGame();
        // X: shut the 9, then stuck on 12 → 36. O: stuck at once on 12? No: 12 = 9 + 3. Use doubles that can't be made late.
        Roll(rules, board, Player.X, 4, 5);
        rules.ExecuteMove(board, S.ShutFrom + (1 << 8), S.TurnCell(board), Player.X);
        board.SetCount(S.TileCell(1), S.Shut); board.SetCount(S.TileCell(2), S.Shut); board.SetCount(S.TileCell(3), S.Shut);
        board.SetCount(S.TileCell(4), S.Shut); board.SetCount(S.TileCell(5), S.Shut); board.SetCount(S.TileCell(6), S.Shut);
        Roll(rules, board, Player.X, 1, 1); // 7, 8 open: 2 can't be made
        Assert.Equal(15, S.ScoreOf(board, Player.X));
        for (int n = 1; n <= 8; n++) board.SetCount(S.TileCell(n), S.Shut);
        Roll(rules, board, Player.O, 1, 1); // only the 9 open
        Assert.Equal(9, S.ScoreOf(board, Player.O));
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));
    }

    [Fact]
    public void BestPlay_LeavesAboutTwelve_AndTheComputerLevelsRankInOrder()
    {
        var e = S.ExpectedScores(9);
        Assert.InRange(e[(1 << 9) - 1], 7, 16);
        var totals = new Dictionary<Difficulty, double>();
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
        {
            double sum = 0;
            for (int seed = 0; seed < 400; seed++)
            {
                var (rules, board) = NewGame(seed: seed);
                for (int moves = 0; S.ScoreOf(board, Player.X) is null; moves++)
                {
                    Assert.True(moves < 100);
                    int move = rules.ChooseAiMove(board, Player.X, level)!.Value;
                    int from = move / 10000 - 1, to = move % 10000;
                    Assert.Contains(to, rules.GetValidDestinations(board, from, Player.X));
                    rules.ExecuteMove(board, from, to, Player.X);
                }
                sum += S.ScoreOf(board, Player.X)!.Value;
            }
            totals[level] = sum / 400;
        }
        Assert.True(totals[Difficulty.Hard] < totals[Difficulty.Medium] && totals[Difficulty.Medium] < totals[Difficulty.Easy],
            $"Easy {totals[Difficulty.Easy]:F2}, Medium {totals[Difficulty.Medium]:F2}, Hard {totals[Difficulty.Hard]:F2}");
    }

    [Fact]
    public void Notation()
    {
        var (rules, board) = NewGame();
        var before = board.Clone();
        Roll(rules, board, Player.X, 4, 5);
        Assert.Equal("Rolled 4 and 5", rules.Describe(before, board, S.RollFrom + 45, S.TurnCell(board), Player.X));
        before = board.Clone();
        Click(rules, board, Player.X, 4);
        Assert.Equal("Picked the 4", rules.Describe(before, board, -1, S.TileCell(4), Player.X));
        before = board.Clone();
        Click(rules, board, Player.X, 5);
        Assert.Equal("Shut 4 + 5", rules.Describe(before, board, -1, S.TileCell(5), Player.X));
    }
}
