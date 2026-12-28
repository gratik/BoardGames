using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

// Town cells use the first eight columns. Low two bits count fires, then station,
// then one bit per crew member. The two packs and shuffle state stay server-side.
public sealed partial class FirebreakRules(Random random) : TableGame(random)
{
    public FirebreakRules() : this(new Random()) { }
    public override GameType Type => GameType.Firebreak;
    public const int Size = 18;
    protected override int GridSize => Size;
    protected override string DealLabel => "Call the crew";
    public override int Columns(int size) => 8;
    public override int Rows(int size) => 6;
    public override bool HidesInformation => true;
    public override bool IsSecret(int cell) => cell is >= Deck and <= Seed;

    // The original 90,000 deal codes remain unlimited. Leave room for the
    // destination and the +1 in TableGame's signed 32-bit move encoding.
    internal const int LimitedDeal = DealFrom + Seeds;
    private const int StationLimit = 179;
    protected override int DealMove() => LimitedDeal + Random.Next(24_000);
    protected override bool IsDeal(int from) => base.IsDeal(from) || from is >= LimitedDeal and < LimitedDeal + 24_000;
    protected override void StartDeal(Board board, int from)
    {
        if (from < LimitedDeal) base.StartDeal(board, from);
        else
        {
            board.SetCount(StationLimit, 6);
            Deal(board, new Random(from - LimitedDeal));
        }
    }

    internal static int? StationsLeft(Board b) => b.GetCount(StationLimit) == 0 ? null :
        b.GetCount(StationLimit) - Towns.Count(t => (b.GetCount(t) & 4) != 0);

    private const int Hand = 108, Roles = 162, Captain = 167, Actions = 168, Draws = 169,
        Spread = 170, Level = 171, Flares = 172, Plans = 173, Left = 174, Threats = 175,
        Cause = 176, Charter = 177, Deck = 200, Threat = 260, Seed = 308;
    private const int Direct = 400, Launch = 401, Shuttle = 402, Build = 403, Douse = 404,
        End = 405, Draw = 406, Burn = 407, Drop = 408, Event = 409, Cancel = 410,
        Give = 420, Take = 430, PlanSet = 500;
    private const int Link = 0, Survey = 1, Pump = 2, Works = 3, Scout = 4;
    private static readonly string[] Jobs = ["Link rider", "Survey lead", "Pump chief", "Works lead", "Trail scout"];
    private static readonly string[] Regions = ["Fen peat", "Ridge pine", "Vale grass", "Cape scrub"];
    private static readonly string[] Events = ["Cloudburst", "Night dew", "Relief shift", "Field shed", "Bucket run"];
    private static readonly string[] Names = ("Orrel Keld Venn Mallow Torva Skerr Hurn Rusk " +
        "Weyle Darn Sedge Brin Crag Fell Pika Knoll " +
        "Lume Moss Eider Rill Tarn Lark Spur Cairn " +
        "Rye Wisp Glen Flax Silt Dun Shell Drift " +
        "Pale Hay Oat Wren Dune Hake Gull Foam " +
        "Mere Sloe Dell Bee Cove Salt Kelp Shoal").Split(' ');
    private static readonly int[] Towns = Enumerable.Range(0, 48).Select(i => i / 8 * Size + i % 8).ToArray();
    private static readonly int[] Rates = [2, 2, 2, 3, 3, 4, 4];
    private static int Region(int i) => i / 24 * 2 + i % 8 / 4;
    private static string Card(int i) => i < 48 ? $"{Names[i]} ({Regions[Region(i)]})" : Events[i - 48];
    internal const string RoadList = "0-1 0-8 1-2 1-9 2-3 2-10 3-11 8-9 8-16 9-10 9-17 10-11 10-19 11-19 16-17 17-18 18-19 18-10 11-12 19-20 4-5 4-12 5-6 5-13 6-7 6-13 7-15 12-13 12-20 13-14 13-21 14-15 14-22 15-23 20-21 21-22 22-23 17-25 19-27 22-30 24-25 24-32 25-26 25-34 26-27 27-35 32-33 32-40 33-34 33-41 34-35 34-42 35-43 40-41 41-42 42-43 35-36 43-44 28-29 28-36 29-30 29-37 30-31 30-38 31-39 36-37 36-44 37-38 37-45 38-39 38-47 39-47 44-45 45-46 46-47";
    private static readonly int[][] Links = BuildRoads();
    private static readonly int[][] Miles = Enumerable.Range(0,48).Select(Distances).ToArray();
    private static int[][] BuildRoads()
    {
        var roads = Enumerable.Range(0,48).Select(_ => new List<int>()).ToArray();
        foreach (string edge in RoadList.Split(' '))
        {
            var ends = edge.Split('-').Select(int.Parse).ToArray();
            roads[ends[0]].Add(ends[1]);
            roads[ends[1]].Add(ends[0]);
        }
        return roads.Select(row => row.ToArray()).ToArray();
    }

