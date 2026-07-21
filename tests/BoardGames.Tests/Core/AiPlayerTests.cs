using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Strategies;

namespace BoardGames.Tests.Core;

public class AiPlayerTests
{
    private static AiPlayer BuildAiPlayer() =>
        new([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void ChooseMove_ReturnsValidEncodedMove_ForAllDifficulties(Difficulty difficulty)
    {
        var ai = BuildAiPlayer();
        var board = new Board();
        var rules = new TicTacToeRules();
        int move = ai.ChooseMove(board, Player.X, difficulty, rules);
        int from = (move / 10000) - 1;
        int to = move % 10000;
        Assert.Equal(-1, from);
        Assert.InRange(to, 0, 8);
    }

    [Fact]
    public void Constructor_Throws_WhenStrategyMissing()
    {
        // Only provide Easy — Medium and Hard are missing
        Assert.Throws<ArgumentException>(() => new AiPlayer([new RandomStrategy()]));
    }

    [Fact]
    public void ChooseMove_Throws_ForUnknownDifficulty()
    {
        var ai = BuildAiPlayer();
        var board = new Board();
        var rules = new TicTacToeRules();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ai.ChooseMove(board, Player.X, (Difficulty)99, rules));
    }
}
