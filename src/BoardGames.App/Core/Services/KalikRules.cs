using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using static BoardGames.App.Core.Services.KalikPhysics;

namespace BoardGames.App.Core.Services;

// Columns 0 to 20 are aim points. Rows 2 to 7 hold one seat each in columns
// 22 to 24 (bean, points and successor). Pending and Used are seat masks.
// A position is stored in whole millimetres, with low values reserved for lifted beans.
public sealed partial class KalikRules(Random random) : TableGame(random), IPacedPlay, IPartnerships
{
    public KalikRules() : this(new Random()) { }
    public const int Size = 28, Hole = 94, Aim = 21, Shots = 22, Pending = 23, Used = 24,
        Last = 25, Target = 26, Force = 27, Changes = 49, Foul = 50, Start = 51, Lots = 52,
        Victories = 8 * Size + 22, GameFrom = 9 * Size + 22;
    public const int Soft = 2000, Hard = 2100;
    public static int Cell(int i) => i * Size + 22 + Size * 2;
    public static int Goal(Board b) => b.Variant switch { 1 or 5 => 10, 2 => 20, _ => 5 };
    public override GameType Type => GameType.Kalik;
    protected override int GridSize => Size;
    protected override int MostPlayers => 6;
    protected override string DealLabel => "Draw the line";
    protected override string DealHint => "Draw the line to begin.";
    private static readonly HandControl Hand = new("drop", "Let go over the mark", "Release in the middle to shoot straight.", 0.3, 2.4, 13, "Straight!", "A little wide.");
    public static int Pack(double x, double y) => 10 + (int)Math.Round(x) * 10000 + (int)Math.Round(y);
    public static Bean Read(int n) => n < 10 ? new(1000, 2300, n == 0 ? 3 : n) : new((n - 10) / 10000, (n - 10) % 10000);
    private static Bean Point(Board b, int aim) => aim % Size == 22 ? Read(b.GetCount(aim)) : new(aim % Size * 100, 2600 - aim / Size * 100);
    private static bool Opening(Board b) => b.GetCount(Pending) != 0;
    /// <summary>A match of several games: a won game is a victory, and two victories win.</summary>
    public static bool Match(Board b) => b.Variant == 6;
    public static int PointsOf(Board b, Player p) => b.GetCount(Cell((int)p - 1) + 1);
    public override int ScoreOf(Board b, Player p) =>
        Match(b) ? b.GetCount(Victories + (int)p - 1) : PointsOf(b, p);
    /// <summary>A computer waits until the bean shot before it lies still, so that the screen keeps up with the game.</summary>
    public int PauseBeforeComputer(Board b) => b.GetCount(Shots) == 0 || b.GetCount(Aim) != 0 ? 0 : b.GetCount(Force) >= Hard ? 2000 : 1700;

    protected override void LayOut(Board b)
    {
        if (Targets(b)) { SetRack(b); return; }
        Set(b, Aim, Player.None, PieceType.Mark, 0);
        b.SetCount(Pending, (1 << PlayersIn(b)) - 1);
        foreach (var p in Everyone(b))
        {
            int c = Cell((int)p - 1);
            Set(b, c, p, PieceType.Pawn, 0);
            Set(b, c + 1, p, PieceType.Mark, 0);
        }
    }
    protected override void Deal(Board b, Random rng) { }

    // The first edition settled leftover ties by seat and put beans back nearer the hole for some seats than for others.
    // Games saved under it have the lower deal numbers and no lots.
    // The second edition still always threw from the left in seat order. Rotate the opening
    // for new deals. Keep the original number ranges so neither edition changes on replay.
    public const int RotatingFrom = LaterFrom + LaterSeeds, RotatingSeeds = 4500, Rotation = 110;
    protected override int DealMove() => RotatingFrom + Random.Next(RotatingSeeds);
    protected override bool IsDeal(int from) => from >= DealFrom && from < RotatingFrom + RotatingSeeds;
    protected override void StartDeal(Board b, int from)
    {
        int seed = from >= RotatingFrom ? from - RotatingFrom + 1 : Math.Max(0, from - LaterFrom + 1);
        b.SetCount(Lots, seed);
        if (b.Variant < 3 || Match(b))
        {
            if (Match(b)) b.SetCount(GameFrom, 1);
            if (from >= RotatingFrom)
            {
                var rng = new Random(seed);
                int n = PlayersIn(b);
                for (int i = 1; i < n; i++) rng.Next();
                int first = rng.Next(n);
                b.SetCount(Rotation, first);
                SetTurn(b, (Player)(first + 1));
            }
            return;
        }
        SetTurn(b, (Player)(Draw(b, PlayersIn(b))[0] + 1));
        if (!Targets(b)) return;
        b.SetCount(StageDistance, 1);
        SetRack(b);
    }

