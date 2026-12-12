using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

/// <summary>Fox and Geese.</summary>
public class FoxAndGeeseTests
{
    private const int N = FoxAndGeeseRules.Size;
    private static int At(string sq) => (N - (sq[1] - '0')) * N + (sq[0] - 'a'); // "d4" is the centre
    private static BoardConfiguration Config(int variant = 0) => new(N, N) { Variant = variant };

    private static (FoxAndGeeseRules Rules, Board Board) NewGame(int variant = 0)
    {
        var rules = new FoxAndGeeseRules(new Random(1));
        var board = new Board(Config(variant));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>An empty board with the fox and some geese, and the fox or the geese to move.</summary>
    private static (FoxAndGeeseRules Rules, Board Board) Position(string fox, string[] geese, bool foxToMove)
    {
        var rules = new FoxAndGeeseRules(new Random(1));
        var board = new Board(Config());
        board.MakeMove(At(fox), Player.O, PieceType.King);
        foreach (var g in geese) board.MakeMove(At(g), Player.X, PieceType.Pawn);
        if (foxToMove) board.SetCount(FoxAndGeeseRules.TurnCell, 1);
        return (rules, board);
    }

    [Fact]
    public void Board_Has33Points_AndDiagonalsOnEvenPoints()
    {
        Assert.Equal(33, FoxAndGeeseRules.Points.Count);
        Assert.False(FoxAndGeeseRules.IsPoint(At("a7")));
        Assert.True(FoxAndGeeseRules.HasDiagonals(At("d4")));
        Assert.False(FoxAndGeeseRules.HasDiagonals(At("d5")));
        Assert.Equal(72, FoxAndGeeseRules.Lines().Count()); // 52 along rows and columns, 20 diagonal
    }

    [Theory]
    [InlineData(0, 13)]
    [InlineData(1, 17)]
    public void NewGame_TheFlockAtTheBottom_TheFoxInTheMiddle(int variant, int geese)
    {
        var (rules, board) = NewGame(variant);
        Assert.Equal(geese, FoxAndGeeseRules.GeeseLeft(board));
        Assert.Equal(At("d4"), FoxAndGeeseRules.FoxAt(board));
        Assert.NotEmpty(rules.GetAvailableMoves(board, Player.X));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
    }

    [Fact]
    public void Geese_NeverMoveBackwards()
    {
        var (rules, board) = Position("d7", ["d4", "a3", "g3", "c1"], foxToMove: false);
        var to = rules.GetValidDestinations(board, At("d4"), Player.X).OrderBy(i => i).ToList();
        // Up, sideways and diagonally up (d4 has diagonals), never down.
        Assert.Equal(new[] { "c5", "d5", "e5", "c4", "e4" }.Select(At).OrderBy(i => i), to);
    }

    [Fact]
    public void Fox_JumpsAlongLines_Only()
    {
        // d5 has no diagonals, so from d5 the fox cannot jump diagonally.
        var (rules, board) = Position("d5", ["d4", "c4", "a3", "g3"], foxToMove: true);
        var to = rules.GetValidDestinations(board, At("d5"), Player.O);
        Assert.Contains(At("d3"), to);
        Assert.DoesNotContain(At("b3"), to);
        // From e5 (even), the diagonal over d4 to c3 is a line.
        var (rules2, board2) = Position("e5", ["d4", "a3", "g3", "c1"], foxToMove: true);
        Assert.Contains(At("c3"), rules2.GetValidDestinations(board2, At("e5"), Player.O));
    }

    [Fact]
    public void Fox_MustKeepJumping_InOneMove()
    {
        var (rules, board) = Position("d7", ["d6", "d4", "a3", "g3", "c1", "e1"], foxToMove: true);
        rules.ExecuteMove(board, At("d7"), At("d5"), Player.O);
        Assert.Equal(At("d5") + 1, board.GetCount(FoxAndGeeseRules.ChainCell));
        Assert.Empty(rules.GetAvailableMoves(board, Player.X)); // the geese wait
        Assert.Equal([At("d5")], rules.GetAvailableMoves(board, Player.O));
        Assert.Equal([At("d3")], rules.GetValidDestinations(board, At("d5"), Player.O));
        Assert.StartsWith("Keep jumping", rules.DescribePhase(board, Player.O));
        rules.ExecuteMove(board, At("d5"), At("d3"), Player.O);
        Assert.Equal(0, board.GetCount(FoxAndGeeseRules.ChainCell));
        Assert.Equal(Player.X, FoxAndGeeseRules.ToMove(board));
    }

    [Fact]
    public void Geese_Win_ByTrappingTheFox()
    {
        // The fox in the top arm's corner c7: every step is taken and every jump blocked.
        var (rules, board) = Position("c7", ["d7", "e7", "c6", "c5", "d6", "e5", "a3"], foxToMove: false);
        rules.ExecuteMove(board, At("a3"), At("a4"), Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public void Fox_Wins_WhenFewerThanFourGeeseAreLeft()
    {
        var (rules, board) = Position("d5", ["d4", "a3", "g3", "c1"], foxToMove: true);
        rules.ExecuteMove(board, At("d5"), At("d3"), Player.O);
        Assert.Equal(3, FoxAndGeeseRules.GeeseLeft(board));
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));
    }

    [Fact]
    public void Fox_Wins_WhenTheGeeseCannotMove()
    {
        // Four geese along the top edge can't move up, and their sideways points are full.
        var (rules, board) = Position("d1", ["c7", "d7", "e7", "c6", "d6", "e6"], foxToMove: true);
        rules.ExecuteMove(board, At("d1"), At("d2"), Player.O);
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));
    }

    [Fact]
    public void QuietMoves_EndInADraw()
    {
        var (rules, board) = Position("d7", ["d1", "a3", "g3", "e1"], foxToMove: false);
        board.SetCount(FoxAndGeeseRules.QuietCell, FoxAndGeeseRules.DrawAfter - 1);
        rules.ExecuteMove(board, At("d1"), At("c1"), Player.X); // sideways: quiet
        Assert.Equal(GameResult.Draw, rules.CheckResult(board));
    }

    [Fact]
    public void Ai_FoxTakesAFreeGoose()
    {
        var (rules, board) = Position("d5", ["d4", "a3", "b3", "c3", "e3", "f3", "g3", "c2", "e2", "d1"], foxToMove: true);
        int move = rules.ChooseAiMove(board, Player.O, Difficulty.Medium)!.Value;
        Assert.Equal(At("d3"), move % 10000);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task Engine_Computers_PlayToAnEnd_AndReplayTheSame(int variant)
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new FoxAndGeeseRules(new Random(variant))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.FoxAndGeese, GameMode.CvC, Difficulty.Medium, Config(variant));
        for (int i = 0; i < 1000 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, engine.Result);

        var final = engine.Board.Clone();
        await engine.RestoreGame(GameType.FoxAndGeese, GameMode.CvC, Difficulty.Medium, Config(variant), engine.MoveHistory.ToList());
        Assert.Equal(final.Cells, engine.Board.Cells);
    }

    [Fact]
    public void HardFox_BeatsRandomGeese()
    {
        int foxWins = 0;
        for (int game = 0; game < 6; game++)
        {
            var rules = new FoxAndGeeseRules(new Random(game));
            var random = new Random(100 + game);
            var board = new Board(Config());
            rules.InitializeBoard(board);
            for (int ply = 0; ply < 400 && rules.CheckResult(board) == GameResult.InProgress; ply++)
            {
                var who = FoxAndGeeseRules.ToMove(board);
                int from, to;
                if (who == Player.O)
                {
                    int m = rules.ChooseAiMove(board, who, Difficulty.Hard)!.Value;
                    from = m / 10000 - 1; to = m % 10000;
                }
                else
                {
                    var sources = rules.GetAvailableMoves(board, who);
                    from = sources[random.Next(sources.Count)];
                    var dests = rules.GetValidDestinations(board, from, who);
                    to = dests[random.Next(dests.Count)];
                }
                rules.ExecuteMove(board, from, to, who);
            }
            if (rules.CheckResult(board) == GameResult.OWins) foxWins++;
        }
        Assert.True(foxWins >= 5, $"fox won {foxWins} of 6");
    }

    [Fact]
    public void MediumGeese_TrapAnEasyFox()
    {
        int geeseWins = 0;
        for (int game = 0; game < 6; game++)
        {
            var rules = new FoxAndGeeseRules(new Random(game));
            var board = new Board(Config(game % 2));
            rules.InitializeBoard(board);
            for (int ply = 0; ply < 400 && rules.CheckResult(board) == GameResult.InProgress; ply++)
            {
                var who = FoxAndGeeseRules.ToMove(board);
                int m = rules.ChooseAiMove(board, who, who == Player.X ? Difficulty.Medium : Difficulty.Easy)!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, who);
            }
            if (rules.CheckResult(board) == GameResult.XWins) geeseWins++;
        }
        Assert.True(geeseWins >= 4, $"geese won {geeseWins} of 6");
    }

    [Fact]
    public void CellLabels()
    {
        Assert.Equal("d4, the fox", CellDescription.Describe(GameType.FoxAndGeese, At("d4"), N, Player.O, PieceType.King));
        Assert.Equal("d1, a goose", CellDescription.Describe(GameType.FoxAndGeese, At("d1"), N, Player.X, PieceType.Pawn));
        Assert.Equal("d5, empty", CellDescription.Describe(GameType.FoxAndGeese, At("d5"), N, Player.None, PieceType.None));
        Assert.Equal("Not a point", CellDescription.Describe(GameType.FoxAndGeese, At("g7"), N, Player.None, PieceType.None));
    }
}
