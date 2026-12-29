using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Services.Cards;

namespace BoardGames.App.Core.Models;

public static partial class GameCatalog
{
    private static IReadOnlyList<GameDescriptor> TrickAndClimbingCards() =>
    [
        new(GameType.Truco, "Truco", typeof(TrucoRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Bluff over three tricks, bet on Envido or Flor, and play one game or a best of three",
            PlayerCounts: [2, 4, 6],
            Variants: TrucoRules.Variants.Select((v, i) => new GameVariant(v, CardRules.Size,
                i is 2 or >= 6 ? [2, 4] : i == 4 ? [4, 6] : null)).ToList()),
        new(GameType.Mus, "Mus", typeof(MusRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Bluff with your team or shed stones on your own in Encaje",
            PlayerCounts: [3, 4, 5, 6], UsualPlayers: 4,
            Variants: MusRules.Variants.Select((v, i) => new GameVariant(v, CardRules.Size, i < 12 ? [4, 6] : [3, 5])).ToList()),
        new(GameType.Konter, "Konter a Matt", typeof(KonterRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🌹", Tagline: "Luxembourg's own card game: three queens are always trumps, and holding them raises the stakes",
            PlayerCounts: KonterRules.PlayerCounts,
            Variants: KonterRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.Botifarra, "Botifarra", typeof(BotifarraRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "For two pairs in Catalonia and Andorra: the nine beats the ace, and you must win the trick if you can",
            PlayerCounts: BotifarraRules.PlayerCounts,
            Variants: BotifarraRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.Kwin, "Kwin", typeof(KwinRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🐗", Tagline: "Kick three cards onto the table, add a fourth to anyone's, and get rid of your hand: a card game of Papua New Guinea",
            PlayerCounts: KwinRules.PlayerCounts,
            Variants: KwinRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
    ];
}
