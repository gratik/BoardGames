using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>Whether a game is going round in circles, for rules that call a repeated position a draw.</summary>
public static class Repeats
{
    /// <summary>
    /// Whether the last position has now stood three times with the same side to move. Everything on the
    /// grid counts, so a ruleset that keeps a running number there should look some other way.
    /// </summary>
    public static bool ThreeTimes(IReadOnlyList<Board> positions)
    {
        int seen = 1;
        for (int i = positions.Count - 3; i >= 0; i -= 2)
            if (Same(positions[i], positions[^1]) && ++seen == 3) return true;
        return false;
    }

    private static bool Same(Board a, Board b) => a.CellCount == b.CellCount
        && Enumerable.Range(0, a.CellCount).All(i => a[i] == b[i] && a.GetPiece(i) == b.GetPiece(i) && a.GetCount(i) == b.GetCount(i));
}