    /// <summary>Each seat's place in the draw, which settles ties and gives out the places on the line.</summary>
    private static int[] Draw(Board b, int n) => b.GetCount(Lots) == 0 ? [.. Enumerable.Range(0, n)] : Shuffled(n, new Random(b.GetCount(Lots)));

    protected override void AddMoves(Board b, Player p, List<(int From, int To)> into)
    {
        if (Targets(b) || b.GetCount(Changes) >= 8) return;
        if (PointsOf(b, p) == 0) { into.Add((-1, Hole)); return; }
        for (int row = 0; row <= 26; row++)
            for (int col = 0; col <= 20; col++) into.Add((-1, row * Size + col));
        foreach (var other in Everyone(b)) if (other != p) into.Add((-1, Cell((int)other - 1)));
    }

    protected override IEnumerable<GameAction> Buttons(Board b, Player p)
    {
        if (Targets(b))
        {
            foreach (int shot in Options(b)) yield return new GameAction(ShotName(b, shot), shot, TurnCellOf(b), Hand: Hand);
            yield break;
        }
        if (b.GetCount(Aim) == 0) yield break;
        yield return new GameAction(Opening(b) ? "Throw" : "Shoot", Soft, TurnCellOf(b), Primary: true, Hand: Hand);
        if (PointsOf(b, p) > 0) yield return new GameAction("Shoot hard", Hard, TurnCellOf(b), Hand: Hand);
    }

    protected override IEnumerable<int> SkillDestinations(Board b, Player p, int from) =>
        Targets(b) ? (Options(b).Any(x => from >= x && from <= x + 20) ? [TurnCellOf(b)] : []) :
        b.GetCount(Aim) > 0 && (from is >= Soft and <= Soft + 20 || PointsOf(b, p) > 0 && from is >= Hard and <= Hard + 20)
            ? [TurnCellOf(b)] : [];

    private Bean[] Fire(Board b, int i, Bean point, bool hard, int error)
    {
        var beans = Enumerable.Range(0, PlayersIn(b)).Select(k => Read(b.GetCount(Cell(k)))).ToArray();
        if (Opening(b))
        {
            int lane = (i + beans.Length - b.GetCount(Rotation)) % beans.Length;
            beans[i] = new(1000 + 150 * (2 * lane + 1 - beans.Length), 300);
        }
        Run(beans, i, point.X, point.Y, hard ? 850 : 0, error);
        return beans;
    }

    protected override void Play(Board b, int from, int to, Player p)
    {
        if (Targets(b)) { ThrowAtRack(b, p, from); return; }
        if (from == -1)
        {
            b.SetCount(Aim, to + 1);
            b.SetCount(Changes, b.GetCount(Changes) + 1);
            return;
        }
        int i = (int)p - 1, shots = b.GetCount(Shots) + 1;
        var point = Point(b, b.GetCount(Aim) - 1);
        var beans = Fire(b, i, point, from >= Hard, from % 100 - 10);
        b.SetCount(Aim, 0);
        b.SetCount(Changes, 0);
        b.SetCount(Shots, shots);
        b.SetCount(Last, i + 1);
        b.SetCount(Target, Pack(point.X, point.Y));
        b.SetCount(Force, from);
        for (int k = 0; k < beans.Length; k++)
        {
            var a = beans[k];
            b.SetCount(Cell(k), a.State == 0 ? Pack(a.X, a.Y) : a.State);
        }
        if (Opening(b))
        {
            Order(b, i, beans, shots);
            return;
        }
        int points = Points(b, i, beans);
        b.SetCount(Foul, points < 0 ? 1 : 0);
        ReturnBeans(b, beans);
        if (points > 0) Award(b, p, PointsOf(b, p) + points);
        else
        {
            b.SetCount(Used, 0);
            SetTurn(b, (Player)b.GetCount(Cell(i) + 2));
        }
        bool limit = shots - b.GetCount(Start) >= 6 * Goal(b) * beans.Length;
        if (PointsOf(b, p) < Goal(b) && !limit) return;
        if (Match(b)) EndGame(b);
        else Finish(b);
    }

