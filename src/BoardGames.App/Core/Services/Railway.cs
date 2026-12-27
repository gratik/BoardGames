using System;
using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Services;

/// <summary>
/// A game of Branch Lines as a compact position, used by <see cref="BranchLinesRules"/> for the real game and by the
/// computer to play games out. Colours are 1 to 8, and 0 is an engine, which goes with any colour (or, for a line, a
/// grey one that takes any).
/// </summary>
public sealed class Railway
{
    public const int Colours = 8, Engine = 0, TrainsEach = 30, OpenCards = 5, LongestBonus = 10, PerColour = 12, Engines = 14;

    public static readonly string[] Cities = ["Inverness", "Aberdeen", "Fort William", "Perth", "Glasgow", "Edinburgh", "Stranraer", "Carlisle", "Newcastle", "Lancaster", "York", "Hull", "Liverpool", "Manchester", "Sheffield", "Holyhead",
        "Nottingham", "Norwich", "Birmingham", "Aberystwyth", "Cambridge", "Swansea", "Cardiff", "Bristol", "Oxford", "London", "Dover", "Brighton", "Southampton", "Exeter", "Penzance"];

    /// <summary>The lines: from, to, length and colour. Two with the same ends lie side by side. branchLines.js has the same list.</summary>
    public static readonly (int A, int B, int Length, int Colour)[] Lines =
    [
        (0, 1, 4, 1), (0, 2, 2, 0), (0, 3, 3, 7), (0, 3, 3, 8), (1, 3, 3, 4), (2, 3, 3, 0), (2, 4, 3, 3), (3, 4, 3, 0), (3, 5, 2, 6), (3, 5, 2, 0), (4, 5, 3, 5), (4, 5, 3, 2), (4, 6, 3, 8), (4, 7, 3, 1), (4, 7, 3, 7), (5, 7, 3, 3),
        (5, 8, 4, 4), (5, 8, 4, 8), (1, 5, 4, 5), (6, 7, 4, 6), (7, 8, 3, 0), (7, 9, 2, 2), (7, 9, 2, 5), (8, 10, 2, 7), (8, 10, 2, 6), (9, 10, 4, 0), (10, 11, 2, 0), (9, 12, 2, 0), (9, 13, 2, 4), (10, 14, 2, 0), (10, 14, 2, 0),
        (11, 14, 2, 8), (12, 13, 2, 0), (12, 13, 2, 0), (13, 14, 2, 0), (12, 15, 3, 1), (15, 19, 3, 2), (12, 18, 3, 7), (12, 18, 3, 3), (13, 18, 3, 1), (13, 18, 3, 8), (14, 16, 1, 0), (14, 16, 1, 0), (11, 17, 4, 5), (11, 16, 3, 3),
        (16, 18, 2, 4), (16, 20, 2, 2), (17, 20, 3, 0), (18, 19, 4, 6), (18, 24, 2, 5), (18, 24, 2, 3), (18, 23, 3, 2), (19, 21, 2, 0), (21, 22, 2, 0), (21, 22, 2, 0), (22, 23, 2, 0), (22, 23, 2, 0), (22, 18, 4, 8), (23, 24, 3, 4),
        (23, 29, 2, 1), (23, 29, 2, 6), (23, 28, 2, 7), (24, 25, 2, 0), (24, 25, 2, 0), (24, 28, 3, 0), (24, 20, 3, 1), (20, 25, 2, 0), (20, 25, 2, 0), (17, 25, 4, 8), (25, 26, 3, 6), (25, 26, 3, 4), (25, 27, 2, 0), (25, 27, 2, 0),
        (25, 28, 3, 3), (25, 28, 3, 5), (27, 26, 3, 0), (28, 27, 3, 0), (28, 29, 4, 2), (29, 30, 4, 7), (29, 30, 4, 4), (21, 30, 5, 1)
    ];
    /// <summary>In the fuller game: lines over the water, which are grey and need so many engines among the cards, and lines through tunnels. branchLines.js has the same lists.</summary>
    public static readonly int[] Ferry = [.. Lines.Select(l => (l.A, l.B) switch { (21, 30) => 2, (1, 5) or (6, 7) or (15, 19) or (11, 17) => 1, _ => 0 })];
    public static readonly bool[] Tunnel = [.. Lines.Select(l => (l.A, l.B) is (22, 23) or (13, 14) or (25, 27) or (9, 10) or (23, 24) or (28, 29))];
    public const int StationsEach = 3, StationWorth = 4;
    public static readonly int[] PointsFor = [0, 1, 2, 4, 7, 10, 15];

