using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Challenges;
using BoardGames.App.Core.GamesNight;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Personalities;
using BoardGames.App.Core.Progress;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Services.Strategies;
using BoardGames.App.Infrastructure;
using BoardGames.App.ViewModels;
using BoardGames.Tests.Infrastructure;

namespace BoardGames.Tests.ViewModels;

/// <summary>Games night, the rivals' ladder, the daily challenge and the rewards, as the page runs them.</summary>
public class HomeViewModelMoreFunTests
{
    private readonly FakeBrowser _browser = new();

    private static AiPlayer Ai() => new([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
    private static IGameRules[] Rules() => GameCatalog.All.Select(g => (IGameRules)Activator.CreateInstance(g.RulesType)!).ToArray();

    private async Task<(HomeViewModel Vm, GameEngine Engine)> CreateAsync(OnlineRoomService? rooms = null, FakeBrowser? browser = null)
    {
        browser ??= _browser;
        var engine = new GameEngine(Ai(), Rules(), Mock.Of<ILogger<GameEngine>>());
        var vm = new HomeViewModel(engine, Ai(), Mock.Of<IStatsService>(), browser.Storage, browser,
            Mock.Of<ILogger<HomeViewModel>>(), Mock.Of<ILogger<CvcScheduler>>(), Mock.Of<ILogger<CameraOverlayManager>>(),
            progress: new LocalStorageProgressService(browser.Storage), rooms: rooms);
        await vm.InitializeAsync();
        return (vm, engine);
    }

    private static readonly int[] FirstPlayerWins = [0, 3, 1, 4, 2], Draw = [0, 1, 2, 4, 3, 5, 7, 6, 8];

    private static async Task PlayAsync(IGameEngine engine, int[] cells)
    {
        foreach (int cell in cells) await engine.HumanMove(-1, cell);
    }

    /// <summary>A seed whose night has Tic-Tac-Toe in game <paramref name="place"/>.</summary>
    private static int Seed(int place) => Enumerable.Range(0, 10_000).First(s => NightCatalog.Pick(2, 3, new Random(s))[place] == GameType.TicTacToe);

    // ── Games night ──

    [Fact]
    public async Task Night_KeepsScore_AndSwapsSeats_AndSurvivesAReload()
    {
        var (vm, engine) = await CreateAsync();
        vm.SeedNight(Seed(0));
        await vm.StartNightAsync(["Ann", " "], 3);

        Assert.Equal(GameMode.PvP, vm.Mode);
        Assert.Equal(("Ann", "Player 2"), (vm.PlayerXName, vm.PlayerOName));
        await PlayAsync(engine, FirstPlayerWins);
        Assert.Equal((3, 0), (vm.Night!.Points(0), vm.Night.Points(1)));
        Assert.True(vm.NightWaiting);

        await vm.HandleUndoMoveAsync(); // a result stands
        Assert.Equal(5, engine.MoveHistory.Count);

        await vm.NextNightGameAsync();
        Assert.Equal(vm.Night!.Games[1], vm.SelectedGame);
        Assert.Equal(("Player 2", "Ann"), (vm.PlayerXName, vm.PlayerOName)); // the other one goes first now

        var (again, _) = await CreateAsync();
        Assert.Equal(3, again.Night!.Points(0));
        Assert.True(again.NightPlaying);
        Assert.Equal(("Player 2", "Ann"), (again.PlayerXName, again.PlayerOName));
    }

    [Fact]
    public async Task Night_SurvivesStartingItsGameOver_ButNotAnotherGame()
    {
        var (vm, _) = await CreateAsync();
        await vm.StartNightAsync(["Ann", "Bo"], 3);
        await vm.StartNewGameAsync();
        Assert.True(vm.NightPlaying);
        Assert.Equal("Ann", vm.PlayerXName);

        await vm.HandleGameTypeChangedAsync(GameType.Chess);
        Assert.Null(vm.Night);
        Assert.Equal("White", vm.PlayerXName);
    }

    [Fact]
    public async Task OnlineNight_ScoresFollowThePlayers_AndEveryoneMustBeReady()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IAiPlayer>(Ai());
        foreach (var rules in Rules()) services.AddSingleton(rules);
        services.AddScoped<IGameEngine, GameEngine>();
        services.AddSingleton(Mock.Of<ILogger<GameEngine>>());
        var rooms = new OnlineRoomService(services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>());
        var (host, _) = await CreateAsync(rooms);
        var (guest, _) = await CreateAsync(rooms, new FakeBrowser());
        host.SeedNight(Seed(0));

        await host.StartNightOnlineAsync(2, 3);
        await guest.JoinFromLinkAsync(host.Room!.Code);
        Assert.Equal(["Host", "Guest"], guest.Night!.Players);

        var room = host.Room!;
        foreach (var (cell, i) in FirstPlayerWins.Select((c, i) => (c, i))) await room.MoveAsync(i % 2 == 0 ? Player.X : Player.O, -1, cell);
        Assert.Equal((3, 0), (guest.Night!.Points(0), guest.Night.Points(1)));

        await host.NextNightGameAsync();
        Assert.True(host.NightWaiting); // not without the guest
        await guest.NextNightGameAsync();

        Assert.True(room.NightPlaying);
        Assert.Equal(room.Night!.Games[1], room.Engine.GameType);
        Assert.Equal(room.Engine.GameType, guest.SelectedGame);
        Assert.Equal((Player.O, 0), (host.Seat, host.NightMe)); // moved round, still the same player
        Assert.Equal(["Host", "Guest"], guest.Night!.Players);

        var saved = room.Snapshot();
        Assert.Equal([0], saved.NightWinners!);
        Assert.True(saved.NightPlaying);
        Assert.Equal([1, 0], saved.Seats!.Select(s => s.NightPlayer));

        guest.Dispose();
        host.Dispose();
    }

    // ── Rivals ──

    [Fact]
    public async Task Rivals_RememberTheScore_AndTheLastGame()
    {
        var (vm, engine) = await CreateAsync();
        vm.SeedBanter(1);
        await vm.PlayRivalAsync("blaze", GameType.TicTacToe);
        Assert.Equal((GameMode.PvC, "Blaze"), (vm.Mode, vm.Personality!.Name));
        Assert.Contains(vm.Banter, vm.Personality.Hello); // a first meeting

        await PlayAsync(engine, FirstPlayerWins);
        var record = vm.Progress.RivalFor("blaze");
        Assert.Equal((1, 0), (record.Wins, record.Losses));
        Assert.Contains(GameType.TicTacToe, record.BeatenAt);

        await vm.StartNewGameAsync();
        Assert.DoesNotContain(vm.Banter, vm.Personality!.Hello);
        Assert.DoesNotContain("{", vm.Banter);
        vm.Dispose();
    }

    [Fact]
    public async Task TheDuchessAndDozy_PlayTheirOwnLevel()
    {
        var (vm, _) = await CreateAsync();
        await vm.PlayRivalAsync("duchess", GameType.ConnectFour);
        Assert.Equal(Difficulty.Hard, vm.Difficulty);
        await vm.SetPersonalityAsync("dozy");
        Assert.Equal(Difficulty.Easy, vm.Difficulty);
        vm.Dispose();
    }

    // ── The daily challenge ──

    [Fact]
    public async Task Challenge_DealsTheDaysGame_AndTheFirstScoreStands()
    {
        var (vm, engine) = await CreateAsync();
        await vm.StartChallengeAsync();
        Assert.Equal(vm.Challenge.Game, vm.SelectedGame);
        Assert.True(vm.PlayingChallenge);
        Assert.Null(vm.ChallengeResult);

        await vm.FinishChallengeAsync();
        var score = vm.ChallengeResult!;
        Assert.Equal(0, score.Moves);

        await engine.TriggerAiMove();
        await vm.FinishChallengeAsync();
        Assert.Equal(score, vm.ChallengeResult);

        await vm.StartNewGameAsync();
        Assert.False(vm.PlayingChallenge);
        vm.Dispose();
    }

    [Theory]
    [InlineData(-3, true)]
    [InlineData(1, true)] // a friend whose tomorrow has begun
    [InlineData(5, false)]
    public async Task ChallengeLink_OffersThatDay_WithoutDealing(int days, bool opens)
    {
        var (vm, engine) = await CreateAsync();
        await vm.OpenChallengeLinkAsync(vm.Today.AddDays(days).ToString("yyyy-MM-dd"));
        Assert.Equal(vm.Today.AddDays(opens ? days : 0), vm.Challenge.Day);
        Assert.True(vm.ShowLobby);
        Assert.Empty(engine.MoveHistory);
    }

    // ── Rewards ──

    [Fact]
    public async Task Rewards_CanBeUsedOnceEarned_AndStayEarned()
    {
        var (vm, engine) = await CreateAsync();
        await vm.ChooseRewardAsync(RewardKind.Pieces, "metal");
        Assert.Equal("", vm.Graphics.PieceLook); // not yet

        await vm.PlayRivalAsync("duchess", GameType.TicTacToe); // Hard
        await PlayAsync(engine, FirstPlayerWins);
        await vm.ChooseRewardAsync(RewardKind.Pieces, "metal");
        Assert.Equal("metal", vm.Graphics.PieceLook);

        await vm.ResetRecordsAsync();
        Assert.Contains("metal", RewardCatalog.Earned(vm.Progress).Select(r => r.Id));
        vm.Dispose();
    }
}
