using System;
using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Services;

/// <summary>
/// One game of Blackthorn Manor: the house, who is where, the cards, and what has been asked. The rules and the computer
/// share it. Cards: 0 to 5 the people, 6 to 11 the things, 12 to 20 the rooms.
/// </summary>
public sealed class Mystery
{
    public enum Phase { Start, Walk, Ask, Show, Done, Accuse, Over }
    public enum Kind { Roll, Passage, Stay, Walk, Ask, Show, Accuse, End }
    /// <summary>A play: Walk to a square or room (A), Ask about person A and thing B, Show card A, Accuse person A, thing B, room C.</summary>
    public readonly record struct Move(Kind Kind, int A = 0, int B = 0, int C = 0);
    /// <summary>A question: who asked, about which three cards, and who showed one, or -1.</summary>
    public readonly record struct Question(int By, int Person, int Thing, int Room, int Shown);

    public const int People = 6, Things = 6, RoomCount = 9, AllCards = 21, FirstThing = 6, FirstRoom = 12, Wide = 22, High = 16;
    public static readonly string[] CardNames =
    [
        "Lady Blackthorn", "Doctor Quill", "Captain Storm", "Miss Larkspur", "Mister Penhallow", "Cook Barley",
        "Teapot", "Violin", "Boot", "Flowerpot", "Globe", "Clock",
        "Kitchen", "Music room", "Winter garden", "Dining room", "Great hall", "Library", "Study", "Gallery", "Cellar"
    ];

    // ── The house, the same as in blackthornManor.js ────────────────

    public static readonly string[] Plan =
    [
        "AAAAAA..BBBBBB...CCCCC",
        "AAAAAA..BBBBBB...CCCCC",
        "AAAAAA..BBBBBB...CCCCC",
        "AAAAA...BBBBBB...CCCCC",
        "........BBBBBB........",
        "......................",
        "DDDDDD...EEEEE..FFFFFF",
        "DDDDDD...EEEEE..FFFFFF",
        "DDDDDD...EEEEE..FFFFFF",
        "DDDDDD...EEEEE..FFFFFF",
        ".........EEEEE..FFFFFF",
        "......................",
        "GGGGG...HHHHHH........",
        "GGGGG..HHHHHHHH..IIIII",
        "GGGGG..HHHHHHHH..IIIII",
        "GGGGG..HHHHHHHH..IIIII"
    ];
    /// <summary>The squares in front of the doors: row, column, room.</summary>
    public static readonly (int Row, int Col, int Room)[] Doors =
    [
        (3, 5, 0), (4, 2, 0), (4, 7, 1), (5, 11, 1), (2, 14, 1), (4, 18, 2), (5, 3, 3), (8, 6, 3), (5, 10, 4), (8, 14, 4), (11, 11, 4), (5, 19, 5), (9, 15, 5), (11, 3, 6), (13, 5, 6), (11, 9, 7), (14, 6, 7), (14, 15, 7), (12, 18, 8)
    ];
    /// <summary>The square that stands for a room: a place is a square's number, or this one for a room.</summary>
    public static readonly int[] RoomSpot = [At(1, 2), At(2, 10), At(1, 19), At(7, 2), At(8, 11), At(8, 18), At(13, 2), At(14, 10), At(14, 19)];
    public static readonly int[] StartAt = [At(0, 6), At(0, 15), At(5, 21), At(12, 21), At(15, 6), At(10, 0)];
    public static int At(int row, int col) => row * Wide + col;
    public static bool Corridor(int place) => Plan[place / Wide][place % Wide] == '.';
    public static int RoomOf(int place) => Array.IndexOf(RoomSpot, place);
    /// <summary>The room at the other end of a secret passage, or -1.</summary>
    public static int PassageFrom(int room) => room switch { 0 => 8, 8 => 0, 2 => 6, 6 => 2, _ => -1 };

    // ── The game ────────────────────────────────────────────────────

