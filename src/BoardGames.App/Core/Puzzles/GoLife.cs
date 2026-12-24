using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Puzzles;

/// <summary>
/// Whether a Go group is alive for certain, by Benson's rule: it could never be captured even if its owner
/// passed for the rest of the game. That is what "two eyes" means exactly: at least two enclosed areas in which
/// every empty point is one of the group's own liberties, so the other side can never fill them both.
/// </summary>
public static class GoLife
{
    /// <summary>Whether <paramref name="player"/>'s group on <paramref name="point"/> is unconditionally alive.</summary>
    public static bool IsAlive(Board board, int point, Player player)
    {
        if (board[point] != player) return false;

        var chains = Areas(board, i => board[i] == player);
        var chainOf = new Dictionary<int, int>();
        for (int c = 0; c < chains.Count; c++)
            foreach (int i in chains[c]) chainOf[i] = c;

        // Each area not held by the player: the chains round it, and those it is an eye for.
        var areas = Areas(board, i => board[i] != player).Select(area =>
        {
            var around = area.SelectMany(i => Neighbours(board, i)).Where(chainOf.ContainsKey).Select(i => chainOf[i]).ToHashSet();
            var eyeFor = around.Where(c => area.Where(i => board[i] == Player.None)
                .All(i => Neighbours(board, i).Any(n => chainOf.TryGetValue(n, out int at) && at == c))).ToHashSet();
            return (Around: around, EyeFor: eyeFor);
        }).ToList();

        // Drop chains without two eyes, then areas that lean on a dropped chain, until nothing changes.
        var alive = Enumerable.Range(0, chains.Count).ToHashSet();
        while (true)
        {
            int dropped = alive.RemoveWhere(c => areas.Count(a => a.EyeFor.Contains(c)) < 2);
            if (dropped == 0) return alive.Contains(chainOf[point]);
            areas.RemoveAll(a => a.Around.Any(c => !alive.Contains(c)));
        }
    }

    /// <summary>The connected areas of points that satisfy <paramref name="inside"/>.</summary>
    private static List<List<int>> Areas(Board board, Func<int, bool> inside)
    {
        var areas = new List<List<int>>();
        var seen = new bool[board.CellCount];
        for (int start = 0; start < board.CellCount; start++)
        {
            if (seen[start] || !inside(start)) continue;
            var area = new List<int> { start };
            seen[start] = true;
            for (int k = 0; k < area.Count; k++)
                foreach (int n in Neighbours(board, area[k]))
                    if (!seen[n] && inside(n)) { seen[n] = true; area.Add(n); }
            areas.Add(area);
        }
        return areas;
    }

    private static IEnumerable<int> Neighbours(Board board, int i)
    {
        int size = board.Size, r = i / size, c = i % size;
        if (r > 0) yield return i - size;
        if (r < size - 1) yield return i + size;
        if (c > 0) yield return i - 1;
        if (c < size - 1) yield return i + 1;
    }
}
