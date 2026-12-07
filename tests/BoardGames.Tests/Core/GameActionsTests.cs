using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

public class GameActionsTests
{
    private static GameEngine CreateEngine(IGameRules rules)
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        return new GameEngine(ai, [new TicTacToeRules(), rules], Mock.Of<ILogger<GameEngine>>());
    }

    [Fact]
    public async Task Go_OffersPass_AndPassingIsAMove()
    {
        var rules = new GoRules(new Random(1));
        var engine = CreateEngine(rules);
        await engine.StartGame(GameType.Go, GameMode.PvP, Difficulty.Easy, new BoardConfiguration(GoRules.Size, GoRules.Size));

        var pass = Assert.Single(rules.GetActions(engine.Board, engine.CurrentPlayer));
        Assert.Equal("Pass", pass.Label);

        await engine.HumanMove(pass.From, pass.To);
        Assert.Single(engine.MoveHistory);
        Assert.Equal("Pass", engine.MoveNotations[0]);
        Assert.Equal(Player.O, engine.CurrentPlayer);
    }

    [Fact]
    public async Task Backgammon_OffersARollOnTheDice_ThenNoneUntilTheTurnEnds()
    {
        var rules = new BackgammonRules(new Random(3));
        var engine = CreateEngine(rules);
        await engine.StartGame(GameType.Backgammon, GameMode.PvP, Difficulty.Easy,
            new BoardConfiguration(BackgammonRules.BoardDimension, BackgammonRules.BoardDimension));

        var roll = Assert.Single(rules.GetActions(engine.Board, engine.CurrentPlayer));
        Assert.True(roll.Primary);
        Assert.Equal(BackgammonRules.DiceCell, roll.Cell);
        Assert.True(BackgammonRules.IsRoll(roll.From));

        await engine.HumanMove(roll.From, roll.To);
        Assert.StartsWith("Rolled ", engine.MoveNotations[0]);
        Assert.Empty(rules.GetActions(engine.Board, engine.CurrentPlayer)); // now move checkers
    }

    [Fact]
    public async Task Battleship_OffersARandomFleetOnlyWhilePlacing()
    {
        var rules = new BattleshipRules(new Random(5));
        var engine = CreateEngine(rules);
        await engine.StartGame(GameType.Battleship, GameMode.PvP, Difficulty.Easy,
            new BoardConfiguration(BattleshipRules.Dimension, BattleshipRules.Dimension, 2));

        var fleetX = Assert.Single(rules.GetActions(engine.Board, Player.X));
        Assert.Empty(rules.GetActions(engine.Board, Player.O)); // X places first
        await engine.HumanMove(fleetX.From, fleetX.To);

        var fleetO = Assert.Single(rules.GetActions(engine.Board, Player.O));
        await engine.HumanMove(fleetO.From, fleetO.To);

        Assert.Empty(rules.GetActions(engine.Board, Player.X)); // battle: shots are clicks on the board
        Assert.Equal(["Random fleet", "Random fleet"], engine.MoveNotations);
    }
}
