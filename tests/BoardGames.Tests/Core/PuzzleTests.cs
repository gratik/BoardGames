using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Puzzles;

namespace BoardGames.Tests.Core;

/// <summary>Every puzzle must be reachable, and its key move must win in time against the Hard computer.</summary>
public class PuzzleTests
{
    private static async Task<GameEngine> SetUpAsync(Puzzle puzzle)
    {
        var game = GameCatalog.Get(puzzle.Game);
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var rules = (IGameRules)Activator.CreateInstance(game.RulesType)!;
        IGameRules[] rulesets = puzzle.Game == GameType.TicTacToe ? [rules] : [new TicTacToeRules(), rules];
        var engine = new GameEngine(ai, rulesets, Mock.Of<ILogger<GameEngine>>()) { HumanSide = puzzle.Learner };
        await engine.RestoreGame(puzzle.Game, GameMode.PvC, Difficulty.Hard,
            new BoardConfiguration(game.BoardSize, game.WinLength ?? game.BoardSize, game.Depth), puzzle.SetupHistory);
        return engine;
    }

    public static TheoryData<string> Ids()
    {
        var data = new TheoryData<string>();
        foreach (var p in PuzzleCatalog.Everything) data.Add(p.Id);
        return data;
    }

    private static Puzzle Get(string id) => PuzzleCatalog.Everything.Single(p => p.Id == id);

    [Fact]
    public void Ids_AreUnique()
    {
        var ids = PuzzleCatalog.Everything.Select(p => p.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public async Task Setup_IsLegal_AndLeavesTheLearnerToMove(string id)
    {
        var puzzle = Get(id);
        var engine = await SetUpAsync(puzzle);

        Assert.Equal(puzzle.Setup.Count, engine.MoveHistory.Count); // no setup move was refused
        Assert.Equal(GameResult.InProgress, engine.Result);
        Assert.Equal(puzzle.Learner, engine.CurrentPlayer);
        Assert.Contains(puzzle.Key.To, engine.GetValidDestinations(puzzle.Key.From));
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public async Task KeyMove_WinsInTime_AgainstTheComputer(string id)
    {
        var puzzle = Get(id);
        var engine = await SetUpAsync(puzzle);
        var session = new PuzzleSession([puzzle], 0);

        await engine.HumanMove(puzzle.Key.From, puzzle.Key.To);
        for (int guard = 0; guard < 20 && session.Update(engine) == PuzzleStatus.Playing; guard++)
            await engine.TriggerAiMove(); // the defence, then the learner's follow-ups (Hard finds the win)

        Assert.Equal(PuzzleStatus.Solved, session.Status);
        Assert.True(session.MovesUsed <= puzzle.Moves);
    }

    [Fact]
    public void Daily_IsTheSameAllDay_AndCyclesThroughEveryPuzzle()
    {
        var start = new DateOnly(2026, 12, 14);
        Assert.Same(PuzzleCatalog.Daily(start), PuzzleCatalog.Daily(start));
        int count = PuzzleCatalog.Everything.Count;
        var ids = Enumerable.Range(0, count).Select(d => PuzzleCatalog.Daily(start.AddDays(d)).Id).ToHashSet();
        Assert.Equal(count, ids.Count); // every puzzle once before any repeats
        Assert.Equal(PuzzleCatalog.Daily(start).Id, PuzzleCatalog.Daily(start.AddDays(count)).Id);
    }

    [Fact]
    public async Task WrongMove_FailsThePuzzle()
    {
        var puzzle = Get("chess-scholar");
        var engine = await SetUpAsync(puzzle);
        var session = new PuzzleSession([puzzle], 0);

        await engine.HumanMove(puzzle.Key.From, puzzle.Key.From - 8); // Qh5–h6?? isn't mate
        Assert.Equal(PuzzleStatus.Failed, session.Update(engine));
    }

    [Fact]
    public void Spotlight_HintShowsThePiece_SolutionTheWholeMove()
    {
        var puzzle = Get("chess-scholar");
        var session = new PuzzleSession([puzzle], 0);
        Assert.Empty(session.Spotlight);
        session.ShowHint();
        Assert.Equal([puzzle.Key.From], session.Spotlight);
        session.ShowSolution();
        Assert.Equal([puzzle.Key.From, puzzle.Key.To], session.Spotlight);
    }
}