    /// <summary>Gives the victory to the highest score, by lot between those tied at the shot limit, and lays out the next game.</summary>
    private void EndGame(Board b)
    {
        int high = Everyone(b).Max(a => PointsOf(b, a)), game = b.GetCount(GameFrom);
        var best = Everyone(b).Where(a => PointsOf(b, a) == high).ToArray();
        var winner = best[best.Length == 1 ? 0 : new Random(b.GetCount(Lots) * 397 + game * 101).Next(best.Length)];
        int won = Victories + (int)winner - 1;
        b.SetCount(won, b.GetCount(won) + 1);
        b.SetCount(LastLot, (int)winner + (best.Length > 1 ? 100 : 0));
        if (b.GetCount(won) == 2) { Finish(b); return; }

        b.SetCount(GameFrom, game + 1);
        b.SetCount(Lots, b.GetCount(Lots) + 1);
        b.SetCount(Pending, (1 << PlayersIn(b)) - 1);
        b.SetCount(Used, 0);
        b.SetCount(Foul, 0);
        b.SetCount(Start, b.GetCount(Shots));
        int first = (b.GetCount(Rotation) + 1) % PlayersIn(b);
        b.SetCount(Rotation, first);
        SetTurn(b, (Player)(first + 1));
        for (int k = 0; k < PlayersIn(b); k++)
            for (int j = 0; j < 3; j++) b.SetCount(Cell(k) + j, 0);
    }

    private void Order(Board b, int i, Bean[] beans, int shots)
    {
        int n = beans.Length, pending = b.GetCount(Pending) & ~(1 << i);
        int Range(int k)
        {
            var a = Read(b.GetCount(Cell(k)));
            return a.State switch { 1 => 0, 2 => 10000, _ => (int)Math.Round(Distance(a.X - 1000, a.Y - 2300)) };
        }
        var seats = Enumerable.Range(0, n);
        if (shots - b.GetCount(Start) <= 2 * n)
        {
            int retry = 0;
            foreach (int k in seats)
                if (beans[k].Hits != 0 || (pending & (1 << k)) == 0 && seats.Any(j => j != k && (pending & (1 << j)) == 0 && Range(j) == Range(k)))
                    retry |= 1 << k;
            pending |= retry;
        }
        b.SetCount(Pending, pending);
        if (pending != 0)
        {
            foreach (int k in seats) if ((pending & (1 << k)) != 0) b.SetCount(Cell(k), 0);
            int next = (i + 1) % n;
            while ((pending & (1 << next)) == 0) next = (next + 1) % n;
            SetTurn(b, (Player)(next + 1));
            return;
        }
        int[] draw = Draw(b, n);
        int[] order = seats.OrderBy(Range).ThenBy(k => draw[k]).ToArray();
        if (b.Variant == 5)
        {
            int first = order[0];
            order = [.. seats.Select(k => (first + k) % n)];
        }
        for (int k = 0; k < n; k++) b.SetCount(Cell(order[k]) + 2, order[(k + 1) % n] + 1);
        SetTurn(b, (Player)(order[0] + 1));
        b.SetCount(Start, shots);
        if (Match(b)) b.SetCount(LastLot, 0);
        ReturnBeans(b, beans);
    }

