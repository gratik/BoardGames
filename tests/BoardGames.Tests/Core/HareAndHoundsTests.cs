using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

public class HareAndHoundsTests
{
    private const int N = HareAndHoundsRules.Size;
    private const Player Hounds = HareAndHoundsRules.Hounds, Hare = HareAndHoundsRules.Hare;

    /// <summary>A square by name, e.g. "a2" (the left end) or "c2" (the centre).</summary>
    private static int At(string sq) => (N - (sq[1] - '0')) * N + (sq[0] - 'a');

    private static (HareAndHoundsRules Rules, Board Board) NewGame()
    {
        var rules = new HareAndHoundsRules(new Random(1));
        var board = new Board(new BoardConfiguration(N, N));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    private static (HareAndHoundsRules Rules, Board Board) Position(string hare, string[] hounds, bool hareToMove, int stalls = 0)
    {
        var rules = new HareAndHoundsRules(new Random(1));
        var board = new Board(new BoardConfiguration(N, N));
        board.MakeMove(At(hare), Hare, PieceType.King);
        foreach (var h in hounds) board.MakeMove(At(h), Hounds, PieceType.Pawn);
        if (hareToMove) board.SetCount(HareAndHoundsRules.TurnCell, 1);
        if (stalls > 0)
        {
            board.MakeMove(HareAndHoundsRules.StallCell, Hounds, PieceType.Mark);
            board.SetCount(HareAndHoundsRules.StallCell, stalls);
        }
        return (rules, board);
    }

    [Fact]
    public void Board_Has11Points()
    {
        var shape = HareAndHoundsRules.Layout;
        Assert.Equal(11, shape.Points.Count);
        Assert.Equal(3, shape.Neighbours(At("a2")).Count);   // an end: the middle row and two diagonals
        Assert.Equal(8, shape.Neighbours(At("c2")).Count);   // the centre: every way
        Assert.Equal(3, shape.Neighbours(At("c3")).Count);   // the top middle: across and down, no diagonals
        Assert.False(shape.IsPoint(At("a3")));
    }

    [Fact]
    public void NewGame_HoundsOnTheLeft_HareOnTheRight_HoundsFirst()
    {
        var (rules, board) = NewGame();
        Assert.Equal(Player.O, board[At("e2")]);
        Assert.All(new[] { "a2", "b3", "b1" }, sq => Assert.Equal(Hounds, board[At(sq)]));
        Assert.Equal(Hounds, HareAndHoundsRules.ToMove(board));
        Assert.Empty(rules.GetAvailableMoves(board, Hare));
    }

    [Fact]
    public void Hounds_NeverMoveBack_TheHareGoesAnyWay()
    {
        var (rules, board) = Position("c2", ["b3", "a2", "b1"], hareToMove: false);
        // b3 may go right (c3) or down (b2), but not back to a2.
        Assert.Equal(new[] { At("b2"), At("c3") }.Order(), rules.GetValidDestinations(board, At("b3"), Hounds).Order());
        rules.ExecuteMove(board, At("b3"), At("b2"), Hounds);
        Assert.Contains(At("b3"), rules.GetValidDestinations(board, At("c2"), Hare)); // the hare may go left
    }

    [Fact]
    public void Hare_WinsByGettingPastEveryHound()
    {
        var (rules, board) = Position("c2", ["c3", "c1", "d2"], hareToMove: true);
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board)); // level with two hounds isn't past them
        rules.ExecuteMove(board, At("c2"), At("b2"), Hare);
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));
    }

    [Fact]
    public void Hounds_WinByTrappingTheHare()
    {
        // The hare on the right end with the three points next to it held.
        var (rules, board) = Position("e2", ["d3", "c2", "d1"], hareToMove: false);
        rules.ExecuteMove(board, At("c2"), At("d2"), Hounds);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public void TenStallsInARow_LoseForTheHounds()
    {
        var (rules, board) = Position("e2", ["b3", "a2", "c1"], hareToMove: false, stalls: 9);
        rules.ExecuteMove(board, At("b3"), At("b2"), Hounds);
        Assert.Equal(GameResult.OWins, rules.CheckResult(board));

        var (rules2, board2) = Position("e2", ["b3", "a2", "c1"], hareToMove: false, stalls: 9);
        rules2.ExecuteMove(board2, At("b3"), At("c3"), Hounds); // forward resets the count
        Assert.Equal(0, HareAndHoundsRules.Stalls(board2));
        Assert.Equal(GameResult.InProgress, rules2.CheckResult(board2));
    }

    [Fact]
    public void PerfectHounds_WinFromTheStart()
    {
        var (_, board) = NewGame();
        Assert.True(HareAndHoundsRules.Value(board, Hounds) > 0);
    }

    [Theory]
    [InlineData(Difficulty.Easy)]
    [InlineData(Difficulty.Hard)]
    public void HardHounds_AlwaysCatchTheHare(Difficulty hare)
    {
        for (int game = 0; game < 4; game++)
        {
            var rules = new HareAndHoundsRules(new Random(game));
            var board = new Board(new BoardConfiguration(N, N));
            rules.InitializeBoard(board);
            for (int i = 0; i < 300 && rules.CheckResult(board) == GameResult.InProgress; i++)
            {
                var p = HareAndHoundsRules.ToMove(board);
                int m = rules.ChooseAiMove(board, p, p == Hounds ? Difficulty.Hard : hare)!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
            }
            Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        }
    }

    [Fact]
    public void HardHare_EscapesSloppyHounds()
    {
        int escapes = 0;
        for (int game = 0; game < 6; game++)
        {
            var rules = new HareAndHoundsRules(new Random(game));
            var board = new Board(new BoardConfiguration(N, N));
            rules.InitializeBoard(board);
            for (int i = 0; i < 300 && rules.CheckResult(board) == GameResult.InProgress; i++)
            {
                var p = HareAndHoundsRules.ToMove(board);
                int m = rules.ChooseAiMove(board, p, p == Hounds ? Difficulty.Easy : Difficulty.Hard)!.Value;
                rules.ExecuteMove(board, m / 10000 - 1, m % 10000, p);
            }
            if (rules.CheckResult(board) == GameResult.OWins) escapes++;
        }
        Assert.True(escapes >= 4, $"the hare escaped {escapes} of 6");
    }

    [Fact]
    public async Task Engine_Computers_PlayToAnEnd_AndReplayTheSame()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new HareAndHoundsRules(new Random(2))], Mock.Of<ILogger<GameEngine>>());
        var config = new BoardConfiguration(N, N);
        await engine.StartGame(GameType.HareAndHounds, GameMode.CvC, Difficulty.Medium, config);
        for (int i = 0; i < 400 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, engine.Result);

        var final = engine.Board.Clone();
        await engine.RestoreGame(GameType.HareAndHounds, GameMode.CvC, Difficulty.Medium, config, engine.MoveHistory.ToList());
        Assert.Equal(final.Cells, engine.Board.Cells);
    }

    [Fact]
    public void CellLabels()
    {
        Assert.Equal("e2, the hare", CellDescription.Describe(GameType.HareAndHounds, At("e2"), N, Hare, PieceType.King));
        Assert.Equal("b3, a hound", CellDescription.Describe(GameType.HareAndHounds, At("b3"), N, Hounds, PieceType.Pawn));
        Assert.Equal("Not a point", CellDescription.Describe(GameType.HareAndHounds, At("a3"), N, Player.None, PieceType.None));
        Assert.Equal("Hare to move", CellDescription.Describe(GameType.HareAndHounds, HareAndHoundsRules.TurnCell, N, Player.None, PieceType.None, 1));
    }
}
