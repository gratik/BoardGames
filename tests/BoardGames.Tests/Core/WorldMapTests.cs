using System.Linq;
using BoardGames.App.Core.World;

namespace BoardGames.Tests.Core;

/// <summary>The world map: every country can be drawn, as a shape or a dot, and the count matches the coverage list.</summary>
public class WorldMapTests
{
    [Fact]
    public void EveryCountry_HasAShapeOrADot()
    {
        Assert.True(WorldMap.Width > 0 && WorldMap.Height > 0);
        var missing = Countries.Sovereign.Where(c => !WorldMap.Paths.ContainsKey(c.Code) && !WorldMap.Dots.ContainsKey(c.Code)).Select(c => c.Name).ToList();
        Assert.Empty(missing);
        Assert.All(WorldMap.Paths.Keys, code => Assert.True(Countries.Exists(code), code));
    }

    [Fact]
    public void TheCoveredCount_MatchesTheMissingList()
    {
        Assert.Equal(Countries.Sovereign.Count() - GameOrigins.Missing(playedIn: true).Count, GameOrigins.CoveredCount());
    }
}
