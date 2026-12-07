using System.Diagnostics;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Strategies;
using Xunit;

namespace BoardGames.Tests.Core.Strategies;

public class MinimaxStrategyTests
{
    private readonly MinimaxStrategy _strategy = new();
    private readonly TicTacToeRules _rules = new();

    [Fact]
    public void Difficulty_IsHard()
    {
        Assert.Equal(Difficulty.Hard, _strategy.Difficulty);
    }

    [Fact]
    public void ChooseMove_Throws_WhenBoardIsFull()
    {
        var board = new Board();
        // Fill every cell so no moves remain
        for (int i = 0; i < 9; i++)
            board.MakeMove(i, i % 2 == 0 ? Player.X : Player.O, PieceType.Mark);

        Assert.Throws<InvalidOperationException>(() => _strategy.ChooseMove(board, Player.X, _rules));
    }

    [Fact]
    public void ChooseMove_WinsImmediately_WhenWinAvailable()
    {
        var board = new Board();
        board.MakeMove(0, Player.X, PieceType.Mark);
        board.MakeMove(1, Player.X, PieceType.Mark);
        // Index 2 wins
        int move = _strategy.ChooseMove(board, Player.X, _rules);
        Assert.Equal(2, move % 10000);
    }

    [Fact]
    public void ChooseMove_BlocksOpponentWin()
    {
        var board = new Board();
        board.MakeMove(0, Player.O, PieceType.Mark);
        board.MakeMove(1, Player.O, PieceType.Mark);
        // X must block at 2
        int move = _strategy.ChooseMove(board, Player.X, _rules);
        Assert.Equal(2, move % 10000);
    }

    [Fact]
    public void ChooseMove_On5x5Board_CompletesWithinTimeLimit()
    {
        // Arrange
        var config = new BoardConfiguration(5, 4);
        var board = new Board(config);
        var stopwatch = new Stopwatch();

        // Act
        stopwatch.Start();
        int move = _strategy.ChooseMove(board, Player.X, _rules);
        stopwatch.Stop();

        // Assert
        Assert.InRange(move % 10000, 0, 24);
        Assert.True(stopwatch.ElapsedMilliseconds < 2000, $"AI took too long: {stopwatch.ElapsedMilliseconds}ms");
    }

    [Fact]
    public void ChooseMove_PreventsImmediateLoss_OnLargerBoard()
    {
        // Arrange
        var config = new BoardConfiguration(5, 4);
        var board = new Board(config);

        // Player O has 3 in a row, needs one more to win (WinLength=4)
        board.MakeMove(0, Player.O, PieceType.Mark);
        board.MakeMove(1, Player.O, PieceType.Mark);
        board.MakeMove(2, Player.O, PieceType.Mark);

        // Act
        int move = _strategy.ChooseMove(board, Player.X, _rules);

        // Assert
        // AI should block at index 3
        Assert.Equal(3, move % 10000);
    }

    [Fact]
    public void ChooseMove_TakesWinningMove_WhenAvailable_OnLargerBoard()
    {
        // Arrange
        var config = new BoardConfiguration(5, 4);
        var board = new Board(config);

        // Player X has 3 in a row
        board.MakeMove(0, Player.X, PieceType.Mark);
        board.MakeMove(1, Player.X, PieceType.Mark);
        board.MakeMove(2, Player.X, PieceType.Mark);

        // Act
        int move = _strategy.ChooseMove(board, Player.X, _rules);

        // Assert
        Assert.Equal(3, move % 10000);
    }

    /// <summary>
    /// Hard AI should never lose against any human strategy.
    /// Exhaustively plays X (minimax) vs O (every possible human response).
    /// </summary>
    [Fact]
    public void HardAi_NeverLoses_AsX_AgainstAnyOpponent()
    {
        PlayAllGames(Player.X, _strategy, _rules);
    }

    [Fact]
    public void HardAi_NeverLoses_AsO_AgainstAnyOpponent()
    {
        PlayAllGames(Player.O, _strategy, _rules);
    }

    private static void PlayAllGames(Player aiPlayer, MinimaxStrategy strategy, TicTacToeRules rules)
    {
        var outcomes = new List<GameResult>();
        Simulate(new Board(), Player.X, aiPlayer, strategy, rules, outcomes);

        foreach (var result in outcomes)
        {
            // AI should not lose
            if (aiPlayer == Player.X)
                Assert.NotEqual(GameResult.OWins, result);
            else
                Assert.NotEqual(GameResult.XWins, result);
        }
    }

    private static void Simulate(Board board, Player current, Player aiPlayer,
                                  MinimaxStrategy strategy, TicTacToeRules rules, List<GameResult> outcomes)
    {
        var result = rules.CheckResult(board);
        if (result != GameResult.InProgress)
        {
            outcomes.Add(result);
            return;
        }

        if (current == aiPlayer)
        {
            var move = strategy.ChooseMove(board, current, rules);
            var clone = board.Clone();
            int from = (move / 10000) - 1;
            int to = move % 10000;
            rules.ExecuteMove(clone, from, to, current);
            var next = current == Player.X ? Player.O : Player.X;
            Simulate(clone, next, aiPlayer, strategy, rules, outcomes);
        }
        else
        {
            foreach (var to in board.GetAvailableMoves())
            {
                var clone = board.Clone();
                rules.ExecuteMove(clone, -1, to, current);
                var next = current == Player.X ? Player.O : Player.X;
                Simulate(clone, next, aiPlayer, strategy, rules, outcomes);
            }
        }
    }

    [Fact]
    public void Chess_PrefersCheckmate_OverStalemate()
    {
        // Black king a8, white king b6, white queen c1. Qc8 is mate; Qc7 is stalemate and is
        // searched first. Without the side to move, both looked like "opponent has no moves".
        var chess = new ChessRules();
        var board = new Board(new BoardConfiguration(8, 8));
        board.MakeMove(0, Player.O, PieceType.King);
        board.MakeMove(17, Player.X, PieceType.King);
        board.MakeMove(58, Player.X, PieceType.Queen);

        var stalemate = board.Clone();
        chess.ExecuteMove(stalemate, 58, 10, Player.X);
        Assert.Equal(GameResult.Draw, chess.CheckResult(stalemate, Player.O));

        int move = _strategy.ChooseMove(board, Player.X, chess);

        Assert.Equal(58, move / 10000 - 1);
        Assert.Equal(2, move % 10000);
    }
}
