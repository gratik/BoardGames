using System;
using System.Linq;
using T = BoardGames.App.Core.Services.TilewrightRules;

namespace BoardGames.Tests.Core;

/// <summary>Tilewright: the trays, taking a colour, the floor, scoring the wall and the computer.</summary>
public class TilewrightTests
{
    private static (T Rules, Board Board) NewGame(int players = 2, int seed = 7, int variant = 0)
    {
        var rules = new T(new Random(1));
        var board = new Board(new BoardConfiguration(T.Size, T.Size) { Players = players, Variant = variant });
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, T.DealFrom + seed, board.CellCount - 1, Player.X);
        return (rules, board);
    }

    private static void Put(Board board, int cell, int tile, Player p = Player.None) { board.MakeMove(cell, p, PieceType.Mark); board.SetCount(cell, tile); }

    /// <summary>X to move with only these tiles left, all on the first tray, and no marker.</summary>
    private static (T Rules, Board Board) With(params int[] tray) => WithWall(0, tray);

    private static (T Rules, Board Board) WithWall(int variant, params int[] tray)
    {
        var (rules, board) = NewGame(variant: variant);
        for (int c = T.TrayRow * T.Size; c < T.Centre + T.Size; c++) if (board.GetCount(c) > 0) board.UndoMove(c);
        for (int k = 0; k < tray.Length; k++) Put(board, T.TrayCell(0, k), tray[k]);
        board.MakeMove(board.CellCount - 1, Player.X, PieceType.None);
        return (rules, board);
    }

    [Theory, InlineData(2, 20), InlineData(3, 28), InlineData(4, 36)]
    public void TheTraysAreFilled_AndTheBagIsSecret(int players, int tiles)
    {
        var (rules, board) = NewGame(players);
        Assert.Equal(tiles, Enumerable.Range(T.TrayRow * T.Size, 2 * T.Size).Count(c => board.GetCount(c) > 0));
        Assert.Equal(T.FirstTile, board.GetCount(T.Centre));
        Assert.True(rules.IsSecret(T.BagCells) && rules.IsSecret(T.SeedCell));
        Assert.All(Enumerable.Range(1, 5), t => Assert.Equal(20, Enumerable.Range(T.BagCells, 100).Count(c => board.GetCount(c) == t)));
    }

    [Fact]
    public void TheWallHasEveryColourOnceInEachLineAndColumn()
    {
        for (int k = 0; k < 5; k++)
        {
            Assert.Equal(5, Enumerable.Range(0, 5).Select(c => T.WallColour(k, c)).Distinct().Count());
            Assert.Equal(5, Enumerable.Range(0, 5).Select(r => T.WallColour(r, k)).Distinct().Count());
            Assert.Equal(k, T.WallColumn(3, T.WallColour(3, k)));
        }
    }

    [Fact]
    public void TakingAColour_SlidesTheRestToTheMiddle_AndTheSurplusFalls()
    {
        var (rules, board) = With(1, 1, 1, 3);
        rules.ExecuteMove(board, T.TrayCell(0, 0), T.RowCell(Player.X, 1, 0), Player.X);
        Assert.Equal((1, 1), (board.GetCount(T.RowCell(Player.X, 1, 0)), board.GetCount(T.RowCell(Player.X, 1, 1))));
        Assert.Equal(1, board.GetCount(T.FloorCell(Player.X, 0)));
        Assert.Equal(3, board.GetCount(T.Centre));
        Assert.Equal(Player.O, T.ToAct(board));
    }

    [Fact]
    public void TheMiddleGivesTheMarker_WhichStartsTheNextRound()
    {
        var (rules, board) = With(1);
        Put(board, T.Centre, T.FirstTile);
        Put(board, T.Centre + 1, 2);
        rules.ExecuteMove(board, T.Centre + 1, T.RowCell(Player.X, 0, 0), Player.X);
        Assert.Equal(T.FirstTile, board.GetCount(T.FloorCell(Player.X, 0)));
        rules.ExecuteMove(board, T.TrayCell(0, 0), T.RowCell(Player.O, 0, 0), Player.O);
        Assert.Equal(Player.X, T.ToAct(board));                 // a new round, X first
        Assert.Equal(0, rules.ScoreOf(board, Player.X));        // one for the tile, less one for the marker
        Assert.Equal(1, rules.ScoreOf(board, Player.O));
        Assert.Equal(2, board.GetCount(T.WallCell(Player.X, 0, T.WallColumn(0, 1))));
    }

    [Fact]
    public void ARowTakesOneColour_NotOneItsWallHas()
    {
        var (rules, board) = With(1, 3);
        Put(board, T.RowCell(Player.X, 2, 0), 3, Player.X);
        Put(board, T.WallCell(Player.X, 4, T.WallColumn(4, 0)), 1, Player.X);
        var blue = rules.GetValidDestinations(board, T.TrayCell(0, 0), Player.X);
        Assert.DoesNotContain(T.RowCell(Player.X, 2, 1), blue);
        Assert.DoesNotContain(T.RowCell(Player.X, 4, 0), blue);
        Assert.Contains(T.RowCell(Player.X, 3, 0), blue);
        Assert.Contains(T.RowCell(Player.X, 2, 1), rules.GetValidDestinations(board, T.TrayCell(0, 1), Player.X));
    }

    [Fact]
    public void FinishingALine_EndsTheGame_WithBonuses()
    {
        var (rules, board) = With(T.WallColour(0, 4) + 1);
        for (int c = 0; c < 4; c++) Put(board, T.WallCell(Player.X, 0, c), T.WallColour(0, c) + 1, Player.X);
        for (int r = 1; r < 5; r++) Put(board, T.WallCell(Player.X, r, 4), T.WallColour(r, 4) + 1, Player.X);
        rules.ExecuteMove(board, T.TrayCell(0, 0), T.RowCell(Player.X, 0, 0), Player.X);
        Assert.Equal(5 + 5 + 2 + 7, rules.ScoreOf(board, Player.X));
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Theory, InlineData(2, Difficulty.Medium), InlineData(3, Difficulty.Easy), InlineData(4, Difficulty.Medium), InlineData(2, Difficulty.Medium, 1), InlineData(4, Difficulty.Easy, 1)]
    public void TheComputersPlayAWholeGame_WithNoTileLost(int players, Difficulty level, int variant = 0)
    {
        var (rules, board) = NewGame(players, variant: variant);
        for (int k = 0; k < 2000 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            var p = T.ToAct(board);
            int move = rules.ChooseAiMove(board, p, level)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, p);
            int table = Enumerable.Range(0, T.BagCells).Count(c => T.PartOf(c).Part != 'p' && board.GetCount(c) is > 0 and < T.FirstTile);
            Assert.Equal(100, table + Enumerable.Range(T.BoxCells, 5).Sum(board.GetCount) + board.GetCount(T.BagSizeCell) - board.GetCount(T.DrawnCell));
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
    }

    [Fact]
    public void OnTheOpenWall_ThePlayerChoosesTheColumn_ButNeverAColourTwice()
    {
        var (rules, board) = WithWall(1, 1);
        Put(board, T.WallCell(Player.X, 0, 0), 2, Player.X);
        Put(board, T.WallCell(Player.X, 3, 2), 1, Player.X);   // blue is in the third column already
        rules.ExecuteMove(board, T.TrayCell(0, 0), T.RowCell(Player.X, 0, 0), Player.X);
        Assert.Equal(Player.X, T.ToAct(board));                // no new round yet: the tile has to be placed
        Assert.Equal([1, 3, 4], rules.GetValidDestinations(board, -1, Player.X).Select(c => T.PartOf(c).Col).Order());
        rules.ExecuteMove(board, -1, T.WallCell(Player.X, 0, 1), Player.X);
        Assert.Equal((1, 2), (board.GetCount(T.WallCell(Player.X, 0, 1)), rules.ScoreOf(board, Player.X)));
        Assert.True(board.GetCount(T.TrayCell(0, 0)) > 0);     // the next round
    }

    [Fact]
    public void OnTheOpenWall_ARowThatFitsNowhereBreaks()
    {
        var (rules, board) = WithWall(1, 1, 1);
        // Line 2 has one place left, in a column that has blue.
        for (int c = 0; c < 4; c++) Put(board, T.WallCell(Player.X, 1, c), c + 2, Player.X);
        Put(board, T.WallCell(Player.X, 4, 4), 1, Player.X);
        board.SetCount(T.PointsCell(Player.X), 10);
        rules.ExecuteMove(board, T.TrayCell(0, 0), T.RowCell(Player.X, 1, 0), Player.X);
        Assert.Equal(0, board.GetCount(T.WallCell(Player.X, 1, 4)));
        Assert.Equal(8, rules.ScoreOf(board, Player.X));       // two tiles on the floor
        Assert.Equal(0, board.GetCount(T.RowCell(Player.X, 1, 0)));
    }
}
