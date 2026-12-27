using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Tâb, the running battle of Egypt, as Edward Lane saw it played in the 1820s:
/// <list type="bullet">
/// <item>Four rows of squares, and a man on each square of each side's own row.</item>
/// <item>Four sticks with a white side: one white side up is <em>tâb</em> and counts 1, two 2, three 3, four 4 and none 6.
/// A 1, 4 or 6 throws again; then the throws are used in any order.</item>
/// <item>A man's first step must be a tâb. Men run along their own row, through the two middle rows, and then round
/// those two, or once through the enemy's row. They can't go on there while their side has men in its own row.</item>
/// <item>Landing on the enemy takes everything there. Landing on their own, men run on together, and a tâb may take one
/// off again. A stack that comes into a row its men have been in before is worn down to one man.</item>
/// <item>The side that loses all its men loses.</item>
/// </list>
/// Place = row × columns + column, with O's row at the top (0) and X's at the bottom (3). A place's mark means that a man
/// there has yet to move.
/// </summary>
public sealed class TabRules(Random random) : ThrowRace(random)
{
    public TabRules() : this(new Random()) { }

    public static readonly string[] Variants = ["Seven squares a row", "Nine squares a row", "Thirteen squares a row", "Eleven squares a row", "Fifteen squares a row"];

    public override GameType Type => GameType.Tab;
    protected override bool PlaysWith(int players) => players == 2;
    protected override int Falls => 16;
    protected override string ThrowLabel => "🥢 Throw the sticks";

    public static int Width(int variant) => variant switch { 1 => 9, 2 => 13, 3 => 11, 4 => 15, _ => 7 };
    public static int Value(int fall) => BitOperations.PopCount((uint)fall) is var n && n == 0 ? 6 : n;

    protected override void Begin(RaceState s)
    {
        int w = Width(s.Variant);
        for (int c = 0; c < w; c++) { s.Put(3 * w + c, 0, 1, true); s.Put(c, 1, 1, true); }
    }

    protected override bool Land(RaceState s, int fall)
    {
        int v = Value(fall);
        s.Pending.Add(v);
        return v is 1 or 4 or 6;
    }

    protected override string FallWord(int fall) => Value(fall) == 1 ? "tâb (1)" : $"{Value(fall)}";

    // Own numbers 0–3 have a bit for each place whose men have been in the enemy's row, and 4–7 for those that have
    // been in the second of the middle rows.
    private const int Raided = 0, Rounded = 4;
    private static bool Has(RaceState s, int which, int place) => (s.Own[which + place / 16] >> place % 16 & 1) == 1;
    private static void Set(RaceState s, int which, int place, bool on)
    {
        ref int bits = ref s.Own[which + place / 16];
        bits = on ? bits | 1 << place % 16 : bits & ~(1 << place % 16);
    }

    /// <summary>
    /// The next square. X runs right along the bottom row, left along the one above, and right along the next; O runs
    /// left along the top row, and so on, so that both go round the middle rows the same way. At the end of a round a man
    /// goes on round, or (once) into the enemy's row.
    /// </summary>
    public static int Step(int seat, int place, int w, bool raid)
    {
        int row = place / w, c = place % w;
        bool right = row is 3 or 1;
        if (right ? c < w - 1 : c > 0) return place + (right ? 1 : -1);
        return row switch
        {
            3 => 2 * w + w - 1,                                    // the bottom row leads up into the lower middle one, at the right
            0 => w,                                                // the top row leads down into the upper middle one, at the left
            2 => seat == 1 && raid ? 3 * w : w,                    // at the left: O may raid the bottom row
            _ => seat == 0 && raid ? w - 1 : 2 * w + w - 1,        // at the right: X may raid the top row
        };
    }

    private static int HomeRow(int seat) => seat == 0 ? 3 : 0;

