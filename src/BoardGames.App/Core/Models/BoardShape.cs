using BoardGames.App.Core.Services;

namespace BoardGames.App.Core.Models;

/// <summary>
/// Boards are stored as square grids; a few games play on fewer columns than the grid has.
/// Take the Brain's printed board is 7 squares by 8, kept in an 8×8 grid whose last column is unused.
/// </summary>
public static class BoardShape
{
    /// <summary>How many columns of a <paramref name="size"/>-wide grid are in play.</summary>
    public static int Columns(GameType game, int size) =>
        game == GameType.TakeTheBrain && size == 8 ? TakeTheBrainRules.Columns : size;
}
