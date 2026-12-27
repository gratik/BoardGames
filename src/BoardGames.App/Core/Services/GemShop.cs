using System;
using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Services;

/// <summary>
/// A game of Lapidary as a compact position, used by <see cref="LapidaryRules"/> for the real game and by the
/// computer to play games out. Gems are numbered 0 to 4, and 5 is gold.
/// </summary>
public sealed class GemShop
{
    public const int Colours = 5, Gold = 5, Slots = 12, MostHeld = 10, MostReserved = 3, Goal = 15, PatronPoints = 3;

    /// <summary>A piece of jewellery: its level (0 to 2), the gem it gives for good, its points and its price by gem.</summary>
    public sealed record Card(int Level, int Gem, int Points, int[] Cost);

    public static readonly Card[] Cards = MakeCards();
    /// <summary>What each patron asks for, in jewellery by gem.</summary>
    public static readonly int[][] Patrons = MakePatrons();

    /// <summary>
    /// The same set of prices for each gem, turned round so that no gem is easier than another. A price is given as
    /// how many of the gems 1, 2, 3 and 4 places further on, and of the gem itself.
    /// </summary>
    private static Card[] MakeCards()
    {
        (int Points, int[] Price)[][] levels =
        [
            [(0, [1, 1, 1, 1, 0]), (0, [2, 1, 1, 1, 0]), (0, [0, 2, 2, 1, 0]), (0, [1, 0, 0, 3, 1]), (0, [0, 2, 0, 1, 0]), (0, [2, 0, 2, 0, 0]), (0, [0, 0, 3, 0, 0]), (1, [0, 0, 0, 4, 0])],
            [(1, [3, 2, 2, 0, 0]), (1, [0, 3, 0, 3, 2]), (2, [0, 1, 4, 2, 0]), (2, [5, 0, 0, 3, 0]), (2, [0, 5, 0, 0, 0]), (3, [0, 0, 0, 0, 6])],
            [(3, [3, 3, 5, 3, 0]), (4, [0, 0, 0, 7, 0]), (4, [3, 0, 0, 6, 3]), (5, [0, 0, 0, 7, 3])]
        ];
        var all = new List<Card>();
        for (int level = 0; level < 3; level++)
            for (int gem = 0; gem < Colours; gem++)
                foreach (var (points, price) in levels[level])
                {
                    var cost = new int[Colours];
                    for (int k = 0; k < Colours; k++) cost[(gem + 1 + k) % Colours] = price[k];
                    all.Add(new Card(level, gem, points, cost));
                }
        return [.. all];
    }

    private static int[][] MakePatrons()
    {
        var all = new List<int[]>();
        for (int k = 0; k < Colours; k++)
        {
            var (two, three) = (new int[Colours], new int[Colours]);
            two[k] = two[(k + 1) % Colours] = 4;
            three[k] = three[(k + 1) % Colours] = three[(k + 2) % Colours] = 3;
            all.Add(two);
            all.Add(three);
        }
        return [.. all];
    }

    public enum Kind { Take, Buy, Reserve, Pass }
    /// <summary>
    /// Take: the gems as bits, or 100 + gem for two alike. Buy: a place on the table (0 to 11) or 12 and up for one's own
    /// reserved cards. Reserve: a place, or 12 and up for the top of a level's pack. Pass: only when nothing else can be done; one of each gem goes back.
    /// </summary>
    public readonly record struct Act(Kind Kind, int What = 0);

    public int N, Turn, First;
    public bool Last, Over;                                   // Last: someone has reached the goal, so the round is played out
    /// <summary>AsksWhom: of several patrons who would come, the player chooses; otherwise the first does. Calling: that choice is open.</summary>
    public bool AsksWhom, Calling;
    public int[] Bank = new int[6];
    public int[][] Held = [], Made = [];                      // gems and gold in hand; jewellery by gem
    public int[] Points = [], Bought = [];
    public List<(int Card, bool Hidden)>[] Reserved = [];
    public int[] Table = new int[Slots];                      // card on each place, or -1; four a level
    public int[][] Packs = [[], [], []];                      // the top is the last of those left
    public int[] Left = new int[3];
    public List<int> Waiting = [];                            // the patrons not yet won

