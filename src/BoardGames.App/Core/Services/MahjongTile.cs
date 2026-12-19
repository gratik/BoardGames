using System;
using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Mahjong tiles as numbers. 0–8 are the dots (circles) 1–9, 9–17 the bamboo, 18–26 the characters, 27–30
/// the winds (East, South, West, North), 31–33 the dragons (red, green, white); there are four of each of
/// these 34 kinds. 34–37 are the four flowers and 38–41 the four seasons, one of each: bonus tiles, set
/// aside when drawn.
/// </summary>
public static class MahjongTile
{
    /// <summary>How many kinds of playing tile there are (not counting the bonus tiles).</summary>
    public const int Kinds = 34;

    /// <summary>How many tiles make a set: 136 playing tiles and 8 bonus tiles.</summary>
    public const int Count = 144;

    public const int East = 27, South = 28, West = 29, North = 30, Red = 31, Green = 32, White = 33, FirstFlower = 34, FirstSeason = 38;

    public static readonly string[] SuitWords = ["dots", "bamboo", "characters"];
    public static readonly string[] WindWords = ["East", "South", "West", "North"];
    private static readonly string[] DragonWords = ["red", "green", "white"];
    private static readonly string[] FlowerWords = ["plum", "orchid", "chrysanthemum", "bamboo flower"];
    private static readonly string[] SeasonWords = ["spring", "summer", "autumn", "winter"];

    public static bool IsSuited(int t) => t is >= 0 and < 27;
    public static bool IsHonour(int t) => t is >= 27 and < 34;
    public static bool IsWind(int t) => t is >= 27 and < 31;
    public static bool IsDragon(int t) => t is >= 31 and < 34;
    public static bool IsBonus(int t) => t is >= 34 and < 42;

    /// <summary>The suit: 0 dots, 1 bamboo, 2 characters, 3 honours.</summary>
    public static int Suit(int t) => Math.Min(t / 9, 3);

    /// <summary>A suited tile's number, 1 to 9.</summary>
    public static int Number(int t) => t % 9 + 1;

    public static bool IsTerminal(int t) => IsSuited(t) && (t % 9 == 0 || t % 9 == 8);

    /// <summary>A one, a nine or an honour: the thirteen kinds of the thirteen orphans.</summary>
    public static bool IsOrphan(int t) => IsTerminal(t) || IsHonour(t);

    public static readonly int[] Orphans = [0, 8, 9, 17, 18, 26, 27, 28, 29, 30, 31, 32, 33];

    /// <summary>A bonus tile's number, 1 to 4 (it is lucky for the seat whose wind has that number).</summary>
    public static int BonusNumber(int t) => (t - FirstFlower) % 4 + 1;

    /// <summary>The tile in words: "5 bamboo", "East wind", "red dragon", "plum (flower 1)".</summary>
    public static string Name(int t) => t switch
    {
        < 27 => $"{Number(t)} {SuitWords[Suit(t)]}",
        < 31 => $"{WindWords[t - East]} wind",
        < 34 => $"{DragonWords[t - Red]} dragon",
        < 38 => $"{FlowerWords[t - FirstFlower]} (flower {t - FirstFlower + 1})",
        _ => $"{SeasonWords[t - FirstSeason]} (season {t - FirstSeason + 1})",
    };

    /// <summary>A short label for a tile in a flat list: "5b", "E", "Rd", "F1".</summary>
    public static string Short(int t) => t switch
    {
        < 27 => $"{Number(t)}{"dbc"[Suit(t)]}",
        < 31 => "ESWN"[t - East].ToString(),
        < 34 => new[] { "Rd", "Gd", "Wd" }[t - Red],
        < 38 => $"F{t - FirstFlower + 1}",
        _ => $"S{t - FirstSeason + 1}",
    };

    /// <summary>A whole set of 144, in order: four of each playing tile, then the flowers and seasons.</summary>
    public static int[] FullSet() => [.. Enumerable.Range(0, Kinds).SelectMany(k => Enumerable.Repeat(k, 4)), .. Enumerable.Range(FirstFlower, 8)];

    /// <summary>How many of each kind (0–33) are in <paramref name="tiles"/>.</summary>
    public static int[] Counts(IEnumerable<int> tiles)
    {
        var c = new int[Kinds];
        foreach (int t in tiles) if (t is >= 0 and < Kinds) c[t]++;
        return c;
    }

    // ── Hands ───────────────────────────────────────────────────────

