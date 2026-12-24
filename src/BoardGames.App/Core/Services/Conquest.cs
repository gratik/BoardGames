using System;
using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Services;

/// <summary>
/// One game of Continents: who holds which region with how many armies, and the cards. The rules and the computer share it.
/// </summary>
public sealed class Conquest
{
    public enum Phase { Muster, Place, Attack, March, Over }
    public enum Kind { Place, Trade, Attack, FightOn, March, Shift, End }
    /// <summary>A play: Place armies in A (Many), Trade cards, Attack B from A, FightOn to the end, March Many armies in after a win, Shift Many from A to B and end, End.</summary>
    public readonly record struct Move(Kind Kind, int A = 0, int B = 0, int Many = 0);

    public const int Regions = 40, Wild = 40, AllCards = 42, MostHeld = 4, ShortGoal = 26;

    // The same order as continentsMap.js.
    public static readonly string[] Names =
    [
        "Alaska", "Western Canada", "Eastern Canada", "Greenland", "Western States", "Eastern States", "Central America", "Colombia", "Brazil", "Peru", "Patagonia",
        "Iceland", "British Isles", "Scandinavia", "Western Europe", "Central Europe", "The Balkans", "Eastern Europe", "North Africa", "Egypt", "West Africa", "Congo", "East Africa", "Southern Africa",
        "Middle East", "Persia", "Kazakh Steppe", "Western Siberia", "Eastern Siberia", "Kamchatka", "Mongolia", "China", "India", "Japan", "Indochina",
        "Indonesia", "New Guinea", "Western Australia", "Eastern Australia", "New Zealand"
    ];
    public static readonly string[] ContinentNames = ["North America", "South America", "Europe", "Africa", "Asia", "Oceania"];
    public static readonly int[] Bonus = [5, 2, 5, 3, 7, 2];
    public static readonly int[] Continent = [0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 2, 2, 2, 3, 3, 3, 3, 3, 3, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 5, 5, 5, 5, 5];
    private static readonly (int A, int B)[] Links =
    [
        (0, 1), (0, 29), (1, 2), (1, 4), (2, 3), (2, 5), (3, 11), (4, 5), (4, 6), (5, 6), (6, 7), (7, 8), (7, 9), (8, 9), (8, 10), (9, 10), (8, 20),
        (11, 12), (11, 13), (12, 13), (12, 14), (13, 15), (13, 17), (14, 15), (14, 16), (14, 18), (15, 16), (15, 17), (16, 17), (16, 18), (16, 19), (16, 24), (17, 24), (17, 26), (17, 27),
        (18, 19), (18, 20), (19, 20), (19, 22), (19, 24), (20, 21), (21, 22), (21, 23), (22, 23), (22, 24),
        (24, 25), (25, 26), (25, 31), (25, 32), (26, 27), (26, 31), (27, 28), (27, 30), (27, 31), (28, 29), (28, 30), (29, 31), (29, 33), (30, 31), (31, 32), (31, 33), (31, 34), (32, 34),
        (34, 35), (35, 36), (35, 37), (36, 38), (37, 38), (38, 39)
    ];
    public static readonly int[][] Near = [.. Enumerable.Range(0, Regions).Select(r => Links.Where(l => l.A == r || l.B == r).Select(l => l.A == r ? l.B : l.A).ToArray())];
    private static readonly int[] SizeOf = [.. Enumerable.Range(0, 6).Select(c => Continent.Count(x => x == c))];
    /// <summary>Armies each at the start, by how many play.</summary>
    public static readonly int[] StartWith = [0, 0, 36, 32, 28, 24, 20];