    public GemShop Copy() => new()
    {
        N = N, Turn = Turn, First = First, Last = Last, Over = Over, Bank = [.. Bank], Held = [.. Held.Select(h => (int[])h.Clone())], Made = [.. Made.Select(h => (int[])h.Clone())],
        Points = [.. Points], Bought = [.. Bought], Reserved = [.. Reserved.Select(r => new List<(int, bool)>(r))], Table = [.. Table], Packs = Packs, Left = [.. Left], Waiting = [.. Waiting]
    };

    public static GemShop Deal(int players, Random rng)
    {
        int gems = players switch { 2 => 4, 3 => 5, _ => 7 };
        var shop = new GemShop
        {
            N = players, Bank = [gems, gems, gems, gems, gems, 5], Held = [.. Enumerable.Range(0, players).Select(_ => new int[6])], Made = [.. Enumerable.Range(0, players).Select(_ => new int[Colours])],
            Points = new int[players], Bought = new int[players], Reserved = [.. Enumerable.Range(0, players).Select(_ => new List<(int, bool)>())],
            Packs = [.. Enumerable.Range(0, 3).Select(level => Shuffle(Enumerable.Range(0, Cards.Length).Where(c => Cards[c].Level == level), rng))],
            Waiting = [.. Shuffle(Enumerable.Range(0, Patrons.Length), rng).Take(players + 1)]
        };
        shop.Turn = shop.First = rng.Next(players);
        shop.Left = [.. shop.Packs.Select(p => p.Length)];
        for (int slot = 0; slot < Slots; slot++) shop.Table[slot] = shop.TakeTop(slot / 4);
        return shop;
    }

    public static int[] Shuffle(IEnumerable<int> items, Random rng)
    {
        var a = items.ToArray();
        for (int i = a.Length - 1; i > 0; i--) { int j = rng.Next(i + 1); (a[i], a[j]) = (a[j], a[i]); }
        return a;
    }

    public int TakeTop(int level) => Left[level] == 0 ? -1 : Packs[level][--Left[level]];

    /// <summary>How much gold a player would need for a card, or -1 if they can't pay.</summary>
    public int GoldFor(int p, int card)
    {
        int need = 0;
        for (int g = 0; g < Colours; g++) need += Math.Max(0, Cards[card].Cost[g] - Made[p][g] - Held[p][g]);
        return need <= Held[p][Gold] ? need : -1;
    }

    public int CardAt(int p, int what) => what < Slots ? Table[what] : what - Slots < Reserved[p].Count ? Reserved[p][what - Slots].Card : -1;

    public List<Act> Options()
    {
        var list = new List<Act>(40);
        int p = Turn;
        for (int k = 0; k < Slots + Reserved[p].Count; k++) if (CardAt(p, k) is >= 0 and var c && GoldFor(p, c) >= 0) list.Add(new(Kind.Buy, k));
        int stocked = Enumerable.Range(0, Colours).Count(g => Bank[g] > 0), size = Math.Min(3, stocked);
        for (int bits = 1; bits < 32; bits++)
        {
            if (System.Numerics.BitOperations.PopCount((uint)bits) != size) continue;
            bool ok = true;
            for (int g = 0; g < Colours; g++) if ((bits >> g & 1) == 1 && Bank[g] == 0) ok = false;
            if (ok) list.Add(new(Kind.Take, bits));
        }
        for (int g = 0; g < Colours; g++) if (Bank[g] >= 4) list.Add(new(Kind.Take, 100 + g));
        if (Reserved[p].Count < MostReserved)
        {
            for (int k = 0; k < Slots; k++) if (Table[k] >= 0) list.Add(new(Kind.Reserve, k));
            for (int level = 0; level < 3; level++) if (Left[level] > 0) list.Add(new(Kind.Reserve, Slots + level));
        }
        if (list.Count == 0) list.Add(new(Kind.Pass));
        return list;
    }

