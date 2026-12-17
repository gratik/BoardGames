using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Kolowis Awithlaknannai's board: a long strip of triangles. Three rows of points: <see cref="Outer"/>
/// on the top and bottom rows and one fewer on the middle row, set between them, each middle point
/// joined to the two points above it and the two below. Lines run along the rows and along the
/// diagonals, so a diagonal jump goes from an outer row, over a middle point, to the other outer row.
///
/// Points are numbered top row left to right, then the middle row, then the bottom row, and stored
/// from cell <see cref="FirstCell"/> of the board, after the cells kept for the game's state.
/// </summary>
public sealed class KolowisGrid(int outer, int firstCell) : IPointGraph
{
    public int Outer { get; } = outer;
    public int FirstCell { get; } = firstCell;
    public int Middle => Outer - 1;
    public int Count => 2 * Outer + Middle;

    // A point's place: its row (0 top, 1 middle, 2 bottom) and x in half-steps (outer rows even, middle odd).
    private static readonly (int dr, int dx)[] Directions = [(0, -2), (0, 2), (-1, -1), (-1, 1), (1, -1), (1, 1)];

    public (int Row, int X) Place(int cell)
    {
        int k = cell - FirstCell;
        if (k < Outer) return (0, 2 * k);
        if (k < Outer + Middle) return (1, 2 * (k - Outer) + 1);
        return (2, 2 * (k - Outer - Middle));
    }

    /// <summary>The cell at <paramref name="row"/> and half-step <paramref name="x"/>, or -1 if there is no point there.</summary>
    public int At(int row, int x)
    {
        bool outerRow = row is 0 or 2;
        if (row is < 0 or > 2 || x < 0 || (outerRow ? x % 2 != 0 || x > 2 * (Outer - 1) : x % 2 != 1 || x > 2 * Middle - 1)) return -1;
        return FirstCell + row switch { 0 => x / 2, 1 => Outer + (x - 1) / 2, _ => Outer + Middle + x / 2 };
    }

    public bool IsPoint(int cell) => cell >= FirstCell && cell < FirstCell + Count;

    public IEnumerable<int> Points => Enumerable.Range(FirstCell, Count);

    private int Step(int cell, (int dr, int dx) d)
    {
        var (r, x) = Place(cell);
        return At(r + d.dr, x + d.dx);
    }

    public IEnumerable<int> Neighbours(int cell) => Directions.Select(d => Step(cell, d)).Where(n => n >= 0);

    public IEnumerable<(int Over, int To)> Jumps(int from) =>
        Directions.Select(d => (Over: Step(from, d), d)).Where(x => x.Over >= 0)
            .Select(x => (x.Over, To: Step(x.Over, x.d))).Where(x => x.To >= 0);

    public IEnumerable<(int A, int B)> Lines() => Points.SelectMany(p => Neighbours(p).Where(n => n > p).Select(n => (p, n)));
}
