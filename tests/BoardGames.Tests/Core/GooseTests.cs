using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

/// <summary>The Game of Goose.</summary>
public class GooseTests
{
    private const int N = GooseRules.BoardDimension;
    private static BoardConfiguration Config(int players = 2) => new(N, N) { Players = players };
    private static int Roll(int d1, int d2) => GooseRules.RollFrom + d1 * 10 + d2;

    private static (GooseRules Rules, Board Board) NewGame(int players = 2)
    {
        var rules = new GooseRules(new Random(1));
        var board = new Board(Config(players));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>Moves <paramref name="p"/> to <paramref name="square"/> directly (setting up a position).</summary>
    private static void Put(Board board, Player p, int square)
    {
        int bit = 1 << ((int)p - 1);
        for (int s = 0; s <= 63; s++)
        {
            int cell = GooseRules.CellOf(s), mask = board.GetCount(cell) & ~bit;
            if (s == square) mask |= bit;
            if (mask == 0) board.UndoMove(cell);
            else { board.MakeMove(cell, Player.X, PieceType.Pawn); board.SetCount(cell, mask); }
        }
    }

    private static void Play(GooseRules rules, Board board, Player p, int d1, int d2)
    {
        int start = GooseRules.SquareOf(board, p);
        rules.ExecuteMove(board, Roll(d1, d2), GooseRules.CellOf(GooseRules.Destination(start, d1, d2)), p);
    }

    [Fact]
    public void Spiral_Covers64Cells_InEightColumns()
    {
        var cells = Enumerable.Range(0, 64).Select(GooseRules.CellOf).ToList();
        Assert.Equal(64, cells.Distinct().Count());
        Assert.All(cells, c => Assert.True(c % N < 8 && c / N < 8));
        Assert.Equal(7 * N, GooseRules.CellOf(0)); // bottom-left corner
        for (int s = 1; s <= 63; s++)
        {
            int a = GooseRules.CellOf(s - 1), b = GooseRules.CellOf(s);
            Assert.Equal(1, Math.Abs(a / N - b / N) + Math.Abs(a % N - b % N)); // each square touches the last
        }
        Assert.Equal(8, BoardShape.Columns(GameType.Goose, N));
    }

    [Fact]
    public void NewGame_EveryoneOnTheStart_XRollsFirst()
    {
        var (rules, board) = NewGame(4);
        Assert.Equal(4, GooseRules.PlayersOn(board, 0).Count);
        Assert.Equal([-1], rules.GetAvailableMoves(board, Player.X));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
        Assert.Equal(Player.P4, board[GooseRules.StatusCell(Player.P4)]); // in the game, free to roll
        Assert.Equal(Player.None, board[GooseRules.StatusCell(Player.P5)]); // not playing
    }

    [Theory]
    [InlineData(6, 3, 26)]
    [InlineData(4, 5, 53)]
    [InlineData(2, 3, 10)] // 5 is a goose: on another 5
    public void FirstThrows(int d1, int d2, int expected)
    {
        Assert.Equal(expected, GooseRules.Destination(0, d1, d2));
    }

    [Fact]
    public void Geese_ChainOn_ByTheSameThrow()
    {
        // From 5, a 9 lands on goose after goose, then 68 counts back to 58, death.
        Assert.Equal([14, 23, 32, 41, 50, 59, 58, 0], GooseRules.Journey(5, 4, 5).Select(s => s.Square));
        Assert.Equal(22, GooseRules.Destination(10, 2, 2)); // 14 and 18 are geese
    }

    [Fact]
    public void Bridge_Maze_AndDeath()
    {
        Assert.Equal(12, GooseRules.Destination(2, 1, 3));
        Assert.Equal(30, GooseRules.Destination(39, 1, 2));
        Assert.Equal(0, GooseRules.Destination(55, 1, 2));
    }

    [Fact]
    public void SixtyThree_NeedsTheExactThrow_TheRestCountsBack()
    {
        Assert.Equal(63, GooseRules.Destination(60, 1, 2));
        Assert.Equal(61, GooseRules.Destination(60, 2, 3)); // 65 → back to 61
        Assert.Equal(56, GooseRules.Destination(60, 4, 6)); // 70: 7 too many, back to 56
    }

    [Fact]
    public void TheInn_CostsATurn()
    {
        var (rules, board) = NewGame(2);
        Put(board, Player.X, 16);
        Play(rules, board, Player.X, 1, 2); // 19, the inn
        Assert.Equal(Player.O, GooseRules.Roller(board));
        var before = board.Clone();
        Play(rules, board, Player.O, 1, 1);
        Assert.Equal(Player.O, GooseRules.Roller(board)); // X misses this turn
        Assert.EndsWith("; X misses a turn", rules.Describe(before, board, Roll(1, 1), 0, Player.O));
        Play(rules, board, Player.O, 1, 1);
        Assert.Equal(Player.X, GooseRules.Roller(board));
    }

    [Fact]
    public void TheWell_HoldsYou_UntilSomeoneElseFallsIn()
    {
        var (rules, board) = NewGame(3);
        Put(board, Player.X, 28);
        Put(board, Player.O, 2);
        Put(board, Player.P3, 29);
        Play(rules, board, Player.X, 1, 2); // 31, the well
        Assert.Equal(GooseRules.Waiting, GooseRules.Status(board, Player.X));
        Play(rules, board, Player.O, 1, 1);
        Play(rules, board, Player.P3, 1, 1); // 31: P3 falls in, X is freed
        Assert.Equal(0, GooseRules.Status(board, Player.X));
        Assert.Equal(GooseRules.Waiting, GooseRules.Status(board, Player.P3));
        Assert.Equal(Player.X, GooseRules.Roller(board));
    }

    [Fact]
    public void IfEveryoneIsStuck_TheNextClimbsOut()
    {
        var (rules, board) = NewGame(2);
        Put(board, Player.X, 49);
        Put(board, Player.O, 28);
        Play(rules, board, Player.X, 1, 2); // 52, the prison
        Play(rules, board, Player.O, 1, 2); // 31, the well: nobody is left to free anyone
        Assert.Equal(Player.X, GooseRules.Roller(board));
        Assert.Equal(0, GooseRules.Status(board, Player.X));
    }

    [Fact]
    public void LandingOn63_Wins()
    {
        var (rules, board) = NewGame(3);
        Put(board, Player.X, 60);
        Play(rules, board, Player.X, 1, 2);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void Notation_TellsTheJourney()
    {
        var (rules, board) = NewGame();
        Assert.Equal("Rolled 6+3: start → 26 (first throw of 9)", Describe(rules, board, 6, 3));
        Put(board, Player.X, 10);
        Assert.Equal("Rolled 2+2: 10 → 14, goose → 18, goose → 22", Describe(rules, board, 2, 2));
        Put(board, Player.X, 2);
        Assert.Equal("Rolled 1+3: 2 → 6, bridge → 12", Describe(rules, board, 1, 3));
        Put(board, Player.X, 16);
        Assert.Equal("Rolled 1+2: 16 → 19 (the inn: miss a turn)", Describe(rules, board, 1, 2));
    }

    private static string? Describe(GooseRules rules, Board board, int d1, int d2)
    {
        var after = board.Clone();
        Play(rules, after, Player.X, d1, d2);
        return rules.Describe(board, after, Roll(d1, d2), 0, Player.X);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(6)]
    public async Task Engine_Computers_PlayToAWin_AndReplayTheSame(int players)
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new GooseRules(new Random(players))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.Goose, GameMode.CvC, Difficulty.Medium, Config(players));
        for (int i = 0; i < 4000 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();
        Assert.NotEqual(GameResult.InProgress, engine.Result);

        var final = engine.Board.Clone();
        await engine.RestoreGame(GameType.Goose, GameMode.CvC, Difficulty.Medium, Config(players), engine.MoveHistory.ToList());
        Assert.Equal(Enumerable.Range(0, N * N).Select(final.GetCount), Enumerable.Range(0, N * N).Select(engine.Board.GetCount));
    }

    [Fact]
    public void CellLabels_NameTheSquaresAndTheTurnRow()
    {
        Assert.Equal("Square 19, the inn, X and player 3", CellDescription.Describe(GameType.Goose, GooseRules.CellOf(19), N, Player.X, PieceType.Pawn, 0b101));
        Assert.Equal("Square 9, goose, empty", CellDescription.Describe(GameType.Goose, GooseRules.CellOf(9), N, Player.None, PieceType.None));
        Assert.Equal("Dice, O rolled 6 and 3", CellDescription.Describe(GameType.Goose, GooseRules.DiceCell, N, Player.O, PieceType.Hit, 63));
        Assert.Equal("Not in play", CellDescription.Describe(GameType.Goose, GooseRules.StatusCell(Player.P3), N, Player.None, PieceType.None));
        Assert.Equal("O: waiting to be freed", CellDescription.Describe(GameType.Goose, GooseRules.StatusCell(Player.O), N, Player.O, PieceType.Mark, GooseRules.Waiting));
    }
}