    public int N, Turn, Actor, DieA, DieB, Person, Thing, Rounds;     // Person and Thing: what has just been asked about
    public Phase Now;
    public int[] Place = new int[People];
    public bool[] Moved = [], Out = [];                               // Moved: called to a room by someone else's question, so may ask there without leaving
    public List<int>[] Hand = [];
    public int[,] Seen = new int[0, 0];                               // [player, card]: who showed it to them, + 1
    public List<int> Open = [];                                       // cards left over, which everyone sees
    public int[] Answer = new int[3];
    public List<Question> Asked = [];
    public bool Strict;                                               // people block corridors and doors, and every card is dealt out
    public int LastShown = -1;                                        // the card the player to act has just been shown

    public static Mystery Deal(int players, Random rng, bool strict = false)
    {
        var g = new Mystery { N = players, Strict = strict, Place = [.. StartAt], Moved = new bool[players], Out = new bool[players], Seen = new int[players, AllCards], Hand = [.. Enumerable.Range(0, players).Select(_ => new List<int>())] };
        g.Answer = [rng.Next(People), FirstThing + rng.Next(Things), FirstRoom + rng.Next(RoomCount)];
        var rest = Mix([.. Enumerable.Range(0, AllCards).Except(g.Answer)], rng);
        int each = players == 2 ? 7 : rest.Count / players;
        for (int k = 0; k < rest.Count; k++) if (k < each * players || strict && players > 2) g.Hand[k % players].Add(rest[k]); else g.Open.Add(rest[k]);
        foreach (var h in g.Hand) h.Sort();
        g.Open.Sort();
        return g;
    }

    private static List<int> Mix(List<int> a, Random rng)
    {
        for (int i = a.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (a[i], a[j]) = (a[j], a[i]); }
        return a;
    }

    public Mystery Copy() => new()
    {
        N = N, Strict = Strict, Turn = Turn, Actor = Actor, DieA = DieA, DieB = DieB, Person = Person, Thing = Thing, Rounds = Rounds, Now = Now, Place = [.. Place], Moved = [.. Moved], Out = [.. Out], Hand = [.. Hand.Select(h => new List<int>(h))],
        Seen = (int[,])Seen.Clone(), Open = [.. Open], Answer = [.. Answer], Asked = [.. Asked], LastShown = LastShown
    };

    /// <summary>The squares and rooms within so many steps, with how far each is. People may be walked past, but not stood on; in the strict game the players still in it can't be passed either.</summary>
    public Dictionary<int, int> Reach(int from, int steps, bool ignoreOthers = false)
    {
        var dist = new Dictionary<int, int>();
        var queue = new Queue<int>();
        int room = RoomOf(from);
        bool InTheWay(int place) => Strict && !ignoreOthers && Corridor(place) && Enumerable.Range(0, N).Any(q => !Out[q] && Place[q] == place);
        void Step(int place, int d) { if (d <= steps && !InTheWay(place) && !dist.ContainsKey(place)) { dist[place] = d; queue.Enqueue(place); } }
        if (room >= 0) { foreach (var door in Doors) if (door.Room == room) Step(At(door.Row, door.Col), 1); }
        else { dist[from] = 0; queue.Enqueue(from); }
        while (queue.Count > 0)
        {
            int at = queue.Dequeue(), d = dist[at];
            if (!Corridor(at)) continue;
            int r = at / Wide, c = at % Wide;
            foreach (var door in Doors) if (door.Row == r && door.Col == c && door.Room != room) Step(RoomSpot[door.Room], d + 1);
            foreach (var (y, x) in new[] { (r - 1, c), (r + 1, c), (r, c - 1), (r, c + 1) }) if (y >= 0 && y < High && x >= 0 && x < Wide && Plan[y][x] == '.') Step(At(y, x), d + 1);
        }
        dist.Remove(from);
        if (!ignoreOthers) foreach (int p in Place) if (Corridor(p)) dist.Remove(p);
        return dist;
    }

    public int RoomNow => RoomOf(Place[Turn]);

    /// <summary>The cards of the last question that a player holds.</summary>
    public List<int> CanShow(int p) => [.. Hand[p].Where(c => c == Person || c == Thing || c == FirstRoom + RoomNow)];

