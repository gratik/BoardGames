using System;
using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Services;

/// <summary>
/// One game of Landfall: the island, everyone's camps, towns and roads, their goods, and the fortune cards. The rules
/// and the computer share it. Goods: 0 timber, 1 clay, 2 wool, 3 grain, 4 ore.
/// </summary>
public sealed class Island
{
    public enum Phase { Camp, FirstRoad, Roll, Main, Discard, Smuggler, Victim, Roads, Harvest, Levy, Answer, Over, Counter }
    public enum Kind { Camp, Town, Road, Roll, Buy, Play, Move, Rob, Drop, Take, Bank, Offer, Accept, Refuse, End, More }
    public enum Card { Watchman, Harvest, Levy, RoadGang, Landmark }
    public readonly record struct Move(Kind Kind, int A = 0, int B = 0, int Many = 0, int To = -1);

    public const int Goods = 5, Desert = 5, Lands = 19, Corners = 54, Edges = 72, Harbours = 9, EachInBank = 19, RoadsEach = 15, CampsEach = 5, TownsEach = 4, WinAt = 10, HandLimit = 7, MostOffers = 3, MostGiven = 4;
    public static readonly int[][] Cost = [[1, 1, 1, 1, 0], [0, 0, 0, 2, 3], [1, 1, 0, 0, 0], [0, 0, 1, 1, 1]]; // camp, town, road, card
    public static readonly int[] CardsOf = [14, 2, 2, 2, 5];

    // ── The shape of the island, which never changes ────────────────

    public static readonly (double X, double Y)[] LandAt;
    public static readonly (double X, double Y)[] CornerAt;
    public static readonly int[][] CornersOf = new int[Lands][];   // six corners of each land
    public static readonly (int A, int B)[] Ends;                  // two corners of each edge
    public static readonly int[][] EdgesAt, LandsAt, Next;         // around each corner: its edges, lands and neighbouring corners
    public static readonly int[] HarbourEdge;                      // the edge each harbour lies on
    public static readonly int[] HarbourAt = new int[Corners];     // which harbour a corner has, or -1

    static Island()
    {
        // The same steps in the same order as landfall.js, so that the numbers agree.
        var lands = new List<(double, double)>();
        for (int r = -2; r <= 2; r++) for (int q = Math.Max(-2, -2 - r); q <= Math.Min(2, 2 - r); q++) lands.Add((Math.Sqrt(3) * (q + r / 2.0), 1.5 * r));
        LandAt = [.. lands];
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
        var coast = Enumerable.Range(0, Edges).Where(e => count[e] == 1).OrderBy(e => Around(e)).ToArray();
        HarbourEdge = [.. new[] { 0, 3, 7, 10, 13, 17, 20, 23, 27 }.Select(k => coast[k])];
        Array.Fill(HarbourAt, -1);
        for (int h = 0; h < Harbours; h++) HarbourAt[Ends[HarbourEdge[h]].A] = HarbourAt[Ends[HarbourEdge[h]].B] = h;
    }

    private static double Around(int e) => Math.Atan2(CornerAt[Ends[e].A].X + CornerAt[Ends[e].B].X, -CornerAt[Ends[e].A].Y - CornerAt[Ends[e].B].Y) + 7;

    /// <summary>How many of the 36 rolls of two dice give a number.</summary>
    public static int Pips(int number) => number == 0 ? 0 : 6 - Math.Abs(7 - number);

    // ── The game ────────────────────────────────────────────────────

    public int N, Turn, Actor, Step, Hexed, DieA, DieB, FreeRoads, Offers, LongestBy = -1, WatchBy = -1, Turns;
    public Phase Now;
    public bool Rolled, Played;
    public int OfferGive, OfferMany, OfferWant, OfferTo = -1;      // OfferTo: the only player asked, or -1 for everyone
    public int[] Terrain = new int[Lands], Number = new int[Lands], Harbour = new int[Harbours];
    public int[] Camp = new int[Corners];                          // 0, a player + 1, or a player + 11 for a town
    public int[] Road = new int[Edges];                            // 0 or a player + 1
    public int[][] Hand = [], Fortune = [];
    public int[] Watch = [], Owed = [], Fresh = new int[Goods], Bank = new int[Goods];
    public List<int> Pack = [];

