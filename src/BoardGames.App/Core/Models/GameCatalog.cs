namespace BoardGames.App.Core.Models;

/// <summary>Player-facing names for each game.</summary>
public static class GameCatalog
{
    public static string DisplayName(GameType game) => game switch
    {
        GameType.TicTacToe => "Tic-Tac-Toe",
        GameType.Draughts => "Draughts",
        GameType.TakeTheBrain => "Take the Brain",
        GameType.ConnectFour => "Connect Four",
        GameType.Othello => "Othello",
        GameType.Chess => "Chess",
        GameType.Gomoku => "Gomoku",
        GameType.Breakthrough => "Breakthrough",
        GameType.Battleship => "Battleship",
        GameType.CodeBreaker => "Code Breaker",
        GameType.Mancala => "Mancala",
        GameType.NineMensMorris => "Nine Men's Morris",
        GameType.Hex => "Hex",
        GameType.DotsAndBoxes => "Dots and Boxes",
        GameType.Hnefatafl => "Hnefatafl",
        GameType.Go => "Go (9×9)",
        GameType.ChineseCheckers => "Chinese Checkers",
        GameType.Backgammon => "Backgammon",
        _ => game.ToString(),
    };

    /// <summary>Browser tab title for the game page.</summary>
    public static string PageTitle(GameType game) => $"{DisplayName(game)} · Board Games";
}