    /// <summary>The tickets: two towns to join, worth as many points as the shortest way has carriages.</summary>
    public static readonly (int A, int B, int Points)[] Tickets = MakeTickets();
    /// <summary>The line beside each, or -1.</summary>
    public static readonly int[] Beside = [.. Lines.Select((l, i) => Array.FindIndex(Lines, 0, m => m.A == l.A && m.B == l.B) is var f && f != i ? f : Array.FindIndex(Lines, i + 1, m => m.A == l.A && m.B == l.B))];
    private static readonly int[][] From = [.. Cities.Select((_, c) => Enumerable.Range(0, Lines.Length).Where(l => Lines[l].A == c || Lines[l].B == c).ToArray())];

    private static (int, int, int)[] MakeTickets()
    {
        (int A, int B)[] pairs = [(0, 25), (1, 23), (30, 5), (2, 26), (4, 28), (15, 17), (6, 11), (8, 22), (0, 12), (1, 13), (5, 20), (7, 27), (10, 29), (21, 26), (12, 25), (30, 18), (9, 24), (4, 14), (3, 15), (19, 25), (11, 28), (17, 23), (2, 8), (13, 27), (29, 20), (6, 1), (19, 16), (22, 10), (5, 18), (30, 25)];
        var far = new int[Cities.Length, Cities.Length];
        for (int a = 0; a < Cities.Length; a++) for (int b = 0; b < Cities.Length; b++) far[a, b] = a == b ? 0 : 99;
        foreach (var l in Lines) far[l.A, l.B] = far[l.B, l.A] = Math.Min(far[l.A, l.B], l.Length);
        for (int k = 0; k < Cities.Length; k++) for (int a = 0; a < Cities.Length; a++) for (int b = 0; b < Cities.Length; b++) far[a, b] = Math.Min(far[a, b], far[a, k] + far[k, b]);
        return [.. pairs.Select(p => (p.A, p.B, far[p.A, p.B]))];
    }

    /// <summary>Choosing: which new tickets to keep. Second: one card drawn, another to come.</summary>
    public enum Phase { Turn = 0, Second = 1, Choosing = 2, Over = 3, Digging = 4 }
    /// <summary>Open: one of the five open cards. Blind: the top of the pack. Ask: three new tickets. Keep: which of them, as bits. Build: a line, paid in a colour, with Extra engines more than needed. Pass: nothing is possible. Station: in a town, paid in a colour. Dig: finish a tunnel, with so many engines in the extra payment. Stop: leave it.</summary>
    public enum Kind { Open, Blind, Ask, Keep, Build, Pass, Station, Dig, Stop }
    public readonly record struct Move(Kind Kind, int What = 0, int Colour = 0, int Extra = 0);

    public bool Fuller;                               // with ferries, tunnels and stations
    public int[] Station = new int[Cities.Length];    // seat + 1
    public Move Tunnelling;                           // the tunnel being built, and
    public int More;                                  // how many cards more it takes
    public int[] Turned = [];                         // the cards turned up for the last tunnel
    public int N, Turn, Left = -1;                    // Left: turns still to come once the last round has begun
    public Phase Now;
    public int[][] Hand = [];                         // cards by colour, engines first
    public int[] Trains = [], Points = [];
    public List<int>[] Held = [];                     // tickets
    public int[] Offer = [];                          // tickets to choose from
    public int[] Owner = new int[Lines.Length];       // seat + 1
    public int[] Open = new int[OpenCards];           // colour + 1, or 0 for none
    public List<int> Pack = [], TicketPack = [];      // the top last
    public int[] Used = new int[Colours + 1];
    public int Started, Passes;                       // how many have chosen their first tickets; how many in a row could do nothing