    public int N, Turn, Left, From = -1, To = -1, Sets, Rounds, LastA, LastB;   // Left: armies still to place; From and To: the last fight
    public Phase Now;
    public bool Won;                                      // has taken a region this turn, and so earns a card
    public bool Whole;                                    // playing for the whole world, not the short game
    public int[] Owner = new int[Regions], Armies = new int[Regions], Spare = [];   // owner: 0 nobody's, or a player + 1; Spare: armies still to muster
    public List<int>[] Hand = [];
    public List<int> Pack = [], Used = [];
    public int[] Dice = new int[5];                       // the last throw: three of the attacker's, two of the defender's

    public static Conquest Deal(int players, bool whole, Random rng)
    {
        var g = new Conquest { N = players, Whole = whole, Hand = [.. Enumerable.Range(0, players).Select(_ => new List<int>())], Pack = Mix([.. Enumerable.Range(0, AllCards)], rng), Spare = new int[players] };
        // With two, a third of the regions belong to nobody and only defend themselves.
        int shares = players == 2 ? 3 : players;
        var order = Mix([.. Enumerable.Range(0, Regions)], rng);
        for (int k = 0; k < Regions; k++)
        {
            int who = k % shares;
            g.Owner[order[k]] = who < players ? who + 1 : 0;
            g.Armies[order[k]] = who < players ? 1 : 2;
        }
        for (int p = 0; p < players; p++) g.Spare[p] = StartWith[players] + Later(players, p) - g.Count(p);
        g.Left = g.Share(0);
        return g;
    }

    private static List<int> Mix(List<int> a, Random rng)
    {
        for (int i = a.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (a[i], a[j]) = (a[j], a[i]); }
        return a;
    }

    public Conquest Copy() => new()
    {
        N = N, Turn = Turn, Left = Left, From = From, To = To, Sets = Sets, Rounds = Rounds, LastA = LastA, LastB = LastB, Now = Now, Won = Won, Whole = Whole, Owner = [.. Owner], Armies = [.. Armies], Spare = [.. Spare],
        Hand = [.. Hand.Select(h => new List<int>(h))], Pack = [.. Pack], Used = [.. Used], Dice = [.. Dice]
    };

    // ── What there is to know ───────────────────────────────────────

    /// <summary>A few more armies for those who play later, since going first is worth something.</summary>
    public static int Later(int players, int p) => players == 2 ? 3 * p : p;

    /// <summary>Everyone musters in two goes, half and then the rest.</summary>
    private int Share(int p) => ArmiesOf(p) == Count(p) ? (Spare[p] + 1) / 2 : Spare[p];

    public int Count(int p) { int n = 0; foreach (int o in Owner) if (o == p + 1) n++; return n; }
    public int ArmiesOf(int p) { int n = 0; for (int r = 0; r < Regions; r++) if (Owner[r] == p + 1) n += Armies[r]; return n; }
    public bool Holds(int p, int continent) { for (int r = 0; r < Regions; r++) if (Continent[r] == continent && Owner[r] != p + 1) return false; return true; }

    /// <summary>New armies at the start of a turn: one for every three regions, at least three, and the continents held.</summary>
    public int Income(int p)
    {
        int n = Math.Max(3, Count(p) / 3);
        for (int c = 0; c < Bonus.Length; c++) if (Holds(p, c)) n += Bonus[c];
        return n;
    }

    /// <summary>What a set of cards brings: 4, 6, 8, 10, 12, 15, and then five more each time.</summary>
    public static int SetWorth(int sets) => sets < 5 ? 4 + 2 * sets : 15 + 5 * (sets - 5);

    public static int KindOf(int card) => card >= Wild ? 3 : card % 3;

    /// <summary>The best three cards to hand in: three alike or one of each, a flag standing for any, few flags and many regions of one's own. Null if there are none.</summary>
    public int[]? BestSet(int p)
    {
        var h = Hand[p];
        int[]? best = null;
        int most = -100;
        for (int a = 0; a < h.Count; a++) for (int b = a + 1; b < h.Count; b++) for (int c = b + 1; c < h.Count; c++)
        {
            int[] cards = [h[a], h[b], h[c]];
            var kinds = cards.Select(KindOf).Where(k => k < 3).ToList();
            if (kinds.Distinct().Count() is var d && d != 1 && d != kinds.Count) continue;
            int worth = -5 * (3 - kinds.Count) + (cards.Any(x => x < Wild && Owner[x] == p + 1) ? 2 : 0);
            if (worth > most) (best, most) = (cards, worth);
        }
        return best;
    }

