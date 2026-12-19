using System;
using System.Diagnostics;
using System.Linq;
using P = BoardGames.App.Core.Services.PegSolitaireRules;

namespace BoardGames.Tests.Core;

/// <summary>Peg solitaire: the English and European boards, jumps, the end, and the computer's way down to one peg.</summary>
public class PegSolitaireTests
{
    private static (P Rules, Board Board) NewGame(int variant = 0)
    {
        var rules = new P(new Random(1));
        var board = new Board(new BoardConfiguration(P.Size, P.Size) { Variant = variant });
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static int Cell(int row, int col) => row * P.Size + col;

    [Fact]
    public void TheBoards_Have33And37Holes_OneEmpty()
    {
        Assert.Equal(33, P.Holes(0).Count);
        Assert.Equal(37, P.Holes(1).Count);
        var (_, english) = NewGame(0);
        Assert.Equal(32, P.Pegs(english));
        Assert.Equal(Player.None, english[P.Centre]);
        var (_, european) = NewGame(1);
        Assert.Equal(36, P.Pegs(european));
        Assert.Equal(Player.None, european[P.EuropeanStart]);
    }

    [Fact]
    public void TheOpening_FourJumpsIntoTheMiddle()
    {
        var (rules, board) = NewGame();
        Assert.Equal(new[] { Cell(1, 3), Cell(3, 1), Cell(3, 5), Cell(5, 3) }.Order(), rules.GetAvailableMoves(board, Player.X).Order());
        Assert.Equal([P.Centre], rules.GetValidDestinations(board, Cell(1, 3), Player.X));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));

        rules.ExecuteMove(board, Cell(1, 3), P.Centre, Player.X);
        Assert.Equal(Player.X, board[P.Centre]);
        Assert.Equal(Player.None, board[Cell(2, 3)]); // jumped and taken off
        Assert.Equal(Player.None, board[Cell(1, 3)]);
        Assert.Equal(31, P.Pegs(board));
        Assert.Equal("d6×d4", rules.Describe(board, board, Cell(1, 3), P.Centre, Player.X));
        Assert.Throws<InvalidOperationException>(() => rules.ExecuteMove(board, Cell(1, 3), P.Centre, Player.X));
    }

    [Fact]
    public void OnePegLeft_Wins_StuckWithMore_Loses()
    {
        var board = new Board(new BoardConfiguration(P.Size, P.Size));
        var rules = new P();
        board.MakeMove(P.Centre, Player.X, PieceType.Pawn);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        board.MakeMove(Cell(0, 2), Player.X, PieceType.Pawn);
        Assert.Equal(GameResult.OWins, rules.CheckResult(board)); // two pegs far apart: no jump
        board.MakeMove(Cell(2, 3), Player.X, PieceType.Pawn);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Hard_SolvesEachBoard_DownToOnePeg(int variant)
    {
        var (rules, board) = NewGame(variant);
        var clock = Stopwatch.StartNew();
        while (rules.CheckResult(board) == GameResult.InProgress)
        {
            int move = rules.ChooseAiMove(board, Player.X, Difficulty.Hard)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.X);
        }
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20), $"took {clock.Elapsed}");
    }

    [Fact]
    public void Easy_PlaysToTheEnd()
    {
        var (rules, board) = NewGame();
        for (int k = 0; k < 40 && rules.CheckResult(board) == GameResult.InProgress; k++)
        {
            int move = rules.ChooseAiMove(board, Player.X, Difficulty.Easy)!.Value;
            rules.ExecuteMove(board, move / 10000 - 1, move % 10000, Player.X);
        }
        Assert.NotEqual(GameResult.InProgress, rules.CheckResult(board));
    }
}
