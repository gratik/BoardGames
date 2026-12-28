namespace BoardGames.Tests.Core;

/// <summary>How long games take, how hard they are to learn and how many they suit: the start screen's filters.</summary>
public class GameTraitsTests
{
    [Fact]
    public void EveryGame_HasALengthAndAnEase()
    {
        var missing = Enum.GetValues<GameType>().Where(g => !GameTraits.IsAssigned(g)).ToList();
        Assert.True(missing.Count == 0, "Add to GameTraits: " + string.Join(", ", missing));
    }

    [Theory]
    [InlineData(GameType.Chess, 2, true)]
    [InlineData(GameType.Chess, 4, false)]
    [InlineData(GameType.Chess, 1, false)]
    [InlineData(GameType.OrchardEcho, 2, true)]
    [InlineData(GameType.OrchardEcho, 3, false)]
    [InlineData(GameType.OrchardEcho, 4, true)]
    [InlineData(GameType.Hearts, 4, true)]
    [InlineData(GameType.Hearts, 2, false)]
    [InlineData(GameType.ChineseCheckers, 6, true)]
    [InlineData(GameType.Klondike, 1, true)]
    [InlineData(GameType.Klondike, 2, false)]
    public void Fits_GoesByTheGamesPlayerCounts(GameType game, int seats, bool fits) =>
        Assert.Equal(fits, PlayOptions.Fits(GameCatalog.Get(game), seats));

    [Fact]
    public void EveryAnswer_LeavesSomethingToPlay()
    {
        Assert.All(Enumerable.Range(1, 6), n => Assert.Contains(GameCatalog.All, g => PlayOptions.Fits(g, n)));
        Assert.All(Enum.GetValues<GameLength>(), l => Assert.Contains(GameCatalog.All, g => GameTraits.Length(g.Type) == l));
        Assert.All(Enum.GetValues<GameEase>(), e => Assert.Contains(GameCatalog.All, g => GameTraits.Ease(g.Type) == e));
    }

    [Theory]
    [InlineData(GameType.Klondike, "1 player")]
    [InlineData(GameType.OrchardEcho, "2 or 4 players")]
    [InlineData(GameType.Chess, "2 players")]
    [InlineData(GameType.Hearts, "4 players")]
    [InlineData(GameType.Ludo, "2 to 4 players")]
    public void Players_ReadsAsWords(GameType game, string words) => Assert.Equal(words, GameTraits.Players(GameCatalog.Get(game)));
}
