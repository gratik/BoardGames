using System;
using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Models;

/// <summary>
/// Everything the app needs to know about a game besides its rules: the player-facing name, the
/// rules class, the board it is played on and what each side is called.
/// </summary>
/// <param name="Type">The game.</param>
/// <param name="Name">Player-facing name (header, help, tab title).</param>
/// <param name="RulesType">The <see cref="Interfaces.IGameRules"/> class, registered in DI from this catalog.</param>
/// <param name="BoardSize">Board width/height in cells.</param>
/// <param name="Depth">Layers; above 1 the board is always layered (Battleship's two oceans).</param>
/// <param name="WinLength">Line length to win, when the rules use one; defaults to <paramref name="BoardSize"/>.</param>
/// <param name="Adjustable">The player may change the board size and switch to 3D (Tic-Tac-Toe).</param>
/// <param name="FirstSide">"Play as" label for X, who moves first.</param>
/// <param name="SecondSide">"Play as" label for O.</param>
/// <param name="Icon">A symbol for the game picker.</param>
/// <param name="Tagline">One line saying what the game is about.</param>
/// <param name="ShowsCaptures">Pieces only ever leave the board by capture, so the status bar shows what each side has taken.</param>
/// <param name="PlayerCounts">How many players the game can be played by; null means two only.</param>
/// <param name="UsualPlayers">How many it starts with; null means two, or the fewest it can be played by.</param>
/// <param name="Variants">Rules the player can choose between (the first is the default); null means one set of rules.</param>
/// <param name="NamedByColour">The sides are told apart only by the players' colours (Backgammon's checkers), so two players at one screen are called by their colour ("Blue", "Red") while those are the default colours.</param>
/// <param name="Solo">Played alone (patience): only X ever moves, the computer can play it for you but never against you, and it isn't played online.</param>
public sealed record GameDescriptor(
    GameType Type,
    string Name,
    Type RulesType,
    int BoardSize,
    int Depth = 1,
    int? WinLength = null,
    bool Adjustable = false,
    string FirstSide = "Play first",
    string SecondSide = "Play second",
    string Icon = "🎲",
    string Tagline = "",
    bool ShowsCaptures = false,
    IReadOnlyList<int>? PlayerCounts = null,
    int? UsualPlayers = null,
    IReadOnlyList<GameVariant>? Variants = null,
    bool Solo = false,
    bool NamedByColour = false)
{
    /// <summary>The player counts on offer (just 2 for most games).</summary>
    public IReadOnlyList<int> SupportedPlayerCounts => PlayerCounts ?? [2];

    /// <summary>The player counts for one of its rule sets.</summary>
    public IReadOnlyList<int> PlayerCountsFor(int variant) => (Variants is { } v && variant >= 0 && variant < v.Count ? v[variant].Players : null) ?? SupportedPlayerCounts;

    /// <summary>How many play when nothing else is chosen: two if the game allows it, else the fewest it allows (Hearts: four).</summary>
    public int DefaultPlayers => UsualPlayers ?? (SupportedPlayerCounts.Contains(2) ? 2 : SupportedPlayerCounts.Min());

    /// <summary>Whether the game can be played in an online room, which seats two: not patience, and not a game for more.</summary>
    public bool Online => !Solo; // rooms seat two to six, with computers in any seats left empty

    /// <summary>The board size for rules variant <paramref name="variant"/>.</summary>
    public int BoardSizeFor(int variant) =>
        Variants is { } v && variant >= 0 && variant < v.Count ? v[variant].BoardSize : BoardSize;
}

/// <summary>One set of rules for a game that offers several (Draughts: English, International…).</summary>
/// <param name="Name">What the rules choice calls it.</param>
/// <param name="BoardSize">The board it is played on.</param>
/// <param name="Players">How many can play by these rules, when that isn't the same as for the game.</param>
public sealed record GameVariant(string Name, int BoardSize, IReadOnlyList<int>? Players = null);
