using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>Finds the rulesets that describe their own cells (<see cref="ICellLook"/>).</summary>
public static class CellLooks
{
    private static readonly Lazy<FrozenDictionary<GameType, ICellLook>> ByGame = new(() =>
        GameCatalog.All.Where(g => typeof(ICellLook).IsAssignableFrom(g.RulesType))
            .ToFrozenDictionary(g => g.Type, g => (ICellLook)Activator.CreateInstance(g.RulesType)!));

    /// <summary>The game's own description of its cells, or null when the shared code describes them.</summary>
    public static ICellLook? For(GameType game) => ByGame.Value.GetValueOrDefault(game);

    /// <summary>A side in words: what the game calls it, or X, O, player 3…</summary>
    public static string Seat(this ICellLook look, Player side) =>
        look.SideWord(side) ?? side switch { Player.X => "X", Player.O => "O", _ => $"player {(int)side}" };
}
