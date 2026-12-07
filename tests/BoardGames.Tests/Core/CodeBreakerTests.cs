using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

public class CodeBreakerTests
{
    private static Board NewBoard() => new(new BoardConfiguration(11, 3));

    private static GameEngine CreateEngine(int seed = 1)
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        // The engine defaults to Tic-Tac-Toe on construction, so it must be registered too.
        return new GameEngine(ai, [new TicTacToeRules(), new CodeBreakerRules(new Random(seed))], Mock.Of<ILogger<GameEngine>>());
    }

    // ── Rules ────────────────────────────────────────────────────────

    [Fact]
    public void Setup_MakerSetsAndLocksTheCode_BeforeAnyGuess()
    {
        var rules = new CodeBreakerRules();
        var board = NewBoard();
        rules.InitializeBoard(board);

        Assert.Empty(rules.GetAvailableMoves(board, Player.X));
        Assert.Equal([110, 111, 112, 113], rules.GetValidDestinations(board, -1, Player.O));

        foreach (var cell in new[] { 110, 111, 112, 113 }) rules.ExecuteMove(board, -1, cell, Player.O);
        Assert.Contains(CodeBreakerRules.LockCell, rules.GetValidDestinations(board, -1, Player.O));

        rules.ExecuteMove(board, -1, CodeBreakerRules.LockCell, Player.O);

        Assert.True(CodeBreakerRules.IsCodeLocked(board));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X));
    }

    [Fact]
    public void EncodedGuess_PlacesPegsAndScoresTheRow()
    {
        var rules = new CodeBreakerRules();
        var board = NewBoard();
        int secret = CodeBreakerSolver.Encode([0, 1, 2, 3]);
        rules.ExecuteMove(board, CodeBreakerRules.EncodedMoveBase + secret, CodeBreakerRules.LockCell, Player.O);

        int guess = CodeBreakerSolver.Encode([0, 2, 1, 5]); // 1 black (pos 0), 2 white (1 and 2 swapped)
        rules.ExecuteMove(board, CodeBreakerRules.EncodedMoveBase + guess, 4, Player.X);

        var history = CodeBreakerRules.ReadHistory(board);
        Assert.Equal([(guess, 1, 2)], history);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));

        rules.ExecuteMove(board, CodeBreakerRules.EncodedMoveBase + secret, 11 + 4, Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    // ── Solver ───────────────────────────────────────────────────────

    [Theory]
    [InlineData(new[] { 0, 0, 1, 1 }, new[] { 1, 1, 0, 0 }, 0, 4)]
    [InlineData(new[] { 0, 1, 2, 3 }, new[] { 0, 1, 2, 3 }, 4, 0)]
    [InlineData(new[] { 0, 0, 0, 0 }, new[] { 0, 1, 1, 1 }, 1, 0)] // repeats only count once
    [InlineData(new[] { 1, 2, 3, 4 }, new[] { 5, 5, 5, 5 }, 0, 0)]
    public void Score_CountsBlackAndWhitePegs(int[] guess, int[] secret, int black, int white)
    {
        Assert.Equal((black, white), CodeBreakerSolver.Score(CodeBreakerSolver.Encode(guess), CodeBreakerSolver.Encode(secret)));
    }

    [Fact]
    public void Hard_CracksSampledCodes_InFiveGuessesOrFewer()
    {
        var random = new Random(3);
        for (int secret = 0; secret < CodeBreakerSolver.CodeCount; secret += 37)
        {
            var history = new System.Collections.Generic.List<(int, int, int)>();
            int guesses = 0;
            while (true)
            {
                int guess = CodeBreakerSolver.NextGuess(history, Difficulty.Hard, random);
                guesses++;
                var (b, w) = CodeBreakerSolver.Score(guess, secret);
                if (b == 4) break;
                history.Add((guess, b, w));
                Assert.True(guesses < 5, $"secret {secret} not solved in 5");
            }
        }
    }

    [Fact]
    public void Medium_AlwaysGuessesACodeConsistentWithTheFeedback()
    {
        var random = new Random(5);
        int secret = CodeBreakerSolver.Encode([4, 2, 2, 0]);
        var history = new System.Collections.Generic.List<(int, int, int)>();
        for (int turn = 0; turn < 10; turn++)
        {
            int guess = CodeBreakerSolver.NextGuess(history, Difficulty.Medium, random);
            Assert.All(history, h => Assert.Equal((h.Item2, h.Item3), CodeBreakerSolver.Score(h.Item1, guess)));
            var (b, w) = CodeBreakerSolver.Score(guess, secret);
            if (b == 4) return;
            history.Add((guess, b, w));
        }
        Assert.Fail("Medium solver did not crack the code in 10 guesses");
    }

    // ── Engine flow ──────────────────────────────────────────────────

    [Fact]
    public async Task Engine_MakerMovesFirst_ThenTheBreaker()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.CodeBreaker, GameMode.CvC, Difficulty.Hard, new BoardConfiguration(11, 3));
        Assert.Equal(Player.O, engine.CurrentPlayer);

        await engine.TriggerAiMove(); // computer sets the secret
        Assert.Equal(Player.X, engine.CurrentPlayer);

        for (int i = 0; i < 10 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();

        Assert.Equal(GameResult.XWins, engine.Result); // Knuth's method never needs more than 5
    }

    [Fact]
    public async Task Engine_RestoresEveryClick_NotJustTheFirst()
    {
        var engine = CreateEngine();
        var config = new BoardConfiguration(11, 3);
        await engine.StartGame(GameType.CodeBreaker, GameMode.PvP, Difficulty.Easy, config);
        await engine.HumanMove(-1, 110);
        await engine.HumanMove(-1, 111);
        await engine.HumanMove(-1, 112);
        await engine.HumanMove(-1, 113);
        await engine.HumanMove(-1, CodeBreakerRules.LockCell);
        await engine.HumanMove(-1, 0);
        await engine.HumanMove(-1, 0);
        var history = engine.MoveHistory.ToList();

        await engine.RestoreGame(GameType.CodeBreaker, GameMode.PvP, Difficulty.Easy, config, history);

        Assert.Equal(history, engine.MoveHistory);
        Assert.Equal(PieceType.Pawn, engine.Board.GetPiece(0)); // clicked twice: red → blue
        Assert.Equal(Player.X, engine.CurrentPlayer);
    }

    [Fact]
    public async Task Engine_UndoAgainstComputer_RemovesOnlyTheHumansLastClick()
    {
        var engine = CreateEngine();
        var config = new BoardConfiguration(11, 3);
        engine.HumanSide = Player.X;
        await engine.StartGame(GameType.CodeBreaker, GameMode.PvC, Difficulty.Easy, config);
        await engine.TriggerAiMove();     // computer (O) sets the code
        await engine.HumanMove(-1, 0);
        await engine.HumanMove(-1, 1);

        await engine.UndoMove();

        Assert.Equal(2, engine.MoveHistory.Count);
        Assert.NotEqual(PieceType.None, engine.Board.GetPiece(0));
        Assert.Equal(PieceType.None, engine.Board.GetPiece(1));
        Assert.Equal(Player.X, engine.CurrentPlayer);
    }

    [Fact]
    public async Task Engine_HumanCanSetTheCode_AndTheComputerCracksIt()
    {
        var engine = CreateEngine();
        engine.HumanSide = Player.O;
        await engine.StartGame(GameType.CodeBreaker, GameMode.PvC, Difficulty.Hard, new BoardConfiguration(11, 3));

        // Human sets green-green-yellow-purple (King ×2 clicks → index 2, etc.)
        foreach (var (cell, clicks) in new[] { (110, 3), (111, 3), (112, 4), (113, 6) })
            for (int c = 0; c < clicks; c++) await engine.HumanMove(-1, cell);
        await engine.HumanMove(-1, CodeBreakerRules.LockCell);
        Assert.Equal(Player.X, engine.CurrentPlayer);

        for (int i = 0; i < 10 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();

        Assert.Equal(GameResult.XWins, engine.Result);
        Assert.InRange(engine.MoveHistory.Count, 18, 22); // 17 setup clicks (16 pegs + lock) + 1–5 guesses
    }
}
