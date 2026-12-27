using System;
using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Services;

/// <summary>
/// A game of Sneezing Dragons as a compact position, used by <see cref="SneezingDragonsRules"/> for the real game
/// and by the computer to play games out. Hands are counts by kind of card; the pack is a list with its top at the end.
/// </summary>
public sealed class DragonDen
{
    public const int Dragon = 1, Hanky = 2, NuhUh = 3, Shove = 4, Tiptoe = 5, Please = 6, Stir = 7, Peek = 8, Toast = 9, Collector = 13, Kinds = 13;
    /// <summary>How many of the pack's top cards a player can keep in mind.</summary>
    public const int Memory = 5;

    public enum Phase { Turn = 0, React = 1, Give = 2, Tuck = 3, Over = 4 }
    public enum Act { Draw, Play, Nope, Let, Give, Tuck }

    /// <summary>
    /// Something a player can do. Play: so many cards of a kind (1, 2 or 3; 5 means five different ones), on whom, and
    /// which kind is named. Give: the kind. Tuck: how many cards go above the dragon.
    /// </summary>
    public readonly record struct Option(Act Act, int Kind = 0, int Count = 0, int Target = -1, int Named = 0);

    public int N, Turn, Owed = 1, Actor = -1;                 // Turn: whose turn it is; Actor: who must answer in another phase
    public bool AskAll;                                       // everyone is asked about a Nuh-uh, whether they hold one or not
    public bool Shoved, Noped;                                // Shoved: the turns owed come from a shove
    public Phase Now;
    public Option Pending;                                    // what is waiting to be answered or carried out
    public int Asked;                                         // who has had the chance to say no, as bits
    public int[][] Hands = [];
    public bool[] Out = [];
    public int[][] Known = [];                                // what each player knows of the pack, from the top; 0 for unknown
    public List<int> Pack = [];
    public int[] Used = new int[Kinds + 1];                   // the discards by kind
    public int Top;                                           // the last card discarded

    public int ToAct => Now is Phase.Turn or Phase.Tuck ? Turn : Actor;
    public int Alive => Out.Count(o => !o);
    public int DragonsLeft => Alive - 1;
    public int HandSize(int p) => Hands[p].Sum();

    public DragonDen Copy()
    {
        var d = (DragonDen)MemberwiseClone();
        (d.Hands, d.Out, d.Known, d.Pack, d.Used) = ([.. Hands.Select(h => (int[])h.Clone())], [.. Out], [.. Known.Select(k => (int[])k.Clone())], [.. Pack], [.. Used]);
        return d;
    }

    private int Next(int p) { do p = (p + 1) % N; while (Out[p]); return p; }

    /// <summary>Everything the player to act may do now.</summary>
    public List<Option> Options()
    {
        var list = new List<Option>();
        var hand = Hands[ToAct];
        switch (Now)
        {
            case Phase.React: return hand[NuhUh] > 0 ? [new(Act.Let), new(Act.Nope)] : [new(Act.Let)];
            case Phase.Give: for (int k = 1; k <= Kinds; k++) if (hand[k] > 0) list.Add(new(Act.Give, k)); return list;
            case Phase.Tuck: for (int k = 0; k <= Pack.Count; k++) list.Add(new(Act.Tuck, k)); return list;
            case Phase.Over: return list;
        }
        list.Add(new(Act.Draw));
        foreach (int k in new[] { Shove, Tiptoe, Stir, Peek }) if (hand[k] > 0) list.Add(new(Act.Play, k, 1));
        for (int q = 0; q < N; q++)
        {
            if (q == Turn || Out[q] || HandSize(q) == 0) continue;
            if (hand[Please] > 0) list.Add(new(Act.Play, Please, 1, q));
            for (int k = Hanky; k <= Kinds; k++)
            {
                if (hand[k] >= 2) list.Add(new(Act.Play, k, 2, q));
                if (hand[k] >= 3) for (int named = Hanky; named <= Kinds; named++) list.Add(new(Act.Play, k, 3, q, named));
            }
        }
        if (hand.Count(n => n > 0) >= 5) for (int k = Hanky; k <= Kinds; k++) if (Used[k] > 0) list.Add(new(Act.Play, 0, 5, -1, k));
        return list;
    }

    /// <summary>The five different cards to give up when they haven't been picked by hand: the ones missed least.</summary>
    public static int[] CheapFive(int[] hand) => [.. Enumerable.Range(1, Kinds).Where(k => hand[k] > 0).OrderBy(k => Worth[k]).Take(5)];
    /// <summary>What each kind is worth keeping, roughly.</summary>
    public static readonly double[] Worth = [0, 0, 10, 4.5, 5, 4, 2.6, 2, 3, 1, 1, 1, 1, 1];

