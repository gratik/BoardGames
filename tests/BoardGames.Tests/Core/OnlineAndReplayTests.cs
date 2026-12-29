using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

public class OnlineAndReplayTests
{
    private static OnlineRoomService CreateRooms(TimeSpan? grace = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IAiStrategy, RandomStrategy>();
        services.AddSingleton<IAiStrategy, WeightedStrategy>();
        services.AddSingleton<IAiStrategy, MinimaxStrategy>();
        services.AddSingleton<IAiPlayer, AiPlayer>();
        services.AddScoped<IGameRules, TicTacToeRules>();
        services.AddScoped<IGameRules, BattleshipRules>();
        services.AddScoped<IGameRules, MancalaRules>();
        services.AddScoped<IGameEngine, GameEngine>();
        services.AddSingleton(Mock.Of<ILogger<GameEngine>>());
        var provider = services.BuildServiceProvider();
        var scopes = provider.GetRequiredService<IServiceScopeFactory>();
        return grace is { } g ? new OnlineRoomService(scopes) { ReconnectGrace = g } : new OnlineRoomService(scopes);
    }

    private static readonly BoardConfiguration TicTacToe = new(3, 3);

    // ── Online rooms ─────────────────────────────────────────────────

    [Fact]
    public async Task Room_SeatsHostAsX_AndGuestAsO_ThenIsFull()
    {
        var rooms = CreateRooms();
        var room = await rooms.CreateAsync("host", "Host", GameType.TicTacToe, TicTacToe);

        Assert.Equal(5, room.Code.Length);
        Assert.Equal(Player.X, room.SeatOf("host"));
        Assert.False(room.IsFull);

        Assert.Same(room, rooms.Join(room.Code.ToLowerInvariant(), "guest", "Guest"));
        Assert.Equal(Player.O, room.SeatOf("guest"));
        Assert.True(room.IsFull);
        Assert.Same(room, rooms.Join(room.Code, "third", "Late")); // a full room lets you watch
        Assert.Equal(Player.None, room.SeatOf("third"));
        Assert.Equal(1, room.SpectatorCount);
        Assert.Null(rooms.Join("NOPE1", "x", "x"));
    }

    [Fact]
    public async Task ProtectedRoom_RequiresPinForNewJoiners()
    {
        var rooms = CreateRooms();
        var room = await rooms.CreateAsync("host", "Host", GameType.TicTacToe, TicTacToe, pin: "2468");

        var missing = Assert.Throws<RoomLimitException>(() => rooms.Join(room.Code, "guest", "Guest"));
        Assert.Contains("protected", missing.Message);
        var wrong = Assert.Throws<RoomLimitException>(() => rooms.Join(room.Code, "guest", "Guest", pin: "0000"));
        Assert.Contains("protected", wrong.Message);

        Assert.Same(room, rooms.Join(room.Code, "guest", "Guest", pin: "2468"));
        Assert.Equal(Player.O, room.SeatOf("guest"));
    }

    [Fact]
    public async Task DroppedPlayer_KeepsTheirSeat_AndCanRejoin()
    {
        var rooms = CreateRooms();
        var room = await rooms.CreateAsync("host", "Host", GameType.TicTacToe, TicTacToe, "tab1");
        rooms.Join(room.Code, "guest", "Guest", "tab2");

        rooms.Disconnect(room, "host", "tab1");
        Assert.NotNull(room.AwaySince(Player.X));
        Assert.True(room.IsFull); // the seat is held

        Assert.Same(room, rooms.Rejoin(room.Code, "host", "tab3"));
        Assert.Null(room.AwaySince(Player.X));

        rooms.Disconnect(room, "host", "tab1"); // the old tab closing late doesn't count
        Assert.Null(room.AwaySince(Player.X));
        Assert.Null(rooms.Rejoin(room.Code, "stranger", "tab9"));
    }

    [Fact]
    public async Task DroppedSeat_IsFreedAfterTheGracePeriod()
    {
        var rooms = CreateRooms(TimeSpan.FromMilliseconds(50));
        var room = await rooms.CreateAsync("host", "Host", GameType.TicTacToe, TicTacToe, "tab1");
        rooms.Join(room.Code, "guest", "Guest", "tab2");

        rooms.Disconnect(room, "guest", "tab2");
        await WaitUntil(() => !room.IsSeated(Player.O));

        Assert.False(room.IsSeated(Player.O));
        Assert.Equal(1, rooms.RoomCount); // the host is still there
        Assert.Same(room, rooms.Join(room.Code, "newcomer", "Guest", "tab4"));
        Assert.Equal(Player.O, room.SeatOf("newcomer"));
    }

