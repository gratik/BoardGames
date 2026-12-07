using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

public class GoTests
{
    private const int N = GoRules.Size;
    private static int P(int r, int c) => r * N + c;
    private static Board NewBoard() => new(new BoardConfiguration(N, N));

    private static void Play(GoRules rules, Board board, params (Player Who, int At)[] moves)
    {
        foreach (var (who, at) in moves) rules.ExecuteMove(board, -1, at, who);
    }

    [Fact]
    public void SurroundingAStone_CapturesIt()
    {
        var rules = new GoRules();
        var board = NewBoard();
        Play(rules, board, (Player.O, P(4, 4)), (Player.X, P(3, 4)), (Player.X, P(5, 4)), (Player.X, P(4, 3)));
        Assert.Equal(Player.O, board[P(4, 4)]);
        rules.ExecuteMove(board, -1, P(4, 5), Player.X);
        Assert.Equal(Player.None, board[P(4, 4)]);
    }

    [Fact]
    public void Groups_AreCapturedTogether_IncludingInTheCorner()
    {
        var rules = new GoRules();
        var board = NewBoard();
        Play(rules, board, (Player.O, P(0, 0)), (Player.O, P(0, 1)), (Player.X, P(1, 0)), (Player.X, P(1, 1)));
        rules.ExecuteMove(board, -1, P(0, 2), Player.X);
        Assert.Equal(Player.None, board[P(0, 0)]);
        Assert.Equal(Player.None, board[P(0, 1)]);
    }

    [Fact]
    public void Suicide_IsIllegal_UnlessItCaptures()
    {
        var rules = new GoRules();
        var board = NewBoard();
        Play(rules, board, (Player.X, P(0, 1)), (Player.X, P(1, 0)));
        Assert.DoesNotContain(P(0, 0), rules.GetValidDestinations(board, -1, Player.O));

        // Now the corner point captures, so it becomes legal for O.
        var capture = NewBoard();
        Play(rules, capture, (Player.X, P(0, 1)), (Player.O, P(0, 2)), (Player.O, P(1, 1)), (Player.X, P(1, 0)), (Player.O, P(2, 0)));
        Assert.Contains(P(0, 0), rules.GetValidDestinations(capture, -1, Player.O));
    }

    [Fact]
    public void Ko_ForbidsImmediateRecapture_ButNotLater()
    {
        var rules = new GoRules();
        var board = NewBoard();
        // Classic ko shape around (1,1)/(1,2).
        Play(rules, board,
            (Player.X, P(0, 1)), (Player.X, P(1, 0)), (Player.X, P(2, 1)),
            (Player.O, P(0, 2)), (Player.O, P(2, 2)), (Player.O, P(1, 3)),
            (Player.O, P(1, 1)));
        rules.ExecuteMove(board, -1, P(1, 2), Player.X);          // X takes the O stone at (1,1)
        Assert.Equal(Player.None, board[P(1, 1)]);
        Assert.DoesNotContain(P(1, 1), rules.GetValidDestinations(board, -1, Player.O)); // ko

        rules.ExecuteMove(board, -1, P(7, 7), Player.O);           // ko threat elsewhere
        rules.ExecuteMove(board, -1, P(7, 1), Player.X);
        Assert.Contains(P(1, 1), rules.GetValidDestinations(board, -1, Player.O));
    }

    [Fact]
    public void TwoPasses_EndTheGame_WithAreaScoringAndKomi()
    {
        var rules = new GoRules();
        var board = NewBoard();
        // X walls off columns 0-3, O columns 5-8: X area 36, O area 36 → O wins by komi.
        for (int r = 0; r < N; r++) { board.MakeMove(P(r, 4), Player.X, PieceType.Mark); board.MakeMove(P(r, 5), Player.O, PieceType.Mark); }
        rules.ExecuteMove(board, GoRules.PassFrom, 0, Player.X);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        rules.ExecuteMove(board, GoRules.PassFrom, 0, Player.O);

        var (black, white, territory) = GoRules.Score(Enumerable.Range(0, N * N).Select(i => board[i]).ToArray());
        Assert.Equal(45, black);   // 9 stones + 36 territory
        Assert.Equal(36, white);   // 9 stones + 27 territory
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Equal(Player.X, territory[P(0, 0)]);
    }

    [Fact]
    public void APass_ThenAStone_ResetsThePassCount()
    {
        var rules = new GoRules();
        var board = NewBoard();
        rules.ExecuteMove(board, GoRules.PassFrom, 0, Player.X);
        Assert.Equal(1, GoRules.Passes(board));
        rules.ExecuteMove(board, -1, P(4, 4), Player.O);
        Assert.Equal(0, GoRules.Passes(board));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Hard)]
    public void Computer_CapturesAStoneInAtari(Difficulty difficulty)
    {
        var rules = new GoRules(new Random(1));
        var board = NewBoard();
        Play(rules, board, (Player.O, P(4, 4)), (Player.X, P(3, 4)), (Player.X, P(5, 4)), (Player.X, P(4, 3)));
        Assert.Equal(P(4, 5), rules.ChooseAiMove(board, Player.X, difficulty)!.Value % 10000);
    }

    [Fact]
    public async Task Engine_ComputerVsComputer_EndsByPassing()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new GoRules(new Random(3))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.Go, GameMode.CvC, Difficulty.Easy, new BoardConfiguration(N, N));

        for (int i = 0; i < 300 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();

        Assert.NotEqual(GameResult.InProgress, engine.Result);
        Assert.Equal(2, GoRules.Passes(engine.Board));
    }
}
