using System;
using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Models;

public static partial class GameCatalog
{
    /// <summary>Browser tab title for the game page.</summary>
    public static string PageTitle(GameType game) => $"{DisplayName(game)} · Board Games";

    /// <summary>The "play as" label for a side.</summary>
    public static string SideLabel(GameType game, Player side) =>
        side == Player.O ? Get(game).SecondSide : Get(game).FirstSide;

    private static readonly HashSet<string> NotSideNames = new(StringComparer.OrdinalIgnoreCase) { "You", "Dealer", "Non-dealer", "Attack" };

    /// <summary>
    /// What the game calls a side, where it names its sides by colour or role ("White" and "Black" in Chess,
    /// "Red" in Xiangqi, "Goats" in Bagh-Chal): the "play as" label without "Play " or its note in brackets.
    /// Null where the labels only give an order ("Play first", "Roll second", "First dealer").
    /// </summary>
    public static string? SideName(GameType game, Player side)
    {
        if (side is not (Player.X or Player.O)) return null;
        // Both sides need a name, or the pair reads oddly ("Fox" against "Player O").
        return LabelWord(game, Player.X) is not null && LabelWord(game, Player.O) is not null ? LabelWord(game, side) : null;
    }

    /// <summary>The side's "play as" label as a one-word name ("Play White (first)" → "White"), or null.</summary>
    private static string? LabelWord(GameType game, Player side)
    {
        var label = SideLabel(game, side).Trim();
        if (label.StartsWith("Play ", StringComparison.Ordinal)) label = label[5..];
        int bracket = label.IndexOf(" (", StringComparison.Ordinal);
        if (bracket > 0) label = label[..bracket];
        label = label.Trim();
        bool word = label.Length > 1 && char.IsUpper(label[0]) && label.All(c => char.IsLetter(c) || c == '-');
        return word && !NotSideNames.Contains(label) ? label : null;
    }
}
