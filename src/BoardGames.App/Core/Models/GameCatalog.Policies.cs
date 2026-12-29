using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Cards;

namespace BoardGames.App.Core.Models;

public static partial class GameCatalog
{
    // Even a finished replay could reveal cards the players never showed.
    public static bool KeepsHandsPrivate(this GameType game, int variant = 0) =>
        game is GameType.Mus or GameType.Truco
        || game == GameType.Knockabout && variant == KnockaboutRules.IslandVariant;

    public static bool WaitingForDeal(this GameType game, Board board) =>
        game.KeepsHandsPrivate() && CardTable.BetweenHands(board);

    public static bool Cooperative(GameType game, int variant) =>
        Cooperative(game) || game == GameType.OrchardEcho && variant is >= 1 and <= 3;

    public static bool Cooperative(GameType game) => game == GameType.Firebreak;
}
