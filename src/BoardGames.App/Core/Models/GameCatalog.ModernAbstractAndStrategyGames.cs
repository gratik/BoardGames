using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Services;

namespace BoardGames.App.Core.Models;

public static partial class GameCatalog
{
    private static IReadOnlyList<GameDescriptor> ModernAbstractAndStrategyGames() =>
    [
        new(GameType.Lasca, "Lasca", typeof(LascaRules), LascaRules.Size,
            FirstSide: "White (moves first)", SecondSide: "Black", ShowsCaptures: false,
            Icon: "🗼", Tagline: "Emanuel Lasker's 1911 draughts game: captured men aren't removed but stack up as prisoners under the column that jumped them"),
        new(GameType.Camelot, "Camelot", typeof(CamelotRules), CamelotRules.Size,
            FirstSide: "White (moves first)", SecondSide: "Black", ShowsCaptures: true,
            Icon: "🏰", Tagline: "George Parker's knights and men on 160 squares: canter over your own, jump the enemy, and get two pieces into their castle"),
        new(GameType.Focus, "Focus", typeof(FocusRules), FocusRules.Size,
            FirstSide: "Red (moves first)", SecondSide: "Green", ShowsCaptures: false,
            Icon: "🥞", Tagline: "Sid Sackson's stacking game: move a stack as far as it is tall, land on top to take control, and anything over five high falls off the bottom"),
        new(GameType.Hedgerow, "Hedgerow", typeof(HedgerowRules), HedgerowRules.Size,
            FirstSide: "Red (from the bottom, moves first)", SecondSide: "Blue (from the top)",
            Icon: "🌳", Tagline: "Race your pawn across the garden, planting hedges to send the other the long way round. In the family of Blockade and Quoridor"),
        new(GameType.Fourfold, "Fourfold", typeof(FourfoldRules), FourfoldRules.Size,
            FirstSide: "Chooses first", SecondSide: "Places first",
            Icon: "🗿", Tagline: "Sixteen pieces, tall or short, light or dark, round or square, solid or hollow. Your opponent picks the one you place: make four in a row that share a trait. In the family of Quarto",
            Variants: FourfoldRules.Variants.Select(v => new GameVariant(v, FourfoldRules.Size)).ToList()),
        new(GameType.Sprouts, "Sprouts", typeof(SproutsRules), SproutsRules.Size,
            FirstSide: "Draws first", SecondSide: "Draws second",
            Icon: "🌱", Tagline: "Join spots with lines that never cross, sprouting a new spot on each; no spot may have more than three lines. Conway and Paterson's pencil-and-paper game",
            Variants: SproutsRules.Variants.Select(v => new GameVariant(v, SproutsRules.Size)).ToList()),
        new(GameType.Highstead, "Highstead", typeof(HighsteadRules), HighsteadRules.Size,
            FirstSide: "Blue (moves first)", SecondSide: "Red",
            Icon: "🏘️", Tagline: "Step, then build: raise a hilltop town storey by storey and be first to climb onto a third floor. In the family of Santorini",
            PlayerCounts: HighsteadRules.PlayerCounts,
            Variants: HighsteadRules.Variants.Select(v => new GameVariant(v, HighsteadRules.Size)).ToList()),
        new(GameType.Cornerstones, "Cornerstones", typeof(CornerstonesRules), CornerstonesRules.Size,
            Icon: "🧩", Tagline: "Fill the garden with 21 shapes that may touch their own colour only at the corners, and fence the others in. In the family of Blokus",
            PlayerCounts: CornerstonesRules.PlayerCounts,
            Variants: CornerstonesRules.Variants.Select(v => new GameVariant(v, CornerstonesRules.Size)).ToList()),
        new(GameType.UnderTheLog, "Under the Log", typeof(UnderTheLogRules), UnderTheLogRules.Size,
            Icon: "🐌", Tagline: "Beetles, crickets, spiders and ants, and no board: keep them all in one group and hem in the other snail. In the family of Hive",
            Variants: UnderTheLogRules.Variants.Select(v => new GameVariant(v, UnderTheLogRules.Size)).ToList()),
        new(GameType.Dameo, "Dameo", typeof(DameoRules), DameoRules.Size,
            FirstSide: "Blue (moves first)", SecondSide: "Red", ShowsCaptures: true,
            Icon: "⛀", Tagline: "Draughts on every square, where a whole line of men can step forward at once. Christian Freeling's modern classic"),
        new(GameType.Tumbleweed, "Tumbleweed", typeof(TumbleweedRules), 16,
            Icon: "🌵", Tagline: "Place a stack where yours can see, as high as the number that see it, and hold more of the desert. Mike Zapawa's modern classic",
            Variants: [new("Usual board (8 a side)", 16), new("Small board (6 a side)", 12), new("Large board (11 a side)", 22)]),
        new(GameType.Arimaa, "Arimaa", typeof(ArimaaRules), ArimaaRules.Size,
            FirstSide: "Blue (moves first)", SecondSide: "Red",
            Icon: "🐘", Tagline: "Four steps a turn, elephants that push rabbits about, and pits to push them into. Get a rabbit across to win. Omar Syed's modern classic"),
        new(GameType.Homeworlds, "Homeworlds", typeof(HomeworldsRules), HomeworldsRules.BigSize,
            FirstSide: "South (moves first)", SecondSide: "North",
            Icon: "🪐", Tagline: "Star empires, a handful of pyramids and four powers. Empty the other homeworld of ships. John Cooper's deep and tiny space game, for 2 to 6",
            PlayerCounts: HomeworldsRules.PlayerCounts,
            Variants: HomeworldsRules.Variants.Select((v, i) => new GameVariant(v, HomeworldsRules.BigSize, i == HomeworldsRules.Secret ? [3, 4, 5, 6] : null)).ToList()),
    ];
}
