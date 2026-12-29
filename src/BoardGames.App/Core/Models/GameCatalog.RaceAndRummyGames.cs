using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Cards;

namespace BoardGames.App.Core.Models;

public static partial class GameCatalog
{
    private static IReadOnlyList<GameDescriptor> RaceAndRummyGames() =>
    [
        new(GameType.YutNori, "Yut Nori", typeof(YutNoriRules), RaceState.Size,
            FirstSide: "First thrower", SecondSide: "Second thrower",
            Icon: "🥢", Tagline: "Korea's New Year race: throw four sticks, take the short cuts, and send the others back to the start",
            PlayerCounts: YutNoriRules.PlayerCounts,
            Variants: YutNoriRules.Variants.Select(v => new GameVariant(v, RaceState.Size)).ToList()),
        new(GameType.Sho, "Sho", typeof(ShoRules), RaceState.Size,
            FirstSide: "First thrower", SecondSide: "Second thrower",
            Icon: "🐚", Tagline: "The dice game of Tibet and Bhutan: slam down the cup, stack your coins, and chase along 64 shells",
            PlayerCounts: ShoRules.PlayerCounts,
            Variants: ShoRules.Variants.Select(v => new GameVariant(v, RaceState.Size)).ToList()),
        new(GameType.Tab, "Tâb", typeof(TabRules), RaceState.Size,
            FirstSide: "First thrower", SecondSide: "Second thrower",
            Icon: "⚔️", Tagline: "Egypt's running battle: no man may stir until his side throws a tâb, and the last army standing wins",
            Variants: TabRules.Variants.Select(v => new GameVariant(v, RaceState.Size)).ToList()),
        new(GameType.Okey, "Okey", typeof(OkeyRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🀫", Tagline: "Turkey's tea-house tile rummy: fourteen tiles, one wild number, and nobody sees what you're building",
            PlayerCounts: OkeyRules.PlayerCounts,
            Variants: OkeyRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.Remi, "Remi pe tablă", typeof(RemiRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🎴", Tagline: "Romania's rummy on the rack: finish fast for a little, or build one colour for a lot",
            PlayerCounts: RemiRules.PlayerCounts,
            Variants: RemiRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.Okey101, "Okey 101", typeof(Okey101Rules), LaidRummyRules.Size,
            Icon: "💯", Tagline: "Turkey's other tile rummy: save up 101 points, lay them on the table, then get rid of the rest on everyone's sets",
            PlayerCounts: LaidRummyRules.PlayerCounts,
            Variants: Okey101Rules.Variants.Select(v => new GameVariant(v, LaidRummyRules.Size)).ToList()),
        new(GameType.RemiEtalat, "Remi etalat", typeof(RemiEtalatRules), LaidRummyRules.Size,
            Icon: "🧱", Tagline: "Romania's rummy laid out on the table: open with 50, raid the row of discards and steal the jokers",
            PlayerCounts: LaidRummyRules.PlayerCounts,
            Variants: RemiEtalatRules.Variants.Select(v => new GameVariant(v, LaidRummyRules.Size)).ToList()),
    ];
}