    public static Island Deal(int players, Random rng)
    {
        var g = new Island
        {
            N = players, Now = Phase.Camp, Hand = [.. Enumerable.Range(0, players).Select(_ => new int[Goods])], Fortune = [.. Enumerable.Range(0, players).Select(_ => new int[5])],
            Watch = new int[players], Owed = new int[players], Bank = [EachInBank, EachInBank, EachInBank, EachInBank, EachInBank], Pack = Mix([.. CardsOf.SelectMany((n, c) => Enumerable.Repeat(c, n))], rng)
        };
        // The lands and their numbers at random, but 6 and 8, the best, never side by side.
        do
        {
            g.Terrain = [.. Mix([0, 0, 0, 0, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 4, 4, 4, Desert], rng)];
            var numbers = new Queue<int>(Mix([2, 3, 3, 4, 4, 5, 5, 6, 6, 8, 8, 9, 9, 10, 10, 11, 11, 12], rng));
            for (int l = 0; l < Lands; l++) g.Number[l] = g.Terrain[l] == Desert ? 0 : numbers.Dequeue();
        }
        while (Enumerable.Range(0, Edges).Any(e => LandsAt[Ends[e].A].Intersect(LandsAt[Ends[e].B]).Count(l => g.Number[l] is 6 or 8) > 1));
        g.Harbour = [.. Mix([0, 1, 2, 3, 4, 5, 5, 5, 5], rng)];
        g.Hexed = Array.IndexOf(g.Terrain, Desert);
        return g;
    }

    private static List<int> Mix(List<int> a, Random rng)
    {
        for (int i = a.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (a[i], a[j]) = (a[j], a[i]); }
        return a;
    }

    public Island Copy() => new()
    {
        N = N, Turn = Turn, Actor = Actor, Step = Step, Hexed = Hexed, DieA = DieA, DieB = DieB, FreeRoads = FreeRoads, Offers = Offers, LongestBy = LongestBy, WatchBy = WatchBy, Turns = Turns, Now = Now, Rolled = Rolled, Played = Played,
        OfferGive = OfferGive, OfferMany = OfferMany, OfferWant = OfferWant, OfferTo = OfferTo, Terrain = Terrain, Number = Number, Harbour = Harbour, Camp = [.. Camp], Road = [.. Road], Hand = [.. Hand.Select(h => (int[])h.Clone())],
        Fortune = [.. Fortune.Select(h => (int[])h.Clone())], Watch = [.. Watch], Owed = [.. Owed], Fresh = [.. Fresh], Bank = [.. Bank], Pack = [.. Pack]
    };

    // ── What there is to know ───────────────────────────────────────

    public static int OwnerOf(int camp) => camp == 0 ? -1 : camp % 10 - 1;
    public static bool IsTown(int camp) => camp > 10;
    public int Total(int p) { int n = 0; foreach (int x in Hand[p]) n += x; return n; }
    public int CampsOf(int p) => Camp.Count(c => c == p + 1);
    public int TownsOf(int p) => Camp.Count(c => c == p + 11);
    public int RoadsOf(int p) => Road.Count(r => r == p + 1);

    /// <summary>The points everyone can see: without the landmarks among the fortune cards.</summary>
    public int Seen(int p)
    {
        int n = (LongestBy == p ? 2 : 0) + (WatchBy == p ? 2 : 0);
        foreach (int c in Camp) if (OwnerOf(c) == p) n += IsTown(c) ? 2 : 1;
        return n;
    }

    public int Points(int p) => Seen(p) + Fortune[p][(int)Card.Landmark];

    /// <summary>How many of a kind the bank asks for one of another: 4, or 3 or 2 at a harbour.</summary>
    public int Rate(int p, int good)
    {
        int rate = 4;
        for (int h = 0; h < Harbours; h++)
        {
            var (a, b) = Ends[HarbourEdge[h]];
            if (OwnerOf(Camp[a]) != p && OwnerOf(Camp[b]) != p) continue;
            if (Harbour[h] == good) return 2;
            if (Harbour[h] == Goods) rate = 3;
        }
        return rate;
    }

    public bool Has(int p, int[] cost) { for (int g = 0; g < Goods; g++) if (Hand[p][g] < cost[g]) return false; return true; }

    /// <summary>Room for a camp: nothing here or on any corner next to it.</summary>
    public bool Room(int c) { if (Camp[c] != 0) return false; foreach (int d in Next[c]) if (Camp[d] != 0) return false; return true; }

    public bool CanCamp(int p, int c) => Room(c) && EdgesAt[c].Any(e => Road[e] == p + 1);

    public bool CanRoad(int p, int e)
    {
        if (Road[e] != 0) return false;
        return Meets(p, Ends[e].A) || Meets(p, Ends[e].B);
    }

    /// <summary>Whether a player can build on from a corner: their camp is there, or their road and nobody else's camp.</summary>
    private bool Meets(int p, int c)
    {
        if (Camp[c] != 0) return OwnerOf(Camp[c]) == p;
        foreach (int e in EdgesAt[c]) if (Road[e] == p + 1) return true;
        return false;
    }