    public Railway Copy() => new()
    {
        Fuller = Fuller, Station = [.. Station], Tunnelling = Tunnelling, More = More, Turned = Turned,
        N = N, Turn = Turn, Left = Left, Now = Now, Hand = [.. Hand.Select(h => (int[])h.Clone())], Trains = [.. Trains], Points = [.. Points], Held = [.. Held.Select(h => new List<int>(h))], Offer = Offer,
        Owner = [.. Owner], Open = [.. Open], Pack = [.. Pack], TicketPack = [.. TicketPack], Used = [.. Used], Started = Started, Passes = Passes
    };

    public static Railway Deal(int players, Random rng, bool fuller = false)
    {
        var r = new Railway
        {
            Fuller = fuller, N = players, Turn = rng.Next(players), Hand = [.. Enumerable.Range(0, players).Select(_ => new int[Colours + 1])], Trains = [.. Enumerable.Repeat(TrainsEach, players)], Points = new int[players],
            Held = [.. Enumerable.Range(0, players).Select(_ => new List<int>())], Pack = [.. Enumerable.Range(0, Colours + 1).SelectMany(c => Enumerable.Repeat(c, c == Engine ? Engines : PerColour))], TicketPack = [.. Enumerable.Range(0, Tickets.Length)]
        };
        Mix(r.Pack, rng);
        Mix(r.TicketPack, rng);
        for (int p = 0; p < players; p++) for (int k = 0; k < 4; k++) r.Hand[p][r.Draw(rng)]++;
        r.Fill(rng);
        r.OfferThree();
        return r;
    }

    private static void Mix(List<int> a, Random rng) { for (int i = a.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (a[i], a[j]) = (a[j], a[i]); } }

    /// <summary>The top card of the pack, or -1 when there are none even among the used ones.</summary>
    private int Draw(Random rng)
    {
        if (Pack.Count == 0)
        {
            for (int c = 0; c <= Colours; c++) { for (int k = 0; k < Used[c]; k++) Pack.Add(c); Used[c] = 0; }
            Mix(Pack, rng);
            if (Pack.Count == 0) return -1;
        }
        int top = Pack[^1];
        Pack.RemoveAt(Pack.Count - 1);
        return top;
    }

    /// <summary>Lays out five open cards. With three engines among them, all five are changed (a few times at most: near the end there may be little else left).</summary>
    private void Fill(Random rng)
    {
        for (int tries = 0; ; tries++)
        {
            for (int k = 0; k < OpenCards; k++) if (Open[k] == 0) Open[k] = Draw(rng) + 1;
            if (Open.Count(c => c == Engine + 1) < 3 || tries == 3) return;
            for (int k = 0; k < OpenCards; k++) { if (Open[k] > 0) Used[Open[k] - 1]++; Open[k] = 0; }
        }
    }

    private void OfferThree()
    {
        Offer = [.. TicketPack.TakeLast(3)];
        TicketPack.RemoveRange(TicketPack.Count - Offer.Length, Offer.Length);
        Now = Phase.Choosing;
    }

    /// <summary>With so many tickets no more can be asked for: there is no room for them.</summary>
    private int MostTickets => Fuller ? 11 : 14;

    public int LeastToKeep => Started < N ? 2 : 1;

