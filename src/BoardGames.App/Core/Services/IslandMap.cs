using System;
using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Services;

/// <summary>
/// The shape of an island in Landfall, which never changes: its lands, their corners and edges, the harbours, and how
/// much there is of everything. There are two, one for up to four and a larger one for five and six.
/// </summary>
public sealed class IslandMap
{
    public static readonly IslandMap Small = new(-2, r => (Math.Max(-2, -2 - r), Math.Min(2, 2 - r)), [0, 3, 7, 10, 13, 17, 20, 23, 27],
        [4, 3, 4, 4, 3, 1], [2, 3, 3, 4, 4, 5, 5, 6, 6, 8, 8, 9, 9, 10, 10, 11, 11, 12], [0, 1, 2, 3, 4, 5, 5, 5, 5], 19, [14, 2, 2, 2, 5]);
    /// <summary>Rows of three to six lands and back to three, with two marshes and more of everything.</summary>
    public static readonly IslandMap Large = new(-3, r => (Math.Max(-3, -3 - r), Math.Min(2, 2 - r)), [0, 3, 7, 10, 14, 17, 21, 24, 28, 31, 35],
        [6, 5, 6, 6, 5, 2], [2, 2, 3, 3, 3, 4, 4, 4, 5, 5, 5, 6, 6, 6, 8, 8, 8, 9, 9, 9, 10, 10, 10, 11, 11, 11, 12, 12], [0, 1, 2, 2, 3, 4, 5, 5, 5, 5, 5], 24, [20, 3, 3, 3, 5]);

    public readonly (double X, double Y)[] LandAt, CornerAt;
    public readonly int[][] CornersOf;                      // six corners of each land
    public readonly (int A, int B)[] Ends;                  // two corners of each edge
    public readonly int[][] EdgesAt, LandsAt, Next;         // around each corner: its edges, lands and neighbouring corners
    public readonly int[] HarbourEdge;                      // the edge each harbour lies on
    public readonly int[] HarbourAt;                        // which harbour a corner has, or -1
    /// <summary>The lands, numbers and harbours there are, before they are shuffled.</summary>
    public readonly int[] Terrains, Numbers, HarbourKinds;
    public readonly int EachInBank;
    /// <summary>How many of each fortune card.</summary>
    public readonly int[] CardsOf;

    public int Lands => LandAt.Length;
    public int Corners => CornerAt.Length;
    public int Edges => Ends.Length;
    public int Harbours => HarbourEdge.Length;

    private IslandMap(int top, Func<int, (int From, int To)> row, int[] harboursAlong, int[] landsOf, int[] numbers, int[] harbours, int eachInBank, int[] cardsOf)
    {
        // The same steps in the same order as landfall.js, so that the numbers agree.
        var lands = new List<(double, double)>();
        for (int r = top; r <= -top; r++) for (int q = row(r).From; q <= row(r).To; q++) lands.Add((Math.Sqrt(3) * (q + r / 2.0), 1.5 * r));
        LandAt = [.. lands];
        CornersOf = new int[Lands][];
        var corners = new List<(double X, double Y)>();
        var ends = new List<(int A, int B)>();
        var count = new List<int>();
        for (int l = 0; l < Lands; l++)
        {
            CornersOf[l] = new int[6];
            for (int k = 0; k < 6; k++)
            {
                double x = LandAt[l].X + Math.Sin(k * Math.PI / 3), y = LandAt[l].Y - Math.Cos(k * Math.PI / 3);
                int at = corners.FindIndex(c => Math.Abs(c.X - x) + Math.Abs(c.Y - y) < 0.01);
                if (at < 0) { at = corners.Count; corners.Add((x, y)); }
                CornersOf[l][k] = at;
            }
            for (int k = 0; k < 6; k++)
            {
                int a = CornersOf[l][k], b = CornersOf[l][(k + 1) % 6];
                int at = ends.FindIndex(e => e == (a, b) || e == (b, a));
                if (at < 0) { ends.Add((a, b)); count.Add(1); } else count[at]++;
            }
        }
        CornerAt = [.. corners];
        Ends = [.. ends];
        EdgesAt = [.. Enumerable.Range(0, Corners).Select(c => Enumerable.Range(0, Edges).Where(e => Ends[e].A == c || Ends[e].B == c).ToArray())];
        LandsAt = [.. Enumerable.Range(0, Corners).Select(c => Enumerable.Range(0, Lands).Where(l => CornersOf[l].Contains(c)).ToArray())];
        Next = [.. Enumerable.Range(0, Corners).Select(c => EdgesAt[c].Select(e => Ends[e].A == c ? Ends[e].B : Ends[e].A).ToArray())];
        // The coast, once round from the top; the harbours three or four edges apart.
        var coast = Enumerable.Range(0, Edges).Where(e => count[e] == 1).OrderBy(Around).ToArray();
        HarbourEdge = [.. harboursAlong.Select(k => coast[k])];
        HarbourAt = new int[Corners];
        Array.Fill(HarbourAt, -1);
        for (int h = 0; h < Harbours; h++) HarbourAt[Ends[HarbourEdge[h]].A] = HarbourAt[Ends[HarbourEdge[h]].B] = h;
        (Terrains, Numbers, HarbourKinds, EachInBank, CardsOf) = ([.. landsOf.SelectMany((n, t) => Enumerable.Repeat(t, n))], numbers, harbours, eachInBank, cardsOf);
    }

    private double Around(int e) => Math.Atan2(CornerAt[Ends[e].A].X + CornerAt[Ends[e].B].X, -CornerAt[Ends[e].A].Y - CornerAt[Ends[e].B].Y) + 7;
}
