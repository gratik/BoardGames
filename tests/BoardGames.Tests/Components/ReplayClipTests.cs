using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using BoardGames.App.Components.Game.Rendering;

namespace BoardGames.Tests.Components;

/// <summary>Replay clips: one frame per position of the game, captioned, ending on the result.</summary>
public class ReplayClipTests
{
    private static GameEngine Engine() =>
        new(new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]), [new TicTacToeRules()], Mock.Of<ILogger<GameEngine>>());

    private static async Task<GameEngine> XWinsAsync()
    {
        var engine = Engine();
        await engine.StartGame(GameType.TicTacToe, GameMode.PvP, Difficulty.Medium, new BoardConfiguration(3, 3));
        foreach (var cell in new[] { 0, 3, 1, 4, 2 }) await engine.HumanMove(-1, cell);
        return engine;
    }

    [Fact]
    public async Task AFinishedGame_HasAFrameForEveryPosition_EndingOnTheResult()
    {
        var engine = await XWinsAsync();

        var frames = ReplayClip.Frames(engine, new BoardSceneState.ViewOptions(), Player.X, "Tic-Tac-Toe · Ann v Bo", "Ann wins");

        Assert.Equal(6, frames.Count); // the empty board and five moves
        Assert.Equal("Tic-Tac-Toe · Ann v Bo", frames[0].Caption);
        Assert.StartsWith("Tic-Tac-Toe · Ann v Bo · 1. ", frames[1].Caption);
        Assert.EndsWith("Ann wins", frames[^1].Caption);

        int Marked(string json) => JsonDocument.Parse(json).RootElement.GetProperty("owners").EnumerateArray().Count(o => o.GetInt32() != 0);
        Assert.Equal(Enumerable.Range(0, 6), frames.Select(f => Marked(f.Json)));
        Assert.Equal(3, JsonDocument.Parse(frames[^1].Json).RootElement.GetProperty("winLine").GetArrayLength());
        Assert.Equal(0, JsonDocument.Parse(frames[^2].Json).RootElement.GetProperty("winLine").GetArrayLength());
    }

    [Fact]
    public void AVeryLongGame_KeepsItsLastMoves()
    {
        const int played = ReplayClip.MaxMoves + 50;
        var rules = new TicTacToeRules();
        var board = new Board(new BoardConfiguration(3, 3));
        var engine = new Mock<IGameEngine>();
        engine.SetupGet(e => e.GameType).Returns(GameType.TicTacToe);
        engine.SetupGet(e => e.Rules).Returns(rules);
        engine.SetupGet(e => e.Board).Returns(board);
        engine.SetupGet(e => e.Result).Returns(GameResult.InProgress);
        engine.SetupGet(e => e.MoveHistory).Returns(Enumerable.Repeat(4, played).ToList());
        engine.SetupGet(e => e.MoveNotations).Returns(Enumerable.Range(1, played).Select(n => $"m{n}").ToList());
        engine.Setup(e => e.GetPositionAfter(It.IsAny<int>())).Returns(() => (board.Clone(), Player.X));

        var frames = ReplayClip.Frames(engine.Object, new BoardSceneState.ViewOptions(), Player.X, "Long");

        Assert.Equal(ReplayClip.MaxMoves + 1, frames.Count);
        Assert.Equal($"Long · {played}. m{played}", frames[^1].Caption);
        Assert.Equal("Long · 50. m50", frames[0].Caption); // starts 300 moves from the end
    }

    [Theory]
    [InlineData(6, 900)]
    [InlineData(80, 500)]
    [InlineData(301, 380)]
    public void TheDelay_ShortensForLongGames_WithinLimits(int frames, int expected) =>
        Assert.Equal(expected, ReplayClip.DelayMs(frames));
}
