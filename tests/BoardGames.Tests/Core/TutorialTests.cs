using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Tutorials;

namespace BoardGames.Tests.Core;

/// <summary>Plays every tutorial through the real rules, so scripted moves stay legal.</summary>
public class TutorialTests
{
    private static GameEngine CreateEngine(GameDescriptor game)
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var rules = (IGameRules)Activator.CreateInstance(game.RulesType)!;
        IGameRules[] rulesets = game.Type == GameType.TicTacToe ? [rules] : [new TicTacToeRules(), rules];
        return new GameEngine(ai, rulesets, Mock.Of<ILogger<GameEngine>>());
    }

    public static TheoryData<GameType> Games()
    {
        var data = new TheoryData<GameType>();
        foreach (var g in GameCatalog.All) data.Add(g.Type);
        return data;
    }

    [Fact]
    public void EveryGame_HasATutorial_EndingInAnExplanation()
    {
        foreach (var game in GameCatalog.All)
        {
            var tutorial = TutorialCatalog.For(game.Type);
            Assert.NotNull(tutorial);
            Assert.True(tutorial.Steps[^1].IsInfo, $"{game.Name}: the last step should be one to read");
            Assert.Contains(tutorial.Steps, s => !s.IsInfo);
        }
    }

    [Theory]
    [MemberData(nameof(Games))]
    public async Task Tutorial_PlaysThroughWithTheRealRules(GameType type)
    {
        var game = GameCatalog.Get(type);
        var engine = CreateEngine(game);
        engine.HumanSide = Player.X;
        await engine.StartGame(type, GameMode.PvC, Difficulty.Easy,
            new BoardConfiguration(game.BoardSize, game.WinLength ?? game.BoardSize, game.Depth) { Players = game.DefaultPlayers });
        var session = new TutorialSession(TutorialCatalog.For(type)!);
        await session.RunOpponentAsync(engine, engine.TriggerAiMove);
        session.Begin(engine);

        while (true)
        {
            var step = session.Step;
            if (step.Expect is { } move)
            {
                Assert.True(session.Allows(move.From, move.To));
                Assert.Contains(move.To, engine.GetValidDestinations(move.From));
                Assert.Equal(move.From >= 0 ? [move.From, move.To] : [move.To], session.Spotlight(engine));
                await engine.HumanMove(move.From, move.To);
                Assert.True(session.IsStepComplete(engine), $"{type} step {session.StepIndex + 1}");
                if (step.Reply is { } reply)
                    Assert.Contains(reply.To, engine.Rules.GetValidDestinations(engine.Board, reply.From, engine.CurrentPlayer));
                await session.RunOpponentAsync(engine, engine.TriggerAiMove, scripted: step.Reply);
            }
            else if (step.AnyMove)
            {
                Assert.False(session.Allows(-99, -99) && step.Expect is not null);
                if (step.ShowMoves) Assert.NotEmpty(session.Spotlight(engine));
                int played = 0;
                for (; played < 300 && !session.IsStepComplete(engine); played++)
                    await engine.TriggerAiMove(); // the computer plays the learner's moves here
                Assert.True(session.IsStepComplete(engine), $"{type} step {session.StepIndex + 1} never finished");
                // A step to play is one turn, not a whole game played out.
                if (game.Solo) Assert.Equal(1, played);
                await session.RunOpponentAsync(engine, engine.TriggerAiMove);
            }
            else if (session.IsLastStep)
            {
                Assert.True(session.Allows(0, 0)); // the closing step is free play
            }
            else
            {
                Assert.False(session.Allows(0, 0)); // reading steps refuse moves
                Assert.NotNull(session.Nudge);
            }

            if (session.IsLastStep) break;
            session.Advance(engine);
            Assert.Null(session.Nudge);
            if (engine.Result != GameResult.InProgress) break;
        }
    }

    [Fact]
    public void WrongMove_IsRefused_WithANudge()
    {
        var session = new TutorialSession(TutorialCatalog.For(GameType.Chess)!);
        var engine = new Mock<IGameEngine>();
        session.Advance(engine.Object); // e2–e4 step

        Assert.False(session.Allows(51, 35));
        Assert.Contains("highlighted", session.Nudge);
        Assert.True(session.Allows(52, 36));
        Assert.Null(session.Nudge);
    }
}
