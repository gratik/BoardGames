using System;
using System.IO;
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

    /// <summary>docs/world-coverage.md is written from this data; variants with their own homes count too. When it falls behind, the failure shows the line it should have.</summary>
    [Fact]
    public void TheCoveragePage_SaysWhatTheDataSays()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "BoardGames.slnx"))) dir = dir.Parent;
        string page = File.ReadAllText(Path.Combine(dir.FullName, "docs", "world-coverage.md"));

        int all = Countries.Sovereign.Count(), byOrigin = all - GameOrigins.Missing(playedIn: false).Count, byPlay = all - GameOrigins.Missing(playedIn: true).Count;
        Assert.Contains($"(where a game was made or first recorded): {byOrigin} of {all} countries.", page);
        Assert.Contains($"isn't counted): {byPlay} of {all} countries.", page);

        var covered = GameOrigins.ByCountry(playedIn: true);
        string expected = string.Join(", ", covered.Where(c => Countries.Of(c.Key)!.IsCountry).Select(c => (Countries.Of(c.Key)!.Name, Games: c.Value.Count))
            .OrderBy(c => c.Name, StringComparer.InvariantCultureIgnoreCase).Select(c => $"{c.Name} ({c.Games})")) + ".";
        string listed = page.Split('\n').Select(l => l.Trim()).Single(l => l.StartsWith("Afghanistan ("));
        Assert.True(expected == listed, "The list of countries should be:\n" + expected);
    }
}