    public bool MustTrade => Now == Phase.Place && Hand[Turn].Count > MostHeld;

    // ── What can be done ────────────────────────────────────────────

    /// <summary>The regions a player's armies can reach through their own.</summary>
    private List<int> Reach(int from)
    {
        var list = new List<int> { from };
        for (int k = 0; k < list.Count; k++) foreach (int r in Near[list[k]]) if (Owner[r] == Owner[from] && !list.Contains(r)) list.Add(r);
        list.RemoveAt(0);
        return list;
    }

    public List<Move> Options()
    {
        var list = new List<Move>();
        int me = Turn + 1;
        switch (Now)
        {
            case Phase.Muster or Phase.Place:
                if (Now == Phase.Place && BestSet(Turn) != null) list.Add(new(Kind.Trade));
                if (MustTrade) break;
                for (int r = 0; r < Regions; r++) if (Owner[r] == me) list.Add(new(Kind.Place, r, 0, Left));
                break;
            case Phase.Attack:
                list.Add(new(Kind.End));
                for (int r = 0; r < Regions; r++)
                {
                    if (Owner[r] != me || Armies[r] < 2) continue;
                    foreach (int t in Near[r]) if (Owner[t] != me) list.Add(new(Kind.Attack, r, t));
                    foreach (int t in Reach(r)) list.Add(new(Kind.Shift, r, t, Armies[r] - 1));
                }
                break;
            case Phase.March:
                for (int n = LastA; n < Armies[From]; n++) list.Add(new(Kind.March, 0, 0, n));
                break;
        }
        return list;
    }

    public bool CanFightOn => Now == Phase.Attack && From >= 0 && Owner[From] == Turn + 1 && Owner[To] != Turn + 1 && Armies[From] > 1;

    // ── Doing it ────────────────────────────────────────────────────

    public void Do(Move m, Random rng)
    {
        switch (m.Kind)
        {
            case Kind.Place:
                Armies[m.A] += m.Many;
                Left -= m.Many;
                if (Now == Phase.Muster) Spare[Turn] -= m.Many;
                if (Left > 0) break;
                if (Now == Phase.Place) { Now = Phase.Attack; break; }
                Turn = (Turn + 1) % N;
                if (Spare[Turn] > 0) Left = Share(Turn);
                else { Turn = 0; Begin(); }
                break;
            case Kind.Trade:
                var set = BestSet(Turn)!;
                foreach (int c in set) { Hand[Turn].Remove(c); Used.Add(c); }
                Left += SetWorth(Sets++);
                // Two more in a region of one's own that is on one of the cards.
                foreach (int c in set) if (c < Wild && Owner[c] == Turn + 1) { Armies[c] += 2; break; }
                break;
            case Kind.Attack:
                (From, To) = (m.A, m.B);
                Throw(rng);
                break;
            case Kind.FightOn:
                while (Now == Phase.Attack && Armies[From] > 3) Throw(rng);
                break;
            case Kind.March: MarchIn(m.Many); break;
            case Kind.Shift:
                Armies[m.A] -= m.Many; Armies[m.B] += m.Many;
                EndTurn(rng);
                break;
            case Kind.End: EndTurn(rng); break;
        }
    }

