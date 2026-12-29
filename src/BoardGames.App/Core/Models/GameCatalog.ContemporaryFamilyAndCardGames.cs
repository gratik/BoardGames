using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Cards;

namespace BoardGames.App.Core.Models;

public static partial class GameCatalog
{
    private static IReadOnlyList<GameDescriptor> ContemporaryFamilyAndCardGames() =>
    [
        new(GameType.Motley, "Motley", typeof(MotleyRules), MotleyRules.Size,
            Icon: "🔷", Tagline: "Six colours, six shapes: build rows that share one and differ in the other, and finish a row of six. In the family of Qwirkle",
            PlayerCounts: MotleyRules.PlayerCounts),
        new(GameType.Muddle, "Muddle", typeof(MuddleRules), MuddleRules.Size,
            Icon: "🎨", Tagline: "One drops coloured counters to make a mess, the other slides them into patterns. Then swap. In the family of Entropy",
            Variants: MuddleRules.Variants.Select(v => new GameVariant(v, MuddleRules.Size)).ToList()),
        new(GameType.Smallholding, "Smallholding", typeof(SmallholdingRules), SmallholdingRules.Size,
            Icon: "🏡", Tagline: "Choose a domino of land, then lay it by your farmhouse: big fields score only if they have barns. In the family of Kingdomino",
            PlayerCounts: SmallholdingRules.PlayerCounts,
            Variants: SmallholdingRules.Variants.Select(v => new GameVariant(v, SmallholdingRules.Size)).ToList()),
        new(GameType.Tilewright, "Tilewright", typeof(TilewrightRules), TilewrightRules.Size,
            Icon: "🔹", Tagline: "Take tiles by colour, fill your rows and build a glazed wall, but whatever doesn't fit breaks on the floor. In the family of Azul",
            PlayerCounts: TilewrightRules.PlayerCounts,
            Variants: TilewrightRules.Variants.Select(v => new GameVariant(v, TilewrightRules.Size)).ToList()),
        new(GameType.TileRummy, "Tile Rummy", typeof(TileRummyRules), TileRummyRules.Size,
            Icon: "🔢", Tagline: "Lay runs and groups of numbered tiles, then take the whole table apart and put it together again to use up your rack. In the family of Rummikub",
            PlayerCounts: TileRummyRules.PlayerCounts,
            Variants: TileRummyRules.Variants.Select(v => new GameVariant(v, TileRummyRules.Size)).ToList()),
        new(GameType.Wordweave, "Wordweave", typeof(WordweaveRules), WordweaveRules.Size,
            Icon: "🔤", Tagline: "Lay words crossword fashion, and put the dear letters where they count double or treble. In the family of Scrabble",
            PlayerCounts: WordweaveRules.PlayerCounts,
            Variants: WordweaveRules.Variants.Select(v => new GameVariant(v, WordweaveRules.Size)).ToList()),
        new(GameType.Whispers, "Whispers at Court", typeof(WhispersRules), WhispersRules.Size,
            Icon: "🤫", Tagline: "One card in your hand, one drawn, one played: work out who holds what before they work out you. In the family of Love Letter",
            PlayerCounts: WhispersRules.PlayerCounts,
            Variants: WhispersRules.Variants.Select(v => new GameVariant(v, WhispersRules.Size)).ToList()),
        new(GameType.KoiKoi, "Koi-Koi", typeof(KoiKoiRules), KoiKoiRules.Size,
            Icon: "🌸", Tagline: "Take cards by month, complete bright and ribbon sets, and decide whether to stop or call koi-koi",
            Variants: KoiKoiRules.Variants.Select(v => new GameVariant(v, KoiKoiRules.Size)).ToList(),
            FirstSide: "Player 1", SecondSide: "Player 2"),
        new(GameType.Hanahuda, "Hanahuda", typeof(HanahudaRules), HanahudaRules.Size,
            Icon: "🌺", Tagline: "Take matching cards, make Palau sets, and bring your side to the target",
            PlayerCounts: HanahudaRules.PlayerCounts,
            Variants: HanahudaRules.Variants.Select(v => new GameVariant(v, HanahudaRules.Size)).ToList(),
            FirstSide: "Player 1", SecondSide: "Player 2"),
        new(GameType.SneezingDragons, "Sneezing Dragons", typeof(SneezingDragonsRules), SneezingDragonsRules.Size,
            Icon: "🐉", Tagline: "Draw a card and hope it isn't a dragon with a cold. The last one not sneezed on wins. In the family of Exploding Kittens",
            PlayerCounts: SneezingDragonsRules.PlayerCounts,
            Variants: SneezingDragonsRules.Variants.Select(v => new GameVariant(v, SneezingDragonsRules.Size)).ToList()),
        new(GameType.Picnic, "Picnic", typeof(PicnicRules), PicnicRules.Size,
            Icon: "🧺", Tagline: "Pick a card and pass the rest on. Two to six can play across nine menus.",
            PlayerCounts: PicnicRules.PlayerCounts,
            Variants: PicnicRules.Variants.Select(v => new GameVariant(v, PicnicRules.Size)).ToList()),
    ];
}