    public int Longest(int p)
    {
        int best = 0;
        var used = new bool[Edges];
        void Walk(int c, int n)
        {
            best = Math.Max(best, n);
            if (n > 0 && Camp[c] != 0 && OwnerOf(Camp[c]) != p) return;
            foreach (int e in EdgesAt[c])
            {
                if (used[e] || Road[e] != p + 1) continue;
                used[e] = true;
                Walk(Ends[e].A == c ? Ends[e].B : Ends[e].A, n + 1);
                used[e] = false;
            }
        }
        for (int c = 0; c < Corners; c++) if (Array.Exists(EdgesAt[c], e => Road[e] == p + 1)) Walk(c, 0);
        return best;
    }

    private void CountRoads()
    {
        var n = new int[N];
        for (int p = 0; p < N; p++) n[p] = Longest(p);
        int most = n.Max();
        if (LongestBy >= 0 && n[LongestBy] == most && most >= 5) return;
        LongestBy = most >= 5 && n.Count(x => x == most) == 1 ? Array.IndexOf(n, most) : -1;
    }

    // ── What can be done ────────────────────────────────────────────

    public List<Move> Options()
    {
        var list = new List<Move>();
        int p = Actor;
        switch (Now)
        {
            case Phase.Camp:
                for (int c = 0; c < Corners; c++) if (Room(c)) list.Add(new(Kind.Camp, c));
                break;
            case Phase.FirstRoad:
                foreach (int e in EdgesAt[Step]) if (Road[e] == 0) list.Add(new(Kind.Road, e));
                break;
            case Phase.Roll:
                list.Add(new(Kind.Roll));
                AddCards(list);
                break;
            case Phase.Discard:
                for (int g = 0; g < Goods; g++) if (Hand[p][g] > 0) list.Add(new(Kind.Drop, g));
                break;
            case Phase.Smuggler:
                for (int l = 0; l < Lands; l++) if (l != Hexed) list.Add(new(Kind.Move, l));
                break;
            case Phase.Victim:
                foreach (int q in Victims()) list.Add(new(Kind.Rob, q));
                break;
            case Phase.Roads:
                for (int e = 0; e < Edges; e++) if (CanRoad(p, e)) list.Add(new(Kind.Road, e));
                break;
            case Phase.Harvest:
                for (int g = 0; g < Goods; g++) if (Bank[g] > 0) list.Add(new(Kind.Take, g));
                break;
            case Phase.Levy:
                for (int g = 0; g < Goods; g++) list.Add(new(Kind.Take, g));
                break;
            case Phase.Answer:
                list.Add(new(Kind.Accept)); list.Add(new(Kind.Refuse));
                if (OfferMany < MostGiven) list.Add(new(Kind.More));
                break;
            case Phase.Counter:
                if (Hand[p][OfferGive] >= OfferMany) list.Add(new(Kind.Accept));
                list.Add(new(Kind.Refuse));
                break;
            case Phase.Main:
                list.Add(new(Kind.End));
                if (Has(p, Cost[0]) && CampsOf(p) < CampsEach) for (int c = 0; c < Corners; c++) if (CanCamp(p, c)) list.Add(new(Kind.Camp, c));
                if (Has(p, Cost[1]) && TownsOf(p) < TownsEach) for (int c = 0; c < Corners; c++) if (Camp[c] == p + 1) list.Add(new(Kind.Town, c));
                if (Has(p, Cost[2]) && RoadsOf(p) < RoadsEach) for (int e = 0; e < Edges; e++) if (CanRoad(p, e)) list.Add(new(Kind.Road, e));
                if (Has(p, Cost[3]) && Pack.Count > 0) list.Add(new(Kind.Buy));
                AddCards(list);
                break;
        }
        return list;
    }

    private void AddCards(List<Move> list)
    {
        if (Played) return;
        for (int c = 0; c < 4; c++)
        {
            if (Fortune[Turn][c] <= Fresh[c]) continue;
            if (c == (int)Card.RoadGang && (RoadsOf(Turn) == RoadsEach || !Enumerable.Range(0, Edges).Any(e => CanRoad(Turn, e)))) continue;
            if (c == (int)Card.Harvest && Bank.All(b => b == 0)) continue;
            list.Add(new(Kind.Play, c));
        }
    }

    public bool CanBank(int give, int want) => Now == Phase.Main && give != want && Bank[want] > 0 && Hand[Turn][give] >= Rate(Turn, give);
    public bool CanOffer(int give, int many, int want) => Now == Phase.Main && Offers < MostOffers && give != want && many > 0 && Hand[Turn][give] >= many;

    public List<int> Victims()
    {
        var list = new List<int>();
        foreach (int c in CornersOf[Hexed]) if (OwnerOf(Camp[c]) is var q and >= 0 && q != Turn && !list.Contains(q) && Total(q) > 0) list.Add(q);
        return list;
    }

    // ── Doing it ────────────────────────────────────────────────────