    private static void ReturnBeans(Board b, Bean[] beans)
    {
        for (int k = 0; k < beans.Length; k++)
        {
            if (beans[k].State == 0) continue;
            bool lots = b.GetCount(Lots) != 0;
            for (int slot = 0; slot < (lots ? 13 : 10); slot++)
            {
                // A place for each bean round the middle of the line, given out by the draw, or the nearest free one to it.
                int own = 1000 + 150 * (2 * Draw(b, beans.Length)[k] + 1 - beans.Length), step = 150 * ((slot + 1) / 2);
                int x = !lots ? 100 + 200 * ((slot + 2 * k + 1) % 10) : own + (slot % 2 == 1 == own < 1000 ? step : -step);
                if (x is < 100 or > 1900) continue;
                if (beans.Any(a => a.State == 0 && Distance(a.X - x, a.Y - 300) < 100)) continue;
                beans[k] = new(x, 300);
                b.SetCount(Cell(k), Pack(x, 300));
                break;
            }
        }
    }

    // The shooter's own bit stands for the hole. A foul cancels the whole shot.
    private int Points(Board b, int i, Bean[] beans, bool save = true)
    {
        int score = PointsOf(b, (Player)(i + 1)), used = b.GetCount(Used), points = 0;
        var a = beans[i];
        if (a.State == 1 && (used & (1 << i)) == 0 && score < Goal(b) - 1)
        {
            points++;
            used |= 1 << i;
        }
        for (int k = 0; k < beans.Length; k++)
        {
            if ((a.Hits & (1 << k)) == 0) continue;
            var other = beans[k];
            if (Distance(a.X - other.X, a.Y - other.Y) < 304.8) return -1;
            if (score == 0 || ArePartners(b, (Player)(i + 1), (Player)(k + 1))) continue;
            if ((used & (1 << k)) == 0) points++;
            used |= 1 << k;
        }
        if (save) b.SetCount(Used, used);
        return Math.Min(points, Goal(b) - score);
    }

    protected override int Choose(Board b, Player p, Difficulty difficulty)
    {
        if (Targets(b)) return ChooseRack(b, difficulty);
        int i = (int)p - 1;
        if (b.GetCount(Aim) > 0)
        {
            int aim = b.GetCount(Aim) - 1;
            int force = aim == Hole ? Soft : Hard;
            int error = SteadyHand.Try(Random, difficulty, 0.45) * (Random.Next(2) == 0 ? 1 : -1);
            return Encode(force + 10 + error, TurnCellOf(b));
        }
        if (PointsOf(b, p) == 0) return Encode(-1, Hole);
        var own = Read(b.GetCount(Cell(i)));
        double Gap(Bean a, Bean other) => Distance(a.X - other.X, a.Y - other.Y);
        var options = Enumerable.Range(0, PlayersIn(b))
            .Where(k => !ArePartners(b, p, (Player)(k + 1)) && (b.GetCount(Used) & (1 << k)) == 0 &&
                (k != i || PointsOf(b, p) < Goal(b) - 1))
            .Select(k => k == i ? Hole : Cell(k)).ToList();
        if (options.Count == 0) return Encode(-1, Hole);
        double Value(int aim)
        {
            var point = Point(b, aim);
            double value = -Gap(own, point) / 4000;
            if (difficulty != Difficulty.Hard) return value;
            foreach (int error in new[] { 0, -2, 2 })
            {
                var beans = Fire(b, i, point, aim != Hole, error);
                double safety = beans.Where(a => a != beans[i] && a.State == 0).Select(a => Gap(a, beans[i])).DefaultIfEmpty(0).Min();
                value += Points(b, i, beans, false) + safety / 30000;
            }
            return value;
        }
        return Encode(-1, difficulty == Difficulty.Easy ? options[Random.Next(options.Count)] : options.MaxBy(Value));
    }

