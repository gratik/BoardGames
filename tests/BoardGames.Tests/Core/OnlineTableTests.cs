using System;
using BoardGames.App.Components.Game.Rendering;
using BoardGames.App.Core.Services.Cards;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.Tests.Core;

/// <summary>Online rooms for three to six: a seat each, computers in the empty ones, and rematches round the table.</summary>
public class OnlineTableTests
{
    private static IServiceScopeFactory Scopes()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IAiStrategy, RandomStrategy>();
        services.AddSingleton<IAiStrategy, WeightedStrategy>();
        services.AddSingleton<IAiStrategy, MinimaxStrategy>();
        services.AddSingleton<IAiPlayer, AiPlayer>();
        foreach (var game in GameCatalog.All) services.AddScoped(typeof(IGameRules), game.RulesType);
        services.AddScoped<IGameEngine, GameEngine>();
        services.AddSingleton(Mock.Of<ILogger<GameEngine>>());
        return services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
    }

    private static BoardConfiguration Hearts()
    {
        var game = GameCatalog.Get(GameType.Hearts);
        return new BoardConfiguration(game.BoardSize, game.WinLength ?? game.BoardSize, Math.Max(1, game.Depth)) { Players = 4 };
    }

    private static readonly IAiPlayer Ai = new AiPlayer([new RandomStrategy(new Random(3)), new WeightedStrategy(), new MinimaxStrategy()]);

    /// <summary>Plays one move for a person, as the computer would choose it.</summary>
    private static async Task PlayForAsync(OnlineRoom room, Player seat)
    {
        Assert.Equal(seat, room.Engine.CurrentPlayer);
        int move = Ai.ChooseMove(room.Engine.Board, seat, Difficulty.Easy, room.Engine.Rules);
        Assert.True(await room.MoveAsync(seat, move / 10000 - 1, move % 10000));
    }

    [Theory]
    [InlineData("harmony")]
    [InlineData("quorvex")]
    public async Task OrchardPartnersSeeOnlyTheirOwnKeyThroughoutAnOnlineTurn(string word)
    {
        var rooms = new OnlineRoomService(Scopes());
        var config = new BoardConfiguration(12,12) { Players = 2, Variant = 1 };
        var room = await rooms.CreateAsync("ann", "Ann", GameType.OrchardEcho, config, "a");
        rooms.Join(room.Code, "bob", "Bob", "b");
        rooms.Join(room.Code, "cat", "Cat", "c");
        Assert.Equal(Player.None, room.SeatOf("cat"));
        Assert.True(await room.MoveAsync(Player.X, TableGame.DealFrom, 143));
        foreach (var clue in OrchardEchoRules.ClueMoves(word, 2))
        {
            Assert.Null(OrchardEchoRules.ClueInPlay(room.Engine.Board));
            Assert.False(await room.MoveAsync(Player.O, clue.From, clue.To));
            Assert.True(await room.MoveAsync(Player.X, clue.From, clue.To));
        }
        var b = room.Engine.Board;
        foreach (var id in new[] { "ann", "bob", "cat" })
        {
            var viewer = room.SeatOf(id);
            var scene = BoardSceneState.Build(room.Engine, new(), [], null, viewer: viewer);
            Assert.Empty(scene.LastMove);
            Assert.Equal(word, scene.OrchardWords![85]);
            for (int j=0;j<25;j++)
            {
                Assert.Equal(0,scene.Counts[60+j]);
                Assert.Equal(0,scene.Counts[111+j]);
                int expected = viewer==Player.None ? 0 : b.GetCount((viewer==Player.X?60:111)+j);
                Assert.Equal(expected,scene.Counts[OrchardEchoRules.Tiles[j]]/1000);
            }
        }
        int frost = OrchardEchoRules.Tiles[Enumerable.Range(0,25).First(j => b.GetCount(60+j)==4)];
        Assert.False(await room.MoveAsync(Player.None,-1,frost));
        Assert.False(await room.MoveAsync(Player.X,-1,frost));
        Assert.True(await room.MoveAsync(Player.O,-1,frost));
        Assert.Equal(GameResult.SharedLoss,room.Engine.Result);
        Assert.Contains("frost",room.Engine.ResultReason);
    }

    [Fact]
    public async Task HomeworldsSeatsAndSpectatorSeeOnlyTheirOwnAndPublicRoles()
    {
        var rooms = new OnlineRoomService(Scopes());
        var config = new BoardConfiguration(28, 28) { Players = 3, Variant = HomeworldsRules.Secret };
        var room = await rooms.CreateAsync("ann", "Ann", GameType.Homeworlds, config, "a");
        foreach (var id in new[] { "bob", "cat", "dan" }) rooms.Join(room.Code, id, id, id);
        Assert.Equal(Player.None, room.SeatOf("dan"));
        Assert.False(await room.MoveAsync(Player.None, TableGame.DealFrom, 0));
        Assert.True(await room.MoveAsync(Player.X, TableGame.DealFrom, 0));
        var engine = room.Engine;
        foreach (var id in new[] { "ann", "bob", "cat", "dan" })
        {
            var viewer = room.SeatOf(id);
            var scene = BoardSceneState.Build(engine, new(), [], null, viewer: viewer);
            Assert.Empty(scene.LastMove);
            Assert.DoesNotContain(TableGame.DealFrom, scene.Counts);
            foreach (var side in room.Seats)
                Assert.Equal(viewer == side, HomeworldsRules.Role(engine.Board, side, viewer) != null);
        }
        // South is Evil. Sacrificing the only ship and ending the turn awards both Good seats the win.
        foreach (int k in new[] { 10, 2, 8, 9, 2, 8, 10, 2, 8 })
            Assert.True(await room.MoveAsync(engine.CurrentPlayer, -1, HomeworldsRules.BankCell(k)));
        Assert.True(await room.MoveAsync(Player.X, HomeworldsRules.ActFrom + 4, 0));
        Assert.True(await room.MoveAsync(Player.X, -1, HomeworldsRules.ShipCell(0, 0, 8)));
        Assert.True(await room.MoveAsync(Player.X, HomeworldsRules.EndFrom, 0));
        Assert.Equal($"{room.NameOf(Player.O)} and {room.NameOf(Player.P3)}", engine.WinnerNames(room.NameOf));
        Assert.Equal("Evil", HomeworldsRules.Role(engine.Board, Player.X, Player.None));
        Assert.Null(HomeworldsRules.Role(engine.Board, Player.O, Player.None));
    }

    [Fact]
    public async Task ARoomForFour_HasFourSeats_AndWaitsUntilTheyAreFilled()
    {
        var rooms = new OnlineRoomService(Scopes());
        var room = await rooms.CreateAsync("host", "Ann", GameType.Hearts, Hearts(), "c1");

        Assert.Equal([Player.X, Player.O, Player.P3, Player.P4], room.Seats);
        Assert.Equal(3, room.EmptySeats);
        Assert.False(room.IsFull);

        rooms.Join(room.Code, "bob", "Guest", "c2");
        rooms.Join(room.Code, "cat", "Guest", "c3");
        Assert.Equal(Player.P3, room.SeatOf("cat"));
        Assert.Equal("Guest 2", room.NameOf(Player.P3));
        Assert.Equal(1, room.EmptySeats);

        int move = Ai.ChooseMove(room.Engine.Board, room.Engine.CurrentPlayer, Difficulty.Easy, room.Engine.Rules);
        Assert.False(await room.MoveAsync(room.Engine.CurrentPlayer, move / 10000 - 1, move % 10000)); // not until everyone is here
    }

    [Fact]
    public async Task ComputersFillTheEmptySeats_PlayTheirTurns_AndHandThemToAFriendWhoArrives()
    {
        var rooms = new OnlineRoomService(Scopes());
        var room = await rooms.CreateAsync("host", "Ann", GameType.Hearts, Hearts(), "c1");
        Assert.False(room.IsComputer(Player.O));

        Assert.False(room.FillWithComputers(Player.O)); // only the host may
        Assert.True(room.FillWithComputers(Player.X));
        Assert.True(room.IsFull);
        Assert.True(room.IsComputer(Player.O) && room.IsComputer(Player.P3) && room.IsComputer(Player.P4));
        Assert.Equal("Computer 1", room.NameOf(Player.O));

        // Play until the computers have taken turns and handed the play back to the host.
        for (int i = 0; i < 4 && room.Engine.Result == GameResult.InProgress; i++)
        {
            await room.WaitForComputersAsync(TimeSpan.FromSeconds(20));
            if (room.Engine.CurrentPlayer == Player.X) await PlayForAsync(room, Player.X);
        }
        await room.WaitForComputersAsync(TimeSpan.FromSeconds(20));
        Assert.True(room.Engine.MoveHistory.Count > 4, "the computers should have played");
        Assert.Equal(Player.X, room.Engine.CurrentPlayer); // back to the person, and waiting for them

        // A friend arriving takes over the first computer's seat.
        var seat = rooms.Join(room.Code, "bob", "Guest", "c2")!.SeatOf("bob");
        Assert.Equal(Player.O, seat);
        Assert.False(room.IsComputer(Player.O));
        Assert.True(room.IsSeated(Player.O));
        Assert.True(room.IsFull);
    }

    [Fact]
    public async Task ARematch_NeedsEveryoneSeated_ThenEveryoneMovesRoundASeat()
    {
        var rooms = new OnlineRoomService(Scopes());
        var config = Hearts();
        var room = await rooms.CreateAsync("ann", "Ann", GameType.Hearts, config, "c1");
        rooms.Join(room.Code, "bob", "Guest", "c2");
        rooms.Join(room.Code, "cat", "Guest", "c3");
        Assert.True(room.FillWithComputers(Player.X)); // the fourth seat
        await room.WaitForComputersAsync(TimeSpan.FromSeconds(5));

        Assert.False(await room.RequestRematchAsync(Player.O, GameType.Hearts, config));
        Assert.Equal(Player.O, room.RematchOfferedBy);
        Assert.True(room.HasAgreedToRematch(Player.O));
        Assert.False(room.HasAgreedToRematch(Player.X));
        Assert.False(await room.RequestRematchAsync(Player.X, GameType.Hearts, config));
        Assert.True(await room.RequestRematchAsync(Player.P3, GameType.Hearts, config)); // the computer never needs asking

        Assert.Equal(Player.O, room.SeatOf("ann"));
        Assert.Equal(Player.P3, room.SeatOf("bob"));
        Assert.Equal(Player.P4, room.SeatOf("cat"));
        Assert.True(room.IsComputer(Player.X));
        Assert.Equal(Player.None, room.RematchOfferedBy);
    }

    [Fact]
    public async Task AFullTableWithComputers_SurvivesARestart()
    {
        var store = new MemoryRoomStore();
        var rooms = new OnlineRoomService(Scopes(), store);
        var room = await rooms.CreateAsync("ann", "Ann", GameType.Hearts, Hearts(), "c1", Difficulty.Hard);
        rooms.Join(room.Code, "bob", "Guest", "c2");
        room.FillWithComputers(Player.X);
        await rooms.FlushAsync();

        var after = new OnlineRoomService(Scopes(), store);
        Assert.Equal(1, await after.RestoreAllAsync());
        var back = after.Find(room.Code)!;
        Assert.Equal(4, back.Seats.Count);
        Assert.Equal(Difficulty.Hard, back.Difficulty);
        Assert.True(back.IsComputer(Player.P3) && back.IsComputer(Player.P4));
        Assert.Equal("Computer 2", back.NameOf(Player.P4));
        Assert.Same(back, after.Rejoin(room.Code, "bob", "c9"));
        Assert.Equal(Player.O, back.SeatOf("bob"));
    }

    [Fact]
    public void AVersionOneSave_StillReadsAsTwoSeats()
    {
        var old = new RoomSnapshot { Version = 1, Code = "ABCDE", Game = "TicTacToe", XKey = "k1", OKey = null, XName = "Ann" };
        var seats = old.AllSeats();
        Assert.Equal(["X", "O"], seats.Select(s => s.Side));
        Assert.Equal("k1", seats[0].Key);
        Assert.Equal("Ann", seats[0].Name);
    }

    // ── Hosted shows ────────────────────────────────────────────────

    private static async Task<(OnlineRoomService Rooms, OnlineRoom Room)> ShowAsync(int players, double speed = 1)
    {
        var rooms = new OnlineRoomService(Scopes());
        var config = new BoardConfiguration(KnowYourOnionsRules.Size, KnowYourOnionsRules.Size, 1) { Players = players };
        var room = await rooms.CreateAsync("ann", "Ann", GameType.KnowYourOnions, config, "c1");
        room.ShowSpeed = speed;
        return (rooms, room);
    }

    private static async Task UntilAsync(Func<bool> done)
    {
        for (int k = 0; k < 1500 && !done(); k++) await Task.Delay(10);
        Assert.True(done());
    }

    private static KnowYourOnionsRules.Phase PhaseIn(OnlineRoom room) => KnowYourOnionsRules.PhaseOf(room.Engine.Board);

    [Fact]
    public async Task AShow_StartsWhenSomeonePresses_AndTakesOnlyTheFirstOfTwoBuzzes()
    {
        var (rooms, room) = await ShowAsync(2, speed: 10);
        var start = (From: KnowYourOnionsRules.StartFrom + 5, To: KnowYourOnionsRules.TurnCell);
        Assert.False(await room.MoveAsync(Player.X, start.From, start.To)); // nobody to play against yet
        rooms.Join(room.Code, "bob", "Bob", "c2");
        Assert.True(await room.MoveAsync(Player.O, start.From, start.To)); // either may
        room.ShowSpeed = 1; // only the opening runs fast: on a busy PC the buzzers would close before the buzzes arrive
        await UntilAsync(() => PhaseIn(room) == KnowYourOnionsRules.Phase.Listen);

        Assert.False(await room.MoveAsync(Player.X, KnowYourOnionsRules.TimeUpFrom, KnowYourOnionsRules.TurnCell)); // the host's to play
        Assert.False(await room.MoveAsync(Player.X, KnowYourOnionsRules.BuzzFrom(Player.O, 0), KnowYourOnionsRules.PodiumCell(Player.O))); // not X's buzzer

        var buzzes = await Task.WhenAll(new[] { Player.O, Player.X }.Select(p =>
            Task.Run(() => room.MoveAsync(p, KnowYourOnionsRules.BuzzFrom(p, 0), KnowYourOnionsRules.PodiumCell(p)))));
        Assert.Single(buzzes, taken => taken);

        var first = KnowYourOnionsRules.Answering(room.Engine.Board);
        Assert.Equal(first, room.Engine.MoveMovers[^1]);
        int choice = KnowYourOnionsRules.FirstChoiceCell + KnowYourOnionsRules.RightAt(room.Engine.Board);
        Assert.False(await room.MoveAsync(first == Player.X ? Player.O : Player.X, -1, choice));
        Assert.True(await room.MoveAsync(first, -1, choice));
        Assert.True(KnowYourOnionsRules.Score(room.Engine.Board, first) > 0);
    }

    [Fact]
    public async Task AShow_AvoidsWhatAnyoneAtTheTableHasSeen()
    {
        var (rooms, room) = await ShowAsync(2, speed: 200);
        rooms.Join(room.Code, "bob", "Bob", "c2");
        var straight = BoardGames.App.Core.Quiz.OnionBank.Of(BoardGames.App.Core.Quiz.Round.Straight).Select(q => q.Id).ToList();
        room.AddQuestionsShown(straight.Take(50).ToList());
        room.AddQuestionsShown(straight.Skip(40).SkipLast(1).ToList());
        Assert.True(await room.MoveAsync(Player.X, KnowYourOnionsRules.StartFrom, KnowYourOnionsRules.TurnCell));
        await UntilAsync(() => PhaseIn(room) == KnowYourOnionsRules.Phase.Listen);

        Assert.Equal(straight[^1], KnowYourOnionsRules.QuestionNow(room.Engine.Board)!.Id);
        Assert.Equal(straight[^1], ((IRemembersQuestions)room.Engine.Rules).QuestionsShown.Seen[^1]);
    }

    [Fact]
    public async Task AShow_RunsItself_AndWaitsWhileNobodyIsThere()
    {
        var (rooms, room) = await ShowAsync(3, speed: 200);
        room.FillWithComputers(Player.X);
        Assert.Equal(KnowYourOnionsRules.Phase.Opening, PhaseIn(room));
        Assert.True(await room.MoveAsync(Player.X, KnowYourOnionsRules.StartFrom, KnowYourOnionsRules.TurnCell));
        await UntilAsync(() => room.Engine.MoveHistory.Count > 4);

        rooms.Disconnect(room, "ann", "c1");
        await Task.Delay(50);
        int still = room.Engine.MoveHistory.Count;
        await Task.Delay(400);
        Assert.Equal(still, room.Engine.MoveHistory.Count);

        rooms.Rejoin(room.Code, "ann", "c3");
        await UntilAsync(() => room.Engine.Result != GameResult.InProgress);
    }

    [Fact]
    public async Task JassQuietPlayHasTheSameOnlineSceneAndReplays()
    {
        var rooms = new OnlineRoomService(Scopes());
        var config = new BoardConfiguration(CardRules.Size, CardRules.Size) { Players = 4 };
        var room = await rooms.CreateAsync("host", "Ann", GameType.Jass, config, "c1");
        for (int n = 2; n <= 4; n++) rooms.Join(room.Code, $"guest{n}", $"Guest {n}", $"c{n}");
        var engine = room.Engine;
        int seed = Enumerable.Range(0, 100).First(i =>
            JassRules.Melds(CardTable.Load(Cards.CardTestKit.Dealt(new JassRules(), 4, seed: i)).Hands[1], 0).Count > 0);
        Assert.True(await room.MoveAsync(Player.X, CardRules.DealFrom + CardRules.Seeds + seed, CardTable.StockCell));
        Assert.True(await room.MoveAsync(Player.O, CardRules.CodeFrom + JassRules.NameGame, 0));
        int from = CardTable.HandCell(1, 0), to = CardTable.TableCell(1);
        Assert.True(await room.MoveAsync(Player.O, from + JassRules.SilentFrom, to));
        var viewers = room.Seats.Append(Player.None).ToArray();
        string Scene(Player viewer) => System.Text.Json.JsonSerializer.Serialize(BoardSceneState.Build(engine, new(), [], null, viewer: viewer));
        var quiet = viewers.Select(Scene).ToArray();
        var (position, _) = engine.GetPositionAfter(3);
        Assert.Equal(engine.Board.GetCount(to), position.GetCount(to));
        await engine.UndoMove();
        Assert.True(await room.MoveAsync(Player.O, from, to));
        Assert.Equal(quiet, viewers.Select(Scene));
    }

    [Fact]
    public async Task HanahudaCutIsAbsentFromEverySceneAndReplays()
    {
        var rooms = new OnlineRoomService(Scopes());
        var config = new BoardConfiguration(HanahudaRules.Size, HanahudaRules.Size) { Players = 2 };
        var room = await rooms.CreateAsync("host", "Ann", GameType.Hanahuda, config, "c1");
        rooms.Join(room.Code, "guest", "Guest", "c2");
        var engine = room.Engine;
        int to = TableGame.TurnCellOf(engine.Board);
        Assert.True(await room.MoveAsync(Player.X, HanahudaRules.Cut + 7, to));
        int bottom = HanahudaRules.PackStart + 47;
        int card = engine.Board.GetCount(bottom);
        Assert.True(card > 0);
        foreach (var viewer in room.Seats.Append(Player.None))
        {
            var scene = BoardSceneState.Build(engine, new(), [], null, viewer: viewer);
            Assert.Equal(0, scene.Counts[bottom]);
            Assert.Empty(scene.LastMove);
        }
        Assert.True(await room.MoveAsync(Player.X, HanahudaRules.Order, to));
        var (position, _) = engine.GetPositionAfter(1);
        Assert.Equal(card, position.GetCount(bottom));
        await engine.UndoMove();
        Assert.Equal(card, engine.Board.GetCount(bottom));
    }

    [Fact]
    public async Task DouDizhuThreeReopensAfterUndoAndReplay()
    {
        var rooms = new OnlineRoomService(Scopes());
        var config = new BoardConfiguration(CardRules.Size, CardRules.Size) { Players = 3 };
        var room = await rooms.CreateAsync("host", "Ann", GameType.DouDizhu, config, "c1");
        for (int n = 2; n <= 3; n++) rooms.Join(room.Code, $"guest{n}", $"Guest {n}", $"c{n}");
        var engine = room.Engine;
        Assert.True(await room.MoveAsync(Player.X, CardRules.DealFrom + CardRules.Seeds + 7, CardTable.StockCell));
        var opener = engine.CurrentPlayer;
        foreach (int bid in new[] { 0, 1, 2, 3 })
            Assert.True(await room.MoveAsync(engine.CurrentPlayer, CardRules.CodeFrom + DouDizhuRules.Bid + bid, 0));
        Assert.Equal(opener, engine.CurrentPlayer);
        Assert.Empty(CardTable.Load(engine.Board).Stock);
        var (position, next) = engine.GetPositionAfter(4);
        Assert.Equal(opener, next);
        Assert.Equal(DouDizhuRules.BidStage, CardTable.Load(position).Stage);
        await engine.UndoMove();
        Assert.Equal(DouDizhuRules.BidStage, CardTable.Load(engine.Board).Stage);
    }

    [Fact]
    public async Task DouDizhuOnlineMasksEveryOtherHandAndReplaysPicks()
    {
        var rooms = new OnlineRoomService(Scopes());
        var config = new BoardConfiguration(CardRules.Size, CardRules.Size) { Players = 4 };
        var room = await rooms.CreateAsync("host", "Ann", GameType.DouDizhu, config, "c1");
        for (int n = 2; n <= 4; n++) rooms.Join(room.Code, $"guest{n}", $"Guest {n}", $"c{n}");
        var engine = room.Engine;
        Assert.True(await room.MoveAsync(engine.CurrentPlayer, CardRules.DealFrom + 7, CardTable.StockCell));
        var lord = engine.CurrentPlayer;
        var bid = Assert.Single(((DouDizhuRules)engine.Rules).GetActions(engine.Board, lord), a => a.Label == "Bid 3");
        Assert.True(await room.MoveAsync(lord, bid.From, bid.To));
        int last = CardTable.HandCell((int)lord - 1, 32);
        Assert.True(await room.MoveAsync(lord, -1, last));
        foreach (var viewer in room.Seats.Append(Player.None))
        {
            var scene = BoardSceneState.Build(engine, new(), [], null, viewer: viewer);
            for (int seat = 0; seat < 4; seat++)
                for (int k = 0; k < 33; k++)
                {
                    int cell = CardTable.HandCell(seat, k);
                    Assert.Equal((int)viewer == seat + 1 ? engine.Board.GetCount(cell) : 0, scene.Counts[cell]);
                }
        }
        var (position, _) = engine.GetPositionAfter(3);
        Assert.Equal(PieceType.King, position.GetPiece(last));
        await engine.UndoMove();
        Assert.Equal(PieceType.Pawn, engine.Board.GetPiece(last));
        Assert.Equal(position.GetCount(last), engine.Board.GetCount(last));
    }
}