    public void Do(Move m, Random rng)
    {
        int p = Actor;
        switch (m.Kind)
        {
            case Kind.Camp:
                Camp[m.A] = p + 1;
                if (Now == Phase.Camp)
                {
                    // The second camp gives one of each good around it.
                    if (Camp.Count(c => c != 0) > N) foreach (int l in LandsAt[m.A]) if (Terrain[l] != Desert) Give(p, Terrain[l], 1);
                    (Now, Step) = (Phase.FirstRoad, m.A);
                    break;
                }
                Pay(p, Cost[0]); CountRoads(); Won();
                break;
            case Kind.Town: Camp[m.A] = p + 11; Pay(p, Cost[1]); Won(); break;
            case Kind.Road:
                Road[m.A] = p + 1;
                if (Now == Phase.FirstRoad) { AfterFirstRoad(); break; }
                if (Now == Phase.Main) Pay(p, Cost[2]);
                CountRoads(); Won();
                if (Now == Phase.Roads && (--FreeRoads == 0 || RoadsOf(p) == RoadsEach || Options().Count == 0)) Back();
                break;
            case Kind.Roll: Roll(rng.Next(6) + 1, rng.Next(6) + 1); break;
            case Kind.Buy:
                Pay(p, Cost[3]);
                int card = Pack[^1]; Pack.RemoveAt(Pack.Count - 1);
                Fortune[p][card]++; Fresh[card]++;
                Won();
                break;
            case Kind.Play:
                Fortune[p][m.A]--; Played = true;
                switch ((Card)m.A)
                {
                    case Card.Watchman:
                        Watch[p]++;
                        if (Watch[p] >= 3 && (WatchBy < 0 || Watch[p] > Watch[WatchBy])) WatchBy = p;
                        Now = Phase.Smuggler; Won();
                        break;
                    case Card.Harvest: (Now, Step) = (Phase.Harvest, 2); break;
                    case Card.Levy: Now = Phase.Levy; break;
                    case Card.RoadGang: (Now, FreeRoads) = (Phase.Roads, 2); break;
                }
                break;
            case Kind.Move:
                Hexed = m.A;
                var victims = Victims();
                if (victims.Count == 0) Back();
                else if (victims.Count == 1) { Steal(victims[0], rng); Back(); }
                else Now = Phase.Victim;
                break;
            case Kind.Rob: Steal(m.A, rng); Back(); break;
            case Kind.Drop: Hand[p][m.A]--; Bank[m.A]++; Owed[p]--; NextToDrop(); break;
            case Kind.Take:
                if (Now == Phase.Levy)
                {
                    for (int q = 0; q < N; q++) if (q != p) { Hand[p][m.A] += Hand[q][m.A]; Hand[q][m.A] = 0; }
                    Back();
                }
                else { Give(p, m.A, 1); if (--Step == 0 || Bank.All(b => b == 0)) Back(); }
                break;
            case Kind.Bank:
                int rate = Rate(p, m.A);
                Hand[p][m.A] -= rate; Bank[m.A] += rate; Give(p, m.B, 1);
                break;
            case Kind.Offer:
                Offers++;
                (OfferGive, OfferWant, OfferMany, OfferTo, Step) = (m.A, m.B, m.Many, m.To, 0);
                Ask();
                break;
            case Kind.Accept:
                int other = Asked;
                Hand[Turn][OfferGive] -= OfferMany; Hand[other][OfferGive] += OfferMany;
                Hand[other][OfferWant]--; Hand[Turn][OfferWant]++;
                (Now, Actor) = (Phase.Main, Turn);
                break;
            case Kind.More: OfferMany++; (Now, Actor) = (Phase.Counter, Turn); break;
            case Kind.Refuse:
                if (Now == Phase.Counter) OfferMany--; // the next player hears the first offer again
                Ask();
                break;
            case Kind.End:
                Array.Clear(Fresh); (Rolled, Played, Offers) = (false, false, 0); Turns++;
                Turn = Actor = (Turn + 1) % N; Now = Phase.Roll;
                Won();
                break;
        }
    }

    /// <summary>Who has been asked for a trade, or wants more for it.</summary>
    public int Asked => (Turn + Step) % N;

    /// <summary>The next player round the table who has what is wanted answers; Step counts how far round it has gone.</summary>
    private void Ask()
    {
        while (++Step < N)
        {
            int q = (Turn + Step) % N;
            if (Hand[q][OfferWant] == 0 || OfferTo >= 0 && q != OfferTo) continue;
            (Now, Actor) = (Phase.Answer, q);
            return;
        }
        (Now, Actor) = (Phase.Main, Turn);
    }

    private void Back() { if (Now != Phase.Over) Now = Rolled ? Phase.Main : Phase.Roll; }

    private void Won() { if (Points(Turn) >= WinAt) { Now = Phase.Over; Actor = Turn; } }

    private void Pay(int p, int[] cost) { for (int g = 0; g < Goods; g++) { Hand[p][g] -= cost[g]; Bank[g] += cost[g]; } }

    private void Give(int p, int good, int n) { n = Math.Min(n, Bank[good]); Bank[good] -= n; Hand[p][good] += n; }

