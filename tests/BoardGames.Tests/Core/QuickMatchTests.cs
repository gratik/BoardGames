using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

/// <summary>Quick match: strangers who ask for the same game are seated together, without a code.</summary>
public class QuickMatchTests
{
    private static readonly GameType Ttt = GameType.TicTacToe;
    private static readonly BoardConfiguration Small = BoardConfiguration.Default;

    private static OnlineRoomService NewRooms(IRoomStore? store = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IAiStrategy, RandomStrategy>();
        services.AddSingleton<IAiStrategy, WeightedStrategy>();
        services.AddSingleton<IAiStrategy, MinimaxStrategy>();
        services.AddSingleton<IAiPlayer, AiPlayer>();
        foreach (var game in GameCatalog.All) services.AddScoped(typeof(IGameRules), game.RulesType);
        services.AddScoped<IGameEngine, GameEngine>();
        services.AddSingleton(Mock.Of<ILogger<GameEngine>>());
        return new OnlineRoomService(services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), store)
        {
            ReconnectGrace = TimeSpan.FromMilliseconds(200),
        };
    }

    [Fact]
    public async Task TheSecondToAsk_PlaysTheFirst_AndTheThirdWaits()
    {
        var rooms = NewRooms();
        var first = await rooms.QuickMatchAsync("ann", Ttt, Small);
        Assert.False(first.IsFull);
        Assert.Equal([Ttt], rooms.WaitingGames("bob"));
        Assert.Empty(rooms.WaitingGames("ann")); // not her own

        Assert.Same(first, await rooms.QuickMatchAsync("bob", Ttt, Small));
        Assert.Equal(Player.O, first.SeatOf("bob"));
        Assert.Equal("Player 1", first.XName);
        Assert.Equal("Player 2", first.OName);
        Assert.True(await first.MoveAsync(Player.X, -1, 4));
        Assert.Empty(rooms.WaitingGames("cat"));

        Assert.NotSame(first, await rooms.QuickMatchAsync("cat", Ttt, Small));
    }

    [Fact]
    public async Task ManyAskingAtOnce_AreAllPairedUp()
    {
        var rooms = NewRooms();
        var matched = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => Task.Run(() => rooms.QuickMatchAsync($"p{i}", Ttt, Small))));
        Assert.Equal(10, rooms.RoomCount);
        Assert.All(matched, r => Assert.True(r.IsFull));
        Assert.All(Enumerable.Range(0, 20), i => Assert.NotEqual(Player.None, matched[i].SeatOf($"p{i}")));
    }

    [Fact]
    public async Task ARoomMadeForAFriend_IsNeverGivenToAStranger()
    {
        var rooms = NewRooms();
        var friends = await rooms.CreateAsync("ann", "Host", Ttt, Small);
        Assert.Empty(rooms.WaitingGames("bob"));
        Assert.NotSame(friends, await rooms.QuickMatchAsync("bob", Ttt, Small));
        Assert.False(friends.IsFull);
    }

    [Fact]
    public async Task OnlyTheSameGameIsPaired_WithTheSameSettingsFirst_ThenAnySettings()
    {
        var rooms = NewRooms();
        var chess = GameCatalog.Get(GameType.Chess);
        await rooms.QuickMatchAsync("chess", GameType.Chess, new BoardConfiguration(chess.BoardSize, chess.WinLength ?? chess.BoardSize));
        var three = await rooms.QuickMatchAsync("ann", Ttt, Small);
        // A second waiting room with other settings: ann's opponent leaves a 4 by 4 player on their own.
        var four = await rooms.CreateAsync("bob", "Player 1", Ttt, BoardConfiguration.FourByFour);
        four.IsOpen = true;

        Assert.Same(four, await rooms.QuickMatchAsync("cat", Ttt, BoardConfiguration.FourByFour)); // though ann waited longer
        Assert.Same(three, await rooms.QuickMatchAsync("dan", Ttt, BoardConfiguration.FiveByFive)); // on ann's settings
        Assert.Equal([GameType.Chess], rooms.WaitingGames("eve"));
    }

    [Fact]
    public async Task SomeoneWhoDroppedOut_IsNotMatchedUntilTheyAreBack()
    {
        var rooms = NewRooms();
        var room = await rooms.QuickMatchAsync("ann", Ttt, Small, "c1");
        rooms.Disconnect(room, "ann", "c1");
        Assert.Empty(rooms.WaitingGames("bob"));
        Assert.True(rooms.Resume(room, "ann", "c2", Player.X));
        Assert.Same(room, await rooms.QuickMatchAsync("bob", Ttt, Small));
    }

    [Fact]
    public async Task AfterTheOpponentLeaves_AnUnstartedGameIsOfferedAgain_AStartedOneIsNot()
    {
        var rooms = NewRooms();
        var room = await rooms.QuickMatchAsync("ann", Ttt, Small);
        await rooms.QuickMatchAsync("bob", Ttt, Small);
        rooms.Leave(room, "ann");
        Assert.Same(room, await rooms.QuickMatchAsync("cat", Ttt, Small));
        Assert.Equal(["Player 1", "Player 2"], new[] { room.XName, room.OName }.Order());

        await room.MoveAsync(Player.X, -1, 4);
        rooms.Leave(room, "cat");
        Assert.NotSame(room, await rooms.QuickMatchAsync("dan", Ttt, Small)); // not dropped into a game half played
    }

    [Fact]
    public async Task ATableForFour_FillsUpOneByOne()
    {
        var rooms = NewRooms();
        var hearts = GameCatalog.Get(GameType.Hearts);
        var config = new BoardConfiguration(hearts.BoardSize, hearts.WinLength ?? hearts.BoardSize, Math.Max(1, hearts.Depth)) { Players = 4 };
        var room = await rooms.QuickMatchAsync("p1", GameType.Hearts, config);
        foreach (var p in new[] { "p2", "p3", "p4" })
        {
            Assert.False(room.IsFull);
            Assert.Same(room, await rooms.QuickMatchAsync(p, GameType.Hearts, config));
        }
        Assert.True(room.IsFull);
        Assert.Equal("Player 4", room.NameOf(Player.P4));
    }

    [Fact]
    public async Task AfterARestart_AWaitingRoomIsStillOpen_OnceItsPlayerIsBack()
    {
        var store = new MemoryRoomStore();
        var before = NewRooms(store);
        var code = (await before.QuickMatchAsync("ann", Ttt, Small, "c1")).Code;
        await before.FlushAsync();

        var after = NewRooms(store);
        await after.RestoreAllAsync();
        Assert.Empty(after.WaitingGames("bob"));
        var room = after.Rejoin(code, "ann", "c2");
        Assert.NotNull(room);
        Assert.Same(room, await after.QuickMatchAsync("bob", Ttt, Small));
    }
}
