using BoardGames.App.Core.Models;

namespace BoardGames.Tests.Core;

public class GameCategoryTests
{
    [Fact]
    public void EveryGame_HasAKind()
    {
        var missing = Enum.GetValues<GameType>().Where(g => !GameCategories.IsAssigned(g)).ToList();
        Assert.True(missing.Count == 0, "No category for: " + string.Join(", ", missing));
    }

    [Fact]
    public void EveryKind_HasGames_AndAName()
    {
        foreach (var category in GameCategories.All)
        {
            Assert.Contains(GameCatalog.All, g => GameCategories.For(g.Type) == category);
            Assert.False(string.IsNullOrWhiteSpace(GameCategories.Name(category)));
        }
    }

    [Theory]
    [InlineData("chess", GameType.Chess)]
    [InlineData("CHINESE chess", GameType.Xiangqi)]
    [InlineData("konane", GameType.Konane)]        // Kōnane, without the macron
    [InlineData("sowing", GameType.Bao)]           // by its kind
    [InlineData("hidden fleet", GameType.Battleship)] // by its tagline
    public void Search_FindsAGame_ByName_TaglineOrKind(string query, GameType expected)
    {
        Assert.True(GameCategories.Matches(GameCatalog.Get(expected), query));
    }

    [Fact]
    public void Search_NeedsEveryWord_AndAnEmptySearchFindsEverything()
    {
        Assert.False(GameCategories.Matches(GameCatalog.Get(GameType.Chess), "chess dice"));
        Assert.All(GameCatalog.All, g => Assert.True(GameCategories.Matches(g, "  ")));
    }
}