    protected override string Hint(Board b, Player p, Func<Player, string> name)
    {
        if (Targets(b)) return RackHint(b);
        string scores = b.Variant == 5 ? $"A {PointsOf(b, Player.X)}, B {PointsOf(b, Player.O)}" :
            string.Join(", ", Everyone(b).Select(a => $"{name(a)} {PointsOf(b, a)}"));
        string task = Opening(b) ? "Throw for order. The closest starts." : PointsOf(b, p) == 0 ?
            "Get your bean into the hole before you may shoot at others." : PointsOf(b, p) == Goal(b) - 1 ?
            "Hit an opponent’s bean to win." : "Aim at the hole or an opponent’s bean. Shoot hard to knock it clear.";
        if (!Opening(b) && b.GetCount(Used) != 0)
        {
            int used = b.GetCount(Used);
            var paid = Everyone(b).Where(a => (used & (1 << ((int)a - 1))) != 0)
                .Select(a => a == p ? "the hole" : name(a));
            task += $" You already scored from {string.Join(", ", paid)} this turn.";
        }
        string action = b.GetCount(Changes) >= 8 ? " Shoot now." : b.GetCount(Aim) > 0 ? " Release over the mark." : PointsOf(b, p) == 0 ? " Tap the hole." : "";
        if (Match(b) && b.GetCount(LastLot) is > 0 and var last)
            task = $"{name((Player)(last % 100))} won that game{(last > 100 ? " by lot" : "")}. {task}";
        string match = Match(b) ? " Two games win the match. Victories: " +
            string.Join(", ", Everyone(b).Select(a => $"{name(a)} {ScoreOf(b, a)}")) + "." : "";
        return (b.GetCount(Foul) > 0 ? "That was too close to score. " : "") + task + action +
            $" You need {Goal(b)} points to win{(Match(b) ? " a game" : "")}. The scores are {scores}." + match;
    }

    public override string Describe(Board before, Board after, int from, int to, Player mover) =>
        from >= DealFrom ? "Drew the line" : Targets(before) ? DescribeRack(before, after, from) : from == -1 ? to == Hole ? "Aimed at the hole" : "Took aim" :
        Opening(before) ? Opening(after) ? "Threw for order" : "Set the playing order" :
        Match(after) && after.GetCount(LastLot) != 0 ? DescribeWin(after, mover) :
        after.GetCount(Foul) > 0 ? "Stopped within a foot, no point" :
        (PointsOf(after, mover) - PointsOf(before, mover)) switch { 0 => "Missed", 1 => "Scored one point", var n => $"Scored {n} points" };

    private string DescribeWin(Board after, Player mover)
    {
        int last = after.GetCount(LastLot);
        var winner = (Player)(last % 100);
        string won = $"won the {(ScoreOf(after, winner) == 2 ? "match" : "game")}";
        return last < 100 && winner == mover ? $"W{won[1..]}" :
            $"Reached the shot limit, player {(int)winner} {won}{(last > 100 ? " by lot" : "")}";
    }

    private static string Lane(int count) => Read(count).X switch { < 1000 => "←", > 1000 => "→", _ => "↑" };

    public override int Columns(int size) => 24;
    public override int Rows(int size) => 27;
    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible) =>
        cell == Hole && piece == PieceType.Mark ? Counted.Of(count, "throw") + " left" :
        cell == Shooter && piece == PieceType.Pawn ? $"Shoot from {Lane(count)}" :
        cell % Size < 21 && piece == PieceType.Pawn ? (Row.Contains(cell) ? "Standing bean" : "Square bean") :
        cell == Hole ? "Hole" : cell % Size < 21 ? $"Aim at {cell % Size * 10}, {260 - cell / Size * 10} cm" :
        owner == Player.None ? "" : cell % Size == 22 ? $"Player {(int)owner}'s bean" : Counted.Of(count, "point");
    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible) =>
        cell == Hole && piece == PieceType.Mark ? (count.ToString(), "look-note") :
        cell == Shooter && piece == PieceType.Pawn ? (Lane(count), LookOf(owner)) :
        cell % Size < 21 && piece == PieceType.Pawn ? (Row.Contains(cell) ? "▮" : "●", "look-note") :
        cell == Hole ? ("◎", "look-note") : cell % Size < 21 ? ("", "look-note") : owner == Player.None ? ("", "look-off") :
        (cell % Size == 22 ? "●" : count.ToString(), LookOf(owner));
}
