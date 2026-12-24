using System;
using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// The hands of the tile rummies: 1 to 13 in four colours, twice over. A tile is its colour × 13 + number − 1, so
/// two alike have the same number. A finished hand is all sets (a number in three or four colours) and runs (three or
/// more in a row of one colour, the 1 low or high), or seven pairs.
/// </summary>
public static class TileMelds
{
    public const int HandSize = 14, Kinds = 52;

    /// <summary>
    /// Whether tiles and wild ones make sets and runs with nothing over, when up to <paramref name="skip"/> tiles may be
    /// left out. Every wild tile must find a place.
    /// </summary>
    public static bool Fits(IEnumerable<int> tiles, int wild, int skip = 0)
    {
        var counts = new int[4, 15];
        foreach (int t in tiles) counts[t / 13, t % 13 + 1]++;
        return Fit(counts, wild, skip, 0, []);
    }

    private static bool Fit(int[,] n, int wild, int skip, int room, HashSet<UInt128> failed)
    {
        int at = 1, colour = 0;
        for (; at <= 14; at++)
        {
            for (colour = 0; colour < 4 && n[colour, at] == 0; colour++) { }
            if (colour < 4) break;
        }
        // Wild tiles left over lengthen a run or a set of three, or make a meld of their own.
        if (at > 14) return wild <= room || wild >= 3;
        UInt128 key = (UInt128)(wild * 64 + skip * 4 + room);
        for (int c = 0; c < 4; c++) for (int k = 1; k <= 14; k++) key = key * 3 + (UInt128)n[c, k];
        if (failed.Contains(key)) return false;

        n[colour, at]--;
        bool ok = Run(n, colour, at, wild, skip, room, failed) || at <= 13 && Set(n, colour, at, wild, skip, room, failed);
        if (!ok && at == 1)
        {
            n[colour, 14]++;
            ok = Fit(n, wild, skip, room, failed);
            n[colour, 14]--;
        }
        if (!ok && skip > 0) ok = Fit(n, wild, skip - 1, room, failed);
        n[colour, at]++;
        if (!ok) failed.Add(key);
        return ok;
    }

    /// <summary>Tries every run of a colour that begins at <paramref name="from"/> (already taken) and has come to <paramref name="at"/>.</summary>
    private static bool Run(int[,] n, int c, int from, int wild, int skip, int room, HashSet<UInt128> failed, int at = 0)
    {
        at = Math.Max(at, from);
        int length = at - from + 1, more = Math.Max(0, 3 - length);
        if (length > 13) return false;
        if (more <= wild && Fit(n, wild - more, skip, Math.Min(3, room + 13 - Math.Max(3, length)), failed)) return true;
        for (int next = at + 1; next <= 14 && next - at - 1 <= wild; next++)
        {
            if (n[c, next] == 0) continue;
            n[c, next]--;
            bool ok = Run(n, c, from, wild - (next - at - 1), skip, room, failed, next);
            n[c, next]++;
            return ok; // a wild tile in place of one that is there never helps
        }
        return false;
    }

    /// <summary>Tries every set of a number with its first colour already taken.</summary>
    private static bool Set(int[,] n, int first, int at, int wild, int skip, int room, HashSet<UInt128> failed)
    {
        for (int others = 0; others < 8; others++)
        {
            int size = 1;
            bool there = true;
            for (int c = first + 1; c < 4 && there; c++)
                if ((others >> (c - 1) & 1) == 1) { size++; there = n[c, at] > 0; }
            if (!there || (others & (1 << first) - 1) != 0 || 3 - size > wild) continue;
            for (int c = first + 1; c < 4; c++) if ((others >> (c - 1) & 1) == 1) n[c, at]--;
            bool ok = Fit(n, wild - Math.Max(0, 3 - size), skip, Math.Min(3, room + (size == 4 ? 0 : 1)), failed);
            for (int c = first + 1; c < 4; c++) if ((others >> (c - 1) & 1) == 1) n[c, at]++;
            if (ok) return true;
        }
        return false;
    }

    /// <summary>How many of seven pairs are there, a wild tile completing one each.</summary>
    public static int Pairs(IReadOnlyList<int> tiles, int wild) =>
        tiles.GroupBy(t => t).Sum(g => g.Count() / 2) is var pairs ? pairs + Math.Min(wild, tiles.Count - 2 * pairs) + Math.Max(0, wild - tiles.Count + 2 * pairs) / 2 : 0;

    /// <summary>How many tiles of a hand of fourteen must be exchanged to finish it: 0 for a finished hand.</summary>
    public static int Distance(IReadOnlyList<int> tiles, int wild)
    {
        int best = 7 - Pairs(tiles, wild);
        for (int k = 0; k < best; k++) if (Fits(tiles, wild + k, k)) return k;
        return best;
    }
}
