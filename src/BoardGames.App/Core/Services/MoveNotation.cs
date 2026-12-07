using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>Turns a played move into the text shown in Move History.</summary>
public static class MoveNotation
{
    /// <summary>Uses the ruleset's own notation when it has one, otherwise <see cref="Default"/>.</summary>
    public static string Describe(IGameRules rules, Board before, Board after, int from, int to, Player mover) =>
        (rules as IMoveNotation)?.Describe(before, after, from, to, mover) ?? Default(before, after, from, to, mover);

    /// <summary>
    /// Grid coordinates: columns a, b, c… left to right, rows numbered from the bottom (like chess).
    /// Placements show the square ("c3"), removing an opponent's piece shows "×c3", and moves show
    /// "a3–a4", or "a3×c5" when an opponent piece disappeared.
    /// </summary>
    public static string Default(Board before, Board after, int from, int to, Player mover)
    {
        var them = mover == Player.X ? Player.O : Player.X;
        if (from >= 1000) return "Special move";
        if (from < 0) return before[to] == them && after[to] != them ? $"×{Square(after, to)}" : Square(after, to);
        bool capture = before.Cells.Count(c => c == them) > after.Cells.Count(c => c == them);
        return $"{Square(before, from)}{(capture ? "×" : "–")}{Square(after, to)}";
    }

    /// <summary>"a1" is the bottom-left square; on 3D boards the layer is shown separately.</summary>
    public static string Square(Board board, int cell)
    {
        int r = cell % (board.Size * board.Size) / board.Size, c = cell % board.Size;
        return $"{(char)('a' + c)}{board.Size - r}";
    }
}
