using System;
using System.Linq;
using S = BoardGames.App.Core.Services.SmallholdingRules;

namespace BoardGames.Tests.Core;

/// <summary>Smallholding: the dominoes, choosing in order, laying, scoring and the computer.</summary>
public class SmallholdingTests
{
    private static (S Rules, Board Board) NewGame(int players = 2, int variant = 0, int seed = 7)
    {
        var rules = new S(new Random(1));
        var board = new Board(new BoardConfiguration(S.Size, S.Size) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, S.DealFrom + seed, board.CellCount - 1, Player.X);
        return (rules, board);
    }

    private static int Square(char land, int barns = 0) => 1 + "BOPGHQ".IndexOf(land) * 4 + barns;

    private static void Put(Board board, Player p, int row, int col, char land, int barns = 0)
    {
        board.MakeMove(S.LandCell(p, row, col), p, PieceType.Mark);
        board.SetCount(S.LandCell(p, row, col), Square(land, barns));
    }

    [Fact]
    public void FortyEightDominoes_QuarryIsRareAndFullOfBarns()
    {
        Assert.Equal(48, S.Pack.Length);
        var squares = S.Pack.SelectMany(d => new[] { d.A, d.B }).ToLookup(S.LandOf);
        Assert.Equal((26, 5), (squares[0].Count(), squares[0].Sum(S.BarnsOf)));
        Assert.Equal((5, 8), (squares[5].Count(), squares[5].Sum(S.BarnsOf)));
    }

    [Theory, InlineData(2, 4, 24), InlineData(3, 3, 36), InlineData(4, 4, 48)]
    public void TheLineIsSorted_AndTheRestIsSecret(int players, int line, int all)
    {
        var (rules, board) = NewGame(players);
        var shown = Enumerable.Range(S.NewLine, 4).Select(board.GetCount).Where(n => n > 0).ToList();
        Assert.Equal(line, shown.Count);
        Assert.Equal(shown.Order(), shown);
        Assert.Equal(all, Enumerable.Range(S.DeckCells, 48).Count(c => board.GetCount(c) > 0));
        Assert.True(rules.IsSecret(S.DeckCells + 5));
    }

    [Fact]
    public void WhoChoseThePlainestDomino_LaysAndChoosesFirst()
    {
        var (rules, board) = NewGame(4);
        for (int k = 0; k < 4; k++)
        {
            var p = S.ToAct(board);
            rules.ExecuteMove(board, -1, rules.GetValidDestinations(board, -1, p)[^1], p); // from the bottom up
            if (k == 3) Assert.Equal(p, S.ToAct(board));
        }
        Assert.True(S.DominoToLay(board) > 0);
    }

    [Fact]
    public void ADominoTouchesItsOwnLandOrHome_AndTheHoldingStaysFiveWide()
    {
        var (rules, board) = NewGame();
        var p = Lay(rules, board, 10); // barley and orchard
        int m = S.Middle;
        var open = rules.GetValidDestinations(board, -1, p);
        Assert.Contains(S.LandCell(p, m, m + 1), open);        // against the house
        Assert.DoesNotContain(S.LandCell(p, m, m + 2), open);  // touching nothing
        Put(board, p, m, m + 1, 'O'); Put(board, p, m, m + 2, 'B');
        open = rules.GetValidDestinations(board, -1, p);
        Assert.Contains(S.LandCell(p, m, m + 3), open);        // barley to barley
        Assert.DoesNotContain(S.LandCell(p, m + 1, m + 3), open); // corner to corner isn't touching
        Put(board, p, m, m - 1, 'G');
        Assert.DoesNotContain(S.LandCell(p, m, m + 3), rules.GetValidDestinations(board, -1, p)); // six wide
    }

    /// <summary>Sets up a turn to lay this domino, lying from left to right.</summary>
    private static Player Lay(S rules, Board board, int domino)
    {
        while (S.DominoToLay(board) == 0) rules.ExecuteMove(board, -1, rules.GetValidDestinations(board, -1, S.ToAct(board))[0], S.ToAct(board));
        int up = Enumerable.Range(S.OldLine, 4).First(c => board.GetCount(c) > 0);
        board.SetCount(up, domino);
        board.SetCount(S.TurnedCell, 0);
        return S.ToAct(board);
    }

    [Fact]
    public void AnAreaScoresSquaresTimesBarns_AndBonusesCountAtTheEnd()
    {
        var (rules, board) = NewGame(variant: 1);
        int m = S.Middle;
        Put(board, Player.X, m, m + 1, 'P', 1); Put(board, Player.X, m, m + 2, 'P', 2); Put(board, Player.X, m + 1, m + 2, 'P');
        Put(board, Player.X, m + 1, m + 1, 'B'); Put(board, Player.X, m - 1, m, 'Q', 1);
        Assert.Equal(9 + 1, rules.ScoreOf(board, Player.X));
        board.SetCount(board.CellCount - 1, (int)TableGame.Stage.Over);
        Assert.Equal(10 + 10 + 5, rules.ScoreOf(board, Player.X));
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Theory, InlineData(2, 0, Difficulty.Medium), InlineData(2, 2, Difficulty.Medium), InlineData(3, 0, Difficulty.Easy), InlineData(4, 1, Difficulty.Medium)]
    public void TheComputersPlayAWholeGame(int players, int variant, Difficulty level)
    {
        var (rules, board) = NewGame(players, variant);
        for (int k = 0; k < 400 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            var p = S.ToAct(board);
            int move = rules.ChooseAiMove(board, p, level)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
        if (level == Difficulty.Medium) Assert.All(Enumerable.Range(1, players), p => Assert.True(rules.ScoreOf(board, (Player)p) > 12));
    }
}
