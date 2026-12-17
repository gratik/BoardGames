using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Services;

/// <summary>
/// The alquerque pattern: a grid of points (n×n, or n rows of <c>columns</c>) joined along the rows and
/// columns, and diagonally through the corners and every other point, so the diagonals form a lattice
/// of crosses. Bagh Chal and Alquerque play on the 5×5, Fanorona on 5 rows of 9. Points are numbered row × <see cref="Stride"/> + column
/// of the grid the board is stored in, which may be wider than the board, and may start
/// <see cref="FirstRow"/> rows down, below rows kept for other things.
/// </summary>
public sealed class AlquerqueGrid(int size, int stride, int firstRow = 0, int columns = 0) : IPointGraph
{
    /// <summary>Rows of points.</summary>
    public int Size { get; } = size;

    /// <summary>Points in a row: as many as there are rows unless given.</summary>
    public int Columns { get; } = columns > 0 ? columns : size;
    public int Stride { get; } = stride;
    public int FirstRow { get; } = firstRow;

    private static readonly (int dr, int dc)[] Orthogonal = [(-1, 0), (1, 0), (0, -1), (0, 1)];
    private static readonly (int dr, int dc)[] Diagonal = [(-1, -1), (-1, 1), (1, -1), (1, 1)];

    public bool IsPoint(int cell) => cell >= 0 && cell / Stride - FirstRow is >= 0 && cell / Stride - FirstRow < Size && cell % Stride < Columns;

    public IEnumerable<int> Points => Enumerable.Range(FirstRow, Size).SelectMany(r => Enumerable.Range(0, Columns).Select(c => r * Stride + c));

    public bool HasDiagonals(int cell) => (cell / Stride - FirstRow + cell % Stride) % 2 == 0;

    public IEnumerable<(int dr, int dc)> Directions(int cell) => HasDiagonals(cell) ? Orthogonal.Concat(Diagonal) : Orthogonal;

    /// <summary>The point one step from <paramref name="cell"/> in direction <paramref name="d"/>, or -1 off the board.</summary>
    public int Step(int cell, (int dr, int dc) d)
    {
        int r = cell / Stride - FirstRow + d.dr, c = cell % Stride + d.dc;
        return r >= 0 && r < Size && c >= 0 && c < Columns ? (r + FirstRow) * Stride + c : -1;
    }

    public IEnumerable<int> Neighbours(int cell) => Directions(cell).Select(d => Step(cell, d)).Where(n => n >= 0);

    /// <summary>Jumps from <paramref name="from"/>: the point jumped over and the landing point, straight on along a line.</summary>
    public IEnumerable<(int Over, int To)> Jumps(int from) =>
        Directions(from).Select(d => (Over: Step(from, d), d)).Where(x => x.Over >= 0)
            .Select(x => (x.Over, To: Step(x.Over, x.d))).Where(x => x.To >= 0);

    /// <summary>Every line segment once, for drawing.</summary>
    public IEnumerable<(int A, int B)> Lines() => Points.SelectMany(p => Neighbours(p).Where(n => n > p).Select(n => (p, n)));
}
