using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Moq;
using BoardGames.App.Core.Services.Strategies;

namespace BoardGames.Tests.Core;

/// <summary>Who has won, when players share a side.</summary>
public class VictoryTests
{
    [Fact]
    public async Task APartnerWinsToo()
    {
        var engine = new GameEngine(new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]), [new TicTacToeRules(), new ShoRules(new Random(1))], Mock.Of<ILogger<GameEngine>>());
        await engine.StartGame(GameType.Sho, GameMode.PvP, Difficulty.Easy, new BoardConfiguration(RaceState.Size, RaceState.Size) { Players = 4 });
        var s = RaceState.Load(engine.Board);
        (s.Home[0], s.Done[0]) = (0, 8);
        s.Put(62, 0, 1);
        s.Save(engine.Board);
        await engine.HumanMove(ThrowRace.ThrowFrom + 2, RaceState.ThrownCell);
        await engine.HumanMove(62, RaceState.DoneStart);
        Assert.Equal(GameResult.XWins, engine.Result);
        Assert.Equal([Player.X, Player.P3], PlayerTurns.InPlay(4).Where(engine.WonBy));
        Assert.Equal("P1 and P3", engine.WinnerNames(p => $"P{(int)p}"));
    }
}
