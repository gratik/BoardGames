using BoardGames.App.Core.Progress;
using BoardGames.App.Core.Tour;

namespace BoardGames.Tests.Core;

public class WorldTourTests
{
    private static PlayerProgress Won(params GameType[] games) =>
        new(games.ToDictionary(g => g, _ => new GameRecord(Wins: 1)), new HashSet<GameType>(), new HashSet<string>(), new Dictionary<string, DateTime>());

    [Fact]
    public void EveryGameIsOneStop()
    {
        var stops = WorldTour.AllStops.Select(s => s.Game).ToList();
        Assert.Equal(stops.Count, stops.Distinct().Count());
        Assert.Equal(GameCatalog.All.Select(g => g.Type).Order(), stops.Order());
    }

    [Fact]
    public void EveryStopHasItsHistory() =>
        Assert.All(WorldTour.AllStops, s =>
        {
            Assert.False(string.IsNullOrWhiteSpace(s.Place));
            Assert.False(string.IsNullOrWhiteSpace(s.Era));
            Assert.False(string.IsNullOrWhiteSpace(s.Story));
        });

    [Fact]
    public void EveryRegionHasEnoughStopsToOpenTheNext() =>
        Assert.All(WorldTour.Regions, r => Assert.True(r.Stops.Count >= WorldTour.WinsToAdvance, r.Name));

    [Fact]
    public void OnlyTheFirstRegionIsOpenAtTheStart()
    {
        Assert.True(WorldTour.IsOpen(PlayerProgress.Empty, 0));
        Assert.All(Enumerable.Range(1, WorldTour.Regions.Count - 1), i => Assert.False(WorldTour.IsOpen(PlayerProgress.Empty, i)));
        Assert.Equal(WorldTour.Regions[0].Stops[0], WorldTour.NextStop(PlayerProgress.Empty));
    }

    [Fact]
    public void ClearingTwoStops_OpensTheNextRegion()
    {
        var first = WorldTour.Regions[0].Stops;
        var one = Won(first[0].Game);
        Assert.False(WorldTour.IsOpen(one, 1));
        Assert.Equal(first[1], WorldTour.NextStop(one));

        var two = Won(first[0].Game, first[1].Game);
        Assert.True(WorldTour.IsOpen(two, 1));
        Assert.False(WorldTour.IsOpen(two, 2));
        Assert.Equal(2, WorldTour.ClearedIn(two, WorldTour.Regions[0]));
        Assert.Equal(first[2], WorldTour.NextStop(two)); // the earlier region's stops come first
    }

    [Fact]
    public void LossesAndDrawsDoNotClearAStop()
    {
        var game = WorldTour.Regions[0].Stops[0].Game;
        var progress = new PlayerProgress(new Dictionary<GameType, GameRecord> { [game] = new(Losses: 3, Draws: 2) },
            new HashSet<GameType>(), new HashSet<string>(), new Dictionary<string, DateTime>());
        Assert.False(WorldTour.IsCleared(progress, game));
    }

    [Fact]
    public void WinningEverything_FinishesTheTour_AndEarnsBothBadges()
    {
        var all = Won([.. GameCatalog.All.Select(g => g.Type)]);
        Assert.Null(WorldTour.NextStop(all));
        Assert.True(WorldTour.EveryRegionVisited(all));
        var earned = AchievementCatalog.NewlyEarned(all).Select(a => a.Id).ToList();
        Assert.Contains("globetrotter", earned);
        Assert.Contains("world-champion", earned);
    }

    [Fact]
    public void OneWinInEveryRegion_IsAGlobetrotter_NotYetAChampion()
    {
        var progress = Won([.. WorldTour.Regions.Select(r => r.Stops[0].Game)]);
        var earned = AchievementCatalog.NewlyEarned(progress).Select(a => a.Id).ToList();
        Assert.Contains("globetrotter", earned);
        Assert.DoesNotContain("world-champion", earned);
    }
}
