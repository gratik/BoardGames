using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Cards;

namespace BoardGames.App.Core.Models;

public static partial class GameCatalog
{
    private static IReadOnlyList<GameDescriptor> ModernCardGames() =>
    [
        new(GameType.FiveHundred, "Five Hundred", typeof(FiveHundredRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Australia's national card game: bid for the kitty, and beware the two jacks and the joker",
            PlayerCounts: FiveHundredRules.PlayerCounts, UsualPlayers: 4),
        new(GameType.Tarok, "Tarok", typeof(TarokRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Slovenia's tarot game: 22 trumps, open talons, and a fool who fears nobody but the smallest",
            PlayerCounts: TarokRules.PlayerCounts,
            Variants: TarokRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.Scopa, "Scopa", typeof(ScopaRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Italy's game of the sweep: fish cards off the table by number, and prize the seven of coins",
            PlayerCounts: ScopaRules.PlayerCounts,
            Variants: ScopaRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.Chkobba, "Chkobba", typeof(ChkobbaRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Tunisia's coffee-house game: sweep the table, and collect sevens and diamonds",
            PlayerCounts: ChkobbaRules.PlayerCounts,
            Variants: ChkobbaRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.Casino, "Casino", typeof(CasinoRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Fish for cards and build sums on the table, with Samoa's Suipi as a rule set",
            PlayerCounts: CasinoRules.PlayerCounts,
            Variants: CasinoRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.PiDeng, "Pi Deng", typeof(PiDengRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Red cards in Lao: make ten, turn a card, and count only the reds"),
        new(GameType.TrenteEtQuarante, "Trente et quarante", typeof(TrenteEtQuaranteRules), TrenteEtQuaranteRules.Size,
            Icon: "🎩", Tagline: "Two rows of cards, and four ways to bet on the lower one. For counters only, by the rules of the casino in Monte Carlo",
            PlayerCounts: TrenteEtQuaranteRules.PlayerCounts,
            Variants: TrenteEtQuaranteRules.Variants.Select(v => new GameVariant(v, TrenteEtQuaranteRules.Size)).ToList()),
        new(GameType.Durak, "Durak", typeof(DurakRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Attack, defend, and don't be the last one holding cards: there are no winners, only a fool",
            PlayerCounts: DurakRules.PlayerCounts,
            Variants: DurakRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.Zsir, "Zsírozás", typeof(ZsirRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Hungary's game of greasing tricks, with sevens that can be anything, and the Czech Sedma",
            PlayerCounts: ZsirRules.PlayerCounts,
            Variants: ZsirRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.Murlan, "Murlan", typeof(MurlanRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Albania's race to empty your hand, with jokers on top and four of a kind as a bomb",
            PlayerCounts: MurlanRules.PlayerCounts,
            Variants: MurlanRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.TienLen, "Tiến lên", typeof(TienLenRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Vietnam's national card game: race to empty your hand, and beware who strikes down your twos",
            PlayerCounts: TienLenRules.PlayerCounts,
            Variants: TienLenRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
        new(GameType.DouDizhu, "Dou Dizhu", typeof(DouDizhuRules), CardRules.Size,
            FirstSide: "First dealer", SecondSide: "Second seat",
            Icon: "🃏", Tagline: "Fight the landlord: two or three farmers team up against one landlord",
            PlayerCounts: DouDizhuRules.PlayerCounts,
            Variants: DouDizhuRules.Variants.Select(v => new GameVariant(v, CardRules.Size)).ToList()),
    ];
}
