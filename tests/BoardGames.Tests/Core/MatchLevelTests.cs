using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

/// <summary>The computer that matches your level: Easy while ahead, Hard while behind, Medium when level.</summary>
public class MatchLevelTests
{
    private static GameEngine CreateEngine(IAiPlayer? ai = null)
    {
        ai ??= new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        var rules = GameCatalog.All.Select(g => (IGameRules)Activator.CreateInstance(g.RulesType)!).ToArray();
        return new GameEngine(ai, rules, Mock.Of<ILogger<GameEngine>>());
    }

    [Fact]
    public async Task Level_PlaysMedium_Behind_PushesHarder()
    {
        var engine = CreateEngine();
        engine.MatchLevel = true;
        await engine.StartGame(GameType.TicTacToe, GameMode.PvC, Difficulty.Medium, BoardConfiguration.Default);
        Assert.Equal(Difficulty.Medium, engine.MoveDifficulty); // an empty board: nobody's ahead

        await engine.HumanMove(-1, 4); // X takes the centre: O, to move, is behind
        Assert.Equal(Difficulty.Hard, engine.MoveDifficulty);

    }

    [Fact]
    public async Task Ahead_EasesOff()
    {
        var engine = CreateEngine();
        engine.MatchLevel = true;
        await engine.StartGame(GameType.TicTacToe, GameMode.PvC, Difficulty.Medium, BoardConfiguration.Default);
        await engine.HumanMove(-1, 4); // X centre
        await engine.HumanMove(-1, 1); // O edge: X, to move, is ahead

        Assert.True(engine.Rules.HeuristicEvaluate(engine.Board, Player.X) > 0);
        Assert.Equal(Difficulty.Easy, engine.MoveDifficulty);
    }

    [Fact]
    public async Task TheComputer_IsAskedAtTheMatchedLevel()
    {
        var ai = new Mock<IAiPlayer>();
        ai.Setup(a => a.ChooseMove(It.IsAny<Board>(), It.IsAny<Player>(), It.IsAny<Difficulty>(), It.IsAny<IGameRules>())).Returns(8);
        var engine = CreateEngine(ai.Object);
        engine.MatchLevel = true;
        await engine.StartGame(GameType.TicTacToe, GameMode.PvC, Difficulty.Medium, BoardConfiguration.Default);
        await engine.HumanMove(-1, 4);

        await engine.TriggerAiMove();

        ai.Verify(a => a.ChooseMove(It.IsAny<Board>(), Player.O, Difficulty.Hard, It.IsAny<IGameRules>()), Times.Once);
    }

    [Fact]
    public async Task Off_OrNotAgainstAHuman_PlaysTheChosenLevel()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.TicTacToe, GameMode.PvC, Difficulty.Easy, BoardConfiguration.Default);
        await engine.HumanMove(-1, 4);
        Assert.Equal(Difficulty.Easy, engine.MoveDifficulty);

        engine.MatchLevel = true;
        await engine.StartGame(GameType.TicTacToe, GameMode.CvC, Difficulty.Easy, BoardConfiguration.Default);
        Assert.Equal(Difficulty.Easy, engine.MoveDifficulty);
    }
}
