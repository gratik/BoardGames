using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

public class PatolliTests
{
    private const int N = PatolliRules.Size;
    private const Player Blue = Player.X, Red = Player.O;

    private static (PatolliRules Rules, Board Board) NewGame(int variant = 1)
    {
        var rules = new PatolliRules(new Random(1));
        var board = new Board(new BoardConfiguration(N, N) { Variant = variant });
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>A throw with <paramref name="marks"/> beans marked side up.</summary>
    private static int Throw(int marks) => PatolliRules.ThrowFrom + (1 << marks) - 1;

    private static void Put(Board board, Player p, int step)
    {
        int cell = PatolliRules.CellAt(p, step);
        board.MakeMove(cell, p, PieceType.Pawn);
        board.SetCount(cell, 1);
        int waiting = PatolliRules.WaitingCell(p);
        int n = board.GetCount(waiting) - 1;
        board.UndoMove(waiting);
        board.SetCount(waiting, n);
        if (n > 0) board.MakeMove(waiting, p, PieceType.Pawn);
    }

    [Fact]
    public void Track_Is52Squares_InACross_AndEachSideStartsOnACentreSquare()
    {
        Assert.Equal(52, PatolliRules.Track.Distinct().Count());
        Assert.Equal(8, PatolliRules.Track.Count(PatolliRules.IsArmEnd));
        Assert.Equal(8, PatolliRules.Track.Count(PatolliRules.IsTriangle));
        Assert.True(PatolliRules.IsCentre(PatolliRules.CellAt(Blue, 0)));
        Assert.True(PatolliRules.IsCentre(PatolliRules.CellAt(Red, 0)));
        // Consecutive squares are neighbours on the grid.
        for (int i = 0; i < 52; i++)
        {
            int a = PatolliRules.Track[i], b = PatolliRules.Track[(i + 1) % 52];
            Assert.Equal(1, Math.Abs(a / N - b / N) + Math.Abs(a % N - b % N));
        }
    }

    [Fact]
    public void Score_CountsMarks_AndAllFiveCountTen()
    {
        Assert.Equal(0, PatolliRules.Score(0));
        Assert.Equal(3, PatolliRules.Score(0b10101));
        Assert.Equal(10, PatolliRules.Score(0b11111));
    }

    [Fact]
    public void AStoneEnters_OnlyOnAOne()
    {
        var (rules, board) = NewGame();
        rules.ExecuteMove(board, Throw(2), PatolliRules.BeansCell, Blue);
        Assert.Equal(Red, PatolliRules.Thrower(board)); // no stone on the track and not a 1: the turn passes
        rules.ExecuteMove(board, Throw(1), PatolliRules.BeansCell, Red);
        Assert.Equal(new[] { PatolliRules.CellAt(Red, 0) }, rules.GetValidDestinations(board, PatolliRules.WaitingCell(Red), Red));
        rules.ExecuteMove(board, PatolliRules.WaitingCell(Red), PatolliRules.CellAt(Red, 0), Red);
        Assert.Equal(Red, board[PatolliRules.CellAt(Red, 0)]);
        Assert.Equal(5, PatolliRules.Waiting(board, Red));
        Assert.Equal(Blue, PatolliRules.Thrower(board));
    }

    [Fact]
    public void ACentreSquare_Captures_ButOtherwiseAnOccupiedSquareIsBlocked()
    {
        var (rules, board) = NewGame();
        Put(board, Blue, 10);
        Put(board, Red, 0);                       // Red's start, a centre square, is Blue's step 26
        Put(board, Blue, 23);
        Put(board, Red, 2);                       // Blue's step 28
        rules.ExecuteMove(board, Throw(3), PatolliRules.BeansCell, Blue);
        var dests = rules.GetValidDestinations(board, PatolliRules.CellAt(Blue, 23), Blue);
        Assert.Equal(new[] { PatolliRules.CellAt(Blue, 26) }, dests);
        rules.ExecuteMove(board, PatolliRules.CellAt(Blue, 23), PatolliRules.CellAt(Blue, 26), Blue);
        Assert.Equal(Blue, board[PatolliRules.CellAt(Red, 0)]);
        Assert.Equal(5, PatolliRules.Waiting(board, Red)); // the captured stone went back

        // Blue's step 28 holds Red, and isn't a centre square: a throw of 2 can't take it.
        rules.ExecuteMove(board, Throw(3), PatolliRules.BeansCell, Red);
        rules.ExecuteMove(board, PatolliRules.CellAt(Red, 2), PatolliRules.CellAt(Red, 5), Red); // (6 would be an arm's end: another throw)
        Put(board, Red, 2);
        rules.ExecuteMove(board, Throw(2), PatolliRules.BeansCell, Blue);
        Assert.DoesNotContain(PatolliRules.CellAt(Blue, 28), rules.GetValidDestinations(board, PatolliRules.CellAt(Blue, 26), Blue));
        Assert.Contains(PatolliRules.CellAt(Blue, 12), rules.GetValidDestinations(board, PatolliRules.CellAt(Blue, 10), Blue));
    }

    [Fact]
    public void AnArmEnd_GivesAnotherThrow_AndATriangle_CostsTheNextOne()
    {
        var (rules, board) = NewGame();
        int end = Enumerable.Range(0, 52).First(s => PatolliRules.IsArmEnd(PatolliRules.CellAt(Blue, s)));
        Put(board, Blue, end - 2);
        rules.ExecuteMove(board, Throw(2), PatolliRules.BeansCell, Blue);
        rules.ExecuteMove(board, PatolliRules.CellAt(Blue, end - 2), PatolliRules.CellAt(Blue, end), Blue);
        Assert.Equal(Blue, PatolliRules.Thrower(board));
        Assert.True(PatolliRules.ThrowsAgain(board));

        int tri = Enumerable.Range(end, 52 - end).First(s => PatolliRules.IsTriangle(PatolliRules.CellAt(Blue, s)));
        int gap = tri - end;
        Assert.InRange(gap, 1, 4);
        rules.ExecuteMove(board, Throw(gap), PatolliRules.BeansCell, Blue);
        rules.ExecuteMove(board, PatolliRules.CellAt(Blue, end), PatolliRules.CellAt(Blue, tri), Blue);
        Assert.True(PatolliRules.LosesNextThrow(board, Blue));
        Assert.Equal(Red, PatolliRules.Thrower(board));
        rules.ExecuteMove(board, Throw(3), PatolliRules.BeansCell, Red); // Red can't move: would pass to Blue, who skips
        Assert.Equal(Red, PatolliRules.Thrower(board));
        Assert.False(PatolliRules.LosesNextThrow(board, Blue));
    }

    [Fact]
    public void GoingPastTheLastSquare_BringsAStoneHome_AndAllHomeWins()
    {
        var (rules, board) = NewGame(variant: 0);
        Assert.Equal(3, PatolliRules.Waiting(board, Blue));
        for (int k = 0; k < 3; k++) Put(board, Blue, 49 - k * 0);
        board.UndoMove(PatolliRules.CellAt(Blue, 49));
        foreach (int s in new[] { 49, 50, 51 }) { board.MakeMove(PatolliRules.CellAt(Blue, s), Blue, PieceType.Pawn); board.SetCount(PatolliRules.CellAt(Blue, s), 1); }
        foreach (int s in new[] { 49, 50, 51 })
        {
            if (PatolliRules.Thrower(board) != Blue) { board.UndoMove(PatolliRules.ThrowerCell); board.MakeMove(PatolliRules.ThrowerCell, Blue, PieceType.Mark); }
            rules.ExecuteMove(board, Throw(4), PatolliRules.BeansCell, Blue);
            rules.ExecuteMove(board, PatolliRules.CellAt(Blue, s), PatolliRules.HomeCell(Blue), Blue);
        }
        Assert.Equal(3, PatolliRules.Home(board, Blue));
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public async Task Engine_Computers_PlayToAnEnd_AndReplayTheSame()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new PatolliRules(new Random(4))], Mock.Of<ILogger<GameEngine>>());
        var config = new BoardConfiguration(N, N) { Variant = 0 };
        await engine.StartGame(GameType.Patolli, GameMode.CvC, Difficulty.Medium, config);
        for (int i = 0; i < 4000 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, engine.Result);

        var final = engine.Board.Clone();
        await engine.RestoreGame(GameType.Patolli, GameMode.CvC, Difficulty.Medium, config, engine.MoveHistory.ToList());
        Assert.Equal(final.Cells, engine.Board.Cells);
    }

    [Fact]
    public void CellLabels()
    {
        Assert.Equal("Square 1, Blue's start, centre, empty", CellDescription.Describe(GameType.Patolli, PatolliRules.CellAt(Blue, 0), N, Player.None, PieceType.None));
        Assert.Equal("Blue's stones waiting, 6 stones", CellDescription.Describe(GameType.Patolli, PatolliRules.WaitingCell(Blue), N, Blue, PieceType.Pawn, 6));
        Assert.Equal("Beans, Red threw 10", CellDescription.Describe(GameType.Patolli, PatolliRules.BeansCell, N, Red, PieceType.Hit, 32));
    }
}