    /// <summary>
    /// How far a hand is from ready: −1 is a complete hand, 0 one tile from it ("ready"), and so on.
    /// <paramref name="melds"/> sets are already on the table; the counts are the concealed tiles.
    /// Considers the standard four sets and a pair, and (with nothing melded) the thirteen orphans.
    /// </summary>
    public static int Shanten(int[] counts, int melds)
    {
        var c = (int[])counts.Clone();
        int need = 4 - melds;
        int best = 2 * need - Groups(c, 0, 0, 0, need);
        for (int i = 0; i < Kinds; i++)
        {
            if (c[i] < 2) continue;
            c[i] -= 2;
            best = Math.Min(best, 2 * need - 1 - Groups(c, 0, 0, 0, need));
            c[i] += 2;
        }
        if (melds == 0) best = Math.Min(best, OrphansShanten(counts));
        return best;
    }

    private static int OrphansShanten(int[] c)
    {
        int kinds = 0;
        bool pair = false;
        foreach (int t in Orphans)
        {
            if (c[t] > 0) kinds++;
            if (c[t] > 1) pair = true;
        }
        return 13 - kinds - (pair ? 1 : 0);
    }

    /// <summary>The most a hand can make of sets (2 each) and part-sets (1 each), at most <paramref name="need"/> of them.</summary>
    private static int Groups(int[] c, int i, int sets, int parts, int need)
    {
        if (sets + parts >= need) return 2 * sets + parts;
        while (i < Kinds && c[i] == 0) i++;
        if (i >= Kinds) return 2 * sets + parts;
        int best = 2 * sets + parts;
        bool chows = i < 27, n7 = chows && i % 9 <= 6, n8 = chows && i % 9 <= 7;
        if (c[i] >= 3) { c[i] -= 3; best = Math.Max(best, Groups(c, i, sets + 1, parts, need)); c[i] += 3; }
        if (n7 && c[i + 1] > 0 && c[i + 2] > 0)
        {
            c[i]--; c[i + 1]--; c[i + 2]--;
            best = Math.Max(best, Groups(c, i, sets + 1, parts, need));
            c[i]++; c[i + 1]++; c[i + 2]++;
        }
        if (c[i] >= 2) { c[i] -= 2; best = Math.Max(best, Groups(c, i, sets, parts + 1, need)); c[i] += 2; }
        if (n8 && c[i + 1] > 0) { c[i]--; c[i + 1]--; best = Math.Max(best, Groups(c, i, sets, parts + 1, need)); c[i]++; c[i + 1]++; }
        if (n7 && c[i + 2] > 0) { c[i]--; c[i + 2]--; best = Math.Max(best, Groups(c, i, sets, parts + 1, need)); c[i]++; c[i + 2]++; }
        // Or leave this tile on its own.
        c[i]--;
        best = Math.Max(best, Groups(c, i, sets, parts, need));
        c[i]++;
        return best;
    }

    /// <summary>Whether the concealed tiles complete the hand, with <paramref name="melds"/> sets already on the table.</summary>
    public static bool IsComplete(int[] counts, int melds) =>
        counts.Sum() == 14 - 3 * melds && Shanten(counts, melds) == -1;

    /// <summary>A set in a finished hand: a chow (three in a row, from <see cref="Tile"/>), a pung or a kong.</summary>
    public readonly record struct Set(SetKind Kind, int Tile, bool Concealed);

    public enum SetKind { Chow, Pung, Kong }

    /// <summary>Every way to split complete concealed tiles into sets and one pair (the pair's kind given).</summary>
    public static List<(List<Set> Sets, int Pair)> Decompositions(int[] counts)
    {
        var found = new List<(List<Set>, int)>();
        var c = (int[])counts.Clone();
        for (int p = 0; p < Kinds; p++)
        {
            if (c[p] < 2) continue;
            c[p] -= 2;
            Split(c, 0, [], sets => found.Add((sets, p)));
            c[p] += 2;
        }
        return found;
    }

    private static void Split(int[] c, int i, List<Set> sets, Action<List<Set>> done)
    {
        while (i < Kinds && c[i] == 0) i++;
        if (i >= Kinds) { done([.. sets]); return; }
        if (c[i] >= 3)
        {
            c[i] -= 3; sets.Add(new Set(SetKind.Pung, i, true));
            Split(c, i, sets, done);
            sets.RemoveAt(sets.Count - 1); c[i] += 3;
        }
        if (i < 27 && i % 9 <= 6 && c[i + 1] > 0 && c[i + 2] > 0)
        {
            c[i]--; c[i + 1]--; c[i + 2]--; sets.Add(new Set(SetKind.Chow, i, true));
            Split(c, i, sets, done);
            sets.RemoveAt(sets.Count - 1); c[i]++; c[i + 1]++; c[i + 2]++;
        }
    }
}
