using System;
using System.Linq;

namespace BoardGames.Tests.Core;

public class GameCatalogTests
{
    [Fact]
    public void EveryGame_HasAFriendlyDisplayName()
    {
        foreach (var game in Enum.GetValues<GameType>())
        {
            var name = GameCatalog.DisplayName(game);
            Assert.False(string.IsNullOrWhiteSpace(name));
            if (game.ToString().Any(char.IsUpper) && game.ToString().Skip(1).Any(char.IsUpper))
                Assert.NotEqual(game.ToString(), name); // multi-word enum names need spaces
        }
    }

    [Fact]
    public void PageTitle_NamesTheGameAndTheApp()
    {
        Assert.Equal("Chess · Board Games", GameCatalog.PageTitle(GameType.Chess));
        Assert.Equal("Nine Men's Morris · Board Games", GameCatalog.PageTitle(GameType.NineMensMorris));
    }
}
