using Microsoft.Extensions.Logging;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Services.Strategies;
using BoardGames.App.ViewModels;
using BoardGames.Tests.Infrastructure;

namespace BoardGames.Tests.ViewModels;

/// <summary>Starred games and the games played last, for the rows at the top of the start screen.</summary>
public class HomeViewModelFavouritesTests
{
    private readonly FakeBrowser _browser = new();

    private HomeViewModel Create()
    {
        var ai = new AiPlayer([new RandomStrategy(new Random(1)), new WeightedStrategy(), new MinimaxStrategy()]);
        var rules = GameCatalog.All.Select(g => (IGameRules)Activator.CreateInstance(g.RulesType)!).ToArray();
        var engine = new GameEngine(ai, rules, Mock.Of<ILogger<GameEngine>>());
        return new HomeViewModel(engine, ai, Mock.Of<IStatsService>(), _browser.Storage, _browser,
            Mock.Of<ILogger<HomeViewModel>>(), Mock.Of<ILogger<CvcScheduler>>(), Mock.Of<ILogger<CameraOverlayManager>>());
    }

    [Fact]
    public async Task Favourites_ToggleAndAreKeptForTheNextVisit()
    {
        var vm = Create();
        await vm.InitializeAsync();

        await vm.ToggleFavouriteAsync(GameType.Chess);
        await vm.ToggleFavouriteAsync(GameType.Go);
        await vm.ToggleFavouriteAsync(GameType.Hearts);
        await vm.ToggleFavouriteAsync(GameType.Go); // unstarred again

        Assert.Equal([GameType.Chess, GameType.Hearts], vm.Favourites);
        Assert.True(vm.IsFavourite(GameType.Chess));
        Assert.False(vm.IsFavourite(GameType.Go));

        var next = Create();
        await next.InitializeAsync();
        Assert.Equal([GameType.Chess, GameType.Hearts], next.Favourites);
    }

    [Fact]
    public async Task RecentGames_PutTheLastPlayedFirst_WithoutRepeats_UpToTheLimit()
    {
        var vm = Create();
        await vm.InitializeAsync();
        var games = GameCatalog.All.Select(g => g.Type).Take(HomeViewModel.RecentLimit + 2).ToList();

        foreach (var game in games) await vm.PlayFromLobbyAsync(game);
        await vm.PlayFromLobbyAsync(games[^3]); // played again: moves to the front, not added twice

        Assert.Equal(HomeViewModel.RecentLimit, vm.RecentGames.Count);
        Assert.Equal(games[^3], vm.RecentGames[0]);
        Assert.Equal(games[^1], vm.RecentGames[1]);
        Assert.Equal(vm.RecentGames.Count, vm.RecentGames.Distinct().Count());

        var next = Create();
        await next.InitializeAsync();
        Assert.Equal(vm.RecentGames, next.RecentGames);
    }

    [Fact]
    public async Task StoredNamesThatAreNoLongerGames_AreSkipped()
    {
        _browser.Local[HomeViewModel.FavouritesKey] = """["Chess","NoSuchGame","Chess"]""";
        var vm = Create();
        await vm.InitializeAsync();
        Assert.Equal([GameType.Chess], vm.Favourites);
    }
}