    private void Steal(int q, Random rng)
    {
        int k = rng.Next(Total(q)), g = 0;
        while (k >= Hand[q][g]) k -= Hand[q][g++];
        Hand[q][g]--; Hand[Turn][g]++;
    }

    private void AfterFirstRoad()
    {
        // Out from the first player to the last, and back again.
        int done = Camp.Count(c => c != 0);
        Step = 0;
        if (done == 2 * N) { Turn = Actor = 0; Now = Phase.Roll; return; }
        Turn = Actor = done < N ? done : 2 * N - 1 - done;
        Now = Phase.Camp;
    }

    private void Roll(int a, int b)
    {
        (DieA, DieB, Rolled) = (a, b, true);
        if (a + b == 7)
        {
            for (int p = 0; p < N; p++) Owed[p] = Total(p) > HandLimit ? Total(p) / 2 : 0;
            NextToDrop();
            return;
        }
        var due = new int[N, Goods];
        for (int l = 0; l < Lands; l++)
        {
            if (Number[l] != a + b || l == Hexed) continue;
            foreach (int c in CornersOf[l]) if (Camp[c] != 0) due[OwnerOf(Camp[c]), Terrain[l]] += IsTown(Camp[c]) ? 2 : 1;
        }
        for (int g = 0; g < Goods; g++)
        {
            int all = 0, who = 0;
            for (int p = 0; p < N; p++) { all += due[p, g]; if (due[p, g] > 0) who++; }
            // When the bank can't pay everyone of a kind, nobody gets any, unless it owes only one player.
            if (all > Bank[g] && who > 1) continue;
            for (int p = 0; p < N; p++) Give(p, g, due[p, g]);
        }
        Now = Phase.Main;
    }

    private void NextToDrop()
    {
        for (int k = 0; k < N; k++) if (Owed[(Turn + k) % N] > 0) { (Now, Actor) = (Phase.Discard, (Turn + k) % N); return; }
        (Now, Actor) = (Phase.Smuggler, Turn);
    }

    // ── The computer's judgement ────────────────────────────────────

    /// <summary>What a corner brings: the chances of its lands, more for a good the player lacks, and a harbour.</summary>
    public double Spot(int p, int c)
    {
        double v = 0;
        foreach (int l in LandsAt[c]) if (Terrain[l] != Desert) v += Pips(Number[l]) * Worth(p, Terrain[l]);
        if (HarbourAt[c] is var h and >= 0) v += Harbour[h] == Goods ? 1.2 : 0.6 + Income(p, Harbour[h]) * 0.25;
        return v;
    }

    public int Income(int p, int good)
    {
        int n = 0;
        for (int c = 0; c < Corners; c++)
        {
            if (OwnerOf(Camp[c]) != p) continue;
            foreach (int l in LandsAt[c]) if (Terrain[l] == good) n += Pips(Number[l]) * (IsTown(Camp[c]) ? 2 : 1);
        }
        return n;
    }

    private double Worth(int p, int good) => Income(p, good) switch { 0 => 1.35, < 4 => 1.1, < 8 => 0.95, _ => 0.8 } * (good is 3 or 4 ? 1.08 : 1);

    private static double Noise(Random rng, double doubt) => 1 + (rng.NextDouble() - 0.5) * doubt;

    /// <summary>The best corner to head for by road, and the first edge towards it, or -1.</summary>
    private (int Edge, double Value) Towards(int p, Random rng, double doubt)
    {
        var from = new int[Corners];
        var dist = new int[Corners];
        Array.Fill(dist, 99);
        var queue = new Queue<int>();
        for (int c = 0; c < Corners; c++) if (Meets(p, c)) { dist[c] = 0; from[c] = -1; queue.Enqueue(c); }
        var best = (Edge: -1, Value: 0.0);
        while (queue.Count > 0)
        {
            int c = queue.Dequeue();
            if (dist[c] > 0 && Room(c))
            {
                double v = Spot(p, c) * Noise(rng, doubt) / (dist[c] + 1.2);
                if (v > best.Value) best = (from[c], v);
            }
            if (dist[c] >= 4 || dist[c] > 0 && Camp[c] != 0) continue;
            foreach (int e in EdgesAt[c])
            {
                int d = Ends[e].A == c ? Ends[e].B : Ends[e].A;
                if (Road[e] != 0 || dist[d] <= dist[c] + 1) continue;
                dist[d] = dist[c] + 1; from[d] = dist[c] == 0 ? e : from[c]; queue.Enqueue(d);
            }
        }
        return best;
    }