    /// <summary>May this player build here at all? With two or three players, only one of two lines side by side can be used.</summary>
    public bool Free(int p, int line) => Owner[line] == 0 && (Beside[line] < 0 || Owner[Beside[line]] == 0 || N > 3 && Owner[Beside[line]] != p + 1);
    public int ColourOf(int line) => Fuller && Ferry[line] > 0 ? 0 : Lines[line].Colour;
    /// <summary>How many places of a line may be paid with cards of a colour; the others take engines.</summary>
    private int Places(int line) => Lines[line].Length - (Fuller ? Ferry[line] : 0);
    public int StationsLeft(int p) => Fuller ? StationsEach - Station.Count(s => s == p + 1) : 0;
    public int StationCost(int p) => StationsEach + 1 - StationsLeft(p);
    public bool CanPayStation(int p, int colour) => StationsLeft(p) > 0 && Hand[p][colour] > 0 && Hand[p][colour] + (colour == Engine ? 0 : Hand[p][Engine]) >= StationCost(p);
    /// <summary>Whether what a tunnel takes beside its own price can be paid with so many engines, and the rest in the colour.</summary>
    public bool CanDig(int engines)
    {
        var (line, colour, extra) = (Tunnelling.What, Tunnelling.Colour, Tunnelling.Extra);
        int own = Own(Turn, line, colour, extra), spare = Lines[line].Length - own;
        if (colour == Engine) return engines == More && Hand[Turn][Engine] >= Lines[line].Length + More;
        return engines <= More && Hand[Turn][colour] - own >= More - engines && Hand[Turn][Engine] - spare >= engines;
    }

    /// <summary>Whether a line can be paid for in a colour, with engines for what is missing.</summary>
    public bool CanPay(int p, int line, int colour) =>
        Lines[line] is var l && Trains[p] >= l.Length && (ColourOf(line) == 0 || l.Colour == colour || colour == Engine) && (colour == Engine ? Hand[p][Engine] >= l.Length : Hand[p][colour] > 0 && Math.Min(Places(line), Hand[p][colour]) + Hand[p][Engine] >= l.Length);

    /// <summary>The same with engines in place of cards of the colour, though there are enough: they may be of more use later.</summary>
    public bool CanPay(int p, int line, int colour, int extra) =>
        CanPay(p, line, colour) && (extra == 0 || colour != Engine && Own(p, line, colour, 0) - extra > 0 && Lines[line].Length - Own(p, line, colour, 0) + extra <= Hand[p][Engine]);

    /// <summary>How many cards of the colour itself go into a payment.</summary>
    public int Own(int p, int line, int colour, int extra) => Math.Min(colour == Engine ? Lines[line].Length : Places(line), Hand[p][colour]) - extra;

    public List<Move> Options()
    {
        var list = new List<Move>();
        if (Now == Phase.Choosing)
        {
            for (int bits = 1; bits < 1 << Offer.Length; bits++) if (System.Numerics.BitOperations.PopCount((uint)bits) >= Math.Min(LeastToKeep, Offer.Length)) list.Add(new(Kind.Keep, bits));
            return list;
        }
        if (Now == Phase.Over) return list;
        if (Now == Phase.Digging)
        {
            for (int e = 0; e <= More; e++) if (CanDig(e)) list.Add(new(Kind.Dig, e));
            list.Add(new(Kind.Stop));
            return list;
        }
        for (int k = 0; k < OpenCards; k++) if (Open[k] > 0 && (Now == Phase.Turn || Open[k] != Engine + 1)) list.Add(new(Kind.Open, k));
        if (Pack.Count + Used.Sum() > 0) list.Add(new(Kind.Blind));
        if (Now == Phase.Second) return list;
        if (TicketPack.Count > 0 && Held[Turn].Count < MostTickets) list.Add(new(Kind.Ask));
        if (Fuller) for (int c = 0; c <= Colours; c++) if (CanPayStation(Turn, c)) for (int t = 0; t < Cities.Length; t++) if (Station[t] == 0) list.Add(new(Kind.Station, t, c));
        for (int l = 0; l < Lines.Length; l++) if (Free(Turn, l)) for (int c = 0; c <= Colours; c++) if (CanPay(Turn, l, c)) list.Add(new(Kind.Build, l, c));
        if (list.Count == 0) list.Add(new(Kind.Pass));
        return list;
    }

