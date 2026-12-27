using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

/// <summary>Online rooms surviving a restart, and the store's and room service's guards against abuse.</summary>
public class RoomStorageTests : IDisposable
{
    private static readonly BoardConfiguration TicTacToe = new(3, 3);
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bg-rooms-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    private static IServiceScopeFactory Scopes()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IAiStrategy, RandomStrategy>();
        services.AddSingleton<IAiStrategy, WeightedStrategy>();
        services.AddSingleton<IAiStrategy, MinimaxStrategy>();
        services.AddSingleton<IAiPlayer, AiPlayer>();
        services.AddScoped<IGameRules, TicTacToeRules>();
        services.AddScoped<IGameRules, MancalaRules>();
        services.AddScoped<IGameRules, LandlordsGameRules>();
        services.AddScoped<IGameEngine, GameEngine>();
        services.AddSingleton(Mock.Of<ILogger<GameEngine>>());
        return services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
    }

    private static OnlineRoomService Rooms(IRoomStore store, TimeSpan? restoredGrace = null, int maxRooms = 500, int perClient = 3) =>
        new(Scopes(), store) { RestoredGrace = restoredGrace ?? TimeSpan.FromDays(1), MaxRooms = maxRooms, MaxRoomsPerClient = perClient };

    /// <summary>Two players, a few moves in: the state a deploy would interrupt.</summary>
    private static async Task<OnlineRoom> GameInProgressAsync(OnlineRoomService rooms)
    {
        var room = await rooms.CreateAsync("host-id", "Ann", GameType.TicTacToe, TicTacToe, "c1");
        rooms.Join(room.Code, "guest-id", "Bob", "c2");
        Assert.True(await room.MoveAsync(Player.X, -1, 4));
        Assert.True(await room.MoveAsync(Player.O, -1, 0));
        Assert.True(await room.MoveAsync(Player.X, -1, 8));
        await rooms.FlushAsync();
        return room;
    }

    [Fact]
    public async Task ARoom_SurvivesARestart_WithItsMovesNamesAndSeats()
    {
        var store = new MemoryRoomStore();
        var before = await GameInProgressAsync(Rooms(store));

        var after = Rooms(store); // the server came back up
        Assert.Equal(1, await after.RestoreAllAsync());

        var room = after.Find(before.Code)!;
        Assert.Equal([4, 0, 8], room.Engine.MoveHistory.Select(m => m % 10000));
        Assert.Equal(Player.O, room.Engine.CurrentPlayer);
        Assert.Equal(("Ann", "Bob"), (room.XName, room.OName));
        Assert.Equal(Player.X, room.SeatOf("host-id"));
        Assert.Equal(Player.O, room.SeatOf("guest-id"));
        Assert.NotNull(room.AwaySince(Player.X)); // nobody is connected until they come back
        Assert.True(room.HeldUntil(Player.O) > DateTime.UtcNow.AddHours(23));
    }

    [Fact]
    public async Task AGamesNight_SurvivesARestart_AndCarriesOnScoring()
    {
        var store = new MemoryRoomStore();
        var rooms = Rooms(store);
        var before = await rooms.CreateAsync("host-id", "Ann", GameType.TicTacToe, TicTacToe, "c1");
        rooms.Join(before.Code, "guest-id", "Bob", "c2");
        before.BeginNight([GameType.TicTacToe, GameType.Mancala, GameType.TicTacToe]);
        foreach (int cell in new[] { 0, 3, 1, 4 }) await before.MoveAsync(before.Engine.CurrentPlayer, -1, cell);
        await rooms.FlushAsync();

        var after = Rooms(store);
        await after.RestoreAllAsync();
        var room = after.Find(before.Code)!;
        Assert.True(room.NightPlaying);
        await room.MoveAsync(Player.X, -1, 2);

        Assert.Equal((3, 0), (room.Night!.Points(0), room.Night.Points(1)));
        Assert.Equal(["Ann", "Bob"], room.Night.Players);
        Assert.Equal(GameType.Mancala, room.Night.Current);
    }

    [Fact]
    public async Task AfterARestart_PlayersRejoinTheirSeats_AndPlayOn()
    {
        var store = new MemoryRoomStore();
        var code = (await GameInProgressAsync(Rooms(store))).Code;
        var after = Rooms(store);
        await after.RestoreAllAsync();

        var guest = after.Rejoin(code, "guest-id", "c3")!;
        after.Rejoin(code, "host-id", "c4");
        Assert.Null(guest.AwaySince(Player.O));
        Assert.True(await guest.MoveAsync(Player.O, -1, 2));
        await after.FlushAsync();
        Assert.Equal(4, store.Rooms[code].Moves.Length); // saved again as play goes on
    }

    [Fact]
    public async Task AfterARestart_AStrangerWithTheCode_CannotTakeAHeldSeat()
    {
        var store = new MemoryRoomStore();
        var code = (await GameInProgressAsync(Rooms(store))).Code;
        var after = Rooms(store);
        await after.RestoreAllAsync();

        Assert.Null(after.Rejoin(code, "someone-else", "c9"));
        var room = after.Join(code, "someone-else", "Eve", "c9")!;
        Assert.Equal(Player.None, room.SeatOf("someone-else")); // only watching
        Assert.Equal(1, room.SpectatorCount);
        Assert.False(await room.MoveAsync(Player.None, -1, 2));
    }

    [Fact]
    public async Task TheStore_KeepsOnlyHashesOfPlayerIds()
    {
        var store = new FileRoomStore(_folder);
        var room = await GameInProgressAsync(Rooms(store));

        var json = await File.ReadAllTextAsync(Path.Combine(_folder, room.Code + ".json"));
        Assert.DoesNotContain("host-id", json);
        Assert.DoesNotContain("guest-id", json);
        Assert.Contains(RoomSnapshot.ClientKey("host-id"), json);
        Assert.DoesNotContain("c1", json.Replace(RoomSnapshot.ClientKey("host-id"), "").Replace(RoomSnapshot.ClientKey("guest-id"), "")); // nor connection ids
    }

    [Fact]
    public async Task TheFileStore_RoundTrips_AndIsReadByAFreshServer()
    {
        var code = (await GameInProgressAsync(Rooms(new FileRoomStore(_folder)))).Code;

        var after = Rooms(new FileRoomStore(_folder));
        Assert.Equal(1, await after.RestoreAllAsync());
        Assert.Equal(3, after.Find(code)!.Engine.MoveHistory.Count);
    }

    [Fact]
    public async Task AnEmptiedRoom_IsDeletedFromTheStore()
    {
        var store = new MemoryRoomStore();
        var rooms = Rooms(store);
        var room = await rooms.CreateAsync("host-id", "Ann", GameType.TicTacToe, TicTacToe, "c1");
        await rooms.FlushAsync();
        Assert.True(store.Rooms.ContainsKey(room.Code));

        rooms.Leave(room, "host-id", "c1");
        await rooms.FlushAsync();
        Assert.Empty(store.Rooms);
    }

    [Fact]
    public async Task OldRooms_AndRoomsThatNoLongerReplay_AreDroppedOnRestore()
    {
        var store = new MemoryRoomStore();
        var good = new RoomSnapshot { Code = "AAAAA", Game = "TicTacToe", Size = 3, WinLength = 3, Moves = [4], XKey = "k1", UpdatedUtc = DateTime.UtcNow };
        await store.SaveAsync(good);
        await store.SaveAsync(good with { Code = "BBBBB", UpdatedUtc = DateTime.UtcNow.AddDays(-8) });       // idle for over a week
        await store.SaveAsync(good with { Code = "CCCCC", Moves = [4, 4] });                                    // an illegal move
        await store.SaveAsync(good with { Code = "DDDDD", Game = "NoSuchGame" });                               // a game since removed
        await store.SaveAsync(good with { Code = "EEEEE", Size = 1 });                                          // a board that can't exist
        await store.SaveAsync(good with { Code = "FFFFF", XKey = null });                                       // nobody to come back

        var rooms = Rooms(store);
        Assert.Equal(1, await rooms.RestoreAllAsync());
        Assert.NotNull(rooms.Find("AAAAA"));
        Assert.Equal(["AAAAA"], store.Rooms.Keys);
    }

    [Fact]
    public async Task ARestoredSeat_IsGivenUp_IfItsPlayerNeverComesBack()
    {
        Timing.LeaveTheTestQueue();
        var store = new MemoryRoomStore();
        var code = (await GameInProgressAsync(Rooms(store))).Code;
        var after = Rooms(store, restoredGrace: TimeSpan.FromMilliseconds(100));
        await after.RestoreAllAsync();
        after.Rejoin(code, "host-id", "c5");

        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (after.Find(code)!.SeatOf("guest-id") != Player.None && DateTime.UtcNow < deadline)
            await Task.Delay(10);
        var room = after.Find(code)!;
        Assert.Equal(Player.X, room.SeatOf("host-id")); // came back
        Assert.Equal(Player.None, room.SeatOf("guest-id")); // didn't
    }

    [Fact]
    public async Task TheFileStore_RefusesCodesThatCouldReachOtherFiles()
    {
        var store = new FileRoomStore(_folder);
        foreach (var bad in new[] { "../x", "..\\..\\a", "AB/CD", "ABCDEF", "", "C:AAA" })
        {
            await Assert.ThrowsAsync<ArgumentException>(() => store.SaveAsync(new RoomSnapshot { Code = bad, Game = "TicTacToe" }));
            await Assert.ThrowsAsync<ArgumentException>(() => store.DeleteAsync(bad));
        }
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact]
    public async Task TheFileStore_SkipsDamagedRenamedAndOversizedFiles()
    {
        var store = new FileRoomStore(_folder);
        await store.SaveAsync(new RoomSnapshot { Code = "GOOD1", Game = "TicTacToe", Size = 3, WinLength = 3, XKey = "k" });
        await File.WriteAllTextAsync(Path.Combine(_folder, "BROKE.json"), "{ not json");
        File.Copy(Path.Combine(_folder, "GOOD1.json"), Path.Combine(_folder, "OTHER.json")); // a file whose name isn't its code
        await File.WriteAllTextAsync(Path.Combine(_folder, "HUGE1.json"), "{\"Code\":\"HUGE1\",\"Game\":\"" + new string('x', 300_000) + "\"}");

        var loaded = await store.LoadAllAsync();
        Assert.Equal(["GOOD1"], loaded.Select(r => r.Code));
    }

    [Fact]
    public async Task OnePlayer_CanOnlyHostAFewRooms()
    {
        var rooms = Rooms(new MemoryRoomStore(), perClient: 2);
        await rooms.CreateAsync("spammer", "S", GameType.TicTacToe, TicTacToe);
        await rooms.CreateAsync("spammer", "S", GameType.TicTacToe, TicTacToe);
        await Assert.ThrowsAsync<RoomLimitException>(() => rooms.CreateAsync("spammer", "S", GameType.TicTacToe, TicTacToe));
        await rooms.CreateAsync("someone-else", "T", GameType.TicTacToe, TicTacToe); // others aren't affected
    }

    [Fact]
    public async Task TheServer_OpensNoMoreThanItsLimitOfRooms()
    {
        var rooms = Rooms(new MemoryRoomStore(), maxRooms: 3);
        for (int i = 0; i < 3; i++) await rooms.CreateAsync($"p{i}", "P", GameType.TicTacToe, TicTacToe);
        await Assert.ThrowsAsync<RoomLimitException>(() => rooms.CreateAsync("p9", "P", GameType.TicTacToe, TicTacToe));
        Assert.Equal(3, rooms.RoomCount);
    }

    [Fact]
    public async Task ARematch_IsSavedWithTheSwappedSeats()
    {
        var store = new MemoryRoomStore();
        var rooms = Rooms(store);
        var room = await GameInProgressAsync(rooms);
        await room.RequestRematchAsync(Player.X, GameType.TicTacToe, TicTacToe);
        await room.RequestRematchAsync(Player.O, GameType.TicTacToe, TicTacToe);
        await rooms.FlushAsync();

        var saved = store.Rooms[room.Code];
        Assert.Empty(saved.Moves);
        Assert.Equal(RoomSnapshot.ClientKey("guest-id"), saved.XKey);
        Assert.Equal("Bob", saved.XName);
    }

    [Fact]
    public async Task AFailingStore_NeverStopsPlay()
    {
        var rooms = Rooms(new FailingStore());
        var room = await rooms.CreateAsync("host-id", "Ann", GameType.TicTacToe, TicTacToe, "c1");
        rooms.Join(room.Code, "guest-id", "Bob", "c2");
        Assert.True(await room.MoveAsync(Player.X, -1, 4));
        await rooms.FlushAsync(); // failures are logged, not thrown
    }

    [Fact]
    public async Task ADiceGame_ComesBackExactly_RollsAndAll()
    {
        var store = new MemoryRoomStore();
        var rooms = Rooms(store);
        var config = new BoardConfiguration(11, 3) { Players = 2, Variant = 1 };
        var room = await rooms.CreateAsync("host-id", "Ann", GameType.LandlordsGame, config, "c1");
        rooms.Join(room.Code, "guest-id", "Bob", "c2");
        for (int i = 0; i < 12 && room.Engine.Result == GameResult.InProgress; i++)
        {
            var action = ((IGameActions)room.Engine.Rules).GetActions(room.Engine.Board, room.Engine.CurrentPlayer)[0];
            Assert.True(await room.MoveAsync(room.Engine.CurrentPlayer, action.From, action.To));
        }
        await rooms.FlushAsync();

        var after = Rooms(store);
        Assert.Equal(1, await after.RestoreAllAsync());
        var back = after.Find(room.Code)!;
        Assert.Equal(room.Engine.MoveHistory, back.Engine.MoveHistory);
        Assert.Equal(room.Engine.CurrentPlayer, back.Engine.CurrentPlayer);
        for (int cell = 0; cell < room.Engine.Board.CellCount; cell++)
            Assert.Equal((room.Engine.Board[cell], room.Engine.Board.GetPiece(cell), room.Engine.Board.GetCount(cell)), (back.Engine.Board[cell], back.Engine.Board.GetPiece(cell), back.Engine.Board.GetCount(cell)));
    }

    [Fact]
    public async Task AStoreThatCannotBeRead_DoesNotStopTheServerStarting() =>
        Assert.Equal(0, await Rooms(new FailingStore()).RestoreAllAsync());

    private sealed class FailingStore : IRoomStore
    {
        public Task SaveAsync(RoomSnapshot room, System.Threading.CancellationToken cancellationToken = default) => throw new IOException("disk full");
        public Task DeleteAsync(string code, System.Threading.CancellationToken cancellationToken = default) => throw new IOException("disk full");
        public Task<System.Collections.Generic.IReadOnlyList<RoomSnapshot>> LoadAllAsync(System.Threading.CancellationToken cancellationToken = default) => throw new IOException("disk full");
    }
}