    /// <summary>Does it. <paramref name="rng"/> decides what is stolen and how the pack is stirred; <paramref name="five"/> says which five are given up.</summary>
    public void Do(Option o, Random rng, IReadOnlyList<int>? five = null)
    {
        switch (o.Act)
        {
            case Act.Draw: DrawOne(); return;
            case Act.Play:
                if (o.Count == 5) foreach (int k in five ?? CheapFive(Hands[Turn])) Spend(Turn, k);
                else for (int k = 0; k < o.Count; k++) Spend(Turn, o.Kind);
                (Pending, Noped, Asked) = (o, false, 1 << Turn);
                Ask(rng);
                return;
            case Act.Nope:
                Spend(Actor, NuhUh);
                (Noped, Asked) = (!Noped, 1 << Actor);
                Ask(rng);
                return;
            case Act.Let: Asked |= 1 << Actor; Ask(rng); return;
            case Act.Give:
                Hands[Actor][o.Kind]--;
                Hands[Turn][o.Kind]++;
                Now = Phase.Turn;
                return;
            case Act.Tuck:
                Pack.Insert(Pack.Count - o.Kind, Dragon);
                for (int q = 0; q < N; q++)
                    if (q == Turn)
                    {
                        for (int k = Memory - 1; k > o.Kind; k--) Known[q][k] = Known[q][k - 1];
                        if (o.Kind < Memory) Known[q][o.Kind] = Dragon;
                    }
                    else Array.Clear(Known[q]);     // it may be anywhere: what they knew is no longer sure
                Now = Phase.Turn;
                EndTurn();
                return;
        }
    }

    private void Spend(int p, int kind) { Hands[p][kind]--; Used[kind]++; Top = kind; }

    /// <summary>Asks the next player who holds a Nuh-uh (or simply the next, if all are asked), or carries the thing out when nobody is left to ask.</summary>
    private void Ask(Random rng)
    {
        for (int k = 1; k <= N; k++)
        {
            int q = (Turn + k) % N;
            if (Out[q] || (Asked >> q & 1) == 1 || Hands[q][NuhUh] == 0 && !AskAll) continue;
            (Now, Actor) = (Phase.React, q);
            return;
        }
        (Now, Actor) = (Phase.Turn, -1);
        if (!Noped) CarryOut(rng);
    }

    private void CarryOut(Random rng)
    {
        var o = Pending;
        if (o.Count == 5) { if (Used[o.Named] > 0) { Used[o.Named]--; Hands[Turn][o.Named]++; } return; }
        if (o.Count == 3) { if (Hands[o.Target][o.Named] > 0) { Hands[o.Target][o.Named]--; Hands[Turn][o.Named]++; } return; }
        if (o.Count == 2)
        {
            int size = HandSize(o.Target);
            if (size == 0) return;
            int pick = rng.Next(size), kind = 1;
            while (pick >= Hands[o.Target][kind]) pick -= Hands[o.Target][kind++];
            Hands[o.Target][kind]--;
            Hands[Turn][kind]++;
            return;
        }
        switch (o.Kind)
        {
            case Shove:
                int owes = (Shoved ? Owed : 0) + 2;
                (Turn, Owed, Shoved) = (Next(Turn), owes, true);
                break;
            case Tiptoe: EndTurn(); break;
            case Please: if (HandSize(o.Target) > 0) (Now, Actor) = (Phase.Give, o.Target); break;
            case Stir:
                for (int i = Pack.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (Pack[i], Pack[j]) = (Pack[j], Pack[i]); }
                foreach (var k in Known) Array.Clear(k);
                break;
            case Peek: for (int k = 0; k < 3; k++) if (k < Pack.Count) Known[Turn][k] = Pack[^(k + 1)]; break;
        }
    }

    private void DrawOne()
    {
        int card = Pack[^1];
        Pack.RemoveAt(Pack.Count - 1);
        foreach (var k in Known) { Array.Copy(k, 1, k, 0, Memory - 1); k[Memory - 1] = 0; }
        if (card != Dragon) { Hands[Turn][card]++; EndTurn(); return; }
        if (Hands[Turn][Hanky] > 0) { Spend(Turn, Hanky); Now = Phase.Tuck; return; }
        for (int k = 1; k <= Kinds; k++) { Used[k] += Hands[Turn][k]; Hands[Turn][k] = 0; }
        Used[Dragon]++;
        Top = Dragon;
        Out[Turn] = true;
        if (Alive == 1) { Now = Phase.Over; Turn = Array.IndexOf(Out, false); return; }
        (Turn, Owed, Shoved) = (Next(Turn), 1, false);
    }

    private void EndTurn()
    {
        if (--Owed > 0) return;
        (Turn, Owed, Shoved) = (Next(Turn), 1, false);
    }

    // ── How a sensible player plays, from what they can know ────────

    /// <summary>How likely this player must think it that the next card is a dragon.</summary>
    public double Danger(int p)
    {
        if (Known[p][0] > 0) return Known[p][0] == Dragon ? 1 : 0;
        int seen = Known[p].Count(k => k > 0), dragons = Known[p].Count(k => k == Dragon);
        return (double)Math.Max(0, DragonsLeft - dragons) / Math.Max(1, Pack.Count - seen);
    }

