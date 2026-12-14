using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Decides whether a piece may be shown to the viewer (hidden information such as
/// Battleship fleets and the Code Breaker secret). Shared by the DOM cell and the 3D renderer.
/// </summary>
public static class PieceVisibility
{
    /// <summary>Index where the Code Breaker secret code starts (hidden from the breaker until game over).</summary>
    public const int CodeBreakerSecretStart = CodeBreakerRules.SecretCodeStart;

    /// <param name="humanSide">The human's side in PvC; ignored in other modes.</param>
    public static bool IsVisible(
        GameType game,
        int index,
        Player owner,
        PieceType piece,
        GameResult result,
        GameMode mode,
        Player currentPlayer,
        Player humanSide = Player.X)
    {
        if (owner == Player.None) return true;
        if (result != GameResult.InProgress) return true;

        if (game == GameType.Dominoes)
        {
            // Tiles in a hand: the holder's own, all of them for spectators. Tiles on the line are public.
            if (!DominoesRules.IsHandCell(index) || mode == GameMode.CvC) return true;
            var seat = mode is GameMode.PvC or GameMode.Online ? (humanSide == Player.None ? Player.X : humanSide) : currentPlayer;
            return owner == seat;
        }

        // Whose eyes are on the screen: against the computer or online, always the same player
        // (humanSide = their side or seat); in hot-seat PvP, whoever is to move.
        var viewer = mode is GameMode.PvC or GameMode.Online ? (humanSide == Player.O ? Player.O : Player.X) : currentPlayer;

        if (game == GameType.CodeBreaker)
        {
            if (index < CodeBreakerSecretStart) return true;
            // The secret belongs to the code maker (O): visible to them, hidden from the breaker
            // and from CvC spectators until the game ends.
            return mode != GameMode.CvC && viewer == Player.O;
        }

        if (game != GameType.Battleship) return true;
        if (piece == PieceType.Hit || piece == PieceType.Miss) return true;
        if (mode == GameMode.CvC) return true;
        return owner == viewer;
    }
}