    private static int[] Distances(int start)
    {
        var miles = Enumerable.Repeat(int.MaxValue,48).ToArray();
        miles[start] = 0;
        Queue<int> queue = new();
        queue.Enqueue(start);
        while (queue.TryDequeue(out int i))
            foreach (int j in Links[i])
                if (miles[j] == int.MaxValue)
                {
                    miles[j] = miles[i] + 1;
                    queue.Enqueue(j);
                }
        return miles;
    }

    internal static int Distance(int a, int b) => Miles[a][b];
    private static IEnumerable<int> Roads(int i) => Links[i];
    public static string Connections(int i) => $"{Names[i]} — {string.Join(", ", Roads(i).Select(j => Names[j]))}";
    private static int Flag(Player p) => 4 << (int)p;
    private static int At(Board b, Player p) => Array.FindIndex(Towns, t => (b.GetCount(t) & Flag(p)) != 0);
    private static int Fire(Board b, int i) => b.GetCount(Towns[i]) & 3;
    private static bool Base(Board b, int i) => (b.GetCount(Towns[i]) & 4) != 0;
    private static bool Planned(Board b, int r) => (b.GetCount(Plans) & (1 << r)) != 0;
    private static int Total(Board b, int r) => Enumerable.Range(0, 48).Where(i => Region(i) == r).Sum(i => Fire(b, i));
    private static int Job(Board b, Player p) => b.GetCount(Roles + (int)p);
    private static int Need(Board b, Player p) => Job(b, p) == Survey ? 4 : 5;
    private static int[] Cards(Board b, Player p) => Enumerable.Range(0, 53).Where(i => b[Hand + i] == p).ToArray();
    private static void Add(Board b, int cell, int delta) => b.SetCount(cell, b.GetCount(cell) + delta);
    private static void Hold(Board b, int card, Player p) => b.MakeMove(Hand + card, p, PieceType.None);

    protected override void LayOut(Board b)
    {
        foreach (int t in Towns) b.MakeMove(t, Player.X, PieceType.Mark);
    }

    protected override void Deal(Board b, Random rng)
    {
        var crew = Everyone(b);
        var jobs = Shuffled(4, rng).Select(j => j + 1).Take(crew.Count - 1).Append(Link).OrderBy(_ => rng.Next()).ToArray();
        var pack = Shuffled(53, rng);
        int first = 0;
        foreach (var p in crew)
        {
            Add(b, Towns[19], Flag(p));
            b.SetCount(Roles + (int)p, jobs[(int)p - 1]);
            for (int k = 0; k < 6 - crew.Count; k++) Hold(b, pack[first++], p);
        }
        Add(b, Towns[19], 4);
        int piles = 4 + Math.Clamp(b.Variant, 0, 2), n = 0;
        for (int k = piles; k > 0; k--)
        {
            int length = (pack.Length - first + k - 1) / k;
            foreach (int j in Shuffled(length + 1, rng))
                b.SetCount(Deck + n++, j == length ? 53 : pack[first + j]);
            first += length;
        }
        b.SetCount(Left, n);
        b.SetCount(Seed, rng.Next());
        var threats = Shuffled(48, rng);
        for (int i = 0; i < 48; i++)
        {
            b.SetCount(Threat + i, threats[i]);
            if (i >= 39) Add(b, Towns[threats[i]], 1 + (i - 39) / 3);
        }
        b.SetCount(Threats, 39);
        Start(b, Player.X);
    }

