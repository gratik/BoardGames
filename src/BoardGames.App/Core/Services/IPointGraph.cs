using System.Collections.Generic;

namespace BoardGames.App.Core.Services;

/// <summary>
/// A board of points joined by lines, where pieces step along a line and jump straight along one:
/// the alquerque lattice (<see cref="AlquerqueGrid"/>) or Kolowis Awithlaknannai's strip of triangles
/// (<see cref="KolowisGrid"/>). Points are board cells.
/// </summary>
public interface IPointGraph
{
    bool IsPoint(int cell);

    IEnumerable<int> Points { get; }

    /// <summary>The points one step along a line.</summary>
    IEnumerable<int> Neighbours(int cell);

    /// <summary>Jumps from <paramref name="from"/>: the point jumped over and the landing point, straight on along a line.</summary>
    IEnumerable<(int Over, int To)> Jumps(int from);

    /// <summary>Every line segment once, for drawing.</summary>
    IEnumerable<(int A, int B)> Lines();
}
