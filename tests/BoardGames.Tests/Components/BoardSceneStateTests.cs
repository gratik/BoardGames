using System.Text.Json;
using BoardGames.App.Components.Game.Rendering;
using BoardGames.App.Core.Interfaces;

using BoardGames.Tests.Core;

namespace BoardGames.Tests.Components;

public class BoardSceneStateTests
{
    private static Mock<IGameEngine> Engine(IGameRules rules, Board board, GameMode mode, Player current, GameResult result = GameResult.InProgress)
    {
        var mock = new Mock<IGameEngine>();
        mock.Setup(e => e.Board).Returns(board);
        mock.Setup(e => e.Rules).Returns(rules);
        mock.Setup(e => e.GameType).Returns(rules.Type);
        mock.Setup(e => e.Mode).Returns(mode);
        mock.Setup(e => e.CurrentPlayer).Returns(current);
        mock.Setup(e => e.Result).Returns(result);
        return mock;
    }

    [Fact]
    public void Battleship_HidesOpponentFleet_FromTheBrowser()
    {
        var rules = new BattleshipRules();
        var board = BattleshipTests.FleetsPlaced(rules);
        var engine = Engine(rules, board, GameMode.PvP, Player.X);

        var state = BoardSceneState.Build(engine.Object, new(), [], null);

        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == Player.O)
            {
                Assert.Equal(0, state.Owners[i]);
                Assert.Equal(string.Empty, state.Pieces[i]);
            }
        }
        Assert.Contains("Carrier", state.Pieces); // own fleet is still shown
    }

    [Theory]
    [InlineData(GameMode.PvC, Player.X, GameResult.InProgress, false)] // you crack the computer's code
    [InlineData(GameMode.PvC, Player.O, GameResult.InProgress, true)]  // you set the code: you see it
    [InlineData(GameMode.CvC, Player.X, GameResult.InProgress, false)] // spectators wait for the reveal
    [InlineData(GameMode.PvC, Player.X, GameResult.OWins, true)]       // revealed when the game ends
    public void CodeBreaker_SecretCode_IsOnlyShownToTheCodeMaker(GameMode mode, Player humanSide, GameResult result, bool visible)
    {
        var rules = new CodeBreakerRules();
        var board = new Board(new BoardConfiguration(11, 3));
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, CodeBreakerRules.EncodedMoveBase + 0, CodeBreakerRules.LockCell, Player.O);
        var engine = Engine(rules, board, mode, Player.X, result);
        engine.Setup(e => e.HumanSide).Returns(humanSide);

        var state = BoardSceneState.Build(engine.Object, new(), [], null);

        for (int i = PieceVisibility.CodeBreakerSecretStart; i < PieceVisibility.CodeBreakerSecretStart + 4; i++)
            Assert.Equal(visible, state.Pieces[i] != string.Empty);
    }

    [Fact]
    public void Battleship_PvC_ShowsTheHumansFleet_EvenOnTheComputersTurn()
    {
        var rules = new BattleshipRules();
        var board = BattleshipTests.FleetsPlaced(rules);
        var engine = Engine(rules, board, GameMode.PvC, Player.O); // computer (O) to move
        engine.Setup(e => e.HumanSide).Returns(Player.X);

        var state = BoardSceneState.Build(engine.Object, new(), [], null);

        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == Player.X) Assert.NotEqual(string.Empty, state.Pieces[i]);
            if (board[i] == Player.O) Assert.Equal(string.Empty, state.Pieces[i]);
        }
    }

    [Fact]
    public void Heatmap_NormalisesScores_AndSkipsOccupiedCells()
    {
        var rules = new TicTacToeRules();
        var board = new Board();
        board.MakeMove(4, Player.X, PieceType.Mark);
        var engine = Engine(rules, board, GameMode.PvC, Player.X);
        var view = new BoardSceneState.ViewOptions
        {
            AiEvaluations = [new(0, 10), new(1, 0), new(4, 99), new(2, 5, "Fork")],
        };

        var state = BoardSceneState.Build(engine.Object, view, [], null);

        Assert.DoesNotContain(state.Heat, h => h.Index == 4);
        Assert.Equal(1.0, state.Heat.Single(h => h.Index == 0).T);
        Assert.Equal(0.0, state.Heat.Single(h => h.Index == 1).T);
        Assert.Equal("Fork", state.Heat.Single(h => h.Index == 2).Label);
    }

    [Fact]
    public void ToJson_UsesCamelCase_ForTheJavaScriptRenderer()
    {
        var engine = Engine(new TicTacToeRules(), new Board(), GameMode.PvP, Player.X);
        var json = BoardSceneState.Build(engine.Object, new() { ValidDestinations = [3], HoveredValidDestinations = [1, 3] }, [0, 1], null).ToJson();

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.Equal("TicTacToe", root.GetProperty("game").GetString());
        Assert.Equal(9, root.GetProperty("owners").GetArrayLength());
        Assert.Equal("[1,3]", root.GetProperty("validDestinations").GetRawText());
        Assert.Equal(1, root.GetProperty("currentPlayer").GetInt32());
    }
}