    /// <summary>Does it, but for giving back gems over the limit and ending the turn.</summary>
    /// <param name="spare">Gems of each kind a buyer would rather keep, paying gold for them.</param>
    public void Do(Act a, int[]? spare = null)
    {
        int p = Turn;
        switch (a.Kind)
        {
            case Kind.Pass:
                // All the gems are in people's hands and nobody can buy: a rule of our own keeps the game going.
                for (int g = 0; g < Colours; g++) if (Held[p][g] > 0) GiveBack(g);
                break;
            case Kind.Take:
                for (int g = 0; g < Colours; g++)
                {
                    int n = a.What >= 100 ? (a.What - 100 == g ? 2 : 0) : a.What >> g & 1;
                    Bank[g] -= n;
                    Held[p][g] += n;
                }
                break;
            case Kind.Reserve:
                bool unseen = a.What >= Slots;
                Reserved[p].Add((unseen ? TakeTop(a.What - Slots) : Table[a.What], unseen));
                if (!unseen) Table[a.What] = TakeTop(a.What / 4);
                if (Bank[Gold] > 0) { Bank[Gold]--; Held[p][Gold]++; }
                break;
            case Kind.Buy:
                int card = CardAt(p, a.What);
                for (int g = 0; g < Colours; g++)
                {
                    int due = Math.Max(0, Cards[card].Cost[g] - Made[p][g]), pay = Math.Min(due, Held[p][g]) - (spare?[g] ?? 0);
                    Held[p][g] -= pay; Bank[g] += pay;
                    Held[p][Gold] -= due - pay; Bank[Gold] += due - pay;
                }
                Made[p][Cards[card].Gem]++;
                Points[p] += Cards[card].Points;
                Bought[p]++;
                if (a.What < Slots) Table[a.What] = TakeTop(a.What / 4); else Reserved[p].RemoveAt(a.What - Slots);
                // A patron who has all they ask for comes by itself, one a turn. Of several, the player may choose.
                int guest = Waiting.FindIndex(w => Pleased(p, w));
                if (AsksWhom && Waiting.Count(w => Pleased(p, w)) > 1) Calling = true;
                else if (guest >= 0) Welcome(guest);
                break;
        }
    }

    /// <summary>The patron at this place in the row comes to the player whose turn it is.</summary>
    public void Welcome(int guest)
    {
        Points[Turn] += PatronPoints;
        Waiting.RemoveAt(guest);
        Calling = false;
    }

    public bool Pleased(int p, int patron)
    {
        for (int g = 0; g < Colours; g++) if (Made[p][g] < Patrons[patron][g]) return false;
        return true;
    }

    public bool TooMany(int p) => Held[p].Sum() > MostHeld;
    public void GiveBack(int gem) { Held[Turn][gem]--; Bank[gem]++; }

    public void EndTurn()
    {
        if (Points[Turn] >= Goal) Last = true;
        Turn = (Turn + 1) % N;
        if (Last && Turn == First) Over = true;
    }

    /// <summary>Everyone level in front: most points, then fewest cards.</summary>
    public List<int> Winners()
    {
        int top = Points.Max(), few = Enumerable.Range(0, N).Where(p => Points[p] == top).Min(p => Bought[p]);
        return [.. Enumerable.Range(0, N).Where(p => Points[p] == top && Bought[p] == few)];
    }

    // ── What a position is worth ────────────────────────────────────

