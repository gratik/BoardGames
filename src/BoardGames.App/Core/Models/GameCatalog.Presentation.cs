using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Services;

namespace BoardGames.App.Core.Models;

public static partial class GameCatalog
{
    /// <summary>
    /// The status bar's turn icon for <paramref name="side"/>: the game's own piece. <c>Tinted</c> icons
    /// are plain shapes drawn in the player's colour; the others carry their own colours.
    /// </summary>
    public static (string Glyph, bool Tinted) TurnIcon(GameType game, Player side)
    {
        if (CellLooks.For(game) is { } look) return look.TurnIcon(side);
        bool first = side != Player.O;
        return game switch
        {
            GameType.TicTacToe or GameType.UltimateTicTacToe => (first ? "✖️" : "⭕", false),
            GameType.Chess => (first ? "♔" : "♚", false),
            GameType.Breakthrough => (first ? "♙" : "♟", false),
            GameType.Draughts or GameType.Backgammon or GameType.Lasca => (first ? "⛀" : "⛂", true),
            GameType.Go or GameType.Gomoku => (first ? "⚫" : "⚪", false), // the default traditional stones
            GameType.TakeTheBrain => ("🧠", false),
            GameType.Battleship => ("🚢", false),
            GameType.CodeBreaker => (first ? "🔑" : "🔐", false),
            GameType.Mancala => ("🫘", false),
            GameType.ToguzKorgool => ("🪨", false),
            GameType.MakYek => (first ? "⚪" : "⚫", false),
            GameType.Kolowis => (first ? "🔴" : "⚫", false),
            GameType.Outbreak => (first ? "🟢" : "🟣", false),
            GameType.LAttaque => (first ? "🟥" : "🟦", false),
            GameType.Overboard => (first ? "🟠" : "⚪", false),
            GameType.Y => (first ? "⚫" : "⚪", false), // the default traditional stones, as Go
            GameType.Threeways => (first ? "🟠" : "🟢", false),
            GameType.Pegbridge => (first ? "🔴" : "⚫", false),
            GameType.Klondike or GameType.FreeCell or GameType.Spider or GameType.Pyramid or GameType.Golf or GameType.CrazyEights or GameType.GinRummy or GameType.Cribbage or GameType.Hearts or GameType.Whist or GameType.Spades or GameType.Baloot or GameType.Belot or GameType.Goofspiel or GameType.Concentration => ("🃏", false),
            GameType.Mahjong or GameType.MahjongSolitaire => ("🀄", false),
            GameType.Yacht or GameType.ShutTheBox or GameType.Farkle or GameType.LiarsDice => ("🎲", false),
            GameType.Carrom => (first ? "⚪" : "⚫", false),
            GameType.PegSolitaire => ("📍", false),
            GameType.Minesweeper => ("💣", false),
            GameType.EchoCave => ("💎", false),
            GameType.Nonogram => ("🖼️", false),
            GameType.LetterMaze => ("🔤", false),
            GameType.Shires => ("🗺️", false),
            GameType.SixFeathers => ("🦉", false),
            GameType.SwingsAndRoundabouts => ("🚗", false),
            GameType.KnowYourOnions => ("🎤", false),
            GameType.Nim or GameType.Timberstack => ("🪵", false),
            GameType.TurnToStone => ("🐍", false),
            GameType.Sprouts => (first ? "✏️" : "🖊️", false),
            GameType.Morabaraba => (first ? "🐂" : "🐄", false),
            GameType.Chamgonu => (first ? "⚫" : "⚪", false),
            GameType.Fourfold => (first ? "🟧" : "🟦", false),
            GameType.Hedgerow => (first ? "🔴" : "🔵", false),
            GameType.Focus => (first ? "🔴" : "🟢", false),
            GameType.Hnefatafl => (first ? "⚔️" : "🛡", false),
            GameType.Xiangqi or GameType.Janggi => (PalaceChess.Glyph(game, PieceType.King, side), true),
            GameType.Hex => ("⬢", true),
            GameType.DotsAndBoxes => ("▦", true),
            GameType.SnakesAndLadders or GameType.Ludo or GameType.Pachisi or GameType.RainbowTrail or GameType.Knockabout or GameType.Ur or GameType.Senet or GameType.Goose or GameType.Patolli or GameType.Puluc or GameType.LandlordsGame => ("●", true),
            GameType.Shatranj => (first ? "♔" : "♚", false),
            GameType.Makruk => (first ? "♔" : "♚", false),
            GameType.Senterej => (first ? "♔" : "♚", false),
            GameType.Shatar => (first ? "♔" : "♚", false),
            GameType.Sittuyin => (first ? "🔴" : "⚫", false),
            GameType.Shax => (first ? "⚫" : "⚪", false),
            _ => ("●", true), // Connect Four, Reversi, Nine Men's Morris, Chinese Checkers
        };
    }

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