    private static void Start(Board b, Player p)
    {
        SetTurn(b, p);
        b.SetCount(Captain, (int)p);
        b.SetCount(Actions, 4);
        b.SetCount(Draws, 2);
    }

    internal const int TimeoutMove = 412 * 10000;
    internal static void Timeout(Board b) => Lose(b, 4);

    private static void Lose(Board b, int cause)
    {
        b.SetCount(Cause, cause);
        Finish(b);
    }

    private static void Ignite(Board b, int i, HashSet<int> chain)
    {
        int r = Region(i);
        if (StageOf(b) == Stage.Over || chain.Contains(i)) return;
        int used = Total(b, r);
        if (used == 0 && Planned(b, r)) return;
        if (Fire(b, i) < 3)
        {
            if (used == 24) Lose(b, 2);
            else Add(b, Towns[i], 1);
            return;
        }
        chain.Add(i);
        Add(b, Flares, 1);
        if (b.GetCount(Flares) == 8) Lose(b, 1);
        else foreach (int j in Roads(i)) Ignite(b, j, chain);
    }

    // The top is at the high end of the live prefix. Its suffix is the discard pile.
    private static void Escalate(Board b)
    {
        Add(b, Level, 1);
        int bottom = b.GetCount(Threat);
        HashSet<int> chain = [];
        for (int i = 0; i < 3; i++) Ignite(b, bottom, chain);
        int live = b.GetCount(Threats);
        var rng = new Random(b.GetCount(Seed));
        var discards = Enumerable.Range(live, 48 - live).Select(i => b.GetCount(Threat + i)).Append(bottom).ToArray();
        for (int i = 1; i < live; i++) b.SetCount(Threat + i - 1, b.GetCount(Threat + i));
        foreach (int i in Shuffled(discards.Length, rng)) b.SetCount(Threat + live++ - 1, discards[i]);
        b.SetCount(Seed, rng.Next());
        b.SetCount(Threats, 48);
    }

    private static int Slot(Player p, int k) => ((int)p - 1) * Size + 8 + k;
    protected override void RefreshTable(Board b)
    {
        Set(b, 178, Player.X, PieceType.Mark, 1);
        foreach (var p in Everyone(b))
        {
            b.MakeMove(Roles + (int)p, p, PieceType.Mark);
            var cards = Cards(b,p);
            for (int k = 0; k < 8; k++)
                Set(b, Slot(p,k), p, PieceType.Mark, k < cards.Length ? cards[k] + 1 : 0);
        }
    }

    protected override void AddMoves(Board b, Player p, List<(int From, int To)> into)
    {
        if (b.GetCount(Actions) == 0 || Cards(b, p).Length > 7) return;
        int here = At(b, p);
        if (b.GetCount(Charter) == 0)
            foreach (var (k,card) in Cards(b,p).Index())
                if (card < 48 && card != here) into.Add((-1, Slot(p,k)));
        for (int i = 0; i < 48; i++)
            if (i != here && (b.GetCount(Charter) != 0 || Distance(i, here) <= (Job(b, p) == Scout ? 2 : 1)))
                into.Add((-1, Towns[i]));
    }

    // A targeted event is a single move, even when played out of turn.
    // The low two digits cannot hold both card and town, so reserve 1000 onward.
    // A relocation saves both towns in one move. Only Field shed can move a station as an event.
    internal const int Relocate = 2000;
    private static int Source(int to) => (to - Relocate) / 48;
    internal static int SourceCell(int to) => Towns[Source(to)];
    private static int EventCard(int to) => to >= Relocate ? 51 : to < 1000 ? to : 48 + (to - 1000) / 48;
    internal static int Target(int to) => to >= Relocate ? (to - Relocate) % 48 : (to - 1000) % 48;
    internal static Player EventHolder(Board b, int from, int to) =>
        from == Event && EventCard(to) is >= 48 and < 53 ? b[Hand + EventCard(to)] : Player.None;