    public void Do(Move m, Random rng)
    {
        int p = Turn;
        Passes = m.Kind == Kind.Pass ? Passes + 1 : 0;
        if (m.Kind is not (Kind.Dig or Kind.Stop)) Turned = [];
        switch (m.Kind)
        {
            case Kind.Keep:
                for (int k = 0; k < Offer.Length; k++) if ((m.What >> k & 1) == 1) Held[p].Add(Offer[k]); else TicketPack.Insert(0, Offer[k]);
                Offer = [];
                Now = Phase.Turn;
                if (Started == N) { EndTurn(); return; }
                // Before the first turn everyone chooses once.
                Turn = (Turn + 1) % N;
                if (++Started < N) OfferThree();
                return;
            case Kind.Ask: OfferThree(); return;
            case Kind.Open:
                int card = Open[m.What] - 1;
                Hand[p][card]++;
                Open[m.What] = 0;
                Fill(rng);
                Drawn(card == Engine);
                return;
            case Kind.Blind:
                if (Draw(rng) is var top and >= 0) Hand[p][top]++;
                Drawn(false);
                return;
            case Kind.Build:
                if (Fuller && Tunnel[m.What])
                {
                    // Three cards are turned up, and each that matches costs one card more.
                    Turned = [.. Enumerable.Range(0, 3).Select(_ => Draw(rng)).Where(c => c >= 0)];
                    foreach (int c in Turned) Used[c]++;
                    (Tunnelling, More) = (m, Turned.Count(c => c == Engine || c == m.Colour));
                    if (More > 0) { Now = Phase.Digging; return; }
                }
                Build(m, 0, 0, rng);
                break;
            case Kind.Dig: Build(Tunnelling, More - m.What, m.What, rng); break;
            case Kind.Stop: break;
            case Kind.Station:
                int cost = StationCost(p), cards = Math.Min(cost, Hand[p][m.Colour]);
                Spend(p, m.Colour, cards);
                Spend(p, Engine, cost - cards);
                Station[m.What] = p + 1;
                if (Open.Contains(0)) Fill(rng);
                break;
        }
        EndTurn();
    }

    private void Spend(int p, int colour, int n) { Hand[p][colour] -= n; Used[colour] += n; }

    /// <summary>Pays for a line, with more of its colour and more engines for a tunnel, and lays it.</summary>
    private void Build(Move m, int moreOwn, int moreEngines, Random rng)
    {
        int p = Turn, length = Lines[m.What].Length, own = Own(p, m.What, m.Colour, m.Extra);
        Spend(p, m.Colour, own + (m.Colour == Engine ? 0 : moreOwn));
        Spend(p, Engine, length - own + moreEngines);
        Owner[m.What] = p + 1;
        Trains[p] -= length;
        Points[p] += PointsFor[length];
        // Open places left empty when the pack had run out are filled again now.
        if (Open.Contains(0)) Fill(rng);
    }

    private void Drawn(bool turnOver)
    {
        if (turnOver || Now == Phase.Second) { EndTurn(); return; }
        Now = Phase.Second;
        if (Pack.Count + Used.Sum() == 0 && Open.All(c => c is 0 or Engine + 1)) EndTurn();
    }

    private void EndTurn()
    {
        Now = Phase.Turn;
        if (Left > 0) Left--;
        else if (Left < 0 && Trains[Turn] <= 2) Left = N;
        Turn = (Turn + 1) % N;
        if (Left == 0 || Passes >= N) Now = Phase.Over;
    }

    // ── Networks ────────────────────────────────────────────────────

    /// <summary>Whether a player's lines, with any borrowed at stations, join the two towns of a ticket.</summary>
    public bool Joined(int p, int a, int b, IReadOnlyList<int>? borrowed = null) => (Reach(p, a, borrowed) >> b & 1) == 1;

    /// <summary>The towns a player's lines join to this one, as bits.</summary>
    private int Reach(int p, int a, IReadOnlyList<int>? borrowed = null)
    {
        int seen = 1 << a, todo = 1 << a;
        while (todo != 0)
        {
            int c = System.Numerics.BitOperations.TrailingZeroCount(todo);
            todo &= todo - 1;
            foreach (int l in From[c])
            {
                if (Owner[l] != p + 1 && (borrowed is null || !borrowed.Contains(l))) continue;
                int d = Lines[l].A == c ? Lines[l].B : Lines[l].A;
                if ((seen >> d & 1) == 1) continue;
                seen |= 1 << d;
                todo |= 1 << d;
            }
        }
        return seen;
    }

