using System;
using System.Linq;
using BoardGames.App.Core.World;

namespace BoardGames.Tests.Core;

/// <summary>Every game has an origin for the world map and timeline, with real country codes and sensible years.</summary>
public class GameOriginsTests
{
    [Fact]
    public void EveryGameHasExactlyOneWholeGameOrigin()
    {
        foreach (var game in Enum.GetValues<GameType>())
            Assert.True(GameOrigins.All.Count(o => o.Game == game && o.Variant is null) == 1, $"{game} needs one origin for the game as a whole");
    }

    [Fact]
    public void CountryCodesAreReal_AndHomesArePlayedIn()
    {
        foreach (var o in GameOrigins.All)
        {
            Assert.All(o.From.Concat(o.PlayedIn), c => Assert.True(Countries.Exists(c), $"{o.Game}: no country {c}"));
            Assert.All(o.From, c => Assert.Contains(c, o.PlayedIn));
        }
    }

    [Fact]
    public void VariantOrigins_NameRealVariants()
    {
        foreach (var o in GameOrigins.All.Where(o => o.Variant is not null))
            Assert.Contains(o.Variant, GameCatalog.Get(o.Game).Variants!.Select(v => v.Name));
    }

    [Fact]
    public void YearsAreSensible()
    {
        Assert.All(GameOrigins.All.Where(o => o.Year is not null), o => Assert.InRange(o.Year!.Value, -3500, 2026));
        Assert.All(GameOrigins.All.Where(o => o.Exact), o => Assert.NotNull(o.Year));
    }

    [Fact]
    public void Countries_HasEveryUnMemberAndTheThreeOthers()
    {
        Assert.Equal(196, Countries.Sovereign.Count());
        Assert.True(Countries.Exists("VA") && Countries.Exists("PS") && Countries.Exists("TW"));
        Assert.False(Countries.Of("GL")!.IsCountry); // Greenland is a territory
    }

    [Fact]
    public void Coverage_CountsPlayedInAsWellAsOrigin()
    {
        int byOrigin = GameOrigins.ByCountry(playedIn: false).Keys.Count(c => Countries.Of(c)!.IsCountry);
        int byPlay = GameOrigins.ByCountry(playedIn: true).Keys.Count(c => Countries.Of(c)!.IsCountry);
        Assert.True(byPlay > byOrigin);
        Assert.Equal(196 - byPlay, GameOrigins.Missing(playedIn: true).Count);
    }
}
