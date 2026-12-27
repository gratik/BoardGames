using System;

namespace BoardGames.App.Core.Models;

/// <summary>Describes the shape and winning line length for a Tic-Tac-Toe board.</summary>
public sealed record BoardConfiguration
{
    public static BoardConfiguration Default => new(3, 3);
    public static BoardConfiguration FourByFour => new(4, 4);
    public static BoardConfiguration FiveByFive => new(5, 5);

    public int Size { get; init; }
    public int Depth { get; init; }
    public int WinLength { get; init; }

    /// <summary>How many players take part (2 for most games; up to 6 where the game allows it).</summary>
    public int Players { get; init; } = 2;

    /// <summary>Which rules variant is played, for games that offer a choice (0 = the standard rules).</summary>
    public int Variant { get; init; }

    /// <summary>White’s recorded bonus in imported Go games. Local games use the board-size default.</summary>
    public double? Komi { get; init; }

    /// <summary>The time control, or null for no clock (two-player games only; see <see cref="Services.GameClock"/>).</summary>
    public TimeControl? Clock { get; init; }

    public int CellCount => Size * Size * Depth;

    public BoardConfiguration(int size, int winLength, int depth = 1)
    {
        if (size < 3)
            throw new ArgumentOutOfRangeException(nameof(size), "Board size must be at least 3.");
        if (depth < 1)
            throw new ArgumentOutOfRangeException(nameof(depth), "Board depth must be at least 1.");
        if (winLength < 3)
            throw new ArgumentOutOfRangeException(nameof(winLength), "Win length must be at least 3.");
        
        // In 3D, we can have WinLength <= max(Size, Depth)
        int maxDim = Math.Max(size, depth);
        if (winLength > maxDim)
            throw new ArgumentOutOfRangeException(nameof(winLength), $"Win length must be between 3 and the maximum dimension ({maxDim}).");

        Size = size;
        Depth = depth;
        WinLength = winLength;
    }
}