    protected override List<RaceMove> Moves(RaceState s)
    {
        int w = Width(s.Variant), seat = s.Turn, enemy = HomeRow(1 - seat);
        bool athome = Enumerable.Range(HomeRow(seat) * w, w).Any(k => s.Owner[k] == seat);
        var moves = new List<RaceMove>();
        for (int k = 0; k < 4 * w; k++)
        {
            if (s.Owner[k] != seat || k / w == enemy && athome) continue;
            foreach (int v in s.Pending.Distinct())
            {
                if (s.Marked[k] && v != 1) continue;
                foreach (bool raid in Has(s, Raided, k) || k / w == enemy ? new[] { false } : [false, true])
                {
                    int to = k;
                    for (int n = 0; n < v; n++) to = Step(seat, to, w, raid);
                    if (s.Owner[to] == seat && s.Marked[to] || moves.Any(m => m.From == k && m.To == to)) continue;
                    moves.Add(new RaceMove(k, to, [v]));
                    if (v == 1 && s.Count[k] > 1) moves.Add(new RaceMove(k, to, [v], Single: true));
                }
            }
        }
        return moves;
    }

    protected override bool Go(RaceState s, RaceMove move)
    {
        int w = Width(s.Variant), seat = s.Turn, n = move.Single ? 1 : s.Count[move.From];
        int row = move.To / w, first = seat == 0 ? 2 : 1, second = 3 - first;
        bool raided = Has(s, Raided, move.From), rounded = Has(s, Rounded, move.From) || move.From / w == second;
        // A stack that comes into a row its men have run through before is worn down to one man.
        if (n > 1 && row != move.From / w && (row == first && move.From / w != HomeRow(seat) || row == second && rounded)) Lose(s, move, ref n);
        s.Put(move.From, seat, s.Count[move.From] - n);
        if (s.Count[move.From] == 0) { Set(s, Raided, move.From, false); Set(s, Rounded, move.From, false); }
        raided |= row == HomeRow(1 - seat);
        if (s.Owner[move.To] == seat)
        {
            n += s.Count[move.To];
            raided |= Has(s, Raided, move.To);
            rounded |= Has(s, Rounded, move.To);
        }
        s.Put(move.To, seat, n);
        Set(s, Raided, move.To, raided);
        Set(s, Rounded, move.To, rounded);
        return false;
    }

    private static void Lose(RaceState s, RaceMove move, ref int n)
    {
        s.Put(move.From, s.Turn, s.Count[move.From] - n + 1);
        n = 1;
    }

    protected override int Winner(RaceState s) => s.OnTrack(1) == 0 ? 0 : s.OnTrack(0) == 0 ? 1 : -1;

    private static readonly double[] Odds = [0, 0.25, 0.375, 0.25, 0.0625, 0, 0.0625];

    protected override double Standing(RaceState s, int seat)
    {
        int w = Width(s.Variant);
        double sum = 0;
        for (int k = 0; k < 4 * w; k++)
        {
            if (s.Owner[k] < 0) continue;
            if (s.Owner[k] == seat) { sum += s.Count[k] * 10 + (s.Marked[k] ? 0 : 2.5) - (s.Count[k] - 1) * 1.5; continue; }
            // An enemy within reach is worth something; one that hasn't moved yet can't strike back.
            foreach (int from in Enumerable.Range(0, 4 * w))
            {
                if (s.Owner[from] != seat || s.Marked[from] && Step(seat, from, w, false) != k) continue;
                bool raid = !Has(s, Raided, from);
                int to = from;
                for (int v = 1; v <= 6; v++) { to = Step(seat, to, w, raid); if (to == k) sum += Odds[v] * s.Count[k] * 5; }
            }
        }
        return sum;
    }

    protected override string PieceWord(int n) => n == 1 ? "a man" : $"{n} men";
    protected override string PlaceWord(RaceState s, int place) => $"{(char)('a' + place % Width(s.Variant))}{4 - place / Width(s.Variant)}";
    protected override string Rule(RaceState s) => s.Pending.Contains(1) ? "Bring a new man into play with the tâb, or move." : "Move a man that is in play.";
}
