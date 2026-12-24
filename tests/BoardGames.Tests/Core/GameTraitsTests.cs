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
    [InlineData(GameType.Chess, GameParty.Two, true)]
    [InlineData(GameType.Chess, GameParty.Four, false)]
    [InlineData(GameType.Chess, GameParty.Alone, false)]
    [InlineData(GameType.Hearts, GameParty.Four, true)]
    [InlineData(GameType.Hearts, GameParty.Two, false)]
    [InlineData(GameType.ChineseCheckers, GameParty.FiveOrMore, true)] // six, though not five
    [InlineData(GameType.Klondike, GameParty.Alone, true)]
    [InlineData(GameType.Klondike, GameParty.Two, false)]
    public void Suits_GoesByTheGamesPlayerCounts(GameType game, GameParty party, bool suits) =>
        Assert.Equal(suits, GameTraits.Suits(GameCatalog.Get(game), party));

    [Fact]
    public void EveryAnswer_LeavesSomethingToPlay()
    {
        Assert.All(Enum.GetValues<GameParty>(), p => Assert.Contains(GameCatalog.All, g => GameTraits.Suits(g, p)));
        Assert.All(Enum.GetValues<GameLength>(), l => Assert.Contains(GameCatalog.All, g => GameTraits.Length(g.Type) == l));
        Assert.All(Enum.GetValues<GameEase>(), e => Assert.Contains(GameCatalog.All, g => GameTraits.Ease(g.Type) == e));
    }

    [Theory]
    [InlineData(GameType.Klondike, "1 player")]
    [InlineData(GameType.Chess, "2 players")]
    [InlineData(GameType.Hearts, "4 players")]
    [InlineData(GameType.Ludo, "2 to 4 players")]
    public void Players_ReadsAsWords(GameType game, string words) => Assert.Equal(words, GameTraits.Players(GameCatalog.Get(game)));
}
