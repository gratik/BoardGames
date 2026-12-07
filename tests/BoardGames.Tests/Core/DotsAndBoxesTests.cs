using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

public class DotsAndBoxesTests
{
    private const int N = DotsAndBoxesRules.BoardDimension; // 11
    private static int Cell(int r, int c) => r * N + c;
    private static Board NewBoard() => new(new BoardConfiguration(N, N));

    private static GameEngine CreateEngine(int seed = 4)
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        return new GameEngine(ai, [new TicTacToeRules(), new DotsAndBoxesRules(new Random(seed))], Mock.Of<ILogger<GameEngine>>());
    }

    [Fact]
    public void Grid_Has60Lines_And25Boxes()
    {
        Assert.Equal(60, DotsAndBoxesRules.AllLines().Count());
        Assert.Equal(25, DotsAndBoxesRules.AllBoxes().Count());
        Assert.Equal(60, new DotsAndBoxesRules().GetValidDestinations(NewBoard(), -1, Player.X).Count);
    }

    [Fact]
    public void FourthSide_ClaimsTheBox_AndGivesAnotherTurn()
    {
        var rules = new DotsAndBoxesRules();
        var board = NewBoard();
        int box = Cell(1, 1);
        rules.ExecuteMove(board, -1, Cell(0, 1), Player.X);
        rules.ExecuteMove(board, -1, Cell(1, 0), Player.O);
        rules.ExecuteMove(board, -1, Cell(1, 2), Player.X);
        Assert.Equal(Player.None, board[box]);

        rules.ExecuteMove(board, -1, Cell(2, 1), Player.O);
        Assert.Equal(Player.O, board[box]);
        Assert.Empty(rules.GetValidDestinations(board, -1, Player.X)); // O goes again
        Assert.NotEmpty(rules.GetValidDestinations(board, -1, Player.O));
        Assert.NotNull(rules.DescribePhase(board, Player.O));
    }

    [Fact]
    public void OneLine_CanCloseTwoBoxes()
    {
        var rules = new DotsAndBoxesRules();
        var board = NewBoard();
        // Two boxes side by side, (1,1) and (1,3), sharing the vertical line (1,2).
        foreach (var l in new[] { Cell(0, 1), Cell(2, 1), Cell(1, 0), Cell(0, 3), Cell(2, 3), Cell(1, 4) })
            board.MakeMove(l, Player.X, PieceType.Mark);

        rules.ExecuteMove(board, -1, Cell(1, 2), Player.O);
        Assert.Equal(2, DotsAndBoxesRules.Score(board, Player.O));
    }

    [Fact]
    public void Computer_TakesAFreeBox_AndOtherwiseAvoidsAThirdSide()
    {
        var rules = new DotsAndBoxesRules(new Random(3));
        var board = NewBoard();
        foreach (var l in new[] { Cell(0, 1), Cell(1, 0), Cell(1, 2) })
            board.MakeMove(l, Player.X, PieceType.Mark);
        Assert.Equal(Cell(2, 1), rules.ChooseAiMove(board, Player.O, Difficulty.Medium)!.Value % 10000);

        var quiet = NewBoard();
        quiet.MakeMove(Cell(0, 1), Player.X, PieceType.Mark);
        quiet.MakeMove(Cell(1, 0), Player.X, PieceType.Mark);
        for (int i = 0; i < 30; i++)
        {
            int line = rules.ChooseAiMove(quiet, Player.O, Difficulty.Hard)!.Value % 10000;
            Assert.NotEqual(Cell(1, 2), line); // would be box (1,1)'s third side
            Assert.NotEqual(Cell(2, 1), line);
        }
    }

    [Fact]
    public async Task Engine_FullGame_ScoresAll25Boxes()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.DotsAndBoxes, GameMode.CvC, Difficulty.Hard, new BoardConfiguration(N, N));
        for (int i = 0; i < 61 && engine.Result == GameResult.InProgress; i++)
            await engine.TriggerAiMove();

        Assert.NotEqual(GameResult.InProgress, engine.Result);
        Assert.Equal(25, DotsAndBoxesRules.Score(engine.Board, Player.X) + DotsAndBoxesRules.Score(engine.Board, Player.O));
        Assert.Equal(60, engine.MoveHistory.Count);
    }

    [Fact]
    public async Task Engine_HardBeatsEasy()
    {
        int hardWins = 0;
        for (int game = 0; game < 4; game++)
        {
            var engine = CreateEngine(seed: game);
            await engine.StartGame(GameType.DotsAndBoxes, GameMode.PvP, Difficulty.Easy, new BoardConfiguration(N, N));
            var hardSide = game % 2 == 0 ? Player.X : Player.O;
            var rules = (IAiMoveProvider)engine.Rules;
            while (engine.Result == GameResult.InProgress)
            {
                var d = engine.CurrentPlayer == hardSide ? Difficulty.Hard : Difficulty.Easy;
                await engine.HumanMove(-1, rules.ChooseAiMove(engine.Board, engine.CurrentPlayer, d)!.Value % 10000);
            }
            if (engine.Result == (hardSide == Player.X ? GameResult.XWins : GameResult.OWins)) hardWins++;
        }
        Assert.True(hardWins >= 3, $"Hard won {hardWins} of 4");
    }
}