    public int TicketScore(int p) => TicketScore(p, Borrowed(p));
    private int TicketScore(int p, IReadOnlyList<int> borrowed) => Held[p].Sum(t => Joined(p, Tickets[t].A, Tickets[t].B, borrowed) ? Tickets[t].Points : -Tickets[t].Points);
    public int TicketsDone(int p) => Borrowed(p) is var b ? Held[p].Count(t => Joined(p, Tickets[t].A, Tickets[t].B, b)) : 0;

    /// <summary>The lines of others a player uses at their stations: one at each into that town, chosen to bring the most for the tickets.</summary>
    public IReadOnlyList<int> Borrowed(int p)
    {
        if (!Fuller) return [];
        var choices = Enumerable.Range(0, Cities.Length).Where(c => Station[c] == p + 1).Select(c => From[c].Where(l => Owner[l] > 0 && Owner[l] != p + 1).ToArray()).Where(l => l.Length > 0).ToList();
        IReadOnlyList<int> best = [];
        if (choices.Count == 0) return best;
        int top = TicketScore(p, best);
        void Try(int k, List<int> chosen)
        {
            if (k == choices.Count)
            {
                if (TicketScore(p, chosen) is var score && score > top) (best, top) = ([.. chosen], score);
                return;
            }
            foreach (int l in choices[k]) { chosen.Add(l); Try(k + 1, chosen); chosen.RemoveAt(chosen.Count - 1); }
        }
        Try(0, []);
        return best;
    }

    /// <summary>A free town where a station would finish an open ticket at once, over one line of another player's; -1 for none.</summary>
    private (int Town, int Points) StationFor(int p, List<int> open)
    {
        var best = (Town: -1, Points: 0);
        foreach (int t in open)
        {
            if (Tickets[t].Points <= best.Points) continue;
            int near = Reach(p, Tickets[t].A), far = Reach(p, Tickets[t].B);
            for (int l = 0; l < Lines.Length; l++)
            {
                if (Owner[l] == 0 || Owner[l] == p + 1) continue;
                var (a, b) = (Lines[l].A, Lines[l].B);
                if (!((near >> a & 1) == 1 && (far >> b & 1) == 1 || (near >> b & 1) == 1 && (far >> a & 1) == 1)) continue;
                int town = Station[a] == 0 ? a : Station[b] == 0 ? b : -1;
                if (town >= 0) { best = (town, Tickets[t].Points); break; }
            }
        }
        return best;
    }

    /// <summary>The longest run of lines without using one twice.</summary>
    public int Longest(int p)
    {
        int best = 0;
        var used = new bool[Lines.Length];
        void Go(int city, int length)
        {
            best = Math.Max(best, length);
            foreach (int l in From[city])
            {
                if (used[l] || Owner[l] != p + 1) continue;
                used[l] = true;
                Go(Lines[l].A == city ? Lines[l].B : Lines[l].A, length + Lines[l].Length);
                used[l] = false;
            }
        }
        for (int c = 0; c < Cities.Length; c++) Go(c, 0);
        return best;
    }

    /// <summary>Everyone's points at the end: lines, tickets and the longest railway.</summary>
    public int[] Totals()
    {
        var total = Enumerable.Range(0, N).Select(p => Points[p] + TicketScore(p) + StationsLeft(p) * StationWorth).ToArray();
        var length = Enumerable.Range(0, N).Select(Longest).ToArray();
        for (int p = 0; p < N; p++) if (length[p] == length.Max()) total[p] += LongestBonus;
        return total;
    }

    // ── How a sensible player plays ─────────────────────────────────