    protected override IEnumerable<GameAction> Buttons(Board b, Player p)
    {
        int here = At(b, p);
        var cards = Cards(b, p);
        bool full = StationsLeft(b) == 0;
        IEnumerable<GameAction> Relocations(string title, int from, int target)
        {
            for (int i = 0; i < 48; i++)
                if (Base(b, i))
                    yield return new($"{title} → {Names[target]} → from {Names[i]}", from, Relocate + i * 48 + target);
        }
        foreach (var q in Everyone(b))
            foreach (int c in Cards(b, q).Where(c => c >= 48))
            {
                string title = $"{Jobs[Job(b, q)]} · {Card(c)}";
                if (c is 50 or 52) yield return new(title, Event, c);
                else for (int i = 0; i < 48; i++)
                    if (c != 51 || !Base(b,i))
                    {
                        if (c == 51 && full)
                        {
                            foreach (var move in Relocations(title, Event, i)) yield return move;
                        }
                        else yield return new($"{title} → {Names[i]}", Event, 1000 + (c - 48) * 48 + i);
                    }
            }
        if (cards.Length > 7)
        {
            foreach (int c in cards) yield return new($"Discard {Card(c)}", Drop, c);
            yield break;
        }
        if (b.GetCount(Charter) != 0) { yield return new("Cancel flight", Cancel, here); yield break; }
        if (b.GetCount(Actions) == 0)
        {
            yield return b.GetCount(Draws) > 0 ? new("Draw crew card", Draw, 0, true) : new("Reveal threat", Burn, 0, true);
            yield break;
        }
        if (Fire(b, here) > 0) yield return new($"Douse {Names[here]}", Douse, here, true);
        if (!Base(b, here) && (cards.Contains(here) || Job(b, p) == Works))
        {
            if (full)
            {
                foreach (var move in Relocations("Move station", Build, here)) yield return move;
            }
            else yield return new("Build station", Build, here);
        }
        if (cards.Contains(here)) yield return new("Charter · choose a town", Launch, here);
        foreach (int c in cards.Where(c => c < 48 && c != here)) yield return new($"Fly to {Card(c)}", Direct, c);
        if (Base(b, here))
        {
            for (int i = 0; i < 48; i++)
                if (i != here && Base(b, i)) yield return new($"Shuttle to {Names[i]}", Shuttle, i);
            foreach (var group in cards.Where(c => c < 48 && !Planned(b, Region(c))).GroupBy(Region))
            {
                int[] set = group.ToArray();
                for (int mask = 1; mask < 1 << set.Length; mask++)
                {
                    var chosen = Selected(set, mask);
                    if (chosen.Length == Need(b, p))
                        yield return new($"Plan {Regions[group.Key]} · {string.Join(", ", chosen.Select(i => Names[i]))}", PlanSet + mask, group.Key, true);
                }
            }
        }
        foreach (var q in Everyone(b).Where(q => q != p && At(b, q) == here))
        {
            bool link = Job(b, p) == Link || Job(b, q) == Link;
            foreach (int c in cards.Where(c => c < 48 && (link || c == here)))
                yield return new($"Give {Card(c)} to {Jobs[Job(b, q)]}", Give + (int)q, c);
            foreach (int c in Cards(b, q).Where(c => c < 48 && (link || c == here)))
                yield return new($"Take {Card(c)} from {Jobs[Job(b, q)]}", Take + (int)q, c);
        }
        yield return new("End actions", End, 0);
    }

    private static int[] Selected(int[] set, int mask) => set.Where((_, i) => (mask & (1 << i)) != 0).ToArray();

