using System;
using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Finds the best way to rearrange a table of rummy tiles and add to it from a rack: every tile on the table must
/// end in a set, and as many of the rack's as possible. It walks up the numbers 1 to 13 and remembers, for each
/// colour, how long its (at most two) unfinished runs are, so every arrangement is covered without listing them.
/// Tiles are 1–104 (26 a colour, two of each number); 105 and 106 are jokers.
/// </summary>
public static class TileRummySolver
{
    public const int Numbers = 13, Colours = 4, Joker = 105;

    public static bool IsJoker(int tile) => tile >= Joker;
    public static int ColourOf(int tile) => (tile - 1) / 26;
    public static int NumberOf(int tile) => (tile - 1) % 13 + 1;

    private const byte End = 0, Real = 1, Wild = 2;

    private readonly record struct Option(int Next, byte A, byte B, int Jokers, int InGroup, double Gain);
    private sealed record Step(int From, Option[] Options, int GroupJokers, double Score);

    // The two run lengths (0 to 3, where 3 is three or more) as one number, longer first.
    private static int Pair(int a, int b) => a >= b ? a * 4 + b : b * 4 + a;

    /// <summary>
    /// The sets that use every tile of <paramref name="table"/> and the most of <paramref name="rack"/>, or null
    /// if the table can't be made to work. With <paramref name="byValue"/> it goes for the highest numbers
    /// instead, as the first meld needs.
    /// </summary>
    public static List<List<int>>? Solve(IReadOnlyList<int> table, IReadOnlyList<int> rack, bool byValue = false)
    {
        var must = new int[Colours, Numbers + 1];
        var may = new int[Colours, Numbers + 1];
        foreach (int t in table) if (!IsJoker(t)) must[ColourOf(t), NumberOf(t)]++;
        foreach (int t in rack) if (!IsJoker(t)) may[ColourOf(t), NumberOf(t)]++;
        int jokersDown = table.Count(IsJoker), jokers = jokersDown + rack.Count(IsJoker);

        var states = new Dictionary<int, Step>[Numbers + 1];
        states[0] = new() { [0] = new Step(0, [], 0, 0) };
        var options = new Option[Colours][];
        for (int v = 1; v <= Numbers; v++)
        {
            var next = states[v] = [];
            var cache = new Option[Colours, 16][];
            foreach (var (key, step) in states[v - 1])
            {
                int used = key >> 16;
                bool dead = false;
                for (int c = 0; c < Colours && !dead; c++)
                {
                    int runs = key >> (c * 4) & 15;
                    options[c] = cache[c, runs] ??= OptionsFor(runs / 4, runs % 4, v, must[c, v], may[c, v], jokers, byValue);
                    dead = options[c].Length == 0;
                }
                if (dead) continue;
                foreach (var a in options[0]) foreach (var b in options[1]) foreach (var c in options[2]) foreach (var d in options[3])
                {
                    int spent = used + a.Jokers + b.Jokers + c.Jokers + d.Jokers;
                    if (spent > jokers) continue;
                    int sum = a.InGroup + b.InGroup + c.InGroup + d.InGroup, most = Math.Max(Math.Max(a.InGroup, b.InGroup), Math.Max(c.InGroup, d.InGroup));
                    for (int j = 0; spent + j <= jokers; j++)
                    {
                        int all = sum + j;
                        if (!(all == 0 || sum > 0 && (most == 1 && all is 3 or 4 || all is >= 6 and <= 8))) continue;
                        int to = a.Next | b.Next << 4 | c.Next << 8 | d.Next << 12 | (spent + j) << 16;
                        // Jokers are worth keeping: one is spent only when it brings at least one more tile down.
                        double score = step.Score + a.Gain + b.Gain + c.Gain + d.Gain + (byValue ? j * v : 0);
                        if (!next.TryGetValue(to, out var was) || was.Score < score) next[to] = new Step(key, [a, b, c, d], j, score);
                    }
                }
            }
        }

        // At the end no run may be left short, and the table's jokers must be back on it.
        var ends = states[Numbers].Where(s => s.Key >> 16 >= jokersDown && Enumerable.Range(0, Colours).All(c => (s.Key >> (c * 4) & 15) is 0 or 12 or 15)).ToList();
        if (ends.Count == 0) return null;
        int best = ends.MaxBy(s => s.Value.Score - (byValue ? 0 : 0.8 * ((s.Key >> 16) - jokersDown))).Key;
        var path = new Step[Numbers + 1];
        for (int v = Numbers, key = best; v > 0; v--) { path[v] = states[v][key]; key = path[v].From; }
        return Build(path, table, rack);
    }