    private void Throw(Random rng)
    {
        int a = Math.Min(3, Armies[From] - 1), d = Math.Min(2, Armies[To]);
        Array.Clear(Dice);
        for (int k = 0; k < a; k++) Dice[k] = rng.Next(6) + 1;
        for (int k = 0; k < d; k++) Dice[3 + k] = rng.Next(6) + 1;
        Array.Sort(Dice, 0, 3, Down); Array.Sort(Dice, 3, 2, Down);
        for (int k = 0; k < Math.Min(a, d); k++) if (Dice[k] > Dice[3 + k]) Armies[To]--; else Armies[From]--;
        (LastA, LastB) = (a, d);
        if (Armies[To] > 0) return;

        int loser = Owner[To] - 1;
        Owner[To] = Turn + 1;
        Won = true;
        if (loser >= 0 && Count(loser) == 0) { Hand[Turn].AddRange(Hand[loser]); Hand[loser].Clear(); }
        if (Enumerable.Range(0, N).All(q => q == Turn || Count(q) == 0) && !Owner.Contains(0) || !Whole && Count(Turn) >= ShortGoal || Enumerable.Range(0, N).All(q => q == Turn || Count(q) == 0))
        {
            int n = Armies[From] - 1; Armies[From] -= n; Armies[To] += n;
            Now = Phase.Over;
            return;
        }
        LastA = Math.Min(a, Armies[From] - 1);
        Now = Phase.March;
        if (Armies[From] - 1 == LastA) MarchIn(LastA);
    }

    private static readonly IComparer<int> Down = Comparer<int>.Create((x, y) => y - x);

    private void MarchIn(int n)
    {
        Armies[From] -= n; Armies[To] += n;
        // Someone else's cards may make too many: they are handed in at once.
        Now = Phase.Attack;
        if (Hand[Turn].Count > MostHeld + 1) { Now = Phase.Place; Left = 0; }
    }

    private void EndTurn(Random rng)
    {
        if (Won)
        {
            if (Pack.Count == 0) { Pack = Mix(Used, rng); Used = []; }
            if (Pack.Count > 0) { Hand[Turn].Add(Pack[^1]); Pack.RemoveAt(Pack.Count - 1); }
        }
        do { Turn = (Turn + 1) % N; if (Turn == 0) Rounds++; } while (Count(Turn) == 0);
        Begin();
    }

    private void Begin()
    {
        (Now, Won, From, To) = (Phase.Place, false, -1, -1);
        Left = Income(Turn);
    }

    // ── The computer's judgement ────────────────────────────────────

    /// <summary>The chance that so many attacking armies (beside the one that stays) take a region from so many defenders, fighting to the end.</summary>
    private static readonly double[,] Chance = Chances();

    private static double[,] Chances()
    {
        // How often the defender loses 2, 1 or 0 armies in one throw of a dice against d.
        var lose = new double[4, 3, 3];
        for (int a = 1; a <= 3; a++) for (int d = 1; d <= 2; d++)
        {
            int all = (int)Math.Pow(6, a + d);
            for (int n = 0; n < all; n++)
            {
                int x = n;
                var att = new int[a]; var def = new int[d];
                for (int k = 0; k < a; k++) { att[k] = x % 6; x /= 6; }
                for (int k = 0; k < d; k++) { def[k] = x % 6; x /= 6; }
                Array.Sort(att, Down); Array.Sort(def, Down);
                int won = 0;
                for (int k = 0; k < Math.Min(a, d); k++) if (att[k] > def[k]) won++;
                lose[a, d, won] += 1.0 / all;
            }
        }
        var p = new double[61, 61];
        for (int a = 0; a <= 60; a++) for (int d = 0; d <= 60; d++)
        {
            if (d == 0) { p[a, d] = 1; continue; }
            if (a == 0) continue;
            int x = Math.Min(3, a), y = Math.Min(2, d), fights = Math.Min(x, y);
            for (int won = 0; won <= fights; won++) p[a, d] += lose[x, y, won] * p[a - (fights - won), d - won];
        }
        return p;
    }

    public static double WinChance(int attackers, int defenders)
    {
        while (attackers > 60 || defenders > 60) (attackers, defenders) = (attackers / 2, (defenders + 1) / 2);
        return attackers <= 0 ? 0 : Chance[attackers, defenders];
    }