    protected override void Play(Board b, int from, int to, Player p)
    {
        int here = At(b, p);
        if (from is Build or Event && to >= Relocate) Add(b, SourceCell(to), -4);
        if (from == -1 && to % Size >= 8)
        {
            from = Direct;
            to = Cards(b,p)[to % Size - 8];
        }
        switch (from)
        {
            case Launch: b.SetCount(Charter, 1); return;
            case Cancel: b.SetCount(Charter, 0); return;
            case Event:
                int target = Target(to);
                int eventCard = EventCard(to);
                b.UndoMove(Hand + eventCard);
                switch (eventCard)
                {
                    case 48: Add(b, Towns[target], -Fire(b, target)); break;
                    case 49: foreach (int i in Roads(target).Append(target)) if (Fire(b, i) > 0) Add(b, Towns[i], -1); break;
                    case 50: Add(b, Actions, 2); break;
                    case 51: Add(b, Towns[target], 4); break;
                    case 52: foreach (int i in Enumerable.Range(0, 48).Where(i => Fire(b, i) == 3)) Add(b, Towns[i], -1); break;
                }
                break;
            case Drop: b.UndoMove(Hand + to); break;
            case Draw:
                if (b.GetCount(Left) == 0) { Lose(b, 3); return; }
                Add(b, Left, -1);
                int c = b.GetCount(Deck + b.GetCount(Left));
                if (c == 53) Escalate(b);
                else Hold(b, c, p);
                Add(b, Draws, -1);
                if (b.GetCount(Draws) == 0) b.SetCount(Spread, Rates[b.GetCount(Level)]);
                break;
            case Burn:
                Add(b, Threats, -1);
                Ignite(b, b.GetCount(Threat + b.GetCount(Threats)), []);
                Add(b, Spread, -1);
                if (b.GetCount(Spread) == 0 && StageOf(b) != Stage.Over) Start(b, After(b, p));
                return;
            case End: b.SetCount(Actions, 0); return;
            default:
                Add(b, Actions, -1);
                switch (from)
                {
                    case -1: case Direct: case Shuttle:
                        if (from == Direct) b.UndoMove(Hand + to);
                        if (b.GetCount(Charter) != 0) b.UndoMove(Hand + here);
                        b.SetCount(Charter, 0);
                        Add(b, Towns[here], -Flag(p));
                        Add(b, from == -1 ? to : Towns[to], Flag(p));
                        break;
                    case Build:
                        if (Job(b, p) != Works) b.UndoMove(Hand + here);
                        Add(b, Towns[here], 4);
                        break;
                    case Douse:
                        Add(b, Towns[here], Planned(b, Region(here)) || Job(b, p) == Pump ? -Fire(b, here) : -1);
                        break;
                    case >= PlanSet:
                        foreach (int i in Selected(Cards(b, p).Where(i => i < 48 && Region(i) == to).ToArray(), from - PlanSet))
                            b.UndoMove(Hand + i);
                        Add(b, Plans, 1 << to);
                        if (b.GetCount(Plans) == 15) Finish(b);
                        break;
                    default: Hold(b, to, from >= Take ? p : (Player)(from - Give)); break;
                }
                break;
        }
        var excess = Everyone(b).FirstOrDefault(q => Cards(b, q).Length > 7);
        SetTurn(b, excess == Player.None ? (Player)b.GetCount(Captain) : excess);
    }

    public override GameResult CheckResult(Board board, Player playerToMove = Player.None) =>
        !IsValidBoard(board) || StageOf(board) != Stage.Over ? GameResult.InProgress :
        board.GetCount(Plans) == 15 ? GameResult.SharedWin : GameResult.SharedLoss;

    public override string? DescribeResult(Board board, Func<Player, string> name) => CheckResult(board) == GameResult.InProgress ? null :
        board.GetCount(Cause) switch { 1 => "Eight flare-ups.", 2 => "Fire supply exhausted.", 3 => "No crew cards left.", 4 => "Out of time", _ => "All four plans found!" };