    /// <summary>A road that makes the longest one longer, when that is within reach.</summary>
    private int Lengthen(int p)
    {
        if (LongestBy == p) return -1;
        int mine = Longest(p), need = Math.Max(5, LongestBy >= 0 ? Longest(LongestBy) + 1 : 5);
        if (need - mine > 2 || RoadsEach - RoadsOf(p) < need - mine) return -1;
        for (int e = 0; e < Edges; e++)
        {
            if (!CanRoad(p, e)) continue;
            Road[e] = p + 1; int n = Longest(p); Road[e] = 0;
            if (n > mine) return e;
        }
        return -1;
    }

    private readonly record struct Goal(Move Build, int[] Price, double Value);

    /// <summary>What a player would like to build, whether or not they can pay yet, the best first by worth against what is missing.</summary>
    private List<(Goal Goal, int Missing, double Score)> Goals(int p, Random rng, double doubt)
    {
        var list = new List<Goal>();
        if (CampsOf(p) < CampsEach)
        {
            int at = -1; double v = 0;
            for (int c = 0; c < Corners; c++) if (CanCamp(p, c) && Spot(p, c) * Noise(rng, doubt) is var s && s > v) (at, v) = (c, s);
            if (at >= 0) list.Add(new(new(Kind.Camp, at), Cost[0], 9 + v));
        }
        if (TownsOf(p) < TownsEach)
        {
            int at = -1; double v = 0;
            for (int c = 0; c < Corners; c++) if (Camp[c] == p + 1 && Spot(p, c) * Noise(rng, doubt) is var s && s > v) (at, v) = (c, s);
            if (at >= 0) list.Add(new(new(Kind.Town, at), Cost[1], 10 + v));
        }
        if (RoadsOf(p) < RoadsEach)
        {
            bool open = list.Exists(g => g.Build.Kind == Kind.Camp);
            if (Lengthen(p) is var far and >= 0) list.Add(new(new(Kind.Road, far), Cost[2], Seen(p) >= 6 ? 13 : 8));
            else if (CampsOf(p) < CampsEach && Towards(p, rng, doubt) is { Edge: >= 0 } t) list.Add(new(new(Kind.Road, t.Edge), Cost[2], (open ? 1.5 : 4) + t.Value));
        }
        if (Pack.Count > 0) list.Add(new(new(Kind.Buy), Cost[3], 6.5));
        list.Add(new(new(Kind.End), new int[Goods], 0.01));          // nothing left to build
        return [.. list.Select(g =>
        {
            int missing = Missing(p, g.Price);
            return (g, missing, g.Value * Noise(rng, doubt) / (missing + 1.3));
        }).OrderByDescending(x => x.Item3)];
    }

    private int Missing(int p, int[] price) { int n = 0; for (int g = 0; g < Goods; g++) n += Math.Max(0, price[g] - Hand[p][g]); return n; }

    /// <summary>What the player to act would sensibly do, from what they can see. The more doubt, the more it errs.</summary>
    public Move Pick(Random rng, double doubt)
    {
        int p = Actor;
        switch (Now)
        {
            case Phase.Camp: return Options().MaxBy(m => Spot(p, m.A) * Noise(rng, doubt));
            case Phase.FirstRoad:
                return Options().MaxBy(m =>
                {
                    int end = Ends[m.A].A == Step ? Ends[m.A].B : Ends[m.A].A;
                    return Next[end].Where(c => c != Step && Room(c)).Select(c => Spot(p, c)).DefaultIfEmpty(0).Max() * Noise(rng, doubt);
                });
            case Phase.Roll:
                if (Useful(p, Card.Watchman) && Blocks(p)) return new(Kind.Play, (int)Card.Watchman);
                return new(Kind.Roll);
            case Phase.Discard:
            {
                var price = Goals(p, rng, doubt)[0].Goal.Price;
                return new(Kind.Drop, Enumerable.Range(0, Goods).Where(g => Hand[p][g] > 0).MaxBy(g => (Hand[p][g] - price[g]) * Noise(rng, doubt)));
            }
            case Phase.Smuggler: return SmugglerTo(rng, doubt)[0];
            case Phase.Victim: return new(Kind.Rob, Victims().MaxBy(q => (Seen(q) * 2 + Total(q)) * Noise(rng, doubt)));
            case Phase.Roads:
            {
                int far = Lengthen(p);
                if (far < 0) far = Towards(p, rng, doubt).Edge;
                return far >= 0 ? new(Kind.Road, far) : Options()[0];
            }
            case Phase.Harvest:
            {
                var goals = Goals(p, rng, doubt);
                int g = -1;
                for (int k = 0; k < Goods; k++) if (Bank[k] > 0 && Hand[p][k] < goals[0].Goal.Price[k]) g = k;
                return new(Kind.Take, g >= 0 ? g : Enumerable.Range(0, Goods).Where(k => Bank[k] > 0).MinBy(k => Hand[p][k] + (k is 3 or 4 ? 0 : 0.5)));
            }
            case Phase.Levy: return new(Kind.Take, LevyOn(p));
            case Phase.Answer: return new(Wants(p, rng, doubt) ? Kind.Accept : OfferMany == 1 && MightFor(p, rng, doubt) ? Kind.More : Kind.Refuse);
            case Phase.Counter:
            {
                // The one card more is worth it when it is spare and what comes in finishes something.
                var price = Goals(p, rng, doubt)[0].Goal.Price;
                return new(Hand[p][OfferGive] - price[OfferGive] >= OfferMany && Hand[p][OfferWant] < price[OfferWant] ? Kind.Accept : Kind.Refuse);
            }
            default: return PickMain(p, rng, doubt);
        }
    }

