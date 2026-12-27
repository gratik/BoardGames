using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Yut Nori, the Korean New Year race game:
/// <list type="bullet">
/// <item>Four sticks, flat on one side. One flat side up is <em>do</em> (1), two <em>gae</em> (2), three <em>geol</em>
/// (3), four <em>yut</em> (4) and none <em>mo</em> (5). Yut and mo throw again, and the throws may be used in any order
/// and for any horses.</item>
/// <item>Four horses each run round the 20 stations of the square and off past the start. A horse that stops on the
/// first or second corner, or in the middle, may take the diagonal.</item>
/// <item>Horses that meet their own run on together. Meeting the others' sends them back to the start and earns another
/// throw.</item>
/// <item>In the second rule set one stick is marked: when it alone lies flat side up, the throw is <em>back-do</em>, one
/// step backwards. With no horse on the board it is lost, counts as a do, or puts a horse by the start, where it waits
/// for another back-do to bring it straight home.</item>
/// <item>Four may play in pairs, partners opposite and sharing four horses.</item>
/// </list>
/// Places: 0–18 are the stations after the start, 19 the start itself (the last one), 20–28 the diagonals with 22 in the
/// middle, 29–32 a side's horses waiting by the start for a back-do.
/// </summary>
public sealed class YutNoriRules(Random random) : ThrowRace(random)
{
    public YutNoriRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] Variants = ["Yut Nori", "With back-do", "With back-do, a do when no horse is out", "With back-do, a horse may wait by the start", "Four in pairs, sharing four horses", "Four in pairs, with back-do"];
    private static bool HasBack(int variant) => variant is 1 or 2 or 3 or 5;
    public const int Horses = 4, Off = -1, Middle = 22, Waiting = 29;
    private const int FirstCorner = 4, SecondCorner = 9, ThirdCorner = 14, Start = 19;

    public override GameType Type => GameType.YutNori;
    protected override bool PlaysWith(int players) => players is >= 2 and <= 4;
    protected override bool InPairs(RaceState s) => s.Players == 4 && s.Variant >= 4;
    protected override int Falls => 16;
    protected override string ThrowLabel => "🥢 Throw the sticks";

    protected override void Begin(RaceState s) { for (int p = 0; p < Sides(s); p++) s.Home[p] = Horses; }

    /// <summary>What a throw counts, a bit for each stick lying flat side up; stick 0 is the marked one.</summary>
    public static int Value(int fall, int variant) => HasBack(variant) && fall == 1 ? -1 : BitOperations.PopCount((uint)fall) is var n && n == 0 ? 5 : n;

    protected override bool Land(RaceState s, int fall)
    {
        int v = Value(fall, s.Variant);
        if (v < 0 && s.Variant == 2 && s.OnTrack(Side(s)) == 0) v = 1;
        s.Pending.Add(v);
        return v >= 4;
    }

    protected override string FallWord(int fall) => BitOperations.PopCount((uint)fall) switch { 0 => "mo (5)", 1 => "do (1)", 2 => "gae (2)", 3 => "geol (3)", _ => "yut (4)" };

    /// <summary>The next station on the way, having come from another.</summary>
    private static int Step(int at, int before) => at switch
    {
        Start => Off,
        20 => 21, 21 => 22, 23 => 24, 24 => ThirdCorner, // the diagonal from the first corner to the third
        25 => 26, 26 => 22, 27 => 28, 28 => Start,       // and from the second corner to the start
        Middle => before == 26 ? 27 : 23,
        _ => at + 1,
    };

    /// <summary>Where a horse gets to; a horse starting on a corner or the middle may take the diagonal.</summary>
    public static int Reach(int from, int steps, bool diagonal)
    {
        if (steps < 0) return from switch { 0 => Start, 20 => FirstCorner, 25 => SecondCorner, 27 => Middle, _ => from - 1 };
        int before = -2, at = from;
        for (int k = 0; k < steps && at != Off; k++)
        {
            int next = k == 0 && diagonal ? at switch { FirstCorner => 20, SecondCorner => 25, Middle => 27, _ => Step(at, before) } : Step(at, before);
            (before, at) = (at, next);
        }
        return at;
    }

    protected override List<RaceMove> Moves(RaceState s)
    {
        var moves = new List<RaceMove>();
        int side = Side(s), done = RaceState.DoneStart + side;
        bool waits = s.Variant == 3 && s.Pending.Contains(-1);
        if (waits && s.Home[side] > 0 && s.OnTrack(side) == 0) moves.Add(new RaceMove(RaceState.HomeStart + side, Waiting + side, [-1]));
        if (waits && s.Owner[Waiting + side] == side) moves.Add(new RaceMove(Waiting + side, done, [-1]));
        foreach (int v in s.Pending.Distinct().Order())
        {
            if (s.Home[side] > 0 && v > 0) moves.Add(new RaceMove(RaceState.HomeStart + side, v - 1, [v]));
            for (int k = 0; k <= 28; k++)
            {
                if (s.Owner[k] != side) continue;
                foreach (bool diagonal in k is FirstCorner or SecondCorner or Middle && v > 0 ? new[] { true, false } : [false])
                {
                    int to = Reach(k, v, diagonal);
                    to = to == Off ? done : k == Start && v < 0 && s.Variant == 3 ? Waiting + side : to;
                    // The smallest throw that will do brings a horse off.
                    if (!moves.Any(m => m.From == k && m.To == to)) moves.Add(new RaceMove(k, to, [v]));
                }
            }
        }
        return moves;
    }

    protected override bool Go(RaceState s, RaceMove move)
    {
        int seat = Side(s), n = 1;
        if (move.From >= RaceState.HomeStart) s.Home[seat]--;
        else { n = s.Count[move.From]; s.Put(move.From, -1, 0); }
        if (move.To >= RaceState.DoneStart) { s.Done[seat] += n; return false; }
        int there = s.Owner[move.To];
        if (there >= 0 && there != seat) s.Home[there] += s.Count[move.To];
        s.Put(move.To, seat, n + (there == seat ? s.Count[move.To] : 0));
        return there >= 0 && there != seat;
    }

    protected override int Winner(RaceState s) => Array.IndexOf(s.Done, Horses, 0, Sides(s));

    /// <summary>How many steps are left from a place by the shortest way.</summary>
    private static int Left(int place) => place switch
    {
        FirstCorner => 11, SecondCorner => 7, Middle => 4, 20 => 10, 21 => 9, 23 => 8, 24 => 7, 25 => 6, 26 => 5, 27 => 3, 28 => 2,
        < FirstCorner => Math.Min(20 - place, 11 + FirstCorner - place + 2), < SecondCorner => Math.Min(20 - place, 7 + SecondCorner - place + 2), _ => 20 - place,
    };

    protected override double Standing(RaceState s, int seat)
    {
        double sum = s.Done[seat] * 21 - s.Home[seat] * 1.5 + (s.Owner[Waiting + seat] == seat ? s.Count[Waiting + seat] * 4 : 0);
        for (int k = 0; k <= 28; k++)
        {
            if (s.Owner[k] != seat) continue;
            double here = 19 - Left(k), risk = 0;
            // A horse just ahead of the others is likely to be sent back, and a stack all the more.
            for (int e = 0; e <= 28; e++)
                if (s.Owner[e] >= 0 && s.Owner[e] != seat)
                    for (int v = 1; v <= 5; v++) if (Reach(e, v, true) == k) risk += v switch { 1 => 0.25, 2 => 0.37, 3 => 0.25, _ => 0.06 };
            if (k < 5) risk += 0.1;
            sum += s.Count[k] * (here + 1.2 - Math.Min(0.6, risk) * (here + 4)) + (s.Count[k] - 1) * 1.5;
        }
        return sum;
    }

    protected override string PieceWord(int n) => n == 1 ? "a horse" : $"{n} horses";
    protected override string PlaceWord(RaceState s, int place) => place switch { FirstCorner => "the first corner", SecondCorner => "the second corner", ThirdCorner => "the third corner", Start => "the last corner", Middle => "the middle", >= Waiting => "wait by the start", _ => $"station {place + 1}" };
    protected override string Rule(RaceState s) => "Pick a horse, or a new one from your side, and where it goes.";
}
