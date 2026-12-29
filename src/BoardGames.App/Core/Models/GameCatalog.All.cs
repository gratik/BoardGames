using System;
using System.Collections.Generic;

namespace BoardGames.App.Core.Models;

/// <summary>
/// The game registry: one entry per game, in menu order. The header's game list, the help
/// dialog, the "play as" labels, the board set-up and DI registration all come from here.
/// </summary>
public static partial class GameCatalog
{
    public static IReadOnlyList<GameDescriptor> All { get; } =
    [
        .. ClassicBoardGames(),
        .. EarlyRaceGames(),
        .. HistoricalAndStrategyGames(),
        .. TraditionalCardAndTileGames(),
        .. ParlourAndSoloGames(),
        .. ModernAbstractAndStrategyGames(),
        .. ContemporaryFamilyAndCardGames(),
        .. PartyAndThemedGames(),
        .. ConnectionAndRegionalGames(),
        .. TrickAndClimbingCards(),
        .. ClassicTrickCards(),
        .. ModernCardGames(),
        .. RaceAndRummyGames(),
    ];

}