    private bool Useful(int p, Card c) => !Played && Fortune[p][(int)c] > Fresh[(int)c];

    /// <summary>Whether the smuggler sits on one of a player's lands.</summary>
    private bool Blocks(int p) => Terrain[Hexed] != Desert && Array.Exists(CornersOf[Hexed], c => OwnerOf(Camp[c]) == p);

    /// <summary>The kind the player is shortest of, as far as the bank shows that others hold some.</summary>
    private int LevyOn(int p)
    {
        var price = Goals(p, Random.Shared, 0)[0].Goal.Price;
        return Enumerable.Range(0, Goods).MaxBy(g => EachInBank - Bank[g] - Hand[p][g] + (price[g] > Hand[p][g] ? 3 : 0));
    }

    private List<Move> SmugglerTo(Random rng, double doubt)
    {
        int p = Turn;
        return [.. Enumerable.Range(0, Lands).Where(l => l != Hexed).OrderByDescending(l =>
        {
            double v = 0;
            foreach (int c in CornersOf[l])
            {
                if (Camp[c] == 0) continue;
                int q = OwnerOf(Camp[c]), pips = Pips(Number[l]) * (IsTown(Camp[c]) ? 2 : 1);
                v += q == p ? -2.5 * pips - 1 : pips * (0.5 + Seen(q) * 0.15) + Math.Min(Total(q), 4) * 0.4;
            }
            return v * Noise(rng, doubt) + rng.NextDouble() * 0.01;
        }).Select(l => new Move(Kind.Move, l))];
    }

    /// <summary>Whether a player takes the offer made to them: they can spare the one, want the other, and don't help the leader home.</summary>
    private bool Wants(int p, Random rng, double doubt)
    {
        if (Seen(Turn) >= 8 || Seen(Turn) >= Seen(p) + 3) return false;
        var price = Goals(p, rng, doubt)[0].Goal.Price;
        int spare = Hand[p][OfferWant] - price[OfferWant];
        bool need = Hand[p][OfferGive] < price[OfferGive];
        return spare > 0 && (need || OfferMany >= 2 || Hand[p][OfferGive] == 0 && Hand[p][OfferWant] >= 3);
    }

    /// <summary>Whether a player who won't take the offer would for one card more.</summary>
    private bool MightFor(int p, Random rng, double doubt)
    {
        OfferMany++;
        bool yes = Wants(p, rng, doubt);
        OfferMany--;
        return yes;
    }

    private Move PickMain(int p, Random rng, double doubt)
    {
        if (Useful(p, Card.Watchman) && (Blocks(p) || Watch[p] >= 2 && WatchBy != p || Watch[p] < 2 && rng.Next(3) == 0)) return new(Kind.Play, (int)Card.Watchman);
        var goals = Goals(p, rng, doubt);
        var (goal, missing, _) = goals[0];
        if (missing == 0) return goal.Build;
        if (Useful(p, Card.RoadGang) && RoadsOf(p) < RoadsEach - 1 && Enumerable.Range(0, Edges).Any(e => CanRoad(p, e))) return new(Kind.Play, (int)Card.RoadGang);
        if (Useful(p, Card.Harvest) && missing <= 2 && Bank.Sum() > 4) return new(Kind.Play, (int)Card.Harvest);
        if (Useful(p, Card.Levy) && Enumerable.Range(0, N).Sum(q => q == p ? 0 : Total(q)) >= 4 + N) return new(Kind.Play, (int)Card.Levy);
        // Something else that takes nothing the first goal needs.
        foreach (var (other, lack, _) in goals.Skip(1))
        {
            if (lack > 0 || other.Build.Kind == Kind.End) continue;
            bool clear = true;
            for (int g = 0; g < Goods; g++) if (other.Price[g] > 0 && Hand[p][g] - other.Price[g] < Math.Min(Hand[p][g], goal.Price[g])) clear = false;
            if (clear || Total(p) > HandLimit) return other.Build;
        }
        if (doubt < 5 || rng.Next(3) == 0)
        {
            for (int want = 0; want < Goods; want++)
            {
                if (Hand[p][want] >= goal.Price[want] || Bank[want] == 0) continue;
                for (int give = 0; give < Goods; give++) if (give != want && Hand[p][give] - goal.Price[give] >= Rate(p, give)) return new(Kind.Bank, give, want);
            }
            if (Offers == 0 && missing <= 2)
            {
                int want = Enumerable.Range(0, Goods).Where(g => Hand[p][g] < goal.Price[g]).MinBy(g => Income(p, g)), give = Enumerable.Range(0, Goods).MaxBy(g => Hand[p][g] - goal.Price[g]);
                int spare = Hand[p][give] - goal.Price[give];
                if (spare > 0 && EachInBank - Bank[want] - Hand[p][want] > 0) return new(Kind.Offer, give, want, spare >= 3 ? 2 : 1);
            }
        }
        return new(Kind.End);
    }

