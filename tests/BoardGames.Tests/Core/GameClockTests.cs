using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.ViewModels;
using BoardGames.Tests.Infrastructure;

namespace BoardGames.Tests.Core;

public class GameClockTests
{
    private static readonly TimeControl FivePlusThree = new(5, 3);
    private static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);

    [Fact]
    public void NothingRuns_UntilTheFirstMove_WhichIsUntimed()
    {
        var time = new FakeTimeProvider();
        var clock = new GameClock(FivePlusThree, time, _ => { });
        time.Advance(S(30));
        Assert.Equal(Player.None, clock.Running);
        Assert.Equal(S(300), clock.Remaining(Player.X));

        clock.MoveMade(Player.X, Player.O);
        Assert.Equal(Player.O, clock.Running);
        Assert.Equal(S(300), clock.Remaining(Player.X)); // no increment for the untimed first move
    }

    [Fact]
    public void HandingOverTheTurn_ChargesTheMover_AndAddsTheIncrement()
    {
        var time = new FakeTimeProvider();
        var clock = new GameClock(FivePlusThree, time, _ => { });
        clock.MoveMade(Player.X, Player.O);
        time.Advance(S(10));
        Assert.Equal(S(290), clock.Remaining(Player.O)); // counts down live

        clock.MoveMade(Player.O, Player.X);
        time.Advance(S(4));
        Assert.Equal(S(293), clock.Remaining(Player.O)); // 300 - 10 + 3, and stopped
        Assert.Equal(S(296), clock.Remaining(Player.X));
    }

    [Fact]
    public void AnExtraTurn_KeepsTheSameClockRunning_WithoutAnIncrement()
    {
        var time = new FakeTimeProvider();
        var clock = new GameClock(FivePlusThree, time, _ => { });
        clock.MoveMade(Player.X, Player.O);
        time.Advance(S(5));
        clock.MoveMade(Player.O, Player.O); // e.g. Mancala's extra turn
        time.Advance(S(5));
        Assert.Equal(Player.O, clock.Running);
        Assert.Equal(S(290), clock.Remaining(Player.O));
    }

    [Fact]
    public void RunningOut_FlagsThePlayer_AndStopsTheClock()
    {
        var time = new FakeTimeProvider();
        var flagged = new List<Player>();
        var clock = new GameClock(new TimeControl(1, 0), time, flagged.Add);
        clock.MoveMade(Player.X, Player.O);
        time.Advance(S(59));
        Assert.Empty(flagged);
        time.Advance(S(2));
        Assert.Equal([Player.O], flagged);
        Assert.Equal(Player.None, clock.Running);
        Assert.Equal(TimeSpan.Zero, clock.Remaining(Player.O));
    }

    [Fact]
    public void SetAndResume_CarryOnFromSavedTimes()
    {
        var time = new FakeTimeProvider();
        var clock = new GameClock(FivePlusThree, time, _ => { });
        clock.Set(S(42), S(17));
        Assert.Equal(Player.None, clock.Running);
        clock.Resume(Player.O);
        time.Advance(S(7));
        Assert.Equal(S(10), clock.Remaining(Player.O));
        Assert.Equal(S(42), clock.Remaining(Player.X));
    }

    // ── In the engine ───────────────────────────────────────────────

    private static GameEngine Engine(FakeTimeProvider time) =>
        new(new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]),
            [new TicTacToeRules()], Mock.Of<ILogger<GameEngine>>(), time);

    [Fact]
    public async Task RunningOutOfTime_LosesTheGame_AndUndoIsOff()
    {
        var time = new FakeTimeProvider();
        var engine = Engine(time);
        int changes = 0;
        engine.GameStateChanged += () => { changes++; return Task.CompletedTask; };
        await engine.StartGame(GameType.TicTacToe, GameMode.PvP, Difficulty.Medium, new BoardConfiguration(3, 3) { Clock = new TimeControl(1, 0) });
        Assert.NotNull(engine.Clock);

        await engine.HumanMove(-1, 4);
        Assert.False(engine.CanUndo); // with a clock, a move stands
        changes = 0;
        time.Advance(S(61)); // O never moves

        Assert.Equal(GameResult.XWins, engine.Result);
        Assert.Equal("Out of time", engine.ResultReason);
        Assert.Equal(1, changes);
    }

    [Fact]
    public async Task TheClockStops_WhenTheGameEndsOnTheBoard()
    {
        var time = new FakeTimeProvider();
        var engine = Engine(time);
        await engine.StartGame(GameType.TicTacToe, GameMode.PvP, Difficulty.Medium, new BoardConfiguration(3, 3) { Clock = new TimeControl(1, 0) });
        foreach (int cell in new[] { 0, 3, 1, 4, 2 }) await engine.HumanMove(-1, cell);
        Assert.Equal(GameResult.XWins, engine.Result);
        time.Advance(S(120));
        Assert.Equal(GameResult.XWins, engine.Result); // nobody runs out afterwards
        Assert.Equal(Player.None, engine.Clock!.Running);
    }

    [Theory]
    [InlineData(GameMode.CvC, 2)]
    [InlineData(GameMode.PvP, 3)]
    public async Task ComputerOnlyAndManyPlayerGames_HaveNoClock(GameMode mode, int players)
    {
        var engine = Engine(new FakeTimeProvider());
        await engine.StartGame(GameType.TicTacToe, mode, Difficulty.Medium, new BoardConfiguration(5, 4) { Players = players, Clock = new TimeControl(5, 3) });
        Assert.Null(engine.Clock);
        Assert.True(engine.CanUndo || engine.MoveHistory.Count == 0);
    }

    // ── In the view model ───────────────────────────────────────────

    [Fact]
    public async Task TheChosenClock_IsSavedWithTheGame_AndCarriesOnAfterAReload()
    {
        var browser = new FakeBrowser();
        var time = new FakeTimeProvider();
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        HomeViewModel NewViewModel(out IGameEngine engine)
        {
            engine = new GameEngine(ai, [new TicTacToeRules()], Mock.Of<ILogger<GameEngine>>(), time);
            return new HomeViewModel(engine, ai, Mock.Of<IStatsService>(), browser.Storage, browser,
                Mock.Of<ILogger<HomeViewModel>>(), Mock.Of<ILogger<CvcScheduler>>(), Mock.Of<ILogger<CameraOverlayManager>>());
        }

        var vm = NewViewModel(out var engine);
        await vm.InitializeAsync();
        await vm.HandleModeChangedAsync(GameMode.PvP);
        Assert.True(vm.IsClockSupported);
        await vm.HandleClockChangedAsync("5+3");
        await engine.HumanMove(-1, 4);
        time.Advance(S(20));
        await engine.HumanMove(-1, 0); // O used 20 s and gained 3

        var reloaded = NewViewModel(out var again);
        await reloaded.InitializeAsync();
        Assert.Equal("5+3", reloaded.Clock?.Name);
        Assert.Equal(S(283), again.Clock!.Remaining(Player.O));
        Assert.Equal(Player.X, again.Clock.Running); // carries on with the player to move

        await reloaded.HandleClockChangedAsync("");
        Assert.Null(again.Clock);
    }
}