    public List<Move> Options()
    {
        var list = new List<Move>();
        switch (Now)
        {
            case Phase.Start:
                list.Add(new(Kind.Roll));
                if (RoomNow >= 0 && PassageFrom(RoomNow) >= 0) list.Add(new(Kind.Passage));
                if (Moved[Turn]) list.Add(new(Kind.Stay));
                break;
            case Phase.Walk: foreach (int place in Reach(Place[Turn], DieA + DieB).Keys) list.Add(new(Kind.Walk, place)); break;
            case Phase.Show: foreach (int c in CanShow(Actor)) list.Add(new(Kind.Show, c)); break;
            case Phase.Done: list.Add(new(Kind.End)); break;
        }
        return list;
    }

    public void Do(Move m, Random rng)
    {
        switch (m.Kind)
        {
            case Kind.Roll:
                (DieA, DieB, Now) = (rng.Next(6) + 1, rng.Next(6) + 1, Phase.Walk);
                if (Options().Count == 0) Now = Phase.Done;
                break;
            case Kind.Passage: Place[Turn] = RoomSpot[PassageFrom(RoomNow)]; Now = Phase.Ask; break;
            case Kind.Stay: Now = Phase.Ask; break;
            case Kind.Walk: Place[Turn] = m.A; Now = RoomNow >= 0 ? Phase.Ask : Phase.Done; break;
            case Kind.Ask:
                (Person, Thing, LastShown) = (m.A, m.B, -1);
                if (Place[Person] != Place[Turn] && Person < N) Moved[Person] = true;
                Place[Person] = Place[Turn];
                Moved[Turn] = false;
                for (int k = 1; k < N; k++)
                {
                    int q = (Turn + k) % N;
                    if (CanShow(q) is not { Count: > 0 } cards) continue;
                    (Now, Actor) = (Phase.Show, q);
                    if (cards.Count == 1) Show(cards[0]);
                    return;
                }
                Asked.Add(new(Turn, Person, Thing, FirstRoom + RoomNow, -1));
                Now = Phase.Done;
                break;
            case Kind.Show: Show(m.A); break;
            case Kind.Accuse:
                if (m.A == Answer[0] && m.B == Answer[1] && m.C == Answer[2]) { Now = Phase.Over; break; }
                Out[Turn] = true;
                if (Out.Count(o => !o) == 1) { Turn = Actor = Array.IndexOf(Out, false); Now = Phase.Over; break; }
                Next();
                break;
            case Kind.End: Next(); break;
        }
    }

    private void Show(int card)
    {
        Seen[Turn, card] = Actor + 1;
        Asked.Add(new(Turn, Person, Thing, FirstRoom + RoomNow, Actor));
        (LastShown, Actor, Now) = (card, Turn, Phase.Done);
    }

    private void Next()
    {
        Moved[Turn] = false;
        do { Turn = (Turn + 1) % N; if (Turn == 0) Rounds++; } while (Out[Turn]);
        (Actor, Now, LastShown, DieA, DieB) = (Turn, Phase.Start, -1, 0, 0);
    }

    // ── What a player can know ──────────────────────────────────────

    /// <summary>What a player has seen for certain, [card, player]: 1 holds it, -1 doesn't. Without working anything out, and if not listening, without noticing who had nothing to show.</summary>
    public int[,] Plain(int me, bool listening = true)
    {
        var has = new int[AllCards, N];
        void Holder(int c, int q) { for (int x = 0; x < N; x++) has[c, x] = x == q ? 1 : -1; }
        for (int c = 0; c < AllCards; c++) has[c, me] = -1;
        foreach (int c in Hand[me]) Holder(c, me);
        foreach (int c in Open) Holder(c, -1);
        if (listening) foreach (var a in Asked)
            for (int k = 1; k < N; k++)
            {
                int q = (a.By + k) % N;
                if (q == a.Shown) break;
                has[a.Person, q] = has[a.Thing, q] = has[a.Room, q] = -1;
            }
        for (int c = 0; c < AllCards; c++) if (Seen[me, c] > 0) Holder(c, Seen[me, c] - 1);
        foreach (int c in Hand[me]) has[c, me] = 1;
        return has;
    }

