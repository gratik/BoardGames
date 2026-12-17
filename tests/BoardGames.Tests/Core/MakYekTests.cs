using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

/// <summary>Mak-yek: Hasami Shogi's engine on 8×8 with single-piece flanking and intervention.</summary>
public class MakYekTests
{
    private static int Sq(int row, int col) => MakYekRules.Cell(row, col);

    private static Board Empty(Player toMove = Player.X)
    {
        var board = new Board(new BoardConfiguration(MakYekRules.Size, MakYekRules.Size));
        board.SetCount(SandwichRules.TurnCell, toMove == Player.O ? 1 : 0);
        return board;
    }

    private static Board With(Board board, Player p, params int[] cells)
    {
        foreach (var c in cells) board.MakeMove(c, p, PieceType.Pawn);
        return board;
    }

    [Fact]
    public void TheStart_HasSixteenEach_OnTheFirstAndThirdRows()
    {
        var board = Empty();
        new MakYekRules().InitializeBoard(board);
        Assert.Equal(16, SandwichRules.Pieces(board, Player.X));
        Assert.Equal(16, SandwichRules.Pieces(board, Player.O));
        Assert.All(Enumerable.Range(0, 8), c =>
        {
            Assert.Equal(Player.X, board[Sq(7, c)]);
            Assert.Equal(Player.X, board[Sq(5, c)]);
            Assert.Equal(Player.None, board[Sq(6, c)]);
            Assert.Equal(Player.O, board[Sq(0, c)]);
            Assert.Equal(Player.O, board[Sq(2, c)]);
        });
    }

    [Fact]
    public void FlankingOne_TakesIt()
    {
        var board = With(With(Empty(), Player.X, Sq(4, 0), Sq(4, 3)), Player.O, Sq(4, 2), Sq(0, 7));
        new MakYekRules().ExecuteMove(board, Sq(4, 0), Sq(4, 1), Player.X);
        Assert.Equal(Player.None, board[Sq(4, 2)]);
    }

    [Fact]
    public void ALineOfTwo_IsSafe()
    {
        var board = With(With(Empty(), Player.X, Sq(4, 0), Sq(4, 4)), Player.O, Sq(4, 2), Sq(4, 3), Sq(0, 7));
        new MakYekRules().ExecuteMove(board, Sq(4, 0), Sq(4, 1), Player.X);
        Assert.Equal(Player.O, board[Sq(4, 2)]);
        Assert.Equal(Player.O, board[Sq(4, 3)]);
    }

    [Fact]
    public void SteppingInBetweenTwo_TakesBoth()
    {
        var board = With(With(Empty(), Player.X, Sq(7, 4)), Player.O, Sq(3, 3), Sq(3, 5), Sq(0, 0));
        new MakYekRules().ExecuteMove(board, Sq(7, 4), Sq(3, 4), Player.X);
        Assert.Equal(Player.None, board[Sq(3, 3)]);
        Assert.Equal(Player.None, board[Sq(3, 5)]);
        Assert.Equal(Player.X, board[Sq(3, 4)]);
    }

    [Fact]
    public void NoCornerCaptures()
    {
        var board = With(With(Empty(), Player.X, Sq(1, 0), Sq(3, 1)), Player.O, Sq(0, 0), Sq(5, 5));
        new MakYekRules().ExecuteMove(board, Sq(3, 1), Sq(0, 1), Player.X);
        Assert.Equal(Player.O, board[Sq(0, 0)]);
    }

    [Fact]
    public void TakingTheLastPiece_Wins_EvenWithOneLeft()
    {
        var rules = new MakYekRules();
        var board = With(With(Empty(), Player.X, Sq(4, 0), Sq(4, 3)), Player.O, Sq(4, 2));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        rules.ExecuteMove(board, Sq(4, 0), Sq(4, 1), Player.X);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
    }

    [Fact]
    public void HasamiShogi_KeepsItsOwnRules()
    {
        // A line of two is taken in Hasami Shogi, and moving in between two enemies is safe there.
        var board = new Board(new BoardConfiguration(HasamiShogiRules.Size, HasamiShogiRules.Size));
        foreach (var c in new[] { HasamiShogiRules.Cell(4, 0), HasamiShogiRules.Cell(4, 4), HasamiShogiRules.Cell(8, 4) }) board.MakeMove(c, Player.X, PieceType.Pawn);
        foreach (var c in new[] { HasamiShogiRules.Cell(4, 2), HasamiShogiRules.Cell(4, 3), HasamiShogiRules.Cell(6, 3), HasamiShogiRules.Cell(6, 5), HasamiShogiRules.Cell(0, 8) }) board.MakeMove(c, Player.O, PieceType.Pawn);
        var rules = new HasamiShogiRules();
        rules.ExecuteMove(board, HasamiShogiRules.Cell(4, 0), HasamiShogiRules.Cell(4, 1), Player.X);
        Assert.Equal(Player.None, board[HasamiShogiRules.Cell(4, 2)]);
        Assert.Equal(Player.None, board[HasamiShogiRules.Cell(4, 3)]);
    }

    [Fact]
    public async Task Computers_PlayAGameToTheEnd()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new MakYekRules(new Random(3))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.MakYek, GameMode.CvC, Difficulty.Easy, new BoardConfiguration(MakYekRules.Size, MakYekRules.Size));
        for (int i = 0; i < 2000 && engine.Result == GameResult.InProgress; i++) await engine.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, engine.Result);
    }

    [Fact]
    public void TheComputer_ComesForward_InsteadOfWaitingAtHome()
    {
        // Left alone, both computers used to shuffle on their own rows until the quiet-move limit.
        var rules = new MakYekRules(new Random(1));
        var board = new Board(new BoardConfiguration(MakYekRules.Size, MakYekRules.Size));
        rules.InitializeBoard(board);
        var mover = Player.X;
        int forward = 0;
        for (int i = 0; i < 10; i++)
        {
            int m = rules.ChooseAiMove(board, mover, Difficulty.Medium)!.Value;
            int from = m / 10000 - 1, to = m % 10000;
            int rows = from / MakYekRules.Size - to / MakYekRules.Size; // X comes up the board, O down it
            if (mover == Player.O) rows = -rows;
            if (rows > 0) forward++;
            rules.ExecuteMove(board, from, to, mover);
            mover = mover == Player.X ? Player.O : Player.X;
        }
        Assert.True(forward >= 7, $"only {forward} of the first 10 moves came forward");
    }
}
