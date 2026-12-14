using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Services.Strategies;
using BoardGames.App.ViewModels;
using BoardGames.Tests.Infrastructure;

namespace BoardGames.Tests.ViewModels;

/// <summary>
/// The view model's circuit plumbing: work from other circuits goes through its dispatcher, loops
/// don't double up, and everything stops when the page goes away.
/// </summary>
public class HomeViewModelCircuitTests
{
    private static IAiPlayer NewAi() => new AiPlayer([new RandomStrategy(new Random(42)), new WeightedStrategy(), new MinimaxStrategy()]);

    private static GameEngine NewEngine() =>
        new(NewAi(), [new TicTacToeRules()], Mock.Of<ILogger<GameEngine>>());

    private static OnlineRoomService NewRooms()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IAiStrategy, RandomStrategy>();
        services.AddSingleton<IAiStrategy, WeightedStrategy>();
        services.AddSingleton<IAiStrategy, MinimaxStrategy>();
        services.AddSingleton<IAiPlayer, AiPlayer>();
        services.AddScoped<IGameRules, TicTacToeRules>();
        services.AddScoped<IGameEngine, GameEngine>();
        services.AddSingleton(Mock.Of<ILogger<GameEngine>>());
        return new OnlineRoomService(services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>());
    }

    private static HomeViewModel NewViewModel(IGameEngine? engine = null, OnlineRoomService? rooms = null) => new(
        engine ?? NewEngine(),
        NewAi(),
        Mock.Of<IStatsService>(),
        new FakeBrowser().Storage,
        new FakeBrowser(),
        Mock.Of<ILogger<HomeViewModel>>(),
        Mock.Of<ILogger<CvcScheduler>>(),
        Mock.Of<ILogger<CameraOverlayManager>>(),
        rooms);

    private static async Task WaitUntil(Func<bool> condition, int ms = 5000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(ms);
        while (!condition() && DateTime.UtcNow < deadline) await Task.Delay(20);
    }

    [Fact]
    public async Task TheOtherPlayersMovesAndReactions_RunThroughThisPagesDispatcher()
    {
        var rooms = NewRooms();
        var host = NewViewModel(rooms: rooms);
        var guest = NewViewModel(rooms: rooms);
        var dispatched = 0;
        guest.UseDispatcher(work => { Interlocked.Increment(ref dispatched); return work(); });

        await host.HandleModeChangedAsync(GameMode.Online);
        await host.CreateRoomAsync();
        await guest.HandleModeChangedAsync(GameMode.Online);
        await guest.JoinRoomAsync(host.Room!.Code);
        Assert.Equal(Player.O, guest.Seat);

        var before = dispatched;
        await host.HandleHumanMoveAsync(4);
        host.SendReaction("🔥");

        await WaitUntil(() => guest.Reactions.Count == 1);
        Assert.True(dispatched >= before + 2, $"Expected the move and the reaction to be dispatched, saw {dispatched - before}.");
        Assert.Equal("🔥", guest.Reactions[0].Emoji);
        Assert.Single(guest.Engine.MoveHistory);
    }

    [Fact]
    public async Task InviteLink_OpensTheRoom_AndAnExpiredOneSaysSo()
    {
        var rooms = NewRooms();
        var host = NewViewModel(rooms: rooms);
        var guest = NewViewModel(rooms: rooms);
        await host.HandleModeChangedAsync(GameMode.Online);
        await host.CreateRoomAsync();
        var link = host.InviteLink("https://example.test/");
        Assert.Equal($"https://example.test/?room={host.Room!.Code}", link);

        await guest.JoinFromLinkAsync(host.Room.Code.ToLowerInvariant()); // from the lobby, in another mode
        Assert.Equal(GameMode.Online, guest.Mode);
        Assert.False(guest.ShowLobby);
        Assert.Same(host.Room, guest.Room);
        Assert.Equal(Player.O, guest.Seat);

        var late = NewViewModel(rooms: rooms);
        await late.JoinFromLinkAsync("ZZZZZ");
        Assert.Null(late.Room);
        Assert.Contains("expired", late.OnlineError);
    }

    [Fact]
    public async Task Rematch_NeedsBothPlayers_ThenEachPageFollowsItsNewSeat()
    {
        var rooms = NewRooms();
        var host = NewViewModel(rooms: rooms);
        var guest = NewViewModel(rooms: rooms);
        await host.HandleModeChangedAsync(GameMode.Online);
        await host.CreateRoomAsync();
        await guest.JoinFromLinkAsync(host.Room!.Code);
        await host.HandleHumanMoveAsync(4);
        await WaitUntil(() => guest.Engine.MoveHistory.Count == 1);

        await host.StartNewGameAsync(); // offers
        await WaitUntil(() => guest.OpponentOffersRematch);
        Assert.True(host.RematchPending);
        Assert.Single(host.Engine.MoveHistory);

        await guest.StartNewGameAsync(); // accepts
        await WaitUntil(() => host.Seat == Player.O && guest.Seat == Player.X && host.Engine.MoveHistory.Count == 0);
        Assert.False(host.RematchPending);
        Assert.False(guest.InputLocked); // the guest moves first now
        Assert.True(host.InputLocked);
    }

    [Fact]
    public async Task PressingPlayTwice_StillStepsOneMoveAtATime()
    {
        var engine = NewEngine();
        var vm = NewViewModel(engine);
        vm.SetShowAiVisualization(true);
        await engine.StartGame(GameType.TicTacToe, GameMode.PvP, Difficulty.Medium, BoardConfiguration.Default);
        await vm.HandleHumanMoveAsync(4); // evaluations for O's eight replies
        Assert.True(vm.AiMoveEvaluations?.Count > 2);

        var steps = 0;
        vm.HandleStepPlayChanged(true);
        vm.HandleStepPlayChanged(true);
        vm.StateChanged += () => Interlocked.Increment(ref steps);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        await Task.Delay(1100);
        var elapsed = clock.ElapsedMilliseconds;
        var seen = steps;

        // One loop steps (and redraws) once every 700 ms; two loops would redraw twice as often.
        // Measured, because a slow CI runner can stretch the delay past a second step of one loop.
        Assert.True(seen <= elapsed / 700, $"{seen} steps in {elapsed} ms: more than one loop was running.");
        vm.HandleStepPlayChanged(false);
    }

    [Fact]
    public async Task ClosingThePage_StopsReplayPlayback()
    {
        var engine = NewEngine();
        var vm = NewViewModel(engine);
        await engine.StartGame(GameType.TicTacToe, GameMode.PvP, Difficulty.Medium, BoardConfiguration.Default);
        await vm.HandleHumanMoveAsync(0);
        await vm.HandleHumanMoveAsync(4);
        await vm.HandleHumanMoveAsync(8);

        vm.ToggleReplayPlayback();
        Assert.True(vm.ReplayPlaying);
        Assert.Equal(0, vm.ReplayIndex);

        vm.Dispose();
        await WaitUntil(() => !vm.ReplayPlaying, 2000);
        await Task.Delay(1000); // longer than a replay step

        Assert.False(vm.ReplayPlaying);
        Assert.Equal(0, vm.ReplayIndex);
    }
}
