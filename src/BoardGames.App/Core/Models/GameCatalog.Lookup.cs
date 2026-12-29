using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;

namespace BoardGames.App.Core.Models;

public static partial class GameCatalog
{
    private static readonly Lazy<Dictionary<GameType, GameDescriptor>> ByType = new(CreateByType);

    private static Dictionary<GameType, GameDescriptor> CreateByType() =>
        All?.ToDictionary(g => g.Type) ?? throw new InvalidOperationException("Game catalog is not initialized.");

    public static GameDescriptor Get(GameType game) =>
        ByType.Value.TryGetValue(game, out var descriptor) ? descriptor : throw new ArgumentOutOfRangeException(nameof(game), game, "Not in the game catalog.");

    public static string DisplayName(GameType game) => ByType.Value.TryGetValue(game, out var d) ? d.Name : game.ToString();

    /// <summary>Whether the status bar should show each side's captured pieces.</summary>
    public static bool ShowsCaptures(GameType game) => ByType.Value.TryGetValue(game, out var d) && d.ShowsCaptures;

    /// <summary>A show run by a host against the clock, where anyone may act at any moment.</summary>
    public static bool IsHosted(GameType game) => ByType.Value.TryGetValue(game, out var d) && typeof(IHostedPlay).IsAssignableFrom(d.RulesType);

    /// <summary>Whether the game is played alone (patience).</summary>
    public static bool IsSolo(GameType game) => ByType.Value.TryGetValue(game, out var d) && d.Solo;

    public static bool IsOnlinePlayable(GameType game) => ByType.Value.TryGetValue(game, out var d) && d.Online;
}