    private static (int First, int Count) Group(int c) => c < FirstThing ? (0, People) : c < FirstRoom ? (FirstThing, Things) : (FirstRoom, RoomCount);
    private bool Nobody(int[,] has, int c) { for (int q = 0; q < N; q++) if (has[c, q] != -1) return false; return true; }
    private bool Held(int[,] has, int c) { if (Open.Contains(c)) return true; for (int q = 0; q < N; q++) if (has[c, q] == 1) return true; return false; }

    /// <summary>Everything that follows from what a player has seen and heard: who must hold what, and what is in the answer.</summary>
    public int[,] Deduced(int me)
    {
        var has = Plain(me);
        bool changed = true;
        void Put(int c, int q, int v) { if (has[c, q] == 0) { has[c, q] = v; changed = true; } }
        while (changed)
        {
            changed = false;
            for (int c = 0; c < AllCards; c++)
            {
                if (Held(has, c)) { for (int q = 0; q < N; q++) Put(c, q, -1); continue; }
                // Alone in its group without a holder, it must be in the answer; and if another of its group is, it must be held.
                var (first, count) = Group(c);
                var free = Enumerable.Range(first, count).Where(x => !Held(has, x)).ToList();
                if (free.Count == 1) for (int q = 0; q < N; q++) Put(c, q, -1);
                else if (free.Any(x => x != c && Nobody(has, x)))
                {
                    var may = Enumerable.Range(0, N).Where(q => has[c, q] == 0).ToList();
                    if (may.Count == 1) Put(c, may[0], 1);
                }
            }
            for (int q = 0; q < N; q++)
            {
                int yes = 0, maybe = 0;
                for (int c = 0; c < AllCards; c++) if (has[c, q] == 1) yes++; else if (has[c, q] == 0) maybe++;
                if (maybe == 0) continue;
                if (yes == Hand[q].Count) for (int c = 0; c < AllCards; c++) Put(c, q, -1);
                else if (yes + maybe == Hand[q].Count) for (int c = 0; c < AllCards; c++) Put(c, q, 1);
            }
            foreach (var a in Asked)
            {
                if (a.Shown < 0) continue;
                int[] three = [a.Person, a.Thing, a.Room];
                if (three.Any(c => has[c, a.Shown] == 1)) continue;
                var may = three.Where(c => has[c, a.Shown] == 0).ToList();
                if (may.Count == 1) Put(may[0], a.Shown, 1);
            }
        }
        return has;
    }

    /// <summary>The answer as far as what is known settles it: a card for each part, or -1.</summary>
    public int[] Settled(int[,] has)
    {
        var found = new[] { -1, -1, -1 };
        for (int c = 0; c < AllCards; c++) if (!Open.Contains(c) && Nobody(has, c)) found[c < FirstThing ? 0 : c < FirstRoom ? 1 : 2] = c;
        return found;
    }

