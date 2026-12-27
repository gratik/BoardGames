using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.ViewModels;
using BoardGames.Tests.Infrastructure;
using Phys = BoardGames.App.Core.Services.RattletrapPhysics;
using Trap = BoardGames.App.Core.Services.RattletrapRules;

namespace BoardGames.Tests.ViewModels;

/// <summary>Rattletrap's marble takes seconds to land: until then the page doesn't tell what it will do.</summary>
public class HomeViewModelSuspenseTests
{
    private readonly FakeBrowser _browser = new();

    /// <summary>Two at one screen, a bare wall wound up, and the marble aimed at the other's mouse, which carries cheese.</summary>
    private async Task<(HomeViewModel Vm, GameEngine Engine)> AimedAsync(int larder, bool animations = true)
    {
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        var rules = GameCatalog.All.Select(g => (IGameRules)Activator.CreateInstance(g.RulesType)!).ToArray();
        var engine = new GameEngine(ai, rules, Mock.Of<ILogger<GameEngine>>());
        var vm = new HomeViewModel(engine, ai, Mock.Of<IStatsService>(), _browser.Storage, _browser,
            Mock.Of<ILogger<HomeViewModel>>(), Mock.Of<ILogger<CvcScheduler>>(), Mock.Of<ILogger<CameraOverlayManager>>());
        await vm.InitializeAsync();
        await vm.HandleModeChangedAsync(GameMode.PvP);
        await vm.HandleGameTypeChangedAsync(GameType.Rattletrap);
        await vm.SetGraphicsAsync(vm.Graphics with { Animations = animations, ReduceMotion = false, Commentary = true });
        if (engine.MoveHistory.Count == 0) await engine.HumanMove(TableGame.DealFrom + 7, engine.Board.CellCount - 1);
        var (board, me) = (engine.Board, engine.CurrentPlayer);
        for (int p = 0; p < Phys.Places; p++) board.UndoMove(Trap.WallCells + p);
        board.SetCount(Trap.WoundCell, 2);
        board.SetCount(Trap.PhaseCell, 1);
        board.SetCount(Trap.LarderCell(me), larder);
        board.SetCount(Trap.MouseCell(me == Player.X ? Player.O : Player.X), 5 + 20 * 4);
        await engine.HumanMove(-1, Trap.HatchCells + 4);
        _browser.Calls.Clear();
        return (vm, engine);
    }

    private static Task LetGoAsync(GameEngine engine) => engine.HumanMove(Trap.LetGoFrom + Trap.Dead, Trap.HatchCells + 4);
    private bool Heard(string tune) => _browser.Calls.Any(c => c.Identifier == "tttSound.play" && Equals(c.Args[0], tune));

    private static async Task LandedAsync(HomeViewModel vm, GameEngine engine)
    {
        for (int n = 0; n < 200 && !ReferenceEquals(vm.ShownNotations, engine.MoveNotations) && !vm.ShownNotations.SequenceEqual(engine.MoveNotations); n++) await Task.Delay(100);
        await Task.Delay(300); // and the tune after it
    }

    [Fact]
    public async Task TheLastMarble_EndsTheGame_WhenItLands()
    {
        var (vm, engine) = await AimedAsync(larder: 18);
        await LetGoAsync(engine);

        Assert.True(engine.Result.IsWin());
        Assert.True(vm.ResultHeld);
        Assert.Equal("Let a marble go", vm.ShownNotations[^1]);
        Assert.DoesNotContain("win", vm.Announcement);
        Assert.DoesNotContain("cage", vm.Announcement + vm.Commentary);
        Assert.False(Heard("win"));

        await LandedAsync(vm, engine);
        Assert.False(vm.ResultHeld);
        Assert.Contains("a cage fell on 5", vm.ShownNotations[^1]);
        Assert.Contains("win", vm.Announcement);
        Assert.True(Heard("win"));
    }

    [Fact]
    public async Task AMarbleInMidGame_HoldsBackOnlyItsOwnLine()
    {
        var (vm, engine) = await AimedAsync(larder: 0);
        await LetGoAsync(engine);
        Assert.False(vm.ResultHeld);
        Assert.Equal("Let a marble go", vm.ShownNotations[^1]);
        Assert.Equal(engine.MoveNotations[^2], vm.ShownNotations[^2]);
        await LandedAsync(vm, engine);
        Assert.Contains("+5 cheese", vm.ShownNotations[^1]);
        Assert.False(Heard("win"));
    }

    [Fact]
    public async Task ANewGame_ForgetsTheMarble()
    {
        var (vm, engine) = await AimedAsync(larder: 18);
        await LetGoAsync(engine);
        await vm.StartNewGameAsync();
        Assert.False(vm.ResultHeld);
        await Task.Delay(6000);
        Assert.False(Heard("win"));
        Assert.Equal(GameResult.InProgress, engine.Result);
    }

    [Fact]
    public async Task WithoutAnimations_NothingWaits()
    {
        var (vm, engine) = await AimedAsync(larder: 18, animations: false);
        await LetGoAsync(engine);
        Assert.False(vm.ResultHeld);
        Assert.Contains("a cage fell on 5", vm.ShownNotations[^1]);
        Assert.True(Heard("win"));
    }
}
