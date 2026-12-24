using System;
using System.Linq;
using M = BoardGames.App.Core.Services.MotleyRules;

namespace BoardGames.Tests.Core;

/// <summary>Motley: dealing, what fits, scoring, swapping, the end, and the computer.</summary>
public class MotleyTests
{
    private static int C(int row, int col) => M.Middle + row * M.Size + col;

    private static (M Rules, Board Board) NewGame(int players = 2, int seed = 7)
    {
        var rules = new M(new Random(1));
        var board = new Board(new BoardConfiguration(M.Size, M.Size) { Players = players });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, M.DealFrom + seed, board.CellCount - 1, Player.X);
        return (rules, board);
    }

    /// <summary>X to play with this hand, and these tiles on the table.</summary>
    private static (M Rules, Board Board) With(int[] hand, params (int Cell, int Tile)[] table)
    {
        var (rules, board) = NewGame();
        board.MakeMove(board.CellCount - 1, Player.X, PieceType.None);
        for (int k = 0; k < M.HandSize; k++) board.UndoMove(M.HandCell(Player.X, k));
        for (int k = 0; k < hand.Length; k++) { board.MakeMove(M.HandCell(Player.X, k), Player.X, PieceType.Pawn); board.SetCount(M.HandCell(Player.X, k), hand[k]); }
        foreach (var (cell, tile) in table) { board.MakeMove(cell, Player.None, PieceType.Mark); board.SetCount(cell, tile); }
        return (rules, board);
    }

    [Theory, InlineData(2), InlineData(3), InlineData(4)]
    public void EveryoneGetsSix_AndTheBagIsSecret(int players)
    {
        var (_, board) = NewGame(players);
        Assert.Equal(M.Tiles - 6 * players, M.InBag(board));
        Assert.All(Enumerable.Range(M.BagRow * M.Size, M.Tiles), c => Assert.True(new M().IsSecret(c)));
        Assert.Equal(Enumerable.Repeat(3, 36), Enumerable.Range(M.BagRow * M.Size, M.Tiles).GroupBy(board.GetCount).Select(g => g.Count()));
    }

    [Fact]
    public void ARowSharesAColourOrAShape_NeverBoth()
    {
        Assert.True(M.Match([M.Tile(0, 0), M.Tile(0, 1), M.Tile(0, 5)]));
        Assert.True(M.Match([M.Tile(0, 3), M.Tile(1, 3), M.Tile(4, 3)]));
        Assert.False(M.Match([M.Tile(0, 0), M.Tile(0, 0)]));
        Assert.False(M.Match([M.Tile(0, 0), M.Tile(1, 1)]));
        Assert.False(M.Match([M.Tile(0, 0), M.Tile(0, 1), M.Tile(1, 1)]));
    }

    [Fact]
    public void TilesOfATurn_GoInOneRow_AndScoreEveryRowTheyMake()
    {
        var (rules, board) = With([M.Tile(0, 1), M.Tile(0, 2), M.Tile(3, 2)], (M.Middle, M.Tile(0, 0)), (C(1, 1), M.Tile(4, 1)));
        // The red square goes right of the red disc, above the blue square: rows of two both ways.
        Assert.Contains(C(0, 1), rules.GetValidDestinations(board, M.HandCell(Player.X, 0), Player.X));
        rules.ExecuteMove(board, M.HandCell(Player.X, 0), C(0, 1), Player.X);
        Assert.Contains(C(0, 2), rules.GetValidDestinations(board, M.HandCell(Player.X, 1), Player.X));
        Assert.DoesNotContain(C(1, 0), rules.GetValidDestinations(board, M.HandCell(Player.X, 1), Player.X)); // not in the same row
        rules.ExecuteMove(board, M.HandCell(Player.X, 1), C(0, 2), Player.X);
        rules.ExecuteMove(board, M.DoneFrom, 0, Player.X);
        Assert.Equal(3 + 2, rules.ScoreOf(board, Player.X));
        Assert.Equal(6, Enumerable.Range(0, 6).Count(k => board.GetCount(M.HandCell(Player.X, k)) > 0));
        Assert.Equal(Player.O, M.ToAct(board));
    }

    [Fact]
    public void ARowOfSix_ScoresTwelve_AndTheComputerTakesIt()
    {
        var table = Enumerable.Range(0, 5).Select(k => (C(0, k), M.Tile(2, k))).ToArray();
        var (rules, board) = With([M.Tile(2, 5), M.Tile(0, 0), M.Tile(1, 1)], table);
        while (M.ToAct(board) == Player.X)
        {
            int move = rules.ChooseAiMove(board, Player.X, Difficulty.Medium)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.X);
        }
        Assert.Equal(12, rules.ScoreOf(board, Player.X));
    }

    [Fact]
    public void TakingBack_AndSwapping()
    {
        var (rules, board) = With([M.Tile(0, 1), M.Tile(0, 2)], (M.Middle, M.Tile(0, 0)));
        rules.ExecuteMove(board, M.HandCell(Player.X, 0), C(0, 1), Player.X);
        rules.ExecuteMove(board, M.BackFrom, 0, Player.X);
        Assert.Equal(0, board.GetCount(C(0, 1)));
        Assert.Equal(M.Tile(0, 1), board.GetCount(M.HandCell(Player.X, 0)));

        int bag = M.InBag(board);
        rules.ExecuteMove(board, M.SwapFrom, 0, Player.X);
        rules.ExecuteMove(board, -1, M.HandCell(Player.X, 1), Player.X);
        rules.ExecuteMove(board, M.ThrowFrom + 5, 0, Player.X);
        Assert.Equal(bag, M.InBag(board));
        Assert.Equal(M.Tile(0, 1), board.GetCount(M.HandCell(Player.X, 0)));
        Assert.Equal(Player.O, M.ToAct(board));
    }

    [Theory, InlineData(2, Difficulty.Hard), InlineData(4, Difficulty.Medium)]
    public void TheComputersPlayAWholeGame(int players, Difficulty level)
    {
        var (rules, board) = NewGame(players);
        for (int k = 0; k < 2000 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            var p = M.ToAct(board);
            int move = rules.ChooseAiMove(board, p, level)!.Value;
            Assert.True(rules.GetValidDestinations(board, move / 10000 - 1, p).Contains(move % 10000) || rules.GetActions(board, p).Any(a => (a.From + 1) * 10000 + a.To == move) || move / 10000 - 1 >= M.ThrowFrom, $"Move {k} isn't allowed: {move}");
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
            var laid = Enumerable.Range(0, M.Area * M.Size).Where(c => board.GetCount(c) > M.Fresh).ToList();
            Assert.True(laid.All(c => c / M.Size == laid[0] / M.Size) || laid.All(c => c % M.Size == laid[0] % M.Size), $"Move {k} left the row");
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
        Assert.True(rules.ScoreOf(board, Player.X) > 50);
    }
}
