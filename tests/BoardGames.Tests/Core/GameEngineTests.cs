using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Moq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Strategies;

namespace BoardGames.Tests.Core;

public class GameEngineTests
{
    private GameEngine CreateEngine(Difficulty difficulty = Difficulty.Hard)
    {
        var strategies = new IAiStrategy[]
        {
            new RandomStrategy(),
            new WeightedStrategy(),
            new MinimaxStrategy()
        };
        var rulesets = new IGameRules[]
        {
            new TicTacToeRules(),
            new DraughtsRules(),
            new TakeTheBrainRules()
        };
        var ai = new AiPlayer(strategies);
        var logger = Mock.Of<ILogger<GameEngine>>();
        return new GameEngine(ai, rulesets, logger);
    }

    [Fact]
    public async Task StartGame_ResetsBoard_AndSetsCurrentPlayerX()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.TicTacToe, GameMode.PvP, Difficulty.Easy, BoardConfiguration.Default);
        Assert.Equal(Player.X, engine.CurrentPlayer);
        Assert.Equal(GameResult.InProgress, engine.Result);
        Assert.All(engine.Board.Cells, c => Assert.Equal(Player.None, c));
    }

    [Fact]
    public async Task StartGame_RaisesGameStateChanged()
    {
        var engine = CreateEngine();
        bool raised = false;
        engine.GameStateChanged += () =>
        {
            raised = true;
            return Task.CompletedTask;
        };
        await engine.StartGame(GameType.TicTacToe, GameMode.PvP, Difficulty.Easy, BoardConfiguration.Default);
        Assert.True(raised);
    }

    [Fact]
    public async Task HumanMove_PlacesCurrentPlayer_AndSwitchesTurn()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.TicTacToe, GameMode.PvP, Difficulty.Easy, BoardConfiguration.Default);
        await engine.HumanMove(-1, 0);
        Assert.Equal(Player.X, engine.Board[0]);
        Assert.Equal(Player.O, engine.CurrentPlayer);
    }

    [Fact]
    public async Task HumanMove_DoesNothing_OnOccupiedCell()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.TicTacToe, GameMode.PvP, Difficulty.Easy, BoardConfiguration.Default);
        await engine.HumanMove(-1, 0);
        var playerBefore = engine.CurrentPlayer;
        await engine.HumanMove(-1, 0); // occupied
        Assert.Equal(playerBefore, engine.CurrentPlayer);
    }

    [Fact]
    public async Task HumanMove_DoesNothing_WhenGameOver()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.TicTacToe, GameMode.PvP, Difficulty.Easy, BoardConfiguration.Default);
        // Force X win
        await engine.HumanMove(-1, 0); await engine.HumanMove(-1, 3);
        await engine.HumanMove(-1, 1); await engine.HumanMove(-1, 4);
        await engine.HumanMove(-1, 2); // X wins top row

        Assert.Equal(GameResult.XWins, engine.Result);
        await engine.HumanMove(-1, 5); // should no-op
        Assert.Equal(Player.None, engine.Board[5]);
    }

    [Fact]
    public async Task HumanMove_RaisesGameStateChanged()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.TicTacToe, GameMode.PvP, Difficulty.Easy, BoardConfiguration.Default);
        int count = 0;
        engine.GameStateChanged += () =>
        {
            count++;
            return Task.CompletedTask;
        };
        await engine.HumanMove(-1, 0);
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task TriggerAiMove_PlacesMove_ForCurrentPlayer()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.TicTacToe, GameMode.PvC, Difficulty.Hard, BoardConfiguration.Default);
        await engine.TriggerAiMove(); // AI plays as X first
        Assert.NotEqual(Player.None, engine.Board.Cells.First(c => c != Player.None));
    }

    [Fact]
    public async Task TriggerAiMove_DoesNothing_WhenGameOver()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.TicTacToe, GameMode.PvP, Difficulty.Easy, BoardConfiguration.Default);
        await engine.HumanMove(-1, 0); await engine.HumanMove(-1, 3);
        await engine.HumanMove(-1, 1); await engine.HumanMove(-1, 4);
        await engine.HumanMove(-1, 2); // X wins

        var boardSnapshot = engine.Board.Cells.ToArray();
        await engine.TriggerAiMove(); // should no-op
        Assert.Equal(boardSnapshot, engine.Board.Cells);
    }

    [Fact]
    public async Task StartGame_SetsCorrectModeAndDifficulty()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.TicTacToe, GameMode.CvC, Difficulty.Medium, BoardConfiguration.Default);
        Assert.Equal(GameMode.CvC, engine.Mode);
        Assert.Equal(Difficulty.Medium, engine.Difficulty);
    }

    [Fact]
    public async Task StartGame_AppliesCustomBoardConfiguration()
    {
        var engine = CreateEngine();
        var custom = BoardConfiguration.FourByFour;
        await engine.StartGame(GameType.TicTacToe, GameMode.PvP, Difficulty.Easy, custom);
        Assert.Equal(4, engine.Board.Size);
        Assert.Equal(custom, engine.CurrentConfiguration);
    }

    [Fact]
    public async Task HumanMove_IsNoOp_InCvCMode()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.TicTacToe, GameMode.CvC, Difficulty.Easy, BoardConfiguration.Default);

        await engine.HumanMove(-1, 0);

        Assert.Equal(Player.None, engine.Board[0]);
    }

    [Fact]
    public async Task TriggerAiMove_IsNoOp_InPvPMode()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.TicTacToe, GameMode.PvP, Difficulty.Easy, BoardConfiguration.Default);

        var snapshot = engine.Board.Cells.ToArray();
        await engine.TriggerAiMove();

        Assert.Equal(snapshot, engine.Board.Cells);
    }

    [Fact]
    public async Task UndoMove_PvP_RevertsLastMove()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.TicTacToe, GameMode.PvP, Difficulty.Easy, BoardConfiguration.Default);
        
        await engine.HumanMove(-1, 0); // X plays at 0
        Assert.Equal(Player.X, engine.Board[0]);
        Assert.True(engine.CanUndo);

        await engine.UndoMove();
        Assert.Equal(Player.None, engine.Board[0]);
        Assert.Equal(Player.X, engine.CurrentPlayer);
        Assert.False(engine.CanUndo);
    }

    [Fact]
    public async Task UndoMove_PvC_RevertsPlayerAndAiMove()
    {
        var engine = CreateEngine();
        await engine.StartGame(GameType.TicTacToe, GameMode.PvC, Difficulty.Hard, BoardConfiguration.Default);
        
        // X is player, O is AI
        await engine.HumanMove(-1, 0); // X plays at 0
        await engine.TriggerAiMove(); // AI plays (usually at 4)
        
        Assert.Equal(2, engine.Board.Cells.Count(c => c != Player.None));
        
        await engine.UndoMove();
        Assert.Equal(0, engine.Board.Cells.Count(c => c != Player.None));
        Assert.Equal(Player.X, engine.CurrentPlayer);
    }
}