    /// <summary>The lines a player still needs for its tickets, and how many carriages those take. Tickets that no longer fit are given up.</summary>
    public (HashSet<int> Lines, int Trains, bool Lost) Needs(int p, IEnumerable<int> tickets)
    {
        var plan = new HashSet<int>();
        int trains = 0;
        bool lost = false;
        Span<int> far = stackalloc int[Cities.Length], by = stackalloc int[Cities.Length];
        foreach (int t in tickets.OrderByDescending(t => Tickets[t].Points))
        {
            var (a, b, _) = Tickets[t];
            far.Fill(int.MaxValue);
            by.Fill(-1);
            far[a] = 0;
            int done = 0;
            while (true)
            {
                int c = -1;
                for (int k = 0; k < far.Length; k++) if ((done >> k & 1) == 0 && far[k] < int.MaxValue && (c < 0 || far[k] < far[c])) c = k;
                if (c < 0 || c == b) break;
                done |= 1 << c;
                foreach (int l in From[c])
                {
                    int cost = Owner[l] == p + 1 || plan.Contains(l) ? 0 : Free(p, l) ? Lines[l].Length * 4 + (ColourOf(l) == 0 ? 0 : 1) + (Fuller ? Ferry[l] * 2 + (Tunnel[l] ? 2 : 0) : 0) + 1 : -1;
                    if (cost < 0) continue;
                    int d = Lines[l].A == c ? Lines[l].B : Lines[l].A;
                    if (far[c] + cost < far[d]) (far[d], by[d]) = (far[c] + cost, l);
                }
            }
            if (far[b] == int.MaxValue) { lost = true; continue; }
            var extra = new List<int>();
            for (int c = b; c != a; c = Lines[by[c]].A == c ? Lines[by[c]].B : Lines[by[c]].A) if (Owner[by[c]] == 0 && !plan.Contains(by[c])) extra.Add(by[c]);
            int more = extra.Sum(l => Lines[l].Length);
            if (trains + more > Trains[p]) { lost = true; continue; }
            trains += more;
            plan.UnionWith(extra);
        }
        return (plan, trains, lost);
    }

    /// <summary>The way to pay for a line that is missed least: the colour asked for, or for a grey one the colour the plan needs least. -1 if it can't be paid.</summary>
    private int BestPay(int p, int line, int[] demand)
    {
        int best = -1, top = int.MinValue;
        for (int c = 1; c <= Colours; c++)
        {
            if (!CanPay(p, line, c)) continue;
            int engines = Lines[line].Length - Own(p, line, c, 0), v = -engines * 6 + Hand[p][c] - demand[c] * 2;
            if (v > top) (best, top) = (c, v);
        }
        return best >= 0 ? best : CanPay(p, line, Engine) ? Engine : -1;
    }

