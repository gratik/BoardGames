using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Services;

/// <summary>
/// The points and lines of a hunt-game board, whatever its shape. A piece steps to the next point
/// along a line, and jumps over the next point to the one after it, straight on along the same line.
/// Built from the board's lines, each listed point by point in order (<see cref="FromLines"/>), or from
/// an <see cref="AlquerqueGrid"/>.
/// </summary>
public sealed class HuntBoard
{
    private readonly Dictionary<int, List<int>> _neighbours = [];
    private readonly Dictionary<int, List<(int Over, int To)>> _jumps = [];

    private HuntBoard() { }

    public IReadOnlyList<int> Points { get; private set; } = [];

    public bool IsPoint(int cell) => _neighbours.ContainsKey(cell);

    public IReadOnlyList<int> Neighbours(int point) => _neighbours.TryGetValue(point, out var n) ? n : [];

    public IReadOnlyList<(int Over, int To)> Jumps(int point) => _jumps.TryGetValue(point, out var j) ? j : [];

    /// <summary>Every line segment once, for drawing.</summary>
    public IEnumerable<(int A, int B)> Segments() => Points.SelectMany(p => Neighbours(p).Where(n => n > p).Select(n => (p, n)));

    private void Link(int a, int b)
    {
        if (!_neighbours[a].Contains(b)) _neighbours[a].Add(b);
        if (!_neighbours[b].Contains(a)) _neighbours[b].Add(a);
    }

    private void AddJump(int from, int over, int to)
    {
        if (!_jumps[from].Contains((over, to))) _jumps[from].Add((over, to));
    }

    private void AddPoints(IEnumerable<int> points)
    {
        foreach (int p in points)
        {
            _neighbours.TryAdd(p, []);
            _jumps.TryAdd(p, []);
        }
        Points = _neighbours.Keys.Order().ToList();
    }

    /// <summary>A board from its lines: each is the points along one straight line, in order.</summary>
    public static HuntBoard FromLines(IEnumerable<int[]> lines)
    {
        var board = new HuntBoard();
        var all = lines.ToList();
        board.AddPoints(all.SelectMany(l => l));
        foreach (var line in all)
        {
            for (int k = 0; k + 1 < line.Length; k++) board.Link(line[k], line[k + 1]);
            for (int k = 0; k + 2 < line.Length; k++)
            {
                board.AddJump(line[k], line[k + 1], line[k + 2]);
                board.AddJump(line[k + 2], line[k + 1], line[k]);
            }
        }
        return board;
    }

    /// <summary>The alquerque grid's points, steps and jumps.</summary>
    public static HuntBoard From(AlquerqueGrid grid)
    {
        var board = new HuntBoard();
        board.AddPoints(grid.Points);
        foreach (int p in grid.Points)
        {
            foreach (int n in grid.Neighbours(p)) board.Link(p, n);
            foreach (var (over, to) in grid.Jumps(p)) board.AddJump(p, over, to);
        }
        return board;
    }
}
