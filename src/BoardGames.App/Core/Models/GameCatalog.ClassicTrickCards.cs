using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Services.Cards;

namespace BoardGames.App.Core.Models;

public static partial class GameCatalog
{
    private static IReadOnlyList<GameDescriptor> ClassicTrickCards() =>
    [
        new(GameType.Tarneeb, "Tarneeb", typeof(TarneebRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Bid how many tricks you'll take, name the trumps and make good: the card game of the Levant",
            PlayerCounts: TarneebRules.PlayerCounts,
            Variants: TarneebRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.Briscola, "Briscola", typeof(BriscolaRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Three cards in hand, no need to follow suit, and an ace worth eleven",
            PlayerCounts: BriscolaRules.PlayerCounts,
            Variants: BriscolaRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.Zole, "Zole", typeof(ZoleRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Latvia's national card game: queens and jacks are trumps, and one plays against two",
            PlayerCounts: ZoleRules.PlayerCounts,
            Variants: ZoleRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.Skat, "Skat", typeof(SkatRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Germany's national card game: bid what your hand is worth, then play one against two",
            PlayerCounts: SkatRules.PlayerCounts,
            Variants: SkatRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.Marias, "Mariáš", typeof(MariasRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Pick trumps from half a hand, show your king and over, and win the last trick with the seven",
            PlayerCounts: MariasRules.PlayerCounts,
            Variants: MariasRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.Jass, "Jass", typeof(JassRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "The Swiss national game: name trumps or push the choice to your partner, and mind the jack",
            PlayerCounts: JassRules.PlayerCounts,
            Variants: JassRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
    ];
}