    /// <summary>Ways the cards may lie that fit all a player knows, drawn at random: for each card its holder, or N for the answer.</summary>
    public List<int[]> Samples(int me, Random rng, int want, int tries)
    {
        var has = Deduced(me);
        var list = new List<int[]>();
        var known = new int[AllCards];
        Array.Fill(known, -1);
        var room = Hand.Select(h => h.Count).ToArray();
        for (int c = 0; c < AllCards; c++)
        {
            if (Open.Contains(c)) known[c] = N + 1;
            for (int q = 0; q < N; q++) if (has[c, q] == 1) { known[c] = q; room[q]--; }
        }
        var asked = Asked.Where(a => a.Shown >= 0 && known[a.Person] != a.Shown && known[a.Thing] != a.Shown && known[a.Room] != a.Shown).ToList();
        for (int t = 0; t < tries && list.Count < want; t++)
        {
            var way = (int[])known.Clone();
            foreach (var (first, count) in new[] { (0, People), (FirstThing, Things), (FirstRoom, RoomCount) })
            {
                var may = Enumerable.Range(first, count).Where(c => known[c] < 0).ToList();
                var sure = may.Where(c => Nobody(has, c)).ToList();
                way[sure.Count > 0 ? sure[0] : may[rng.Next(may.Count)]] = N;
            }
            var left = (int[])room.Clone();
            // Those that fewest can hold are placed first.
            bool fits = true;
            foreach (int c in Mix([.. Enumerable.Range(0, AllCards).Where(c => way[c] < 0)], rng).OrderBy(c => Enumerable.Range(0, N).Count(q => has[c, q] == 0)))
            {
                int all = 0;
                for (int q = 0; q < N; q++) if (has[c, q] == 0) all += left[q];
                if (all == 0) { fits = false; break; }
                int k = rng.Next(all);
                for (int q = 0; q < N; q++) if (has[c, q] == 0 && (k -= left[q]) < 0) { way[c] = q; left[q]--; break; }
            }
            if (fits && asked.TrueForAll(a => way[a.Person] == a.Shown || way[a.Thing] == a.Shown || way[a.Room] == a.Shown)) list.Add(way);
        }
        return list;
    }

    // ── The computer ────────────────────────────────────────────────

    /// <summary>What a player does. Level 0 keeps notes but asks and wanders much as it pleases, 1 also asks about what it doesn't know, 2 works out all that follows and asks what tells it most.</summary>
    public Move Pick(Random rng, int level)
    {
        int me = Actor;
        if (Now == Phase.Show)
        {
            // Rather a card this player has shown them before; the room last, since they can come back to it.
            return new(Kind.Show, CanShow(me).MinBy(c => (Seen[Turn, c] == me + 1 ? 0 : level < 2 ? 2 : Asked.Any(a => a.Shown == me && (a.Person == c || a.Thing == c || a.Room == c)) ? 1 : 2, rng.Next())));
        }
        var has = level < 2 ? Plain(me, level > 0) : Deduced(me);
        var sure = Settled(has);
        if (level < 2) for (int part = 0; part < 3; part++) if (sure[part] < 0)
        {
            var (first, count) = Group(part * 6);
            var free = Enumerable.Range(first, count).Where(c => !Held(has, c)).ToList();
            if (free.Count == 1) sure[part] = free[0];
        }
        if (Now is Phase.Start or Phase.Done && sure.All(c => c >= 0)) return new(Kind.Accuse, sure[0], sure[1], sure[2]);
        var ways = level == 2 ? Samples(me, rng, 160, 4000) : [];
        if (ways.Count < 25) ways = [];
        // When it is nearly certain it takes the risk.
        if (ways.Count > 0 && Now is Phase.Start or Phase.Done && Likeliest(ways) is var (guess, share) && share >= 0.9) return guess;
        switch (Now)
        {
            case Phase.Start:
            {
                double here = Moved[me] ? BestAsk(RoomNow).Worth : -1, there = RoomNow >= 0 && PassageFrom(RoomNow) is var p and >= 0 ? BestAsk(p).Worth : -1;
                double walk = Goal(7.0).Worth;
                if (here >= 0 && here >= there && here >= walk * 0.8) return new(Kind.Stay);
                if (there >= 0 && there >= walk * 0.8) return new(Kind.Passage);
                return new(Kind.Roll);
            }
            case Phase.Walk:
            {
                var reach = Reach(Place[me], DieA + DieB);
                var goal = Goal(DieA + DieB);
                if (reach.ContainsKey(RoomSpot[goal.Room])) return new(Kind.Walk, RoomSpot[goal.Room]);
                // As near to it as the dice allow.
                return new(Kind.Walk, reach.Keys.MinBy(x => (RoomOf(x) >= 0 ? 0 : Reach(x, 99, true).GetValueOrDefault(RoomSpot[goal.Room], 99), rng.Next())));
            }
            case Phase.Ask: return BestAsk(RoomNow).Ask;
            default: return new(Kind.End);
        }

        // The room to make for, by what a question there tells against the turns it takes.
        (int Room, double Worth) Goal(double pace)
        {
            var far = Reach(Place[me], 99, true);
            var best = (Room: 0, Worth: -1.0);
            for (int r = 0; r < RoomCount; r++)
            {
                if (r == RoomNow || !far.TryGetValue(RoomSpot[r], out int d)) continue;
                double worth = BestAsk(r).Worth / Math.Max(1, Math.Ceiling(d / pace) * 0.7 + 0.3) + rng.NextDouble() * 0.01;
                if (worth > best.Worth) best = (r, worth);
            }
            return best;
        }

        (Move Ask, double Worth) BestAsk(int room)
        {
            var best = (Ask: new Move(Kind.Ask, 0, FirstThing), Worth: -1.0);
            for (int a = 0; a < People; a++) for (int b = FirstThing; b < FirstRoom; b++)
            {
                double worth = ways.Count > 0 ? Told(ways, me, a, b, FirstRoom + room) : Doubt(a, 0) + Doubt(b, 1) + Doubt(FirstRoom + room, 2);
                worth += rng.NextDouble() * (level == 0 ? 3 : 0.05);
                if (worth > best.Worth) best = (new(Kind.Ask, a, b), worth);
            }
            return best;
        }

        // How much there is to learn about a card. One that somebody else holds is worse than nothing, since they may show it again;
        // one's own is a good blind for the rest.
        double Doubt(int c, int part) => Held(has, c) ? has[c, me] == 1 && sure[part] < 0 ? 0.25 : has[c, me] == 1 ? 0.3 : -0.6 : sure[part] == c ? 0.3 : 1;
    }

