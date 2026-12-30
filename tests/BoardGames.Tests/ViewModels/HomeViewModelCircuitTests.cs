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

    private static HomeViewModel NewViewModel(IGameEngine? engine = null, OnlineRoomService? rooms = null, FakeBrowser? browser = null) => new(
        engine ?? NewEngine(),
        NewAi(),
        Mock.Of<IStatsService>(),
        (browser ?? new FakeBrowser()).Storage,
        browser ?? new FakeBrowser(),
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
    public async Task SomeoneWatching_StillWatchesAfterAReload()
    {
        var rooms = NewRooms();
        var (host, guest) = (NewViewModel(rooms: rooms), NewViewModel(rooms: rooms));
        await host.HandleModeChangedAsync(GameMode.Online);
        await host.CreateRoomAsync();
        var room = host.Room!;
        await guest.HandleModeChangedAsync(GameMode.Online);
        await guest.JoinRoomAsync(room.Code);
        var browser = new FakeBrowser();
        var watcher = NewViewModel(rooms: rooms, browser: browser);
        await watcher.InitializeAsync();
        await watcher.JoinFromLinkAsync(room.Code);
        Assert.True(watcher.IsSpectator);

        guest.LeaveRoom(); // a seat comes free, but whoever watches didn't ask to play
        watcher.Dispose();
        Assert.Equal(0, room.SpectatorCount);
        var reloaded = NewViewModel(rooms: rooms, browser: browser);
        await reloaded.InitializeAsync();
        Assert.Same(room, reloaded.Room);
        Assert.True(reloaded.IsSpectator);
        Assert.Equal((1, false), (room.SpectatorCount, room.IsFull));

        reloaded.LeaveRoom(); // leaving on purpose is not undone by a reload
        var later = NewViewModel(rooms: rooms, browser: browser);
        await later.InitializeAsync();
        Assert.Null(later.Room);

        await later.JoinFromLinkAsync(room.Code); // now there is a seat, and a reload keeps it
        later.Dispose();
        var player = NewViewModel(rooms: rooms, browser: browser);
        await player.InitializeAsync();
        Assert.Equal((Player.O, false), (player.Seat, player.IsSpectator));

        player.LeaveRoom();
        await player.JoinRoomAsync(room.Code);
        host.LeaveRoom();
        player.LeaveRoom();
        Assert.Equal(0, rooms.RoomCount);
    }

    [Fact]
    public async Task ARoomThatClosedMeanwhile_IsForgottenByItsWatcher()
    {
        var rooms = NewRooms();
        var browser = new FakeBrowser();
        await browser.Storage.WriteAsync("bg_online_room", "GONE1:watching", StorageArea.Session);
        var vm = NewViewModel(rooms: rooms, browser: browser);
        await vm.InitializeAsync();
        Assert.Null(vm.Room);
        Assert.Null(await browser.Storage.GetAsync("bg_online_room", StorageArea.Session));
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
    public async Task Online_TheComputerGivesNoHelp_NoScoresHighlightsOrWinWarnings()
    {
        var rooms = NewRooms();
        var host = NewViewModel(rooms: rooms);
        var guest = NewViewModel(rooms: rooms);
        await host.HandleModeChangedAsync(GameMode.Online);
        await host.SetGraphicsAsync(host.Graphics with { Commentary = true });
        host.SetShowAiVisualization(true);
        await host.CreateRoomAsync();
        await guest.HandleModeChangedAsync(GameMode.Online);
        await guest.JoinRoomAsync(host.Room!.Code);

        // X takes two corners and the centre's diagonal is open: offline the commentator would cry "threatens to win".
        await host.HandleHumanMoveAsync(0);
        await guest.HandleHumanMoveAsync(1);
        await host.HandleHumanMoveAsync(4);
        await WaitUntil(() => host.Engine.MoveHistory.Count == 3);

        Assert.Null(host.AiMoveEvaluations);
        Assert.Null(host.ForkCells);
        Assert.Null(host.BlockCells);
        Assert.NotNull(host.LastFacts); // the commentator did speak
        Assert.False(host.LastFacts.Threatens);
        Assert.False(host.LastFacts.LeavesWin);
        host.HandleHintRequested();
        Assert.Null(host.HintIndex);
    }

    [Fact]
    public async Task GuessingRoomCodes_IsSlowedDown()
    {
        var rooms = NewRooms();
        var guesser = NewViewModel(rooms: rooms);
        await guesser.HandleModeChangedAsync(GameMode.Online);
        for (int i = 0; i < HomeViewModel.FreeWrongCodes; i++)
        {
            await guesser.JoinRoomAsync($"ZZZZ{i}");
            Assert.Equal("No room with that code.", guesser.OnlineError);
        }

        var host = NewViewModel(rooms: rooms);
        await host.HandleModeChangedAsync(GameMode.Online);
        await host.CreateRoomAsync();
        await guesser.JoinRoomAsync(host.Room!.Code); // even the right code waits now
        Assert.Null(guesser.Room);
        Assert.Contains("Too many wrong codes", guesser.OnlineError);
    }

    [Fact]
    public async Task ResetIgnoresInputUntilTheNewBoardIsReady()
    {
        var vm = NewViewModel();
        await vm.StartNewGameAsync();
        var reset = vm.StartNewGameAsync();
        Assert.True(vm.ShowResetAnim);
        Assert.True(vm.InputLocked);
        await vm.HandleHumanMoveAsync(0);
        Assert.Empty(vm.Engine.MoveHistory);
        await reset;
        Assert.False(vm.InputLocked);
        await vm.HandleHumanMoveAsync(0);
        Assert.Single(vm.Engine.MoveHistory);
    }

    [Fact]
    public async Task ProtectedInvite_PromptsForPinAndLetsGuestRetry()
    {
        var rooms = NewRooms();
        var host = NewViewModel(rooms: rooms);
        var guest = NewViewModel(rooms: rooms);
        await host.HandleModeChangedAsync(GameMode.Online);
        await host.CreateRoomAsync("2468");
        string code = host.Room!.Code;
        await guest.JoinFromLinkAsync(code);
        Assert.Null(guest.Room);
        Assert.Contains("PIN", guest.OnlineError);
        Assert.False(guest.ShowLobby);
        await guest.JoinRoomAsync(code, "2468");
        Assert.Same(host.Room, guest.Room);
        Assert.Equal(Player.O, guest.Seat);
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
    public async Task QuickMatch_PairsTwoPages_AndFindsSomeoneNewWhenTheOpponentLeaves()
    {
        var rooms = NewRooms();
        var ann = NewViewModel(rooms: rooms);
        var bob = NewViewModel(rooms: rooms);
        await ann.HandleModeChangedAsync(GameMode.Online);
        await bob.HandleModeChangedAsync(GameMode.Online);
        var redraws = 0;
        bob.StateChanged += () => Interlocked.Increment(ref redraws);

        await ann.QuickMatchAsync();
        Assert.True(ann.OnlineWaiting);
        await WaitUntil(() => redraws > 0); // bob's page hears that someone is waiting
        Assert.Equal([GameType.TicTacToe], bob.WaitingGames);

        await Task.WhenAll(bob.QuickMatchAsync(), bob.QuickMatchAsync()); // a double click
        Assert.Same(ann.Room, bob.Room);
        Assert.Equal(1, rooms.RoomCount);
        Assert.False(ann.OnlineWaiting);

        await ann.HandleHumanMoveAsync(4);
        bob.LeaveRoom();
        Assert.True(ann.CanFindSomeoneNew);
        var old = ann.Room;
        await ann.QuickMatchAsync();
        Assert.NotSame(old, ann.Room);
        Assert.False(ann.CanFindSomeoneNew);
        Assert.Equal(1, rooms.RoomCount); // the old room closed
    }

    [Fact]
    public async Task QuickMatch_TwoWhoEndedUpWaitingApart_AreJoinedWhenOneComesBack()
    {
        var rooms = NewRooms();
        var ann = NewViewModel(rooms: rooms);
        var bob = NewViewModel(rooms: rooms);
        await ann.HandleModeChangedAsync(GameMode.Online);
        await bob.HandleModeChangedAsync(GameMode.Online);
        await ann.QuickMatchAsync();
        ann.OnConnectionDown();
        await bob.QuickMatchAsync();
        Assert.NotSame(ann.Room, bob.Room);

        ann.OnConnectionUp();
        await WaitUntil(() => ann.Room == bob.Room);
        Assert.Same(bob.Room, ann.Room);
        Assert.True(bob.Room!.IsFull);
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
