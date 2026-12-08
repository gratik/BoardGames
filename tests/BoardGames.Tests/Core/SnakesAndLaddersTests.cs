using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace BoardGames.Tests.Core;

public class SnakesAndLaddersTests
{
    private const int Size = SnakesAndLaddersRules.BoardDimension;
    private static BoardConfiguration Config(int players = 2) => new(Size, Size) { Players = players };
    private static int Roll(int die) => SnakesAndLaddersRules.RollFrom + die;

    private static (SnakesAndLaddersRules Rules, Board Board) NewGame(int players = 2)
    {
        var rules = new SnakesAndLaddersRules(new Random(1));
        var board = new Board(Config(players));
        rules.InitializeBoard(board);
        return (rules, board);
    }

    /// <summary>Rolls <paramref name="die"/> for <paramref name="who"/>, through the same checks the engine makes.</summary>
    private static void Play(SnakesAndLaddersRules rules, Board board, Player who, int die)
    {
        int to = rules.GetValidDestinations(board, Roll(die), who).Single();
        rules.ExecuteMove(board, Roll(die), to, who);
    }

    /// <summary>Puts <paramref name="who"/> on <paramref name="square"/> by rolling from the start.</summary>
    private static void PlaceOn(SnakesAndLaddersRules rules, Board board, Player who, int square)
    {
        while (SnakesAndLaddersRules.SquareOf(board, who) is var at && at != square)
        {
            // The largest roll that lands on a plain square without passing the target.
            int die = Enumerable.Range(1, 6).Reverse().First(d => at + d <= square
                && !SnakesAndLaddersRules.Snakes.ContainsKey(at + d) && !SnakesAndLaddersRules.Ladders.ContainsKey(at + d));
            Play(rules, board, who, die);
        }
    }

    [Fact]
    public void Squares_WindUpFromTheBottomLeft()
    {
        Assert.Equal(90, SnakesAndLaddersRules.CellOf(1));   // bottom-left
        Assert.Equal(99, SnakesAndLaddersRules.CellOf(10));  // bottom-right
        Assert.Equal(89, SnakesAndLaddersRules.CellOf(11));  // row 2 comes back from the right
        Assert.Equal(80, SnakesAndLaddersRules.CellOf(20));
        Assert.Equal(0, SnakesAndLaddersRules.CellOf(100));  // top-left
        for (int s = 1; s <= 100; s++) Assert.Equal(s, SnakesAndLaddersRules.SquareOf(SnakesAndLaddersRules.CellOf(s)));
    }

    [Fact]
    public void Start_EveryoneIsOffTheBoard_AndHasARoll()
    {
        var (rules, board) = NewGame(4);
        Assert.All(Enumerable.Range(0, 100), c => Assert.Equal(Player.None, board[c]));
        foreach (var p in PlayerTurns.InPlay(4))
        {
            Assert.Equal(0, SnakesAndLaddersRules.SquareOf(board, p));
            Assert.Equal([-1], rules.GetAvailableMoves(board, p));
            Assert.Equal([SnakesAndLaddersRules.CellOf(1)], rules.GetValidDestinations(board, -1, p));
        }
        Assert.Empty(rules.GetAvailableMoves(board, Player.P5)); // not in a four-player game
    }

    [Fact]
    public void Roll_MovesTheToken_AndLaddersAndSnakesApply()
    {
        var (rules, board) = NewGame();
        Play(rules, board, Player.X, 2);
        Assert.Equal(2, SnakesAndLaddersRules.SquareOf(board, Player.X));
        Play(rules, board, Player.X, 1); // 3 is the foot of a ladder
        Assert.Equal(22, SnakesAndLaddersRules.SquareOf(board, Player.X));
        Play(rules, board, Player.X, 3); // 25 is a snake's head
        Assert.Equal(6, SnakesAndLaddersRules.SquareOf(board, Player.X));
    }

    [Fact]
    public void Tokens_ShareSquares()
    {
        var (rules, board) = NewGame(3);
        Play(rules, board, Player.X, 4);
        Play(rules, board, Player.O, 4);
        Play(rules, board, Player.P3, 4);
        int cell = SnakesAndLaddersRules.CellOf(4);
        Assert.Equal([Player.X, Player.O, Player.P3], SnakesAndLaddersRules.PlayersOn(board, cell));
        Play(rules, board, Player.O, 1);
        Assert.Equal([Player.X, Player.P3], SnakesAndLaddersRules.PlayersOn(board, cell));
        Assert.Equal(Player.X, board[cell]);
        Assert.Equal("Square 4, X and player 3 tokens",
            CellDescription.Describe(GameType.SnakesAndLadders, cell, Size, board[cell], board.GetPiece(cell), board.GetCount(cell)));
    }

    [Fact]
    public void Finish_NeedsAnExactRoll()
    {
        var (rules, board) = NewGame();
        PlaceOn(rules, board, Player.X, 96);
        Play(rules, board, Player.X, 5); // would pass 100
        Assert.Equal(96, SnakesAndLaddersRules.SquareOf(board, Player.X));
        Assert.Equal(GameResult.InProgress, rules.CheckResult(board));
        Play(rules, board, Player.X, 4);
        Assert.Equal(GameResult.XWins, rules.CheckResult(board));
        Assert.Empty(rules.GetAvailableMoves(board, Player.O));
    }

    [Fact]
    public void Notation_DescribesTheRoll()
    {
        var (rules, board) = NewGame();
        var before = board.Clone();
        Play(rules, board, Player.X, 3);
        Assert.Equal("Rolled 3: start → 3, ladder up to 22", MoveNotation.Describe(rules, before, board, Roll(3), SnakesAndLaddersRules.CellOf(22), Player.X));
        before = board.Clone();
        Play(rules, board, Player.X, 2);
        Assert.Equal("Rolled 2: 22 → 24", MoveNotation.Describe(rules, before, board, Roll(2), SnakesAndLaddersRules.CellOf(24), Player.X));
    }

    [Fact]
    public void Actions_OfferARollOnTheToken()
    {
        var (rules, board) = NewGame();
        var roll = Assert.Single(rules.GetActions(board, Player.X));
        Assert.True(SnakesAndLaddersRules.IsRoll(roll.From));
        Assert.Equal(SnakesAndLaddersRules.CellOf(1), roll.Cell);
        Assert.Contains(roll.To, rules.GetValidDestinations(board, roll.From, Player.X));
        Assert.Throws<ArgumentException>(() => rules.ExecuteMove(board, -1, roll.To, Player.X));
    }

    [Fact]
    public async Task Engine_FourComputers_PlayInTurn_ToAWin_AndReplayTheSame()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new SnakesAndLaddersRules(new Random(5))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.SnakesAndLadders, GameMode.CvC, Difficulty.Easy, Config(4));

        var expected = Player.X;
        for (int i = 0; i < 3000 && engine.Result == GameResult.InProgress; i++)
        {
            Assert.Equal(expected, engine.CurrentPlayer);
            await engine.TriggerAiMove();
            expected = expected.Next(4);
        }

        Assert.True(engine.Result.IsWin());
        var winner = engine.Result.Winner();
        Assert.Equal(100, SnakesAndLaddersRules.SquareOf(engine.Board, winner));

        var history = engine.MoveHistory.ToList();
        await engine.RestoreGame(GameType.SnakesAndLadders, GameMode.CvC, Difficulty.Easy, Config(4), history);
        Assert.Equal(winner, engine.Result.Winner());
    }
}