    [Fact]
    public async Task ConnectionBlip_ResumesTheSeat_UnlessItWasGivenUp()
    {
        var rooms = CreateRooms(TimeSpan.FromMilliseconds(50));
        var room = await rooms.CreateAsync("host", "Host", GameType.TicTacToe, TicTacToe, "tab1");
        rooms.Join(room.Code, "guest", "Guest", "tab2");

        rooms.Disconnect(room, "guest", "tab2");
        Assert.True(rooms.Resume(room, "guest", "tab2", Player.O));
        Assert.Null(room.AwaySince(Player.O));

        rooms.Disconnect(room, "guest", "tab2");
        await WaitUntil(() => !room.IsSeated(Player.O));
        Assert.False(rooms.Resume(room, "guest", "tab2", Player.O));
    }

    /// <summary>
    /// Waits for a grace-period timer to fire: polls rather than sleeping a fixed time, since timers
    /// can run late while the whole test suite is busy.
    /// </summary>
    private static async Task WaitUntil(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (!condition() && DateTime.UtcNow < deadline) await Task.Delay(20);
    }

    [Fact]
    public async Task Reactions_ReachEveryone_ButNotTooOften()
    {
        var rooms = CreateRooms();
        var room = await rooms.CreateAsync("host", "Host", GameType.TicTacToe, TicTacToe);
        var seen = new List<RoomReaction>();
        room.Reacted += seen.Add;

        Assert.True(room.React("host", Player.X, "Host", "🔥"));
        Assert.False(room.React("host", Player.X, "Host", "🔥")); // cooldown
        Assert.False(room.React("other", Player.None, "Spectator", "💩")); // not on the list
        Assert.True(room.React("other", Player.None, "Spectator", "👏"));
        Assert.True(room.React("guest", Player.O, "Guest", "Good game!"));

        Assert.Equal(["🔥", "👏", "Good game!"], seen.Select(x => x.Emoji));
        Assert.Equal("Host", seen[0].Name);
    }

    [Fact]
    public async Task Rematch_StartsOnlyWhenBothAsk_AndSwapsSides()
    {
        var rooms = CreateRooms();
        var room = await rooms.CreateAsync("host", "Ann", GameType.TicTacToe, TicTacToe);
        rooms.Join(room.Code, "guest", "Bo");
        await room.MoveAsync(Player.X, -1, 4);

        // One player alone can't wipe the board, even mid-game.
        Assert.False(await room.RequestRematchAsync(Player.X, GameType.TicTacToe, TicTacToe));
        Assert.Equal(Player.X, room.RematchOfferedBy);
        Assert.False(await room.RequestRematchAsync(Player.X, GameType.TicTacToe, TicTacToe)); // asking twice changes nothing
        Assert.Single(room.Engine.MoveHistory);

        Assert.True(await room.RequestRematchAsync(Player.O, GameType.TicTacToe, TicTacToe));
        Assert.Empty(room.Engine.MoveHistory);
        Assert.Equal(Player.None, room.RematchOfferedBy);
        Assert.Equal(Player.O, room.SeatOf("host"));  // whoever moved second now moves first
        Assert.Equal(Player.X, room.SeatOf("guest"));
        Assert.Equal("Bo", room.XName);
        Assert.Equal("Ann", room.OName);
        Assert.True(await room.MoveAsync(Player.X, -1, 0)); // the guest, now X, opens
    }

    [Fact]
    public async Task RematchOffer_CanBeDeclined_AndNeedsBothPlayers()
    {
        var rooms = CreateRooms();
        var room = await rooms.CreateAsync("host", "Ann", GameType.TicTacToe, TicTacToe);
        Assert.False(await room.RequestRematchAsync(Player.X, GameType.TicTacToe, TicTacToe)); // alone in the room
        Assert.Equal(Player.None, room.RematchOfferedBy);

        rooms.Join(room.Code, "guest", "Bo");
        await room.RequestRematchAsync(Player.X, GameType.TicTacToe, TicTacToe);
        room.DeclineRematch(Player.O);
        Assert.Equal(Player.None, room.RematchOfferedBy);
        Assert.Equal(Player.X, room.SeatOf("host"));

        await room.RequestRematchAsync(Player.O, GameType.TicTacToe, TicTacToe);
        rooms.Leave(room, "guest");
        Assert.Equal(Player.None, room.RematchOfferedBy); // the offer goes when its player leaves
        room.DeclineRematch(Player.None); // spectators can't touch it
    }