    private static Option[] OptionsFor(int a, int b, int v, int must, int may, int jokers, bool byValue)
    {
        var list = new List<Option>();
        for (byte x = End; x <= Wild; x++)
        {
            if (!Allowed(a, x, v)) continue;
            for (byte y = End; y <= Wild; y++)
            {
                if (!Allowed(b, y, v) || a == b && y > x) continue;
                int reals = (x == Real ? 1 : 0) + (y == Real ? 1 : 0), wild = (x == Wild ? 1 : 0) + (y == Wild ? 1 : 0);
                if (reals > must + may || wild > jokers) continue;
                int next = Pair(x == End ? 0 : Math.Min(3, a + 1), y == End ? 0 : Math.Min(3, b + 1));
                for (int g = Math.Max(0, must - reals); g <= Math.Min(2, must + may - reals); g++)
                {
                    int fromRack = reals + g - must;
                    list.Add(new Option(next, x, y, wild, g, byValue ? (reals + g + wild) * v : fromRack * (1 + v * 0.01)));
                }
            }
        }
        return [.. list];
    }

    /// <summary>A run may stop only at nothing or at three or more, and mustn't start too late to reach three.</summary>
    private static bool Allowed(int length, byte act, int v) => act == End ? length is 0 or 3 : v + Math.Max(0, 3 - (length + 1)) <= Numbers;

    private static List<List<int>> Build(Step[] path, IReadOnlyList<int> table, IReadOnlyList<int> rack)
    {
        // Tiles from the table are handed out before those from the rack.
        var stock = new Queue<int>[Colours * (Numbers + 1)];
        for (int i = 0; i < stock.Length; i++) stock[i] = new();
        var wild = new Queue<int>();
        foreach (int t in table.Concat(rack)) if (IsJoker(t)) wild.Enqueue(t); else stock[ColourOf(t) * (Numbers + 1) + NumberOf(t)].Enqueue(t);
        var sets = new List<List<int>>();
        var runs = Enumerable.Range(0, Colours).Select(_ => new[] { new List<int>(), new List<int>() }).ToArray();
        for (int v = 1; v <= Numbers; v++)
        {
            var grouped = new List<int>();
            for (int c = 0; c < Colours; c++)
            {
                var o = path[v].Options[c];
                int Take() => stock[c * (Numbers + 1) + v].Dequeue();
                foreach (var (act, k) in new[] { (o.A, 0), (o.B, 1) })
                {
                    if (act != End) { runs[c][k].Add(act == Real ? Take() : wild.Dequeue()); continue; }
                    if (runs[c][k].Count > 0) sets.Add(runs[c][k]);
                    runs[c][k] = [];
                }
                if (Math.Min(3, runs[c][0].Count) < Math.Min(3, runs[c][1].Count)) (runs[c][0], runs[c][1]) = (runs[c][1], runs[c][0]);
                for (int g = 0; g < o.InGroup; g++) grouped.Add(Take());
            }
            for (int j = 0; j < path[v].GroupJokers; j++) grouped.Add(wild.Dequeue());
            if (grouped.Count == 0) continue;
            if (grouped.Count <= 4) { sets.Add(grouped); continue; }
            // Two groups: a colour that is there twice goes once in each, and the rest even them out.
            List<int> one = [], two = [];
            var twice = grouped.Where(t => !IsJoker(t)).GroupBy(ColourOf).Where(x => x.Count() == 2).ToList();
            foreach (var pair in twice) { one.Add(pair.First()); two.Add(pair.Last()); }
            foreach (int t in grouped.Where(t => !one.Contains(t) && !two.Contains(t))) (one.Count <= two.Count ? one : two).Add(t);
            sets.Add(one);
            sets.Add(two);
        }
        foreach (var pair in runs) foreach (var run in pair) if (run.Count > 0) sets.Add(run);
        return sets;
    }

    /// <summary>
    /// These tiles as a set in its proper order with jokers in their places, and what it adds up to; or null if
    /// they make neither a run nor a group. The order they come in doesn't matter.
    /// </summary>
    public static (List<int> Tiles, int Value)? AsSet(IReadOnlyCollection<int> tiles)
    {
        if (tiles.Count < 3 || tiles.Count > Numbers) return null;
        var real = tiles.Where(t => !IsJoker(t)).OrderBy(NumberOf).ThenBy(ColourOf).ToList();
        var wild = new Queue<int>(tiles.Where(IsJoker));
        if (real.Count == 0) return null;
        if (tiles.Count <= 4 && real.All(t => NumberOf(t) == NumberOf(real[0])) && real.Select(ColourOf).Distinct().Count() == real.Count)
            return ([.. real, .. wild], NumberOf(real[0]) * tiles.Count);
        if (real.Any(t => ColourOf(t) != ColourOf(real[0])) || real.Select(NumberOf).Distinct().Count() != real.Count) return null;
        int first = NumberOf(real[0]), last = NumberOf(real[^1]);
        if (last - first + 1 > tiles.Count) return null;
        var run = new List<int>();
        for (int n = first, k = 0; n <= last; n++) run.Add(NumberOf(real[k]) == n ? real[k++] : wild.Dequeue());
        while (wild.Count > 0) if (last < Numbers) { run.Add(wild.Dequeue()); last++; } else { run.Insert(0, wild.Dequeue()); first--; }
        return (run, (first + last) * run.Count / 2);
    }
}