    public Option Sensible(Random rng)
    {
        int p = ToAct;
        var hand = Hands[p];
        double danger = Danger(p);
        switch (Now)
        {
            case Phase.React:
                if (hand[NuhUh] == 0) return new(Act.Let);
                bool against = Pending.Target == p || Pending.Kind == Shove && Pending.Count == 1 && Next(Turn) == p;
                bool wants = Turn == p ? Noped : against && !Noped;
                double keen = Turn == p ? 0.55 : Pending.Kind == Shove && Pending.Count == 1 ? 0.35 + danger * 2 : hand[Hanky] > 0 || HandSize(p) <= 3 ? 0.7 : 0.35;
                return new(wants && rng.NextDouble() < keen ? Act.Nope : Act.Let);
            case Phase.Give:
                return new(Act.Give, Enumerable.Range(1, Kinds).Where(k => hand[k] > 0).MinBy(k => Worth[k] + (hand[k] == 2 && k >= Toast ? 1 : 0)));
            case Phase.Tuck:
                // On top for the next player, unless there are more turns to take first.
                int depth = Owed > 1 ? Owed + rng.Next(3) : rng.NextDouble() < 0.65 ? 0 : rng.Next(6);
                return new(Act.Tuck, Math.Min(Pack.Count, depth));
        }

        int target = -1, most = 0;
        for (int q = 0; q < N; q++) if (q != p && !Out[q] && HandSize(q) > most) (target, most) = (q, HandSize(q));
        bool afraid = danger > (hand[Hanky] > 0 ? 0.45 : 0.14);
        if (target >= 0)
        {
            for (int k = Toast; k <= Kinds; k++)
            {
                if (hand[k] >= 3 && hand[Hanky] == 0) return new(Act.Play, k, 3, target, Hanky);
                if (hand[k] >= 2 && (afraid || rng.NextDouble() < 0.4)) return new(Act.Play, k, 2, target);
            }
            if (hand[Please] > 0 && (afraid || rng.NextDouble() < 0.25)) return new(Act.Play, Please, 1, target);
        }
        if (!afraid) return new(Act.Draw);
        if (danger < 1 && Known[p][0] == 0 && hand[Peek] > 0) return new(Act.Play, Peek, 1);
        if (hand[Shove] > 0) return new(Act.Play, Shove, 1);
        if (danger == 1 && hand[Stir] > 0 && (Owed > 1 || hand[Tiptoe] == 0)) return new(Act.Play, Stir, 1);
        if (hand[Tiptoe] > 0) return new(Act.Play, Tiptoe, 1);
        if (hand[Hanky] == 0 && Used[Hanky] > 0 && hand.Count(n => n > 0) >= 5) return new(Act.Play, 0, 5, -1, Hanky);
        return new(Act.Draw);
    }

    /// <summary>
    /// The same game with everything this player can't see dealt at random, in keeping with what they do know: the
    /// size of each hand, the discards, that every dragon left is in the pack, and any cards at the top they remember.
    /// </summary>
    public DragonDen Guessed(int me, int[] all, Random rng)
    {
        var d = Copy();
        var left = (int[])all.Clone();
        for (int k = 1; k <= Kinds; k++) left[k] -= Used[k] + Hands[me][k];
        left[Dragon] = 0;
        var pack = new int[Pack.Count];                       // from the top
        for (int k = 0; k < Math.Min(Memory, pack.Length); k++) if ((pack[k] = Known[me][k]) > Dragon) left[pack[k]]--;
        int dragons = (Now == Phase.Tuck ? DragonsLeft - 1 : DragonsLeft) - pack.Count(c => c == Dragon);
        var pool = Enumerable.Range(1, Kinds).SelectMany(k => Enumerable.Repeat(k, Math.Max(0, left[k]))).ToArray();
        for (int i = pool.Length - 1; i > 0; i--) { int j = rng.Next(i + 1); (pool[i], pool[j]) = (pool[j], pool[i]); }
        int at = 0;
        for (int q = 0; q < N; q++)
        {
            if (q == me) continue;
            int size = HandSize(q);
            // Whoever is asked holds a Nuh-uh, but the one deciding is always the player whose guess this is.
            Array.Clear(d.Hands[q]);
            for (int k = 0; k < size && at < pool.Length; k++) d.Hands[q][pool[at++]]++;
        }
        var free = Enumerable.Range(0, pack.Length).Where(k => pack[k] == 0).OrderBy(_ => rng.Next()).ToList();
        foreach (int slot in free) pack[slot] = dragons-- > 0 ? Dragon : at < pool.Length ? pool[at++] : Toast;
        d.Pack = [.. pack.Reverse()];
        for (int q = 0; q < N; q++) if (q != me) for (int k = 0; k < Memory; k++) if (d.Known[q][k] > 0) d.Known[q][k] = k < pack.Length ? pack[k] : 0;
        return d;
    }
}