    [Fact]
    public async Task Room_OnlyAcceptsMovesFromTheSeatWhoseTurnItIs()
    {
        var rooms = CreateRooms();
        var room = await rooms.CreateAsync("host", "Host", GameType.TicTacToe, TicTacToe);

        Assert.False(await room.MoveAsync(Player.X, -1, 4)); // nobody to play against yet
        rooms.Join(room.Code, "guest", "Guest");

        Assert.False(await room.MoveAsync(Player.O, -1, 4)); // not O's turn
        Assert.True(await room.MoveAsync(Player.X, -1, 4));
        Assert.False(await room.MoveAsync(Player.X, -1, 0)); // X can't move twice
        Assert.True(await room.MoveAsync(Player.O, -1, 0));
        Assert.Equal(2, room.Engine.MoveHistory.Count);
    }

    [Fact]
    public async Task Room_BothPlayersSeeEveryMove_AndAnEmptyRoomCloses()
    {
        var rooms = CreateRooms();
        var room = await rooms.CreateAsync("host", "Host", GameType.TicTacToe, TicTacToe);
        rooms.Join(room.Code, "guest", "Guest");
        int notifications = 0;
        room.Engine.GameStateChanged += () => { notifications++; return Task.CompletedTask; };

        await room.MoveAsync(Player.X, -1, 4);
        Assert.Equal(1, notifications);

        rooms.Leave(room, "host");
        Assert.Equal(1, rooms.RoomCount);
        rooms.Leave(room, "guest");
        Assert.Equal(0, rooms.RoomCount);
    }

    [Fact]
    public void OnlineBattleship_EachSeatSeesOnlyItsOwnFleet()
    {
        var rules = new BattleshipRules();
        var board = BattleshipTests.FleetsPlaced(rules);
        int xShip = Enumerable.Range(0, 100).First(i => board[i] == Player.X);
        int oShip = Enumerable.Range(100, 100).First(i => board[i] == Player.O);

        bool Visible(int cell, Player seat, Player toMove) => PieceVisibility.IsVisible(
            GameType.Battleship, cell, board[cell], board.GetPiece(cell), GameResult.InProgress, GameMode.Online, toMove, seat);

        foreach (var toMove in new[] { Player.X, Player.O })
        {
            Assert.True(Visible(xShip, Player.X, toMove));
            Assert.False(Visible(oShip, Player.X, toMove));
            Assert.True(Visible(oShip, Player.O, toMove));
            Assert.False(Visible(xShip, Player.O, toMove));
            // A spectator (no seat) sees neither fleet: a player can't peek from a second tab.
            Assert.False(Visible(xShip, Player.None, toMove));
            Assert.False(Visible(oShip, Player.None, toMove));
        }
    }

    // ── Replay / move attribution ────────────────────────────────────

    [Fact]
    public async Task Replay_RebuildsAnyEarlierPosition_AndRecordsWhoMoved()
    {
        var ai = new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]);
        var engine = new GameEngine(ai, [new TicTacToeRules(), new MancalaRules()], Mock.Of<ILogger<GameEngine>>());
        var config = new BoardConfiguration(MancalaRules.BoardDimension, MancalaRules.BoardDimension);
        await engine.StartGame(GameType.Mancala, GameMode.PvP, Difficulty.Easy, config);

        await engine.HumanMove(-1, 2);   // X: extra turn
        await engine.HumanMove(-1, 5);   // X again
        await engine.HumanMove(-1, 8);   // O

        Assert.Equal([Player.X, Player.X, Player.O], engine.MoveMovers);

        var (start, startToMove) = engine.GetPositionAfter(0);
        Assert.Equal(4, start.GetCount(2));
        Assert.Equal(Player.X, startToMove);

        var (afterOne, toMove) = engine.GetPositionAfter(1);
        Assert.Equal(0, afterOne.GetCount(2));
        Assert.Equal(1, afterOne.GetCount(MancalaRules.XStore));
        Assert.Equal(Player.X, toMove);  // still X: the extra turn
        Assert.Equal(3, engine.MoveHistory.Count); // the live game is untouched
    }
}
