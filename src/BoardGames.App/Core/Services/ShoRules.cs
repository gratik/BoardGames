using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Sho, the dice race of Tibet and Bhutan, along a spiral of 64 cowrie shells with nine coins a side:
/// <list type="bullet">
/// <item>Two dice give the number. A side with no coin on the track enters two together on that place (three with a 2 or
/// a 3), and one more if it kills there, whatever its size.</item>
/// <item>Otherwise the throw enters one coin or moves a stack on. Coins that meet their own stay together for good, and
/// earn another throw.</item>
/// <item>A stack may land on one of the others' that is no larger: it is killed, goes back to its owner's hand, and earns
/// another throw. A larger one can't be landed on.</item>
/// <item>Two ones (<em>pa ra</em>) are kept while the side throws again; it then uses the throws one after
/// the other, or both together.</item>
/// <item>A side that has nothing left on the track and throws 3 and 6 enters every coin it holds on the ninth place, if
/// that is empty.</item>
/// <item>The first to bring all nine off the end wins.</item>
/// <item>Four play in two pairs, partners opposite and sharing nine coins.</item>
/// <item>The second rule set: killing the last stack a side has on the track ends the turn, and what a stack doesn't
/// need to get home moves another stack.</item>
/// </list>
/// </summary>
public sealed class ShoRules(Random random) : ThrowRace(random)
{
    public ShoRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] Variants = ["Sho", "With leftover steps"];
    public const int Coins = 9, Length = 64, PaRa = 2;
    // Own numbers: whether each seat has entered before (0–3), whether the last throw was a 3 and a 6, and the
    // steps left over by a stack that went home, which wait among the throws but have to be used first.
    private const int CrookedAt = 4, LeftOverAt = 5;

    public override GameType Type => GameType.Sho;
    protected override bool PlaysWith(int players) => players is >= 2 and <= 4;
    protected override bool InPairs(RaceState s) => s.Players == 4;
    protected override int Falls => 36;
    protected override string ThrowLabel => "🎲 Slam the dice down";

    protected override void Begin(RaceState s) { for (int p = 0; p < Sides(s); p++) s.Home[p] = Coins; }

    public static (int A, int B) Dice(int fall) => (fall / 6 + 1, fall % 6 + 1);

    protected override bool Land(RaceState s, int fall)
    {
        var (a, b) = Dice(fall);
        s.Pending.Add(a + b);
        s.Own[CrookedAt] = a * b == 18 && a + b == 9 ? 1 : 0;
        return a + b == PaRa;
    }

    protected override string FallWord(int fall) => Dice(fall) is var (a, b) && a + b == PaRa ? "pa ra (1 and 1)" : $"{a + b} ({a} and {b})";

    protected override List<RaceMove> Moves(RaceState s)
    {
        int seat = Side(s), hand = RaceState.HomeStart + seat, left = s.Own[LeftOverAt];
        bool none = s.OnTrack(seat) == 0;
        var ways = s.Pending.Distinct().Select(v => (int[])[v]).ToList();
        if (s.Pending.Count > 1) ways.Add([.. s.Pending]);
        if (left > 0) ways = [[left]];
        var moves = new List<RaceMove>();
        void Add(int from, int to, int[] uses, int size, bool any = false)
        {
            if (to < Length && s.Owner[to] >= 0 && s.Owner[to] != seat && s.Count[to] > size && !any) return;
            to = to >= Length ? RaceState.DoneStart + seat : to;
            if (!moves.Any(m => m.From == from && m.To == to)) moves.Add(new RaceMove(from, to, uses));
        }
        foreach (var uses in ways)
        {
            int n = uses.Sum();
            if (s.Home[seat] > 0 && left == 0) Add(hand, n - 1, uses, 1, none);
            for (int k = 0; k < Length; k++) if (s.Owner[k] == seat) Add(k, k + n, uses, s.Count[k]);
        }
        return moves;
    }

    protected override bool Go(RaceState s, RaceMove move)
    {
        int seat = Side(s), n;
        bool none = s.OnTrack(seat) == 0, entering = move.From >= RaceState.HomeStart;
        int there = move.To < Length ? s.Owner[move.To] : -1;
        bool kills = there >= 0 && there != seat, joins = there == seat;
        s.Own[LeftOverAt] = 0;
        if (entering)
        {
            int throwOf = move.Uses.Sum();
            n = !none ? 1 : s.Own[seat] == 1 && s.Own[CrookedAt] == 1 && throwOf == 9 && there < 0 ? s.Home[seat] : (throwOf <= 3 ? 3 : 2) + (kills ? 1 : 0);
            n = Math.Min(n, s.Home[seat]);
            s.Home[seat] -= n;
            s.Own[seat] = 1;
        }
        else { n = s.Count[move.From]; s.Put(move.From, -1, 0); }
        if (move.To >= RaceState.DoneStart)
        {
            s.Done[seat] += n;
            int over = move.From + move.Uses.Sum() - Length;
            if (s.Variant == 0 || over == 0 || s.Done[seat] == Coins) return false;
            s.Own[LeftOverAt] = over;
            s.Pending.Add(over);
            if (Moves(s).Count > 0) return false;
            // No stack can use it: it is lost.
            s.Own[LeftOverAt] = 0;
            s.Pending.RemoveAt(s.Pending.Count - 1);
            return false;
        }
        if (kills) s.Home[there] += s.Count[move.To];
        s.Put(move.To, seat, n + (joins ? s.Count[move.To] : 0));
        if (s.Variant > 0 && kills && s.OnTrack(there) == 0) { s.Pending.Clear(); return false; }
        return joins || kills && !(entering && none);
    }

    protected override int Winner(RaceState s) => Array.IndexOf(s.Done, Coins, 0, Sides(s));

    private static readonly double[] Odds = [0, 0, 1 / 36.0, 2 / 36.0, 3 / 36.0, 4 / 36.0, 5 / 36.0, 6 / 36.0, 5 / 36.0, 4 / 36.0, 3 / 36.0, 2 / 36.0, 1 / 36.0];

    protected override double Standing(RaceState s, int seat)
    {
        double sum = s.Done[seat] * 80;
        for (int k = 0; k < Length; k++)
        {
            if (s.Owner[k] != seat) continue;
            double risk = 0;
            for (int v = 2; v <= 12; v++)
                if (k - v >= 0 && s.Owner[k - v] >= 0 && s.Owner[k - v] != seat && s.Count[k - v] >= s.Count[k] || k == v - 1 && s.Count[k] == 1) risk += Odds[v];
            sum += s.Count[k] * ((k + 8) * (1 - Math.Min(0.6, risk))) + s.Count[k] * 2;
        }
        return sum;
    }

    protected override string PieceWord(int n) => n == 1 ? "a coin" : $"{n} coins";
    protected override string PlaceWord(RaceState s, int place) => $"shell {place + 1}";
    protected override string Rule(RaceState s) => s.Own[LeftOverAt] is var left and > 0 ? $"{left} left over: move another stack on." : s.OnTrack(Side(s)) == 0 ? "Enter your coins." : "Enter a coin, or move a stack on.";
}