    /// <summary>
    /// How a player stands: points, jewellery (which matters most early on), and the cards within reach, each counted
    /// for less the more turns of collecting it still needs.
    /// </summary>
    public double Standing(int p)
    {
        int lead = 0;
        for (int q = 0; q < N; q++) lead = Math.Max(lead, Points[q]);
        double early = Math.Max(0.1, 1 - lead / 13.0);
        var (held, made) = (Held[p], Made[p]);
        double v = Points[p] * 3;
        for (int g = 0; g < Colours; g++) v += early * (2.2 * Math.Min(made[g], 4) + 1.2 * Math.Max(0, made[g] - 4)) + 0.05 * held[g] - (held[g] > 4 ? 0.1 : 0);
        v += 0.2 * held[Gold] - 0.12 * Reserved[p].Count;

        double a = 0, b = 0, c = 0;
        for (int k = 0; k < Slots + Reserved[p].Count; k++)
        {
            int id = CardAt(p, k);
            if (id < 0) continue;
            var card = Cards[id];
            int shortBy = 0, worst = 0;
            for (int g = 0; g < Colours; g++) if (card.Cost[g] - made[g] - held[g] is var s and > 0) { shortBy += s; worst = Math.Max(worst, s); }
            shortBy -= held[Gold];
            int turns = shortBy <= 0 ? 0 : Math.Max((shortBy + 2) / 3, Math.Max(1, worst - held[Gold] - (worst > 1 ? 1 : 0)));
            double worth = card.Points * 1.5 + early * 1.7 + (k >= Slots ? 0.1 : 0);
            foreach (int w in Waiting) if (Patrons[w][card.Gem] > made[card.Gem]) worth += 0.25;
            worth *= Reach[Math.Min(turns, Reach.Length - 1)];
            if (worth > a) (a, b, c) = (worth, a, b); else if (worth > b) (b, c) = (worth, b); else if (worth > c) c = worth;
        }
        v += 0.6 * a + 0.4 * b + 0.3 * c;
        foreach (int w in Waiting)
        {
            int missing = 0;
            for (int g = 0; g < Colours; g++) missing += Math.Max(0, Patrons[w][g] - made[g]);
            v += PatronPoints * 1.2 * Reach[Math.Min(missing + 1, Reach.Length - 1)] * 0.6;
        }
        return v;
    }

    private static readonly double[] Reach = [1, 0.78, 0.6, 0.45, 0.33, 0.24, 0.17, 0.12, 0.08, 0.05, 0.03];

    /// <summary>Gives back what is missed least until the hand is within the limit.</summary>
    public List<int> Trim()
    {
        var gone = new List<int>();
        while (TooMany(Turn))
        {
            int best = 0;
            double top = double.MinValue;
            for (int g = 0; g < Colours; g++)
            {
                if (Held[Turn][g] == 0) continue;
                Held[Turn][g]--;
                double v = Standing(Turn);
                Held[Turn][g]++;
                if (v > top) (best, top) = (g, v);
            }
            GiveBack(best);
            gone.Add(best);
        }
        return gone;
    }

    /// <summary>The options with how the player would stand after each, best first.</summary>
    public List<(Act Act, double Value)> Ranked(Random rng, double doubt)
    {
        int p = Turn;
        var list = new List<(Act, double)>();
        foreach (var a in Options())
        {
            var s = Copy();
            s.Do(a);
            // Gems given back are a turn half wasted; without this, two hoarders can swap gems for ever.
            int wasted = s.TooMany(p) ? s.Trim().Count : 0;
            double v = s.Standing(p) - 0.8 * wasted + rng.NextDouble() * doubt;
            if (s.Points[p] >= Goal) v += Enumerable.Range(0, N).All(q => q == p || Points[q] < s.Points[p]) ? 40 : 0;
            list.Add((a, v));
        }
        list.Sort((x, y) => y.Item2.CompareTo(x.Item2));
        return list;
    }

    /// <summary>The same game with what this player can't see shuffled: the packs, and cards others took unseen.</summary>
    public GemShop Guessed(int me, Random rng)
    {
        var s = Copy();
        s.Packs = new int[3][];
        for (int level = 0; level < 3; level++)
        {
            var hidden = new List<(int P, int K)>();
            for (int q = 0; q < N; q++) if (q != me) for (int k = 0; k < Reserved[q].Count; k++) if (Reserved[q][k].Hidden && Cards[Reserved[q][k].Card].Level == level) hidden.Add((q, k));
            var pool = Shuffle(Packs[level].Take(Left[level]).Concat(hidden.Select(h => Reserved[h.P][h.K].Card)), rng);
            for (int i = 0; i < hidden.Count; i++) s.Reserved[hidden[i].P][hidden[i].K] = (pool[Left[level] + i], true);
            s.Packs[level] = pool;
        }
        return s;
    }
}
