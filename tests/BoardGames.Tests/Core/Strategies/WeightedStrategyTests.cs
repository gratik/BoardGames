using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Strategies;

namespace BoardGames.Tests.Core.Strategies;

public class WeightedStrategyTests
{
    private readonly WeightedStrategy _strategy = new();
    private readonly TicTacToeRules _rules = new();

    [Fact]
    public void Difficulty_IsMedium()
    {
        Assert.Equal(Difficulty.Medium, _strategy.Difficulty);
    }

    [Fact]
    public void ChooseMove_WinsImmediately_WhenWinAvailable()
    {
        var board = new Board();
        board.MakeMove(0, Player.X, PieceType.Mark);
        board.MakeMove(1, Player.X, PieceType.Mark);
        // Index 2 completes top row for X

        int move = _strategy.ChooseMove(board, Player.X, _rules);
        Assert.Equal(2, move % 10000);
    }

    [Fact]
    public void ChooseMove_BlocksOpponent_WhenOpponentAboutToWin()
    {
        var board = new Board();
        board.MakeMove(0, Player.O, PieceType.Mark);
        board.MakeMove(1, Player.O, PieceType.Mark);
        // Index 2 would complete top row for O — X should block

        int move = _strategy.ChooseMove(board, Player.X, _rules);
        Assert.Equal(2, move % 10000);
    }

    [Fact]
    public void ChooseMove_PrefersWinOverBlock_WhenBothAvailable()
    {
        var board = new Board();
        board.MakeMove(0, Player.X, PieceType.Mark);
        board.MakeMove(1, Player.X, PieceType.Mark);
        // X can win at 2
        board.MakeMove(6, Player.O, PieceType.Mark);
        board.MakeMove(7, Player.O, PieceType.Mark);
        // O can win at 8

        int move = _strategy.ChooseMove(board, Player.X, _rules);
        Assert.Equal(2, move % 10000); // should win, not block
    }
}
