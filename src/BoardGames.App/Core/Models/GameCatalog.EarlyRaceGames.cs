using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Services;

namespace BoardGames.App.Core.Models;

public static partial class GameCatalog
{
    private static IReadOnlyList<GameDescriptor> EarlyRaceGames() =>
    [
        new(GameType.ChineseCheckers, "Chinese Checkers", typeof(ChineseCheckersRules), ChineseCheckersRules.GridSize,
            Icon: "✳", Tagline: "Hop your marbles across the star, for 2 to 6 players",
            PlayerCounts: ChineseCheckersRules.PlayerCounts),
        new(GameType.Backgammon, "Backgammon", typeof(BackgammonRules), BackgammonRules.BoardDimension,
            Icon: "🎲", Tagline: "Race your checkers home with the dice, in a single game or a match with the doubling cube, or play Nard, Plakoto or Fevga", NamedByColour: true,
            Variants: BackgammonRules.Variants.Select(v => new GameVariant(v, BackgammonRules.BoardDimension)).ToList()),
        new(GameType.SnakesAndLadders, "Snakes and Ladders", typeof(SnakesAndLaddersRules), SnakesAndLaddersRules.BoardDimension,
            FirstSide: "Roll first", SecondSide: "Roll second",
            Icon: "🐍", Tagline: "Climb the ladders, dodge the snakes, for 2 to 6 players",
            PlayerCounts: SnakesAndLaddersRules.PlayerCounts),
        new(GameType.Ludo, "Ludo", typeof(LudoRules), LudoRules.BoardDimension,
            FirstSide: "Roll first", SecondSide: "Roll second",
            Icon: "🎯", Tagline: "Roll a six, race your tokens home, for 2 to 4 players",
            PlayerCounts: LudoRules.PlayerCounts),
        new(GameType.Pachisi, "Pachisi", typeof(PachisiRules), PachisiRules.BoardDimension,
            FirstSide: "Throw first", SecondSide: "Throw second",
            Icon: "🐚", Tagline: "India's royal race game: throw the cowries, or roll two dice the Western way",
            PlayerCounts: PachisiRules.PlayerCounts,
            Variants: PachisiRules.Variants.Select(v => new GameVariant(v, PachisiRules.BoardDimension)).ToList()),
        new(GameType.RainbowTrail, "Rainbow Trail", typeof(RainbowTrailRules), RainbowTrailRules.BoardDimension,
            FirstSide: "Draw first", SecondSide: "Draw second",
            Icon: "🌈", Tagline: "Draw a colour, hop along the garden path, for 2 to 4 players",
            PlayerCounts: RainbowTrailRules.PlayerCounts),
        new(GameType.Knockabout, "Knockabout", typeof(KnockaboutRules), KnockaboutRules.BoardDimension,
            FirstSide: "Draw first", SecondSide: "Draw second",
            Icon: "💥", Tagline: "Race round with cards: go back, split, trade places, knock them home, 2 to 4 players",
            PlayerCounts: KnockaboutRules.PlayerCounts,
            Variants: KnockaboutRules.Variants.Select((v, i) => new GameVariant(v, KnockaboutRules.BoardDimension,
                i == KnockaboutRules.IslandVariant ? [4] : null)).ToList()),
    ];
}
