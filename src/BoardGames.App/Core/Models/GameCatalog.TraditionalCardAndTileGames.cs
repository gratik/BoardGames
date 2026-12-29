using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Cards;

namespace BoardGames.App.Core.Models;

public static partial class GameCatalog
{
    private static IReadOnlyList<GameDescriptor> TraditionalCardAndTileGames() =>
    [
        new(GameType.Dominoes, "Dominoes", typeof(DominoesRules), DominoesRules.Size,
            FirstSide: "Shuffle and deal", SecondSide: "Second seat",
            Icon: "🁣", Tagline: "The draw game with a double-six set: match the ends, draw when you can't, and be first to empty your hand",
            PlayerCounts: DominoesRules.PlayerCounts),
        new(GameType.CrazyEights, "Crazy Eights", typeof(CrazyEightsRules), CrazyEightsRules.Size,
            FirstSide: "Shuffle and deal", SecondSide: "Second seat",
            Icon: "🎴", Tagline: "Follow suit or rank, play an eight to call a new suit, and be first to empty your hand",
            PlayerCounts: CrazyEightsRules.PlayerCounts,
            Variants: CrazyEightsRules.Variants.Select(v => new GameVariant(v, CrazyEightsRules.Size)).ToList()),
        new(GameType.Whist, "Whist", typeof(WhistRules), WhistRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🎩", Tagline: "Two partnerships, thirteen tricks and a trump suit: the Georgian game that grew into bridge",
            PlayerCounts: WhistRules.PlayerCounts,
            Variants: WhistRules.Variants.Select(v => new GameVariant(v, WhistRules.Size)).ToList()),
        new(GameType.Shires, "Shires", typeof(ShiresRules), ShiresRules.Size,
            FirstSide: "Play first", SecondSide: "Play second",
            Icon: "🗺️", Tagline: "Lay land tiles to build a shared map of roads, towns and abbeys, and post your wardens to claim them. For 2 to 4",
            PlayerCounts: ShiresRules.PlayerCounts,
            Variants: ShiresRules.Variants.Select(v => new GameVariant(v, ShiresRules.Size)).ToList()),
        new(GameType.Spades, "Spades", typeof(SpadesRules), SpadesRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "♠️", Tagline: "Bid your tricks with your partner, spades always trump, and watch your bags: the American partnership classic",
            PlayerCounts: SpadesRules.PlayerCounts,
            Variants: SpadesRules.Variants.Select(v => new GameVariant(v, SpadesRules.Size)).ToList()),
        new(GameType.Baloot, "Baloot", typeof(BalootRules), BalootRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "☀️", Tagline: "Buy the turned card as Hokm or Sun, declare your projects, and race your partner to 152: the card game of the Gulf",
            PlayerCounts: BalootRules.PlayerCounts,
            Variants: BalootRules.Variants.Select(v => new GameVariant(v, BalootRules.Size)).ToList()),
        new(GameType.Belot, "Belot", typeof(BelotRules), BelotRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Bid a trump suit, No trumps or All trumps, declare your runs and fours, and reach 151: the Balkans' favourite card game",
            PlayerCounts: BelotRules.PlayerCounts,
            Variants: BelotRules.Variants.Select(v => new GameVariant(v, BelotRules.Size)).ToList()),
        new(GameType.Hearts, "Hearts", typeof(HeartsRules), HeartsRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "♥️", Tagline: "Four players, thirteen tricks: duck the hearts, dodge the queen of spades, or take them all and shoot the moon",
            PlayerCounts: HeartsRules.PlayerCounts,
            Variants: HeartsRules.Variants.Select(v => new GameVariant(v, HeartsRules.Size)).ToList()),
        new(GameType.Mahjong, "Mahjong", typeof(MahjongRules), MahjongRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🀄", Tagline: "Four players, 144 tiles: draw and discard, claim pungs and chows, and build four sets and a pair to go out",
            PlayerCounts: MahjongRules.PlayerCounts,
            Variants: MahjongRules.Variants.Select(v => new GameVariant(v, MahjongRules.Size)).ToList()),
    ];
}