    /// <summary>What taking a region is worth: a step towards a continent, a continent broken, a rival nearly out, the first card of the turn.</summary>
    private double Prize(int p, int t)
    {
        int c = Continent[t], mine = 0, theirs = 0, foe = Owner[t];
        for (int r = 0; r < Regions; r++) if (Continent[r] == c) { if (Owner[r] == p + 1) mine++; else if (Owner[r] == foe) theirs++; }
        double v = 1 + 2.2 * Bonus[c] * Math.Pow((mine + 1.0) / SizeOf[c], 3);
        if (foe > 0 && theirs == SizeOf[c]) v += Bonus[c] * 1.2;
        if (foe > 0 && Count(foe - 1) is var left && left <= 3) v += (4 - left) * (1.5 + Hand[foe - 1].Count * 1.2);
        // Fewer borders to guard afterwards.
        int open = 0;
        foreach (int r in Near[t]) if (Owner[r] != p + 1) open++;
        return v - open * 0.12;
    }

    /// <summary>How much a border region needs guarding: the armies next door against its own, more when a whole continent lies behind it.</summary>
    private double Danger(int p, int r)
    {
        int foes = 0;
        foreach (int t in Near[r]) if (Owner[t] != p + 1 && Owner[t] != 0) foes = Math.Max(foes, Armies[t]);
        if (foes == 0) return 0;
        return Math.Max(0, foes - Armies[r]) * (Holds(p, Continent[r]) ? 0.9 : 0.25);
    }

    private bool Border(int r) { foreach (int t in Near[r]) if (Owner[t] != Owner[r]) return true; return false; }

    private double Opening(int p, int r, int extra)
    {
        double best = 0;
        foreach (int t in Near[r]) if (Owner[t] != p + 1) best = Math.Max(best, Prize(p, t) * WinChance(Armies[r] - 1 + extra, Armies[t]));
        return best;
    }

    /// <summary>The best attacks, best first, as (attack, score); below nothing means better not.</summary>
    private List<(Move Move, double Score)> Attacks(int p, Random rng, double doubt)
    {
        var list = new List<(Move, double)>();
        for (int r = 0; r < Regions; r++)
        {
            if (Owner[r] != p + 1 || Armies[r] < 2) continue;
            foreach (int t in Near[r])
            {
                if (Owner[t] == p + 1) continue;
                double chance = WinChance(Armies[r] - 1, Armies[t]);
                // After the first region, and the card it brings, only what is nearly sure.
                double floor = Won ? 0.72 : 0.55, score = Prize(p, t) * (Won ? 1 : 1.3) * chance - (1 - chance) * 3 - Math.Min(Armies[t] * 0.12, 1.5);
                if (chance > 0.9) score = Math.Max(score, 0.1);
                if (chance < floor) score -= 3;
                list.Add((new(Kind.Attack, r, t), score + (rng.NextDouble() - 0.5) * doubt));
            }
        }
        return [.. list.OrderByDescending(x => x.Item2)];
    }

    private List<Move> Places(int p, Random rng, double doubt) => [.. Enumerable.Range(0, Regions).Where(r => Owner[r] == p + 1 && Border(r))
        .OrderByDescending(r => Opening(p, r, Left) * 1.5 + Danger(p, r) * 0.6 + (rng.NextDouble() - 0.5) * doubt).Select(r => new Move(Kind.Place, r, 0, Left))];

    /// <summary>The best use of the last march: the biggest idle force to the border region that needs it most.</summary>
    private Move? LastMarch(int p)
    {
        int from = -1;
        for (int r = 0; r < Regions; r++) if (Owner[r] == p + 1 && Armies[r] > 1 && !Border(r) && (from < 0 || Armies[r] > Armies[from])) from = r;
        if (from < 0) return null;
        var to = Reach(from).Where(Border).ToList();
        return to.Count == 0 ? null : new Move(Kind.Shift, from, to.MaxBy(r => Danger(p, r) + Opening(p, r, Armies[from])), Armies[from] - 1);
    }

