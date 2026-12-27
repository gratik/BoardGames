using System;
using System.Diagnostics;
using System.Linq;
using F = BoardGames.App.Core.Services.FocusRules;

namespace BoardGames.Tests.Core;

/// <summary>Focus: the board, moving part of a stack, five high, the reserve, losing, and the computer.</summary>
public class FocusTests
{
    private static (F Rules, Board Board) NewGame(int seed = 1)
    {
        var rules = new F(new Random(seed));
        var board = new Board(new BoardConfiguration(F.Size, F.Size));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static void Put(Board board, int cell, params Player[] bottomUp)
    {
        board.UndoMove(cell);
        if (bottomUp.Length == 0) return;
        int bits = 0;
        for (int k = 0; k < bottomUp.Length; k++) if (bottomUp[k] == Player.X) bits |= 1 << k;
        board.MakeMove(cell, bottomUp[^1], PieceType.Pawn);
        board.SetCount(cell, F.Code(bottomUp.Length, bits));
    }

    private static Board Empty()
    {
        var board = new Board(new BoardConfiguration(F.Size, F.Size));
        return board;
    }

    [Fact]
    public void TheBoard_Has52Squares_AndStartsWith18Each()
    {
        Assert.Equal(52, F.Squares.Length);
        Assert.False(F.IsSquare(0)); Assert.False(F.IsSquare(1)); Assert.False(F.IsSquare(8));
        Assert.True(F.IsSquare(2)); Assert.True(F.IsSquare(16));
        var (_, board) = NewGame();
        Assert.Equal(18, F.Squares.Count(s => board[s] == Player.X));
        Assert.Equal(18, F.Squares.Count(s => board[s] == Player.O));
        Assert.Equal(Player.X, board[9]); Assert.Equal(Player.X, board[10]); Assert.Equal(Player.O, board[11]);
        Assert.Equal(Player.O, board[17]);
    }

    [Fact]
    public void APieceMovesOneSquare_OntoAnother()
    {
        var (rules, board) = NewGame();
        Assert.Contains(10, rules.GetAvailableMoves(board, Player.X));
        Assert.Equal([2, 18, 9, 11], rules.GetValidDestinations(board, 10, Player.X).OrderBy(c => c == 2 ? 0 : c == 18 ? 1 : c == 9 ? 2 : 3));
        var before = board.Clone();
        rules.ExecuteMove(board, 10, 11, Player.X);
        Assert.Equal(Player.None, board[10]);
        Assert.Equal([Player.O, Player.X], F.Pieces(F.StackAt(board, 11)));
        Assert.Equal(Player.X, board[11]);
        Assert.Equal("b7 to d7".Replace("b7", F.SquareName(10)).Replace("d7", F.SquareName(11)), rules.Describe(before, board, 10, 11, Player.X));
    }

    [Fact]
    public void TakingTwoOffAStackOfThree_MovesThemTwoSquares()
    {
        var board = Empty();
        Put(board, 27, Player.O, Player.X, Player.X); // d5: O at the bottom, two X on top
        Put(board, 44, Player.O);
        var rules = new F();
        var dests = rules.GetValidDestinations(board, 27, Player.X);
        Assert.Contains(29, dests); Assert.Contains(30, dests); Assert.Contains(51, dests);
        rules.ExecuteMove(board, 27, 29, Player.X);
        Assert.Equal([Player.O], F.Pieces(F.StackAt(board, 27)));
        Assert.Equal([Player.X, Player.X], F.Pieces(F.StackAt(board, 29)));
    }

    [Fact]
    public void OverFiveHigh_OwnPiecesGoToReserve_TheirsAreCaptured()
    {
        var board = Empty();
        Put(board, 27, Player.O, Player.X, Player.O, Player.X);
        Put(board, 29, Player.X, Player.X);
        Put(board, 44, Player.O);
        var rules = new F();
        rules.ExecuteMove(board, 29, 27, Player.X); // six high: the bottom O is captured
        Assert.Equal([Player.X, Player.O, Player.X, Player.X, Player.X], F.Pieces(F.StackAt(board, 27)));
        Assert.Equal(1, board.GetCount(F.CapturedCell(Player.X)));
        Assert.Equal(0, board.GetCount(F.ReserveCell(Player.X)));
        Put(board, 26, Player.X);
        rules.ExecuteMove(board, 26, 27, Player.X); // six again: the bottom X goes to the reserve
        Assert.Equal([Player.O, Player.X, Player.X, Player.X, Player.X], F.Pieces(F.StackAt(board, 27)));
        Assert.Equal(1, board.GetCount(F.CapturedCell(Player.X)));
        Assert.Equal(1, board.GetCount(F.ReserveCell(Player.X)));
        Assert.Contains(F.ReserveCell(Player.X), rules.GetAvailableMoves(board, Player.X));
    }

    [Fact]
    public void AReservePiece_DropsAnywhere_AndTakesControl()
    {
        var board = Empty();
        Put(board, 27, Player.O, Player.O, Player.O);
        Put(board, 20, Player.O);
        board.MakeMove(F.ReserveCell(Player.X), Player.X, PieceType.Pawn);
        board.SetCount(F.ReserveCell(Player.X), 1);
        var rules = new F();
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        Assert.Equal(52, rules.GetValidDestinations(board, F.ReserveCell(Player.X), Player.X).Count);
        rules.ExecuteMove(board, F.ReserveCell(Player.X), 27, Player.X);
        Assert.Equal(Player.X, board[27]);
        Assert.Equal(Player.None, board[F.ReserveCell(Player.X)]);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
    }

    [Fact]
    public void NoStackAndNoReserve_Loses()
    {
        var board = Empty();
        Put(board, 27, Player.X, Player.O);
        Assert.Equal(GameResult.OWins, new F().CheckResult(board));
        Assert.Empty(new F().GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void TheComputer_PlaysQuickly_AndHardBeatsEasy()
    {
        int hardWins = 0;
        Timing.Within(TimeSpan.FromSeconds(60), () =>
        {
            hardWins = 0;
            for (int seed = 0; seed < 6; seed++)
            {
                var rules = new F(new Random(seed));
                var board = new Board(new BoardConfiguration(F.Size, F.Size));
                rules.InitializeBoard(board);
                var hard = seed % 2 == 0 ? Player.X : Player.O;
                var toMove = Player.X;
                for (int ply = 0; ply < 400 && rules.CheckResult(board) == GameResult.InProgress; ply++)
                {
                    var move = rules.ChooseAiMove(board, toMove, toMove == hard ? Difficulty.Hard : Difficulty.Easy);
                    Assert.NotNull(move);
                    rules.ExecuteMove(board, move.Value / 10000 - 1, move.Value % 10000, toMove);
                    toMove = toMove == Player.X ? Player.O : Player.X;
                }
                if (rules.CheckResult(board) == hard.WinFor()) hardWins++;
            }
        });
        Assert.True(hardWins >= 5, $"Hard won {hardWins} of 6");
    }
}
