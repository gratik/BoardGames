using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Services;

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
public sealed record GameDescriptor(
    GameType Type,
    string Name,
    Type RulesType,
    int BoardSize,
    int Depth = 1,
    int? WinLength = null,
    bool Adjustable = false,
    string FirstSide = "Play first",
    string SecondSide = "Play second");

/// <summary>
/// The game registry: one entry per game, in menu order. The header's game list, the help
/// dialog, the "play as" labels, the board set-up and DI registration all come from here.
/// </summary>
public static class GameCatalog
{
    public static IReadOnlyList<GameDescriptor> All { get; } =
    [
        new(GameType.TicTacToe, "Tic-Tac-Toe", typeof(TicTacToeRules), 3, Adjustable: true),
        new(GameType.Draughts, "Draughts", typeof(DraughtsRules), 8),
        new(GameType.TakeTheBrain, "Take the Brain", typeof(TakeTheBrainRules), 8),
        new(GameType.ConnectFour, "Connect Four", typeof(ConnectFourRules), 7, WinLength: 4),
        new(GameType.Othello, "Othello", typeof(OthelloRules), 8),
        new(GameType.Chess, "Chess", typeof(ChessRules), 8, FirstSide: "Play White", SecondSide: "Play Black"),
        new(GameType.Gomoku, "Gomoku", typeof(GomokuRules), 15),
        new(GameType.Breakthrough, "Breakthrough", typeof(BreakthroughRules), 8),
        new(GameType.Battleship, "Battleship", typeof(BattleshipRules), BattleshipRules.Dimension, Depth: 2),
        new(GameType.CodeBreaker, "Code Breaker", typeof(CodeBreakerRules), CodeBreakerRules.RowSize, FirstSide: "Crack the code", SecondSide: "Set the code"),
        new(GameType.Mancala, "Mancala", typeof(MancalaRules), MancalaRules.BoardDimension),
        new(GameType.NineMensMorris, "Nine Men's Morris", typeof(NineMensMorrisRules), NineMensMorrisRules.BoardDimension),
        new(GameType.Hex, "Hex", typeof(HexRules), HexRules.DefaultSize),
        new(GameType.DotsAndBoxes, "Dots and Boxes", typeof(DotsAndBoxesRules), DotsAndBoxesRules.BoardDimension),
        new(GameType.Hnefatafl, "Hnefatafl", typeof(HnefataflRules), HnefataflRules.Size, FirstSide: "Attack (move first)", SecondSide: "Defend the king"),
        new(GameType.Go, "Go (9×9)", typeof(GoRules), GoRules.Size),
        new(GameType.ChineseCheckers, "Chinese Checkers", typeof(ChineseCheckersRules), ChineseCheckersRules.GridSize),
        new(GameType.Backgammon, "Backgammon", typeof(BackgammonRules), BackgammonRules.BoardDimension),
    ];

    private static readonly Dictionary<GameType, GameDescriptor> ByType = All.ToDictionary(g => g.Type);

    public static GameDescriptor Get(GameType game) =>
        ByType.TryGetValue(game, out var descriptor) ? descriptor : throw new ArgumentOutOfRangeException(nameof(game), game, "Not in the game catalog.");

    public static string DisplayName(GameType game) => ByType.TryGetValue(game, out var d) ? d.Name : game.ToString();

    /// <summary>Browser tab title for the game page.</summary>
    public static string PageTitle(GameType game) => $"{DisplayName(game)} · Board Games";

    /// <summary>The "play as" label for a side.</summary>
    public static string SideLabel(GameType game, Player side) =>
        side == Player.O ? Get(game).SecondSide : Get(game).FirstSide;
}
