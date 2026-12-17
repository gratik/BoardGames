using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

/// <summary>Puluc: entering, stacking, taking prisoners, rescuing them, and coming off the far end.</summary>
public class PulucTests
{
    private static Board NewBoard()
    {
        var board = new Board(new BoardConfiguration(PulucRules.Size, PulucRules.Size));
        new PulucRules().InitializeBoard(board);
        return board;
    }

    /// <summary>Throws a mask with <paramref name="marks"/> marked sides up (0 counts 5).</summary>
    private static void Throw(PulucRules rules, Board board, Player p, int marks) =>
        rules.ExecuteMove(board, PulucRules.ThrowFrom + ((1 << marks) - 1), PulucRules.KernelsCell, p);

    private static void Put(Board board, int cell, Player owner, int own, int prisoners = 0)
    {
        if (board[cell] != Player.None) board.UndoMove(cell);
        board.MakeMove(cell, owner, PieceType.Pawn);
        board.SetCount(cell, own * 8 + prisoners);
    }

    private static void SetHome(Board board, Player p, int n)
    {
        int cell = PulucRules.HomeCell(p);
        if (board[cell] != Player.None) board.UndoMove(cell);
        board.SetCount(cell, n * 8);
        if (n > 0) board.MakeMove(cell, p, PieceType.Pawn);
    }

    [Fact]
    public void TheStart_FiveEach_BlueThrowsFirst()
    {
        var board = NewBoard();
        Assert.Equal(5, PulucRules.Home(board, Player.X));
        Assert.Equal(5, PulucRules.Home(board, Player.O));
        Assert.Equal(Player.X, PulucRules.Thrower(board));
        Assert.Equal(new[] { -1 }, new PulucRules().GetAvailableMoves(board, Player.X));
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(4, 4)]
    public void Kernels_CountMarks_NoneIsFive(int marks, int score) => Assert.Equal(score, PulucRules.Score((1 << marks) - 1));

    [Fact]
    public void Entering_CountsFromYourOwnEnd()
    {
        var rules = new PulucRules();
        var board = NewBoard();
        Throw(rules, board, Player.X, 3);
        Assert.Equal(new[] { 2 }, rules.GetValidDestinations(board, PulucRules.XHome, Player.X));
        rules.ExecuteMove(board, PulucRules.XHome, 2, Player.X);
        Assert.Equal(4, PulucRules.Home(board, Player.X));
        Assert.Equal((1, 0), PulucRules.Stack(board, 2));
        Assert.Equal(Player.O, PulucRules.Thrower(board));
        Throw(rules, board, Player.O, 2);
        Assert.Equal(new[] { 7 }, rules.GetValidDestinations(board, PulucRules.OHome, Player.O)); // two in from the right
    }

    [Fact]
    public void Landing_OnAnEnemyStack_TakesItsWarriorsPrisoner_AndFreesYours()
    {
        var rules = new PulucRules();
        var board = NewBoard();
        SetHome(board, Player.X, 2); SetHome(board, Player.O, 3);
        Put(board, 1, Player.X, 1);
        Put(board, 4, Player.O, 2, prisoners: 1); // Red holds one of Blue's warriors
        Throw(rules, board, Player.X, 3);
        rules.ExecuteMove(board, 1, 4, Player.X);
        Assert.Equal(Player.X, board[4]);
        Assert.Equal((1, 2), PulucRules.Stack(board, 4)); // Blue on top, two Red prisoners
        Assert.Equal(3, PulucRules.Home(board, Player.X)); // the freed warrior is back at Blue's end
        Assert.Equal(Player.None, board[1]);
    }

    [Fact]
    public void Landing_OnYourOwnStack_JoinsIt()
    {
        var rules = new PulucRules();
        var board = NewBoard();
        Put(board, 0, Player.X, 1);
        Put(board, 2, Player.X, 1, prisoners: 1);
        SetHome(board, Player.X, 3); SetHome(board, Player.O, 4);
        Throw(rules, board, Player.X, 2);
        rules.ExecuteMove(board, 0, 2, Player.X);
        Assert.Equal((2, 1), PulucRules.Stack(board, 2));
    }

    [Fact]
    public void RunningPastTheFarEnd_SendsYourWarriorsHome_AndKillsThePrisoners()
    {
        var rules = new PulucRules();
        var board = NewBoard();
        SetHome(board, Player.X, 2); SetHome(board, Player.O, 1);
        Put(board, 7, Player.X, 2, prisoners: 2); // step 8 for Blue
        Put(board, 5, Player.O, 1);
        Throw(rules, board, Player.X, 3);
        Assert.Contains(PulucRules.XHome, rules.GetValidDestinations(board, 7, Player.X));
        rules.ExecuteMove(board, 7, PulucRules.XHome, Player.X);
        Assert.Equal(4, PulucRules.Home(board, Player.X));
        Assert.Equal(Player.None, board[7]);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board)); // Red still has two warriors
    }

    [Fact]
    public void TakingTheLastFreeWarrior_Wins()
    {
        var rules = new PulucRules();
        var board = NewBoard();
        SetHome(board, Player.X, 0); SetHome(board, Player.O, 0);
        Put(board, 2, Player.X, 1, prisoners: 4);
        Put(board, 4, Player.O, 1);
        Throw(rules, board, Player.X, 2);
        rules.ExecuteMove(board, 2, 4, Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public async Task Computers_PlayAGameToTheEnd_AndWarriorsAreNeverLostOrMade()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new PulucRules(new Random(4))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.Puluc, GameMode.CvC, Difficulty.Medium, new BoardConfiguration(PulucRules.Size, PulucRules.Size));
        int lastTotal = 10;
        for (int i = 0; i < 4000 && engine.Result == GameResult.InProgress; i++)
        {
            await engine.TriggerAiMove();
            var b = engine.Board;
            int total = PulucRules.Home(b, Player.X) + PulucRules.Home(b, Player.O)
                + Enumerable.Range(0, PulucRules.TrackLength).Sum(c => PulucRules.Stack(b, c).Own + PulucRules.Stack(b, c).Prisoners);
            Assert.True(total <= lastTotal, "warriors appeared from nowhere");
            lastTotal = total;
        }
        Assert.NotEqual(GameResult.InProgress, engine.Result);
    }
}
