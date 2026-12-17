using System;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Toguz Korgool, the Kyrgyz and Kazakh "nine stones": Mancala's engine on a 6×6 board, which
/// <see cref="MancalaRules"/> plays with 9 pits, 9 stones and the tuzdyk. A game of its own (not a
/// Mancala rules choice) so it has its own records and its own stop on the world tour.
/// </summary>
public sealed class ToguzKorgoolRules : MancalaRules
{
    public override GameType Type => GameType.ToguzKorgool;

    public new const int BoardDimension = ToguzBoardDimension;

    public ToguzKorgoolRules() { }

    public ToguzKorgoolRules(Random random) : base(random) { }
}