    public List<Move> Likely(Random rng, double doubt)
    {
        int p = Turn;
        if (Now == Phase.Choosing)
            return [.. Options().Select(m =>
            {
                var kept = Enumerable.Range(0, Offer.Length).Where(k => (m.What >> k & 1) == 1).Select(k => Offer[k]).ToList();
                var (_, trains, lost) = Needs(p, Held[p].Concat(kept));
                bool late = Trains.Min() < 12;
                double v = kept.Sum(t => Tickets[t].Points) * (late ? 0.4 : 1) - trains * 1.1 - (lost ? 40 : 0) - (trains > Trains[p] - 4 ? 12 : 0);
                return (m, v: v + rng.NextDouble() * doubt * 4);
            }).OrderByDescending(x => x.v).Select(x => x.m)];

        if (Now == Phase.Digging)
        {
            // Finish it with as few engines as will do, unless it isn't worth them.
            var ways = Options();
            return ways.Count == 1 || ways[0].What > 1 && !Needs(p, Held[p].Where(t => !Joined(p, Tickets[t].A, Tickets[t].B)).ToList()).Lines.Contains(Tunnelling.What) ? [ways[^1], .. ways.SkipLast(1)] : ways;
        }

        var borrowed = Borrowed(p);
        var open = Held[p].Where(t => !Joined(p, Tickets[t].A, Tickets[t].B, borrowed)).ToList();
        var (plan, need, lostOne) = Needs(p, open);
        var demand = new int[Colours + 1];
        foreach (int l in plan) if (ColourOf(l) > 0) demand[ColourOf(l)] += Lines[l].Length; else if (Fuller) demand[Engine] += Ferry[l];
        var scored = new List<(Move M, double V)>();
        int leastTrains = Trains.Min();

        if (Now == Phase.Turn)
        {
            if (TicketPack.Count > 0 && plan.Count == 0 && Held[p].Count < MostTickets && leastTrains >= 13 && Trains[p] >= 12) scored.Add((new(Kind.Ask), 7));
            if (Fuller && open.Count > 0 && (lostOne || leastTrains < 9 || Left >= 0) && StationsLeft(p) > 0 && StationFor(p, open) is { Town: >= 0 } help)
            {
                int pay = Enumerable.Range(1, Colours).Where(c => CanPayStation(p, c)).DefaultIfEmpty(CanPayStation(p, Engine) ? Engine : -1).MinBy(c => c < 0 ? 0 : demand[c] * 2 + Math.Max(0, StationCost(p) - Hand[p][c]) * 4);
                if (pay >= 0) scored.Add((new(Kind.Station, help.Town, pay), help.Points * 1.2 + (Left >= 0 ? 6 : 0)));
            }
            for (int l = 0; l < Lines.Length; l++)
            {
                if (!Free(p, l) || Trains[p] < Lines[l].Length) continue;
                bool needed = plan.Contains(l);
                if (!needed && Trains[p] - Lines[l].Length < need) continue;
                int c = BestPay(p, l, demand);
                if (c < 0) continue;
                int engines = c == Engine ? Lines[l].Length : Lines[l].Length - Own(p, l, c, 0);
                double v = PointsFor[Lines[l].Length] - engines * 1.2;
                // A tunnel with nothing to spare fails about half the time.
                if (Fuller && Tunnel[l]) v -= Hand[p][c] + (c == Engine ? 0 : Hand[p][Engine]) - Lines[l].Length switch { <= 0 => Left >= 0 ? 1 : 4, 1 => 1.5, _ => 0.5 };
                if (needed) v += 7 + (Beside[l] < 0 || N < 4 ? 1.5 : 0);
                else v += plan.Count == 0 ? (leastTrains < 10 ? 6 : 1.5) : -3 - demand[c == Engine ? 0 : c] * 0.5;
                scored.Add((new(Kind.Build, l, c), v));
            }
        }
        for (int k = 0; k < OpenCards; k++)
        {
            if (Open[k] == 0 || Now == Phase.Second && Open[k] == Engine + 1) continue;
            int c = Open[k] - 1;
            double v = c == Engine ? 5.2 + (demand[Engine] > Hand[p][Engine] ? 1.5 : 0) : demand[c] > Hand[p][c] ? 5.6 + 0.3 * Math.Min(Hand[p][c], 4) : 2.6 + 0.35 * Math.Min(Hand[p][c], 5);
            scored.Add((new(Kind.Open, k), v));
        }
        if (Pack.Count + Used.Sum() > 0) scored.Add((new(Kind.Blind), 4.6));
        if (scored.Count == 0) return [Options()[0]];
        return [.. scored.Select(x => (x.M, V: x.V + rng.NextDouble() * doubt)).OrderByDescending(x => x.V).Select(x => x.M)];
    }

    /// <summary>The same game with what this player can't see dealt anew: the other hands, their tickets and the packs.</summary>
    public Railway Guessed(int me, Random rng)
    {
        var r = Copy();
        var pool = new List<int>(Pack);
        var tickets = new List<int>(TicketPack);
        for (int q = 0; q < N; q++) if (q != me) { for (int c = 0; c <= Colours; c++) pool.AddRange(Enumerable.Repeat(c, Hand[q][c])); tickets.AddRange(Held[q]); }
        Mix(pool, rng);
        Mix(tickets, rng);
        for (int q = 0; q < N; q++)
        {
            if (q == me) continue;
            int n = Hand[q].Sum();
            Array.Clear(r.Hand[q]);
            for (int k = 0; k < n; k++) { r.Hand[q][pool[^1]]++; pool.RemoveAt(pool.Count - 1); }
            r.Held[q] = [.. tickets.Take(Held[q].Count)];
            tickets.RemoveRange(0, Held[q].Count);
        }
        (r.Pack, r.TicketPack) = (pool, tickets);
        return r;
    }
}
