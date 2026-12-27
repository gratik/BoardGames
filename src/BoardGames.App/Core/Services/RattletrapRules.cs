using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using static BoardGames.App.Core.Services.RattletrapPhysics;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Rattletrap: mice after cheese under a wall of planks, springs and windmills, for 2 to 4, in the manner of Mouse
/// Trap but with nothing left to a die. On your turn you run your mouse up to three spaces, then either tinker with
/// the wall (fit a part or turn one round) or, once it is wound up, let a marble go at the top. The marble falls by
/// real physics (<see cref="RattletrapPhysics"/>), and the cup it lands in brings a cage down on the space below.
/// <para>
/// 20×20 grid. Row 0: the floor, the count being the cheese there: the left hole, nine spaces and the right hole.
/// Row 1: the mice (where + 20 × what each carries). Row 2: the larders. Row 4: the wall's 18 places (kind × 10 + how
/// it is turned). Row 5: three spare parts, then the nine hatches. Row 6: the bookkeeping. Rows 7 and 8: the wall
/// and the mice as they were when the last marble was let go, for the board to replay the run from.
/// </para>
/// </summary>
public sealed class RattletrapRules(Random random) : TableGame(random)
{
    public RattletrapRules() : this(new Random()) { }

    public const int Size = 20, Spaces = 9, RightHole = Spaces + 1, Stride = 3, Tools = 3, RoundLimit = 40;
    public const int MiceCells = Size, LarderCells = 2 * Size, WallCells = 4 * Size, ToolCells = 5 * Size, HatchCells = ToolCells + 5, Info = 6 * Size;
    public const int PickedCell = Info, AimCell = Info + 1, WoundCell = Info + 2, SeedCell = Info + 3, RunsCell = Info + 4, DropCell = Info + 5,
        PhaseCell = Info + 6, CaughtCell = Info + 7, CupsCell = Info + 8, TurnPartCell = Info + 9, TurnsCell = Info + 10, BellsCell = Info + 11, TakenCell = Info + 12;
    public const int RanWall = 7 * Size, RanMice = 8 * Size;
    public const int TurnFrom = 5_000, LetGoFrom = 6_000, Dead = 10; // the hand gives 0 to 20: 10 is dead on the mark
    /// <summary>How far one notch off the mark moves the marble, in thousandths of a cup.</summary>
    public const int Notch = 20;

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] Variants = ["First to 20", "Quick raid: first to 10", "Crowded wall: first to 20"];
    private static readonly int[] StartingCheese = [1, 1, 2, 2, 3, 2, 2, 1, 1];
    // What comes out of the box of parts: more planks than anything, as they steer best.
    private static readonly Part[] Box = [Part.Plank, Part.Plank, Part.Plank, Part.Seesaw, Part.Spring, Part.Windmill, Part.Mallet, Part.Spare, Part.Bell];

    public override GameType Type => GameType.Rattletrap;
    protected override int GridSize => Size;
    protected override string DealLabel => "Build the wall";

    // ── Reading the table ───────────────────────────────────────────

    public static int Target(Board board) => board.Variant == 1 ? 10 : 20;
    /// <summary>How many tinkers wind the wall up: one for each player, so that the first shot goes round.</summary>
    public int Needed(Board board) => PlayersIn(board);
    public static int MouseCell(Player p) => MiceCells + (int)p - 1;
    public static int LarderCell(Player p) => LarderCells + (int)p - 1;
    public static int At(Board board, Player p) => board.GetCount(MouseCell(p)) % 20;
    public static int Carries(Board board, Player p) => board.GetCount(MouseCell(p)) / 20;
    private static void PutMouse(Board board, Player p, int at, int carries) => Set(board, MouseCell(p), p, PieceType.Pawn, at + 20 * carries);
    private static bool IsHole(int at) => at is 0 or RightHole;
    public static bool Ready(Board board) => board.GetCount(WoundCell) >= Math.Clamp(board.Players, 2, 4);
    private static bool Running(Board board) => board.GetCount(PhaseCell) == 0;
    public static int[] WallOf(Board board) => [.. Enumerable.Range(0, Places).Select(p => board.GetCount(WallCells + p))];
    public static bool Turns(int code) => (Part)(code / 10) is Part.Plank or Part.Seesaw or Part.Mallet;
    private static int Turned(int code) => code / 10 * 10 + 1 - code % 10;

    private static void SetPart(Board board, int cell, int code)
    {
        if (code == 0) board.UndoMove(cell); else Set(board, cell, Player.None, PieceType.Rook, code);
    }

    private static void SetCheese(Board board, int space, int n)
    {
        if (n == 0) board.UndoMove(space); else Set(board, space, Player.None, PieceType.Queen, n);
    }

    /// <summary>Marks the hatch the marble hangs over (none for -1).</summary>
    private static void Aim(Board board, int hatch)
    {
        if (hatch < 0) board.UndoMove(AimCell); else Set(board, AimCell, Player.None, PieceType.Bishop, hatch + 1);
    }

    /// <summary>The next number below n from the game's own stream, which starts from the deal's seed: the same game replays the same.</summary>
    private static int Next(Board board, int n)
    {
        long s = (board.GetCount(SeedCell) * 48271L + 11) % 2147483647;
        board.SetCount(SeedCell, (int)s);
        return (int)(s / 64 % n);
    }

    /// <summary>Where a mouse may go: up to three spaces either way, or stay. The two holes are joined behind the skirting board.</summary>
    public static IEnumerable<int> Reach(int at)
    {
        for (int to = 0; to <= RightHole; to++)
            if (Math.Abs(to - at) <= Stride || at == 0 && to >= RightHole - Stride || at == RightHole && to <= Stride) yield return to;
    }

    // ── The deal and the moves ──────────────────────────────────────

    protected override void LayOut(Board board)
    {
        foreach (var p in Everyone(board)) { PutMouse(board, p, 0, 0); Set(board, LarderCell(p), p, PieceType.King, 0); }
        Set(board, WoundCell, Player.None, PieceType.Knight, 0); // the clockwork that shows how far the wall is wound
    }

    private static int NewPart(Board board) => (int)Box[Next(board, Box.Length)] * 10;

    protected override void Deal(Board board, Random rng)
    {
        board.SetCount(SeedCell, rng.Next(1, 2_000_000_000));
        for (int k = 0; k < Spaces; k++) SetCheese(board, k + 1, StartingCheese[k]);
        int parts = board.Variant == 2 ? Places : Places / 2;
        foreach (int p in Shuffled(Places, rng).Take(parts))
        {
            int code = NewPart(board);
            SetPart(board, WallCells + p, code + (Turns(code) ? Next(board, 2) : code / 10 == (int)Part.Windmill ? Next(board, 6) : 0));
        }
        for (int k = 0; k < Tools; k++) SetPart(board, ToolCells + k, NewPart(board));
        SetTurn(board, (Player)(rng.Next(PlayersIn(board)) + 1));
    }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        if (Running(board))
        {
            foreach (int to in Reach(At(board, player))) into.Add((-1, to));
            return;
        }
        int picked = board.GetCount(PickedCell) - 1;
        for (int k = 0; k < Tools; k++) if (k != picked) into.Add((-1, ToolCells + k));
        for (int p = 0; p < Places; p++)
            if (picked >= 0 || Turns(board.GetCount(WallCells + p)) && board.GetCount(TurnPartCell) != p + 1) into.Add((-1, WallCells + p));
        if (Ready(board)) for (int h = 0; h < Hatches; h++) if (board.GetCount(AimCell) != h + 1) into.Add((-1, HatchCells + h));
    }

    public static readonly HandControl Hand = new("drop", "Stop the marble over the mark", "Dead on, and it falls just as the chalk line says", 0.3, 2.6, 13, "On the mark!", "A little off…");

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        if (Running(board)) { yield return new GameAction("Stay put", -1, At(board, player)); yield break; }
        if (board.GetCount(TurnPartCell) is var turn and > 0) yield return new GameAction("Turn it round", TurnFrom, WallCells + turn - 1, Primary: true, Cell: WallCells + turn - 1);
        if (board.GetCount(AimCell) is var aim and > 0) yield return new GameAction("Let the marble go", LetGoFrom, HatchCells + aim - 1, Primary: true, Cell: HatchCells + aim - 1, Hand: Hand);
    }

    protected override IEnumerable<int> SkillDestinations(Board board, Player player, int from) =>
        !Running(board) && Ready(board) && from >= LetGoFrom && from <= LetGoFrom + 2 * Dead && board.GetCount(AimCell) is var aim and > 0 ? [HatchCells + aim - 1] : [];

    protected override void Play(Board board, int from, int to, Player player)
    {
        if (Running(board)) { RunTo(board, to, player); return; }
        if (from >= LetGoFrom) { LetGo(board, to - HatchCells, from - LetGoFrom, player); return; }
        if (from == TurnFrom) { SetPart(board, to, Turned(board.GetCount(to))); Tinkered(board, player); return; }
        int picked = board.GetCount(PickedCell) - 1;
        if (to >= ToolCells)
        {
            // Picking a spare part or a hatch puts down whatever else was picked.
            board.SetCount(TurnPartCell, 0);
            board.SetCount(PickedCell, to < HatchCells ? to - ToolCells + 1 : 0);
            Aim(board, to - HatchCells);
        }
        else if (picked >= 0)
        {
            SetPart(board, to, board.GetCount(ToolCells + picked));
            SetPart(board, ToolCells + picked, NewPart(board));
            Tinkered(board, player);
        }
        else { board.SetCount(TurnPartCell, to - WallCells + 1); Aim(board, -1); }
    }

    private void RunTo(Board board, int to, Player player)
    {
        int carries = Carries(board, player);
        if (IsHole(to))
        {
            board.SetCount(LarderCell(player), ScoreOf(board, player) + carries);
            carries = 0;
        }
        else { carries += board.GetCount(to); SetCheese(board, to, 0); }
        PutMouse(board, player, to, carries);
        board.SetCount(PhaseCell, 1);
        if (ScoreOf(board, player) >= Target(board)) Finish(board);
    }

    private void Tinkered(Board board, Player player)
    {
        board.SetCount(WoundCell, Math.Min(Needed(board), board.GetCount(WoundCell) + 1));
        EndTurn(board, player);
    }

    private void EndTurn(Board board, Player player)
    {
        Aim(board, -1);
        foreach (int c in new[] { PickedCell, TurnPartCell, PhaseCell }) board.SetCount(c, 0);
        board.SetCount(TurnsCell, board.GetCount(TurnsCell) + 1);
        if (board.GetCount(TurnsCell) >= RoundLimit * PlayersIn(board)) Finish(board);
        else SetTurn(board, After(board, player));
    }

    /// <summary>Where a marble falls from when it is let go so many notches past the mark (10 is dead on), in thousandths.</summary>
    public static int DropAt(int hatch, int hand) => hatch * 1000 + 500 + (hand - Dead) * Notch;

    private void LetGo(Board board, int hatch, int hand, Player player)
    {
        var wall = WallOf(board);
        int drop = DropAt(hatch, hand);
        for (int p = 0; p < Places; p++) board.SetCount(RanWall + p, wall[p]);
        foreach (var p in Everyone(board)) board.SetCount(RanMice + (int)p - 1, board.GetCount(MouseCell(p)));
        var run = RunAll(wall, drop / 1000.0);
        for (int p = 0; p < Places; p++) if (run.Wall[p] != wall[p]) SetPart(board, WallCells + p, run.Wall[p]);

        int cups = run.Cups.Aggregate(0, (mask, cup) => mask | 1 << cup), caught = 0, taken = run.Bells;
        foreach (var p in Everyone(board))
        {
            int at = At(board, p), carries = Carries(board, p);
            if (IsHole(at) || (cups >> at - 1 & 1) == 0) continue;
            caught |= 1 << (int)p - 1;
            // Whoever let the marble go takes what a caught mouse was carrying, and one more; their own mouse just drops its cheese.
            if (p == player) SetCheese(board, at, board.GetCount(at) + carries); else taken += carries + 1;
            PutMouse(board, p, 0, 0);
        }
        board.SetCount(LarderCell(player), ScoreOf(board, player) + taken);
        // The rattling shakes two more bits of cheese off the shelf.
        for (int k = 0; k < 2; k++)
        {
            int space = 1 + Next(board, Spaces);
            SetCheese(board, space, board.GetCount(space) + 1 + Next(board, 2));
        }
        board.SetCount(DropCell, drop);
        board.SetCount(RunsCell, board.GetCount(RunsCell) + 1);
        board.SetCount(CupsCell, cups);
        board.SetCount(CaughtCell, caught);
        board.SetCount(BellsCell, run.Bells);
        board.SetCount(TakenCell, taken);
        board.SetCount(WoundCell, 0);
        EndTurn(board, player);
        if (ScoreOf(board, player) >= Target(board)) Finish(board);
    }

    /// <summary>How long the board takes to show the last marble's run: a third slower than life, and a moment to look at the cages.</summary>
    public static double LastRunSeconds(Board board) =>
        RunAll([.. Enumerable.Range(0, Places).Select(p => board.GetCount(RanWall + p))], board.GetCount(DropCell) / 1000.0).Steps * Dt * 1.35 + 1.4;

    public override int ScoreOf(Board board, Player player) => IsValidBoard(board) ? board.GetCount(LarderCell(player)) : 0;
    protected override int TieBreak(Board board, Player player) => Carries(board, player);

    // ── The computer ────────────────────────────────────────────────

    /// <summary>What each hatch does with the wall as it is: how often each cup is hit, and the bells rung.</summary>
    private sealed record Odds(double[][] Hit, double[] Bells)
    {
        /// <summary>The best anybody could do against each space.</summary>
        public double Danger(int space) => space is 0 or RightHole ? 0 : Hit.Max(h => h[space - 1]);
    }

    /// <summary>Tries every hatch a few times: dead on, then off by as much as a hand usually is.</summary>
    private static Odds Try(IReadOnlyList<int> wall, int[] notches)
    {
        var hit = new double[Hatches][];
        var bells = new double[Hatches];
        for (int h = 0; h < Hatches; h++)
        {
            hit[h] = new double[Cups];
            foreach (int off in notches)
            {
                var run = RunAll(wall, DropAt(h, Dead + off) / 1000.0);
                foreach (int cup in run.Cups.Distinct()) hit[h][cup] += 1.0 / notches.Length;
                bells[h] += (double)run.Bells / notches.Length;
            }
        }
        return new(hit, bells);
    }

    private static int[] Slips(Difficulty level) => level == Difficulty.Hard ? [0, -1, 1, -2, 2] : [0, -3, 3];

    private int AiHand(Difficulty level)
    {
        double gauss = Math.Sqrt(-2 * Math.Log(1 - Random.NextDouble())) * Math.Cos(2 * Math.PI * Random.NextDouble());
        return Math.Clamp(Dead + (int)Math.Round(gauss * SteadyHand.Spread(level) * 10), 0, 2 * Dead);
    }

    /// <summary>What letting a marble go from a hatch should bring, with our own mouse standing at <paramref name="at"/>.</summary>
    private double Worth(Board board, Player me, Odds odds, int hatch, int at, int carries)
    {
        double worth = odds.Bells[hatch];
        foreach (var p in Everyone(board))
        {
            if (p == me || IsHole(At(board, p))) continue;
            worth += odds.Hit[hatch][At(board, p) - 1] * (1.5 + 1.6 * Carries(board, p)); // theirs lost as well as ours gained
        }
        return IsHole(at) ? worth : worth - odds.Hit[hatch][at - 1] * (0.5 + carries);
    }

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        if (difficulty == Difficulty.Easy) return ChooseEasy(board, player);
        var odds = Try(WallOf(board), Slips(difficulty));
        return Running(board) ? Encode(-1, BestRun(board, player, odds, difficulty)) : Machine(board, player, odds, difficulty);
    }

    /// <summary>Easy goes for the nearest cheese, never minds the wall, and lets the marble go straight above somebody.</summary>
    private int ChooseEasy(Board board, Player player)
    {
        int at = At(board, player), carries = Carries(board, player);
        if (Running(board))
            return Encode(-1, Reach(at).MaxBy(to => (IsHole(to) ? carries >= 3 ? 9 : 0 : board.GetCount(to)) + (carries >= 3 ? 0.3 * -Math.Min(to, RightHole - to) : 0) + Random.NextDouble()));
        var others = Everyone(board).Where(p => p != player && !IsHole(At(board, p))).ToList();
        if (Ready(board) && others.Count > 0) return Shoot(board, player, At(board, others[Random.Next(others.Count)]) - 1, Difficulty.Easy);
        return Tinker(board, player, Random.Next(Tools), Random.Next(Places));
    }

    private int BestRun(Board board, Player me, Odds odds, Difficulty level)
    {
        int at = At(board, me), carries = Carries(board, me), score = ScoreOf(board, me);
        bool ready = Ready(board);
        // Whether anyone gets a shot before our next turn: after a tinker of ours, the wall is wound one more by each player.
        bool exposed = board.GetCount(WoundCell) + 1 + PlayersIn(board) - 2 >= Needed(board);
        double Value(int to)
        {
            bool home = IsHole(to);
            int now = home ? 0 : carries + board.GetCount(to);
            double worth = home ? carries + (score + carries >= Target(board) ? 100 : 0) : now * 0.72 - 0.06 * now * Math.Min(to, RightHole - to);
            // Cheese within reach of here next turn is worth something too.
            worth += 0.25 * Reach(to).Where(s => !IsHole(s) && s != to).Max(s => board.GetCount(s));
            double shot = ready ? Enumerable.Range(0, Hatches).Max(h => Worth(board, me, odds, h, to, now)) : 0;
            double danger = home ? 0 : odds.Danger(to) * (0.8 + 1.5 * now);
            // Shooting now unwinds the wall, so nobody can shoot back at once.
            return worth + Math.Max(shot, exposed ? -danger * 0.8 : 0) + Random.NextDouble() * (level == Difficulty.Hard ? 0.05 : 0.8);
        }
        return Reach(at).MaxBy(Value);
    }

    private int Machine(Board board, Player me, Odds odds, Difficulty level)
    {
        int at = At(board, me), carries = Carries(board, me);
        bool exposedAfter = board.GetCount(WoundCell) + 1 + PlayersIn(board) - 2 >= Needed(board);
        double risk = exposedAfter ? odds.Danger(at) * (0.5 + carries) : 0;
        if (Ready(board))
        {
            int hatch = Enumerable.Range(0, Hatches).MaxBy(h => Worth(board, me, odds, h, at, carries));
            double worth = Worth(board, me, odds, hatch, at, carries);
            if (worth > 0.45 || worth > -risk && risk > 0.7) return Shoot(board, me, hatch, level);
        }
        // Medium tries a few changes and Hard many, each on a copy of the wall: what does it do for us and against us?
        var wall = WallOf(board);
        int[] notches = level == Difficulty.Hard ? [0, 2] : [0];
        double best = double.NegativeInfinity;
        (int Tool, int Place) pick = (0, Random.Next(Places));
        for (int k = 0; k < (level == Difficulty.Hard ? 36 : 6); k++)
        {
            int place = Random.Next(Places), tool = Random.Next(Tools + 1) - 1;
            if (tool < 0 && !Turns(wall[place])) tool = Random.Next(Tools);
            var changed = (int[])wall.Clone();
            changed[place] = tool < 0 ? Turned(wall[place]) : board.GetCount(ToolCells + tool);
            var now = Try(changed, notches);
            // A wall that hits us is bad while the others have the next shot, and one that hits them is good when it's ours.
            double value = -(exposedAfter ? 1 : 0.2) * now.Danger(at) * (0.5 + carries);
            foreach (var p in Everyone(board))
                if (p != me && !IsHole(At(board, p))) value += (exposedAfter ? 0.15 : 0.7) * now.Danger(At(board, p)) * (1 + Carries(board, p));
            value += 0.2 * now.Bells.Max() * (exposedAfter ? -1 : 1) + Random.NextDouble() * 0.05;
            if (value > best) { best = value; pick = (tool, place); }
        }
        return Tinker(board, me, pick.Tool, pick.Place);
    }

    private int Tinker(Board board, Player me, int tool, int place)
    {
        if (tool < 0) return Plan(board, me, board.GetCount(TurnPartCell) == place + 1 ? [Encode(TurnFrom, WallCells + place)] : [Encode(-1, WallCells + place), Encode(TurnFrom, WallCells + place)]);
        return Plan(board, me, board.GetCount(PickedCell) == tool + 1 ? [Encode(-1, WallCells + place)] : [Encode(-1, ToolCells + tool), Encode(-1, WallCells + place)]);
    }

    private int Shoot(Board board, Player me, int hatch, Difficulty level)
    {
        int let = Encode(LetGoFrom + AiHand(level), HatchCells + hatch);
        return Plan(board, me, board.GetCount(AimCell) == hatch + 1 ? [let] : [Encode(-1, HatchCells + hatch), let]);
    }

    // ── Words ───────────────────────────────────────────────────────

    public static string NameOf(int code) => (Part)(code / 10) switch
    {
        Part.Plank => code % 10 == 0 ? "plank sloping down to the left" : "plank sloping down to the right",
        Part.Seesaw => code % 10 == 0 ? "seesaw, left end down" : "seesaw, right end down",
        Part.Spring => "spring", Part.Windmill => "windmill", Part.Mallet => code % 10 == 0 ? "mallet leaning left" : "mallet leaning right",
        Part.Spare => "spare marble", Part.Bell => "bell", _ => "empty place",
    };
    private static string PlaceName(int p) { var (_, _, row) = PlaceAt(p); int first = row switch { 0 => 0, 1 => 4, 2 => 7, 3 => 11, _ => 14 }; return $"{(char)('A' + row)}{p - first + 1}"; }
    private static string SpaceName(int at) => at == 0 ? "the left hole" : at == RightHole ? "the right hole" : $"space {at}";
    private static string Short(int code) => NameOf(code / 10 * 10).Split(' ', ',')[0] is "spare" ? "spare marble" : NameOf(code).Split(' ', ',')[0];

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        if (Running(board))
        {
            int c = Carries(board, player);
            return "Run your mouse up to three spaces, or stay put." + (c > 0 ? $" It is carrying {c}: a hole at either end gets it safely home." : " It picks up the cheese where it stops.");
        }
        if (board.GetCount(PickedCell) > 0) return $"Click a place on the wall to fit the {Short(board.GetCount(ToolCells + board.GetCount(PickedCell) - 1))}. It replaces whatever is there.";
        if (board.GetCount(TurnPartCell) > 0) return "Click it again to turn it round, or pick something else.";
        if (board.GetCount(AimCell) > 0) return "The chalk line shows how the marble starts, if you let it go dead on the mark. Where will it end up?";
        int left = Needed(board) - board.GetCount(WoundCell);
        return left <= 0 ? "The wall is wound up! Click a hatch at the top to aim a marble, or tinker with the wall instead."
            : $"Tinker with the wall: pick a spare part and a place for it, or click a plank, seesaw or mallet to turn it. It is wound up after {left} more.";
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom) return "Built the wall";
        if (Running(before))
        {
            int cheese = IsHole(to) ? Carries(before, mover) : before.GetCount(to);
            return (to == At(before, mover) ? "Stayed put" : $"Ran to {SpaceName(to)}") + (cheese == 0 ? "" : IsHole(to) ? $" and put {cheese} in the larder" : $" for {cheese} cheese");
        }
        if (from >= LetGoFrom)
        {
            int cups = after.GetCount(CupsCell), caught = after.GetCount(CaughtCell), bells = after.GetCount(BellsCell);
            string where = string.Join(" and ", Enumerable.Range(0, Cups).Where(c => (cups >> c & 1) != 0).Select(c => c + 1));
            int n = System.Numerics.BitOperations.PopCount((uint)caught);
            string own = (caught >> (int)mover - 1 & 1) != 0 ? ", their own among them" : "";
            return $"Let a marble go: a cage fell on {where}. " + (n == 0 ? "Nobody was there" : n == 1 && own != "" ? "It caught their own mouse" : $"{n} {(n == 1 ? "mouse" : "mice")} caught{own}")
                + (bells > 0 ? $", {bells} {(bells == 1 ? "bell" : "bells")} rung" : "") + (after.GetCount(TakenCell) is var t and > 0 ? $": +{t} cheese" : "");
        }
        if (from == TurnFrom) return $"Turned the {Short(before.GetCount(to))} at {PlaceName(to - WallCells)}";
        if (to >= HatchCells) return $"Aimed from hatch {to - HatchCells + 1}";
        if (to >= ToolCells) return $"Picked up a {Short(before.GetCount(to))}";
        return before.GetCount(PickedCell) > 0 ? $"Fitted a {Short(before.GetCount(ToolCells + before.GetCount(PickedCell) - 1))} at {PlaceName(to - WallCells)}" : $"Took hold of the {Short(before.GetCount(to))} at {PlaceName(to - WallCells)}";
    }

    public override string? DescribeResult(Board board, Func<Player, string> name) => !IsValidBoard(board) || StageOf(board) != Stage.Over ? null
        : "Cheese in the larder: " + string.Join(", ", Everyone(board).Select(p => $"{name(p)} {ScoreOf(board, p)}")) + ".";

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => 18;
    public override int Rows(int size) => 6;
    public override bool IsSecret(int cell) => cell == SeedCell;
    public override bool MarksEveryChoice => true;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("🐭", false);

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        int col = cell % Size;
        switch (cell / Size)
        {
            case 0 when col <= RightHole: return char.ToUpperInvariant(SpaceName(col)[0]) + SpaceName(col)[1..] + (count > 0 ? $", {count} cheese" : "");
            case 1 when owner != Player.None: return $"Player {(int)owner}'s mouse, at {SpaceName(count % 20)}" + (count >= 20 ? $", carrying {count / 20}" : "");
            case 2 when owner != Player.None: return $"Player {(int)owner}'s larder, {count} cheese";
            case 4 when col < Places: return $"Wall {PlaceName(col)}, {NameOf(count)}";
            case 5 when col < Tools: return $"Spare part, {NameOf(count)}";
            case 5 when cell >= HatchCells && cell < HatchCells + Hatches: return $"Hatch {cell - HatchCells + 1}";
            default: return "";
        }
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        int col = cell % Size;
        string part = (Part)(count / 10) switch { Part.Plank => count % 10 == 0 ? "╱" : "╲", Part.Seesaw => count % 10 == 0 ? "⟋" : "⟍", Part.Spring => "◎", Part.Windmill => "✛", Part.Mallet => "🔨", Part.Spare => "●", Part.Bell => "🔔", _ => "·" };
        return (cell / Size) switch
        {
            0 when col <= RightHole => (col is 0 or RightHole ? "⌂" : count > 0 ? $"🧀{count}" : $"{col}", "look-tile"),
            1 when owner != Player.None => ($"🐭{count % 20}", LookOf(owner)),
            2 when owner != Player.None => ($"{count}", LookOf(owner)),
            4 when col < Places => (part, "look-tile"),
            5 when col < Tools => (part, "look-note"),
            5 when cell >= HatchCells && cell < HatchCells + Hatches => ("▼", "look-tile"),
            _ => ("", "look-off"),
        };
    }
}
