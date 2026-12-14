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
    public void ACycleOfPositions_EndsTheGame_TheThirdTimeRound()
    {
        // A triple ko cycles through six positions, so each comes back with the same side to play,
        // and nothing ends it: the third time round the game is drawn ("no result").
        var rules = new GoRules();
        Board Stones(int at) { var b = NewBoard(); b.MakeMove(at, Player.X, PieceType.Mark); return b; }
        var cycle = Enumerable.Range(1, 6).Select(Stones).ToList();
        var positions = new List<Board> { NewBoard() };
        positions.AddRange(cycle);
        positions.AddRange(cycle);
        Assert.Null(rules.CheckHistory(positions, Player.X)); // twice round: play on
        positions.Add(cycle[0]);
        Assert.Equal(GameResult.Draw, rules.CheckHistory(positions, Player.O)?.Result); // a third time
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

    // ── Bigger boards ───────────────────────────────────────────────

    private static Board BoardOf(int size) => new(new BoardConfiguration(size, size));

    [Theory]
    [InlineData(13)]
    [InlineData(19)]
    public void BigBoards_CaptureInTheFarCorner_AndForbidSuicide(int size)
    {
        var rules = new GoRules();
        var board = BoardOf(size);
        int Q(int r, int c) => r * size + c;
        int last = size - 1;
        Play(rules, board, (Player.O, Q(last, last)), (Player.X, Q(last - 1, last)));
        rules.ExecuteMove(board, -1, Q(last, last - 1), Player.X);
        Assert.Equal(Player.None, board[Q(last, last)]);
        Assert.DoesNotContain(Q(last, last), rules.GetValidDestinations(board, -1, Player.O));
    }

    [Fact]
    public void BigBoards_UseSevenAndAHalfKomi()
    {
        Assert.Equal(6.5, GoRules.KomiFor(9));
        Assert.Equal(7.5, GoRules.KomiFor(13));
        Assert.Equal(7.5, GoRules.KomiFor(19));

        // Black walls off 7 columns of 13 (91 points) against White's 6 (78): 13 ahead, so Black wins
        // by 5.5; with the wall one column further White would win.
        var rules = new GoRules();
        var board = BoardOf(13);
        for (int r = 0; r < 13; r++)
        {
            board.MakeMove(r * 13 + 6, Player.X, PieceType.Mark);
            board.MakeMove(r * 13 + 7, Player.O, PieceType.Mark);
        }
        rules.ExecuteMove(board, GoRules.PassFrom, 0, Player.X);
        rules.ExecuteMove(board, GoRules.PassFrom, 0, Player.O);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        var (black, white, _) = GoRules.Score(Enumerable.Range(0, 169).Select(i => board[i]).ToArray());
        Assert.Equal((91, 78), (black, white));
    }

    [Fact]
    public void Notation_On19x19_SkipsI_AndCountsRowsFromTheBottom()
    {
        var rules = new GoRules();
        var before = BoardOf(19);
        var after = before.Clone();
        rules.ExecuteMove(after, -1, 18, Player.X);
        Assert.Equal("T19", rules.Describe(before, after, -1, 18, Player.X));
        Assert.Equal("A1", rules.Describe(before, before, -1, 18 * 19, Player.X));
        Assert.Equal("K10", rules.Describe(before, before, -1, 9 * 19 + 9, Player.X));
    }

    [Theory]
    [InlineData(13, Difficulty.Medium)]
    [InlineData(19, Difficulty.Hard)]
    public void Computer_OpensOnAStarPoint_OnBigBoards(int size, Difficulty difficulty)
    {
        var move = new GoRules(new Random(1)).ChooseAiMove(BoardOf(size), Player.X, difficulty)!.Value % 10000;
        Assert.Contains(move, GoRules.StarPoints(size));
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Medium)]
    [InlineData(Difficulty.Hard)]
    public void Computer_TakesACapture_On19x19(Difficulty difficulty)
    {
        var board = BoardOf(19);
        int Q(int r, int c) => r * 19 + c;
        var rules = new GoRules(new Random(2));
        Play(rules, board, (Player.O, Q(9, 9)), (Player.X, Q(8, 9)), (Player.X, Q(10, 9)), (Player.X, Q(9, 8)),
            (Player.O, Q(3, 3)), (Player.X, Q(15, 15)));
        Assert.Equal(Q(9, 10), rules.ChooseAiMove(board, Player.X, difficulty)!.Value % 10000);
    }

    [Fact]
    public void Computer_On19x19_AnswersQuickly_InTheMiddleGame()
    {
        var rules = new GoRules(new Random(4));
        var board = BoardOf(19);
        var random = new Random(5);
        var player = Player.X;
        for (int i = 0; i < 60; i++)
        {
            var legal = rules.GetValidDestinations(board, -1, player);
            rules.ExecuteMove(board, -1, legal[random.Next(legal.Count)], player);
            player = player == Player.X ? Player.O : Player.X;
        }
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Assert.NotNull(rules.ChooseAiMove(board, player, Difficulty.Hard));
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), $"Hard took {clock.Elapsed.TotalSeconds:0.0}s");
    }

    [Fact]
    public void Catalog_OffersThreeBoardSizes()
    {
        var go = GameCatalog.Get(GameType.Go);
        Assert.Equal(["9×9", "13×13", "19×19"], go.Variants!.Select(v => v.Name));
        Assert.Equal([9, 13, 19], Enumerable.Range(0, 3).Select(go.BoardSizeFor));
    }
}
