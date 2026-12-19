using System;
using System.Linq;
using BoardGames.App.Components.Dialogs;
using BoardGames.App.Core.Interfaces;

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
            // "FreeCell" really is written as one word.
            if (game != GameType.FreeCell && game.ToString().Any(char.IsUpper) && game.ToString().Skip(1).Any(char.IsUpper))
                Assert.NotEqual(game.ToString(), name); // multi-word enum names need spaces
        }
    }

    [Fact]
    public void PageTitle_NamesTheGameAndTheApp()
    {
        Assert.Equal("Chess · Board Games", GameCatalog.PageTitle(GameType.Chess));
        Assert.Equal("Nine Men's Morris · Board Games", GameCatalog.PageTitle(GameType.NineMensMorris));
    }

    [Fact]
    public void EveryGame_IsInTheCatalogExactlyOnce()
    {
        Assert.Equal(Enum.GetValues<GameType>().Order(), GameCatalog.All.Select(g => g.Type).Order());
    }

    [Fact]
    public void EveryCatalogEntry_NamesRulesForThatGame()
    {
        foreach (var game in GameCatalog.All)
        {
            var rules = Assert.IsAssignableFrom<IGameRules>(Activator.CreateInstance(game.RulesType));
            Assert.Equal(game.Type, rules.Type);
            Assert.True(game.BoardSize > 0 && game.Depth > 0);
        }
    }

    [Fact]
    public void EveryCatalogBoard_CanBeSetUp()
    {
        foreach (var game in GameCatalog.All)
        {
            var rules = (IGameRules)Activator.CreateInstance(game.RulesType)!;
            var board = new Board(new BoardConfiguration(game.BoardSize, game.WinLength ?? game.BoardSize, game.Depth) { Players = game.DefaultPlayers });
            rules.InitializeBoard(board);
            Assert.NotEmpty(rules.GetAvailableMoves(board, Player.X).Concat(rules.GetAvailableMoves(board, Player.O)));
        }
    }

    [Fact]
    public void EveryGame_HasAHelpPage()
    {
        foreach (var game in GameCatalog.All)
            Assert.True(HelpDialog.HelpComponent(game.Type) is not null, $"Missing Components/Help/{game.Type}Help.razor");
    }

    [Fact]
    public void EveryGame_HasAHistoryPage()
    {
        foreach (var game in GameCatalog.All)
            Assert.True(HelpDialog.HistoryComponent(game.Type) is not null, $"Missing Components/History/{game.Type}History.razor");
    }

    [Fact]
    public void SideLabels_ComeFromTheCatalog()
    {
        Assert.Equal("Play White", GameCatalog.SideLabel(GameType.Chess, Player.X));
        Assert.Equal("Set the code", GameCatalog.SideLabel(GameType.CodeBreaker, Player.O));
        Assert.Equal("Play second", GameCatalog.SideLabel(GameType.Hex, Player.O));
    }

    [Theory]
    [InlineData(GameType.Chess, "White", "Black")]
    [InlineData(GameType.Xiangqi, "Red", "Black")]
    [InlineData(GameType.Shogi, "Black", "White")]
    [InlineData(GameType.BaghChal, "Goats", "Tigers")]
    [InlineData(GameType.FoxAndGeese, "Geese", "Fox")]
    [InlineData(GameType.TicTacToe, null, null)]   // "Play first": only an order
    [InlineData(GameType.Hnefatafl, null, null)]   // "Attack", "Defend the king": not names
    [InlineData(GameType.Mahjong, null, null)]
    [InlineData(GameType.Klondike, null, null)]
    public void SideNames_ComeFromThePlayAsLabels_WhereBothSidesHaveOne(GameType game, string? first, string? second)
    {
        Assert.Equal(first, GameCatalog.SideName(game, Player.X));
        Assert.Equal(second, GameCatalog.SideName(game, Player.O));
    }
}