    private (Move Guess, double Share) Likeliest(List<int[]> ways)
    {
        var top = ways.Select(w => (Array.IndexOf(w, N, 0), Array.IndexOf(w, N, FirstThing), Array.IndexOf(w, N, FirstRoom))).GroupBy(x => x).MaxBy(x => x.Count())!;
        return (new(Kind.Accuse, top.Key.Item1, top.Key.Item2, top.Key.Item3), top.Count() / (double)ways.Count);
    }

    /// <summary>How much a question is expected to tell about the answer, in bits, over ways the cards may lie.</summary>
    private double Told(List<int[]> ways, int me, int a, int b, int c)
    {
        // What the player would see: who shows, and which card (each that they could, equally likely).
        var seen = new Dictionary<int, Dictionary<int, double>>();
        foreach (var w in ways)
        {
            int answer = Array.IndexOf(w, N, 0) * 1000 + Array.IndexOf(w, N, FirstThing) * 40 + Array.IndexOf(w, N, FirstRoom);
            int by = -1;
            for (int k = 1; k < N && by < 0; k++) { int q = (me + k) % N; if (w[a] == q || w[b] == q || w[c] == q) by = q; }
            if (by < 0) { Add(-1, answer, 1); continue; }
            int[] cards = [.. new[] { a, b, c }.Where(x => w[x] == by)];
            foreach (int x in cards) Add(by * 100 + x, answer, 1.0 / cards.Length);
        }
        double bits = 0, all = ways.Count;
        var before = new Dictionary<int, double>();
        foreach (var outcome in seen.Values) foreach (var (answer, v) in outcome) before[answer] = before.GetValueOrDefault(answer) + v;
        foreach (var outcome in seen.Values)
        {
            bits += outcome.Values.Sum() / all * Bits(outcome);
        }
        return Math.Max(0, Bits(before) - bits);

        static double Bits(Dictionary<int, double> chances)
        {
            double sum = chances.Values.Sum(), h = 0;
            foreach (double v in chances.Values) h -= v / sum * Math.Log2(v / sum);
            return h;
        }

        void Add(int key, int answer, double v)
        {
            if (!seen.TryGetValue(key, out var d)) seen[key] = d = [];
            d[answer] = d.GetValueOrDefault(answer) + v;
        }
    }
}