    /// <summary>What is worth thinking about further: the sensible move first, then others.</summary>
    public List<Move> Likely(Random rng)
    {
        int p = Actor;
        var list = new List<Move> { Pick(rng, 0) };
        void Add(IEnumerable<Move> more) { foreach (var m in more) if (!list.Contains(m)) list.Add(m); }
        switch (Now)
        {
            case Phase.Camp: Add(Options().OrderByDescending(m => Spot(p, m.A)).Take(8)); break;
            case Phase.Smuggler: Add(SmugglerTo(rng, 0).Take(5)); break;
            case Phase.FirstRoad or Phase.Answer or Phase.Counter or Phase.Victim or Phase.Harvest or Phase.Roll: Add(Options()); break;
            case Phase.Main:
                foreach (var (goal, missing, _) in Goals(p, rng, 0))
                {
                    if (missing == 0) Add([goal.Build]);
                    else for (int want = 0; want < Goods; want++)
                        if (Hand[p][want] < goal.Price[want]) for (int give = 0; give < Goods; give++) if (CanBank(give, want) && Hand[p][give] - Rate(p, give) >= goal.Price[give]) Add([new(Kind.Bank, give, want)]);
                }
                var all = Options();
                Add(all.Where(m => m.Kind is Kind.Town or Kind.Camp).OrderByDescending(m => Spot(p, m.A)).Take(3));
                Add(all.Where(m => m.Kind is Kind.Play or Kind.End));
                break;
        }
        return [.. list.Take(9)];
    }

    /// <summary>How well a player stands: points, what comes in, and what they hold.</summary>
    public double Standing(int p)
    {
        if (Now == Phase.Over) return Turn == p ? 200 : Points(p) * 5;
        double v = Points(p) * 10, income = 0;
        var by = new int[Goods];
        for (int g = 0; g < Goods; g++) { by[g] = Income(p, g); income += by[g] * Worth(p, g); if (by[g] == 0) v -= 2.5; }
        v += income * 1.1 + Math.Min(Total(p), HandLimit) * 0.7 + (Fortune[p].Sum() - Fortune[p][4]) * 2.5 + Watch[p] * 1.2;
        if (CampsOf(p) < CampsEach && Enumerable.Range(0, Corners).Any(c => CanCamp(p, c))) v += 2.5;
        return v;
    }

    /// <summary>The game as a player sees it, with what they can't see dealt anew: the others' goods, all the fortune cards but their own.</summary>
    public Island Guessed(int me, Random rng)
    {
        var g = Copy();
        var goods = new List<int>();
        for (int k = 0; k < Goods; k++) for (int n = EachInBank - Bank[k] - Hand[me][k]; n > 0; n--) goods.Add(k);
        Mix(goods, rng);
        var cards = new List<int>(Pack);
        for (int q = 0; q < N; q++) if (q != me) for (int c = 0; c < 5; c++) for (int n = 0; n < Fortune[q][c]; n++) cards.Add(c);
        Mix(cards, rng);
        for (int q = 0; q < N; q++)
        {
            if (q == me) continue;
            int n = Total(q), m = Fortune[q].Sum();
            g.Hand[q] = new int[Goods]; g.Fortune[q] = new int[5];
            // Who has been asked for a good is known to have one.
            if (Now is Phase.Answer or Phase.Counter && q == Asked && goods.Remove(OfferWant)) { g.Hand[q][OfferWant]++; n--; }
            if (Now == Phase.Answer && q == Turn) while (g.Hand[q][OfferGive] < OfferMany && n > 0 && goods.Remove(OfferGive)) { g.Hand[q][OfferGive]++; n--; }
            for (; n > 0; n--) { g.Hand[q][goods[^1]]++; goods.RemoveAt(goods.Count - 1); }
            for (; m > 0; m--) { g.Fortune[q][cards[^1]]++; cards.RemoveAt(cards.Count - 1); }
        }
        g.Pack = cards;
        // Nobody can hold landmarks enough to have won already.
        for (int q = 0; q < N; q++)
            while (q != me && g.Points(q) >= WinAt) { g.Fortune[q][4]--; g.Fortune[q][0]++; g.Pack.Remove(0); g.Pack.Insert(0, 4); }
        return g;
    }
}
