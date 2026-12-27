using System;
using System.Diagnostics;
using System.Linq;
using U = BoardGames.App.Core.Services.UltimateTicTacToeRules;

namespace BoardGames.Tests.Core;

/// <summary>Ultimate Tic-Tac-Toe: being sent to a board, closed boards, winning, and the computer.</summary>
public class UltimateTicTacToeTests
{
    private static (U Rules, Board Board) NewGame(int seed = 1)
    {
        var rules = new U(new Random(seed));
        var board = new Board(new BoardConfiguration(U.Size, 3));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static void Play(U rules, Board board, Player p, int smallBoard, int square) =>
        rules.ExecuteMove(board, -1, U.CellOf(smallBoard, square), p);

    [Fact]
    public void FirstMove_CanGoAnywhere()
    {
        var (rules, board) = NewGame();
        Assert.Equal(81, rules.GetValidDestinations(board, -1, Player.X).Count);
        Assert.Contains("anywhere", rules.DescribePhase(board, Player.X));
    }

    [Fact]
    public void TheSquareYouPlay_SendsYourOpponentToThatBoard()
    {
        var (rules, board) = NewGame();
        Play(rules, board, Player.X, 4, 2); // top-right square of the centre board
        var moves = rules.GetValidDestinations(board, -1, Player.O);
        Assert.Equal(9, moves.Count);
        Assert.All(moves, c => Assert.Equal(2, U.BoardOf(c)));
        Assert.Equal("Play in the top-right board.", rules.DescribePhase(board, Player.O));
    }

    [Fact]
    public void SentToAClosedBoard_PlayAnywhereOpen()
    {
        var (rules, board) = NewGame();
        Play(rules, board, Player.X, 0, 0); // O to 0
        Play(rules, board, Player.O, 0, 6); // X to 6
        Play(rules, board, Player.X, 6, 0); // O to 0
        Play(rules, board, Player.O, 0, 7); // X to 7
        Play(rules, board, Player.X, 7, 0); // O to 0
        var before = board.Clone();
        Play(rules, board, Player.O, 0, 8); // O takes board 0 (bottom row); X to 8
        Assert.Equal(Player.O, U.SmallWinner(board, 0));
        Assert.Contains("taking it", rules.Describe(before, board, -1, U.CellOf(0, 8), Player.O));
        Play(rules, board, Player.X, 8, 0); // sends O to the closed board 0
        var moves = rules.GetValidDestinations(board, -1, Player.O);
        Assert.DoesNotContain(moves, c => U.BoardOf(c) == 0);
        Assert.Contains(moves, c => U.BoardOf(c) == 4);
        Assert.Equal(81 - 9 - 3, moves.Count); // every open board's empty squares
        Assert.Contains("any open board", rules.DescribePhase(board, Player.O));
    }

    [Fact]
    public void ThreeSmallBoardsInARow_WinsTheGame()
    {
        var (rules, board) = NewGame();
        // Fill boards 0, 1 and 2 with X lines directly (the result doesn't depend on the order).
        foreach (int b in new[] { 0, 1, 2 })
            foreach (int s in new[] { 0, 4, 8 })
                board.MakeMove(U.CellOf(b, s), Player.X, PieceType.Mark);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Equal([U.CellOf(0, 4), U.CellOf(1, 4), U.CellOf(2, 4)], rules.GetWinningLine(board)!);
    }

    [Fact]
    public void NoLine_MoreBoardsWins()
    {
        var (rules, board) = NewGame();
        // Every board drawn except board 0 (X) and boards 1 and 5 (O): no line, O has more.
        int[] drawn = [0, 1, 0, 0, 1, 1, 1, 0, 0]; // X O X / X O O / O X X as owners 0=X,1=O
        for (int b = 0; b < 9; b++)
            for (int s = 0; s < 9; s++)
                board.MakeMove(U.CellOf(b, s), drawn[s] == 0 ? Player.X : Player.O, PieceType.Mark);
        Assert.Equal(GameResult.Draw, rules.CheckResult(board));
        foreach (int s in new[] { 0, 1, 2 }) board.MakeMove(U.CellOf(1, s), Player.O, PieceType.Mark);
        foreach (int s in new[] { 0, 1, 2 }) board.MakeMove(U.CellOf(5, s), Player.O, PieceType.Mark);
        foreach (int s in new[] { 0, 1, 2 }) board.MakeMove(U.CellOf(0, s), Player.X, PieceType.Mark);
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));
        Assert.Contains("boards won", rules.DescribeResult(board, p => p.ToString()));
    }

    [Fact]
    public void TheComputer_PlaysOnlyLegalMoves()
    {
        foreach (var level in new[] { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard })
        {
            Timing.Within(TimeSpan.FromSeconds(30), () =>
            {
                var (freshRules, freshBoard) = NewGame(7);
                var freshPlayer = Player.X;
                int freshMoves = 0;
                while (freshRules.CheckResult(freshBoard) == GameResult.InProgress && freshMoves < 81)
                {
                    int? m = freshRules.ChooseAiMove(freshBoard, freshPlayer, level);
                    Assert.NotNull(m);
                    Assert.Contains(m!.Value, freshRules.GetValidDestinations(freshBoard, -1, freshPlayer));
                    freshRules.ExecuteMove(freshBoard, -1, m.Value, freshPlayer);
                    freshPlayer = freshPlayer == Player.X ? Player.O : Player.X;
                    freshMoves++;
                    if (level == Difficulty.Hard && freshMoves >= 12) break;
                }
            });
        }
    }

    [Fact]
    public void Medium_BeatsEasy()
    {
        int hardWins = 0;
        for (int g = 0; g < 4; g++)
        {
            var (rules, board) = NewGame(g + 10);
            var hard = g % 2 == 0 ? Player.X : Player.O;
            var p = Player.X;
            while (rules.CheckResult(board) == GameResult.InProgress)
            {
                int m = rules.ChooseAiMove(board, p, p == hard ? Difficulty.Medium : Difficulty.Easy)!.Value;
                rules.ExecuteMove(board, -1, m, p);
                p = p == Player.X ? Player.O : Player.X;
            }
            if (rules.CheckResult(board) == hard.WinFor()) hardWins++;
        }
        Assert.True(hardWins >= 3, $"Medium beat Easy {hardWins} times out of 4");
    }
}
