using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Puzzles;

namespace BoardGames.Tests.Core;

/// <summary>Every puzzle must be reachable, and its key move must reach the goal in time against the best defence.</summary>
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
    public async Task KeyMove_ReachesTheGoalInTime_AgainstTheBestDefence(string id)
    {
        var puzzle = Get(id);
        var engine = await SetUpAsync(puzzle);
        var session = new PuzzleSession([puzzle], 0);
        var solver = new PuzzleSolver(engine.Rules, puzzle);

        await engine.HumanMove(puzzle.Key.From, puzzle.Key.To);
        for (int guard = 0; guard < 20 && session.Update(engine) == PuzzleStatus.Playing; guard++)
        {
            // The defence as in the app; the player's follow-ups from the solver, or from Hard where that is too big a search.
            bool learnersTurn = engine.CurrentPlayer == puzzle.Learner;
            bool sameTurn = learnersTurn && engine.MoveMovers[^1] == puzzle.Learner;
            (int From, int To)? move = learnersTurn
                ? solver.Solutions(engine.Board, puzzle.Moves - session.MovesUsed + (sameTurn ? 1 : 0)) is { Count: > 0 } ways ? ways[0] : null
                : session.Defend(engine);
            if (move is { } m) await engine.HumanMove(m.From, m.To);
            else await engine.TriggerAiMove();
        }

        Assert.Equal(PuzzleStatus.Solved, session.Status);
        if (puzzle.Aim != PuzzleAim.WinTheCount) Assert.True(session.MovesUsed <= puzzle.Moves);
    }

    /// <summary>The puzzles small enough to search whole: the key is proved to work against every reply, and to be the only way.</summary>
    public static TheoryData<string> Searchable()
    {
        GameType[] games = [GameType.Go, GameType.Othello, GameType.Shogi, GameType.NineMensMorris, GameType.LinesOfAction,
            GameType.Alquerque, GameType.Konane, GameType.FoxAndGeese];
        var data = new TheoryData<string>();
        foreach (var p in PuzzleCatalog.Everything.Where(p => games.Contains(p.Game))) data.Add(p.Id);
        return data;
    }

    [Theory]
    [MemberData(nameof(Searchable))]
    public async Task TheKeyIsTheOnlySolution_AndThereIsNoQuickerOne(string id)
    {
        var puzzle = Get(id);
        var engine = await SetUpAsync(puzzle);
        var solver = new PuzzleSolver(engine.Rules, puzzle, budget: 200_000);

        Assert.Equal([(puzzle.Key.From, puzzle.Key.To)], solver.Solutions(engine.Board, puzzle.Moves));
        if (puzzle.Moves > 1 && puzzle.Aim != PuzzleAim.WinTheCount) Assert.Empty(solver.Solutions(engine.Board, puzzle.Moves - 1)!);
    }

    public static TheoryData<string> GoIds() => [.. PuzzleCatalog.For(GameType.Go).Select(p => p.Id)];

    /// <summary>The solver looks only at a Go puzzle's region, so check that White can't escape by playing outside it.</summary>
    [Theory]
    [MemberData(nameof(GoIds))]
    public async Task GoPuzzles_HoldAgainstRepliesAnywhereOnTheBoard(string id)
    {
        var puzzle = Get(id);
        var engine = await SetUpAsync(puzzle);
        Assert.Equal(puzzle.Setup.Count, engine.Board.Cells.Count(c => c != Player.None)); // the diagram: nothing was captured on the way
        await engine.HumanMove(puzzle.Key.From, puzzle.Key.To);
        if (puzzle.Moves == 1) return;

        var solver = new PuzzleSolver(engine.Rules, puzzle, budget: 200_000);
        foreach (int reply in engine.GetValidDestinations(-1))
        {
            var board = engine.Board.Clone();
            engine.Rules.ExecuteMove(board, -1, reply, Player.O);
            Assert.True(solver.Solutions(board, puzzle.Moves - 1) is { Count: > 0 }, $"White escapes at {GoRules.PointName(reply, 9)}.");
        }
    }

    [Fact]
    public async Task AWrongMove_MeetsTheReplyThatSpoilsIt()
    {
        var puzzle = Get("go-two-eyes") with { Moves = 2 }; // a second go, so White gets to answer
        var engine = await SetUpAsync(puzzle);
        var session = new PuzzleSession([puzzle], 0);
        int vital = puzzle.Key.To;

        await engine.HumanMove(-1, 40); // the middle of the board
        Assert.Equal(PuzzleStatus.Playing, session.Update(engine));
        Assert.Equal((-1, vital), session.Defend(engine));
    }

    [Fact]
    public async Task ALostDefence_StillPlaysTheNaturalReply()
    {
        var puzzle = Get("go-snapback");
        var engine = await SetUpAsync(puzzle);
        var session = new PuzzleSession([puzzle], 0);

        await engine.HumanMove(puzzle.Key.From, puzzle.Key.To);
        session.Update(engine);
        Assert.Equal((-1, 72), session.Defend(engine)); // A1 takes the stone thrown in
    }

    [Fact]
    public async Task AMillAndTheManItTakes_AreOneTurn()
    {
        var puzzle = Get("morris-second-mill");
        var engine = await SetUpAsync(puzzle);
        var session = new PuzzleSession([puzzle], 0);

        await engine.HumanMove(puzzle.Key.From, puzzle.Key.To); // completes the mill
        session.Update(engine);
        Assert.Equal((puzzle.Learner, 1), (engine.CurrentPlayer, session.MovesUsed));
        await engine.HumanMove(-1, engine.GetValidDestinations(-1)[0]); // takes a man
        Assert.Equal(PuzzleStatus.Playing, session.Update(engine));
        Assert.Equal(1, session.MovesUsed);
    }

    [Theory]
    [InlineData("A2 B2 C2 D2 D1", false)]    // three in a row inside: one eye until B1 is played
    [InlineData("A2 B2 C2 D2 D1 B1", true)]  // A1 and C1
    [InlineData("A2 B1 B2", false)]          // one eye in the corner
    [InlineData("A2 B1 C1 D1 D2 D3 C3 B3", false)] // B2 and C2 inside: one eye of two points, and A2 hangs on by a false one
    public void GoLife_NeedsTwoEyes(string stones, bool alive)
    {
        var board = new Board(new BoardConfiguration(9, 9));
        foreach (var name in stones.Split(' '))
            board.MakeMove((9 - (name[1] - '0')) * 9 + "ABCDEFGHJ".IndexOf(name[0]), Player.X, PieceType.Mark);
        Assert.Equal(alive, GoLife.IsAlive(board, 63, Player.X)); // A2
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

    [Fact]
    public void Spotlight_RingsWhatTheGoalIsAbout_UntilTheHint()
    {
        var puzzle = Get("go-snapback");
        var session = new PuzzleSession([puzzle], 0);
        Assert.Equal(puzzle.Target, session.Spotlight);
        session.ShowHint();
        Assert.Equal([puzzle.Key.To], session.Spotlight);
    }
}