    public override int ScoreOf(Board board, Player player) => System.Numerics.BitOperations.PopCount((uint)board.GetCount(Plans));
    public override int HeuristicEvaluate(Board board, Player maximizer) => !IsValidBoard(board) ? 0 :
        ScoreOf(board, maximizer) * 100 - board.GetCount(Flares) * 10 - Towns.Sum(t => board.GetCount(t) & 3);

    public override string? Describe(Board before, Board after, int from, int to, Player mover) => from switch
    {
        >= DealFrom => DealLabel,
        TimeoutMove / 10000 - 1 => "Out of time",
        -1 when to % Size >= 8 => $"Fly to {Card(Cards(before,mover)[to % Size - 8])}",
        -1 => $"To {Names[Array.IndexOf(Towns, to)]}",
        Build or Event when to >= Relocate => $"{(from == Event ? "Field shed" : "Station")} from {Names[Source(to)]} to {Names[Target(to)]}",
        Draw => after.GetCount(Cause) == 3 ? "Empty pack" : after.GetCount(Level) > before.GetCount(Level) ? "Escalation" :
            $"Drew {Card(Cards(after, mover).Except(Cards(before, mover)).First())}",
        Burn => $"Threat at {Names[after.GetCount(Threat + after.GetCount(Threats))]}",
        _ => Buttons(before, mover).First(a => a.From == from && a.To == to).Label
    };

    protected override string Hint(Board b, Player p, Func<Player, string> name)
    {
        string state = Cards(b, p).Length > 7 ? "Reduce your hand to seven" : b.GetCount(Charter) != 0 ? "Choose any destination" :
            b.GetCount(Actions) > 0 ? $"{Counted.Of(b.GetCount(Actions), "action")} · follow a road or tap a card" :
            b.GetCount(Draws) > 0 ? $"Draw {b.GetCount(Draws)}" : $"{Counted.Of(b.GetCount(Spread), "threat")} left";
        if (b.GetCount(Actions) > 0 && b.GetCount(Charter) == 0 && Cards(b,p).Length <= 7)
            return $"{state}. Roads to {string.Join(", ", Roads(At(b,p)).Select(i => Names[i]))}.";
        return state;
    }

    public string Report(Board b, Func<Player,string> name)
    {
        if (StageOf(b) == Stage.Undealt) return "Call the crew to begin.";
        var hands = Everyone(b).Select(q => $"{(int)q} {name(q)} · {Jobs[Job(b,q)]} at {Names[At(b,q)]}: {string.Join(", ", Cards(b,q).Select(Card))}");
        var plans = Regions.Select((s,r) => $"{s} {Total(b,r)}/24{(Planned(b,r) ? Total(b,r) == 0 ? " out" : " ✓" : "")}");
        return $"Threats {b.GetCount(Threats)} · flares {b.GetCount(Flares)}/8 · rate {Rates[b.GetCount(Level)]} · deck {b.GetCount(Left)} · {string.Join(" · ", plans)}.\n{string.Join("\n", hands)}";
    }

    private static string Tile(int cell, int n)
    {
        int i = Array.IndexOf(Towns, cell);
        if (i < 0) return "";
        string crew = string.Concat(Enumerable.Range(1, 4).Where(k => (n & (4 << k)) != 0));
        return $"{Names[i]}\n{(n & 3)}{((n & 4) != 0 ? "⌂" : "")} {crew}".TrimEnd();
    }
    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible) =>
        Array.IndexOf(Towns, cell) is var i && i >= 0
            ? $"{Names[i]}, {Regions[Region(i)]}, {count & 3} fires, roads to {string.Join(", ", Roads(i).Select(j => Names[j]))}" + ((count & 4) != 0 ? ", station" : "")
              + string.Concat(Enumerable.Range(1, 4).Where(k => (count & (4 << k)) != 0).Select(k => $", crew {k}"))
            : "";
    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible) =>
        (Tile(cell, count), $"fire-town fire-region-{Region(Array.IndexOf(Towns, cell))}");
}