    public Move Pick(Random rng, double doubt)
    {
        int p = Turn;
        switch (Now)
        {
            case Phase.Muster:
            case Phase.Place:
                if (Now == Phase.Place && BestSet(p) != null && (MustTrade || Hand[p].Count >= 3 && rng.NextDouble() < 0.8)) return new(Kind.Trade);
                var best = Places(p, rng, doubt)[0];
                // Now and then a share to a second place while mustering, so that one corner doesn't hold everything.
                return Now == Phase.Muster && Left > 3 ? best with { Many = Left / 2 } : best;
            case Phase.Attack:
                if (CanFightOn && Armies[From] > 3 && WinChance(Armies[From] - 1, Armies[To]) > 0.5) return new(Kind.FightOn);
                var attacks = Attacks(p, rng, doubt);
                if (attacks.Count > 0 && attacks[0].Score > 0) return attacks[0].Move;
                return LastMarch(p) ?? new(Kind.End);
            case Phase.March:
                int most = Armies[From] - 1;
                if (!Border(From)) return new(Kind.March, 0, 0, most);
                if (!Border(To)) return new(Kind.March, 0, 0, LastA);
                double here = Danger(p, From) + Opening(p, From, 0), there = Opening(p, To, most) + 0.5;
                return new(Kind.March, 0, 0, here > there * 1.5 ? LastA : Holds(p, Continent[From]) ? Math.Max(LastA, most * 2 / 3) : most);
            default: return new(Kind.End);
        }
    }

    /// <summary>What is worth thinking about further: the sensible move first, then others.</summary>
    public List<Move> Likely(Random rng)
    {
        int p = Turn;
        var list = new List<Move> { Pick(rng, 0) };
        void Add(IEnumerable<Move> more) { foreach (var m in more) if (!list.Contains(m)) list.Add(m); }
        switch (Now)
        {
            case Phase.Muster or Phase.Place when list[0].Kind == Kind.Trade:
                if (!MustTrade) Add(Places(p, rng, 0).Take(1));
                break;
            case Phase.Muster or Phase.Place: Add(Places(p, rng, 0).Take(6)); break;
            case Phase.Attack:
                Add(Attacks(p, rng, 0).Take(6).Select(a => a.Move));
                Add([LastMarch(p) ?? new(Kind.End)]);
                break;
            case Phase.March: Add([new(Kind.March, 0, 0, LastA), new(Kind.March, 0, 0, Armies[From] - 1), new(Kind.March, 0, 0, Math.Max(LastA, Armies[From] / 2))]); break;
        }
        return list;
    }

    /// <summary>How well a player stands: armies to come, armies on the map, regions and cards.</summary>
    public double Standing(int p)
    {
        int count = Count(p);
        if (count == 0) return -40;
        if (Now == Phase.Over) return Turn == p ? 150 : 0;
        double worth = SetWorth(Sets) / 3.0;
        return Income(p) * 3 + ArmiesOf(p) + count * 0.6 + Math.Min(Hand[p].Count, 5) * Math.Min(worth, 8) * 0.7;
    }

    /// <summary>The game as a player sees it: the others' cards and the pack dealt anew.</summary>
    public Conquest Guessed(int me, Random rng)
    {
        var g = Copy();
        var unseen = new List<int>(Pack);
        for (int q = 0; q < N; q++) if (q != me) unseen.AddRange(Hand[q]);
        Mix(unseen, rng);
        for (int q = 0; q < N; q++)
        {
            if (q == me) continue;
            g.Hand[q] = unseen.GetRange(0, Hand[q].Count);
            unseen.RemoveRange(0, Hand[q].Count);
        }
        g.Pack = unseen;
        return g;
    }
}
