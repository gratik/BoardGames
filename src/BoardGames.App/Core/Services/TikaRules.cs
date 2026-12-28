using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

// Cells 0..7 are the two racks. The next two rows hold forward and lateral millimetres.
// Zero means unthrown, 1 out. Lateral positions have a 3000 mm offset. Keep the last launch across a change of ends for animation.
public sealed class TikaRules(Random random) : TableGame(random), IPartnerships, IPacedPlay
{
    public TikaRules() : this(new Random()) { }
    public const int Size = 8, Score = 24, Next = 26, Round = 28, Wind = 29, Reed = 30, Aim = 31,
        Leader = 32, Shots = 33, Seed = 34, Starter = 35, Last = 36, Direction = 37, Force = 38, Range = 39, Turns = 40;
    public const int Pick = 100, Point = 200, Throw = 300, Limit = 20;
    public static readonly string[] Directions = ["Far left", "Left", "Straight", "Right", "Far right"];
    public static readonly string[] Slopes = ["Dash low", "Dash midway", "Dash steeply"];
    public const int StringAndFoot = 3, Strung = 41; // one cell per party holds its strung reed index plus one
    private static int[] Pitches(Board b, Player p) => b.Variant != StringAndFoot ? [0, 1, 2] :
        b.GetCount(Strung + Side(p)) == 0 ? [2, 3, 4] : [2, 4];
    private static readonly string[] Styles = ["Plain", "With string", "From foot"];
    public static string ThrowName(Board b, int pitch) => b.Variant == StringAndFoot ? Styles[pitch - 2] : Slopes[pitch];
    private static readonly HandControl Hand = new("drop", "Dash the reed", "Let go over the mark.", 0.3, 2.4, 13, "Straight!", "A little wide.");
    public override GameType Type => GameType.Tika;
    protected override int GridSize => Size;
    protected override int MostPlayers => 6;
    protected override string DealLabel => "Share the reeds";
    protected override string DealHint => "The longest throw wins the round.";
    private static int Side(Player p) => ((int)p - 1) & 1;
    public bool ArePartners(Board board, Player a, Player b) => a != b && a != Player.None && b != Player.None && Side(a) == Side(b);
    public override int ScoreOf(Board b, Player p) => b.GetCount(Score + Side(p));
    public static int Goal(Board b) => b.Variant == 1 ? 20 : 10;
    public override GameResult CheckResult(Board board, Player playerToMove = Player.None) =>
        !IsValidBoard(board) || StageOf(board) != Stage.Over ? GameResult.InProgress :
        (board.GetCount(Score) - board.GetCount(Score + 1)) switch
        {
            > 0 => GameResult.XWins, < 0 => GameResult.OWins, _ => GameResult.Draw
        };

    /// <summary>A computer waits until the reed thrown before it lies still, so that the screen keeps up with the game.</summary>
    public int PauseBeforeComputer(Board b) => b.GetCount(Shots) == 0 || b.GetCount(Reed) != 0 ? 0 : 2300;

    protected override void Deal(Board b, Random rng)
    {
        b.SetCount(Seed, rng.Next(1000000));
        b.SetCount(Next, 1);
        b.SetCount(Next + 1, 2);
        Open(b, b.GetCount(Turns) == 0 ? 0 : rng.Next(2));
    }

    // Throwing last in a round is worth something. In the first edition blue always began and the losers of a round began the
    // next, so whoever had that edge kept it. Now a draw decides and the parties take turns. Games saved under the first
    // edition have the lower deal numbers.
    protected override int DealMove() => LaterFrom + Random.Next(LaterSeeds);
    protected override bool IsDeal(int from) => from >= DealFrom && from < LaterFrom + LaterSeeds;
    protected override void StartDeal(Board b, int from)
    {
        b.SetCount(Turns, from >= LaterFrom ? 1 : 0);
        base.StartDeal(b, from);
    }

    private static void Open(Board b, int first)
    {
        int round = b.GetCount(Round) + 1;
        var rng = new Random(b.GetCount(Seed) + round * 997);
        int skip = rng.Next(5);
        for (int i = 0; i < 8; i++)
        {
            int k = i % 4;
            Set(b, i, (Player)(1 + i / 4), PieceType.Pawn, 3 + k + (k >= skip ? 1 : 0));
            b.SetCount(8 + i, 0);
            b.SetCount(16 + i, 0);
        }
        b.SetCount(Wind, round == 1 ? rng.Next(5) : (b.GetCount(Wind) + rng.Next(1, 5)) % 5);
        b.SetCount(Round, round);
        b.SetCount(Leader, 0);
        if (b.Variant == StringAndFoot)
        {
            b.SetCount(Strung, 0);
            b.SetCount(Strung + 1, 0);
        }
        b.SetCount(Starter, first);
        SetTurn(b, (Player)b.GetCount(Next + first));
    }

    private static IEnumerable<int> Rack(Board b, int side) =>
        Enumerable.Range(side * 4, 4).Where(i => b.GetCount(8 + i) == 0);
    protected override void AddMoves(Board b, Player p, List<(int From, int To)> into) { }
    protected override IEnumerable<GameAction> Buttons(Board b, Player p)
    {
        int to = TurnCellOf(b);
        if (b.GetCount(Reed) == 0)
        {
            foreach (int i in Rack(b, Side(p))) yield return new($"{b.GetCount(i)} knots", Pick + i, to);
        }
        else if (b.GetCount(Aim) == 0)
        {
            for (int i = 0; i < 5; i++) yield return new(Directions[i], Point + i, to);
        }
        else
        {
            foreach (int i in Pitches(b, p))
                yield return new(ThrowName(b, i), Throw + i * 100, to, Hand: i < 3 ? Hand : Hand with { Title = ThrowName(b, i) });
        }
    }
    protected override IEnumerable<int> SkillDestinations(Board b, Player p, int from) =>
        b.GetCount(Aim) > 0 && Pitches(b, p).Contains(from / 100 - 3) && from % 100 <= 20 ? [TurnCellOf(b)] : [];

    private static int Cast(Board b, int i, int aim, int pitch, int error, bool save = false)
    {
        bool Stops(double x, double z)
        {
            for (int k = 0; k < 8; k++)
            {
                int d = b.GetCount(8 + k);
                if (d > 1 && Math.Abs(3000 + x * 1000 - b.GetCount(16 + k)) <= 100 && Math.Abs(z * 1000 - d) <= 900) return true;
            }
            return false;
        }
        var rest = TikaPhysics.Run(b.GetCount(i), aim, pitch, error, b.GetCount(Wind) - 2, Stops);
        if (save) b.SetCount(16 + i, 3000 + (int)Math.Round(rest.X * 1000));
        return rest.Z == 0 ? 1 : (int)Math.Round(rest.Z * 1000);
    }

    protected override void Play(Board b, int from, int to, Player p)
    {
        if (from < Point) { b.SetCount(Reed, from - Pick + 1); return; }
        if (from < Throw) { b.SetCount(Aim, from - Point + 1); return; }
        int i = b.GetCount(Reed) - 1, side = Side(p), aim = b.GetCount(Aim) - 3;
        int distance = Cast(b, i, aim, from / 100 - 3, from % 100 - 10, true);
        if (from / 100 == 6) b.SetCount(Strung + side, i + 1);
        b.SetCount(8 + i, distance);
        b.SetCount(Last, i);
        b.SetCount(Direction, aim + 2);
        b.SetCount(Force, from);
        b.SetCount(Range, distance);
        b.SetCount(Reed, 0);
        b.SetCount(Aim, 0);
        b.SetCount(Next + side, ((int)p + 1) % PlayersIn(b) + 1);
        int shots = b.GetCount(Shots) + 1;
        b.SetCount(Shots, shots);
        int best = b.GetCount(Leader) - 1;
        if (distance > 1 && (best < 0 || distance > b.GetCount(8 + best)))
        {
            best = i;
            b.SetCount(Leader, i + 1);
        }
        if (shots % 8 != 0) SetTurn(b, (Player)b.GetCount(Next + 1 - side));
        else CloseRound(b, best);
    }

    private static void CloseRound(Board b, int best)
    {
        int first = 1 - b.GetCount(Starter);
        if (best >= 0)
        {
            int winner = best / 4;
            int other = Enumerable.Range(4 * (1 - winner), 4).Max(i => b.GetCount(8 + i));
            int points = b.Variant == 2 ? Enumerable.Range(winner * 4, 4).Count(i => b.GetCount(8 + i) > other) : b.GetCount(best);
            if (points > 0 && b.GetCount(Turns) == 0) first = 1 - winner;
            b.SetCount(Score + winner, b.GetCount(Score + winner) + points);
        }
        if (b.GetCount(Round) >= Limit || Math.Max(b.GetCount(Score), b.GetCount(Score + 1)) >= Goal(b)) Finish(b);
        else Open(b, first);
    }

    /// <summary>How often Hard's hand misses by 0 to 4 steps, each way.</summary>
    private static readonly double[] Misses = [0.36, 0.15, 0.1, 0.05, 0.02];

    protected override int Choose(Board b, Player p, Difficulty difficulty) => ChooseThrow(b, p, difficulty);

    internal int ChooseThrow(Board b, Player p, Difficulty difficulty, int omit = -1)
    {
        int Move(int from) => Encode(from, TurnCellOf(b));
        int wind = b.GetCount(Wind) - 2, side = Side(p), reed = b.GetCount(Reed) - 1;
        if (reed < 0)
        {
            var rack = Rack(b, side).ToArray();
            if (difficulty == Difficulty.Easy) return Move(Pick + rack[Random.Next(rack.Length)]);
            if (difficulty == Difficulty.Medium) return Move(Pick + rack[0]);
            int leader = b.GetCount(Leader) - 1;
            int ahead = leader < 0 ? 0 : b.GetCount(8 + leader);
            int threat = Rack(b, 1 - side).Select(i => Cast(b, i, -wind, 2, 1)).DefaultIfEmpty(0).Max();
            // Protect a valuable lead by spending a heavy reed. Save speed for the reply.
            double Value(int i)
            {
                int reach = Cast(b, i, -wind, 2, 0);
                int pigs = b.Variant == 2 ? 1 : b.GetCount(i);
                if (leader >= 0 && leader / 4 == side && b.Variant != 2 && pigs < b.GetCount(leader))
                    return reach > ahead ? -10 + pigs : pigs;
                // A close rival can shut the lane. Take distance before they do.
                if (threat >= ahead && threat > 0) return reach / 1000.0;
                // A throw that falls short must rank below any that can take the lead.
                return reach <= ahead ? reach / 10000.0 : pigs + 4;
            }
            return Move(Pick + rack.MaxBy(Value));
        }
        int aim = b.GetCount(Aim) - 3;
        int leading = b.GetCount(Leader) - 1;
        bool protect = b.Variant != 2 && leading >= 0 && leading / 4 == side && b.GetCount(leading) > b.GetCount(reed);
        int lead = leading < 0 ? 0 : b.GetCount(8 + leading);
        var pitches = Pitches(b, p);
        if (omit >= 0) pitches = pitches.Where(k => k != omit).ToArray();
        // Approximate the chance that every remaining rival falls short. A light reed
        // threatens about 23 m, and the other party can use its string just once.
        double Holds(int distance)
        {
            double chance = 1;
            bool stringLeft = b.GetCount(Strung + 1 - side) == 0;
            for (int i = (1 - side) * 4; i < (1 - side) * 4 + 4; i++)
            {
                if (b.GetCount(8 + i) != 0) continue;
                int reach = 23200 - 300 * (b.GetCount(i) - 3);
                chance *= 1 - 0.72 * Math.Clamp((reach + 100 - distance) / 650.0, 0, 1);
                if (stringLeft && b.GetCount(i) >= 6)
                {
                    chance *= distance < 25700 ? 0.72 : 0.95;
                    stringLeft = false;
                }
            }
            return chance;
        }
        bool modern = b.Variant == StringAndFoot;
        bool saveString = modern && Rack(b, side).Any(i => b.GetCount(i) > b.GetCount(reed));
        double standing = !modern || leading < 0 ? 0 : leading / 4 == side
            ? Holds(lead) * b.GetCount(leading) : -b.GetCount(leading);
        // What a throw is worth on average, over the misses a good hand makes. Beating the longest throw is what counts.
        double Quality(int a, int pitch)
        {
            double sum = 0;
            for (int e = -4; e <= 4; e++)
            {
                int d = Cast(b, reed, a, pitch, e);
                if (modern)
                {
                    if (d > Math.Max(1, lead))
                        sum += (Holds(d) * b.GetCount(reed) - standing) * Misses[Math.Abs(e)];
                    continue;
                }
                if (d == 1) continue;
                double worth = leading < 0 ? d / 25000.0 : d <= lead ? 0.01 : protect ? -1 : 1 + (d - lead) / 10000.0;
                sum += worth * Misses[Math.Abs(e)];
            }
            // Keep the string for a heavier reed when the gain is marginal.
            if (pitch == 3 && saveString) sum -= 0.5;
            return sum;
        }
        int simple = b.GetCount(reed) >= 6 && b.GetCount(Strung + side) == 0 ? 3 :
            Math.Abs(wind) == 2 || b.GetCount(reed) >= 5 ? 4 : 2;
        if (aim == -3)
        {
            int direction = difficulty == Difficulty.Hard ? Enumerable.Range(-2, 5).MaxBy(a =>
                pitches.Max(k => Quality(a, k))) : modern && simple == 4 ? 0 : -wind;
            return Move(Point + direction + 2);
        }
        // Medium dashes steeply only when nothing less will do, and Easy sees that half the time.
        int slope = difficulty switch
        {
            Difficulty.Hard => pitches.MaxBy(k => Quality(aim, k)),
            _ when b.Variant == StringAndFoot => difficulty == Difficulty.Easy ? Random.GetItems(pitches, 1)[0] :
                simple,
            _ when (difficulty == Difficulty.Medium || Random.Next(2) == 0) && leading >= 0 && leading / 4 != side && Cast(b, reed, aim, 1, 0) <= lead => 2,
            _ => 1
        };
        int error = SteadyHand.Try(Random, difficulty, 0.55) * (Random.Next(2) == 0 ? 1 : -1);
        return Move(Throw + slope * 100 + 10 + error);
    }

    protected override string Hint(Board b, Player p, Func<Player, string> name)
    {
        string breeze = new[] { "Wind blows hard left.", "Wind blows left.", "The air is still.", "Wind blows right.", "Wind blows hard right." }[b.GetCount(Wind)];
        string task = b.GetCount(Reed) == 0 ? "Pick a reed. Fewer knots fly farther." :
            b.GetCount(Aim) == 0 ? "Aim into the breeze." :
            b.Variant == StringAndFoot ? (b.GetCount(Strung + Side(p)) == 0
                ? "A string adds speed but can send you out. A foot throw carries heavy reeds well."
                : "Your string is spent. A foot throw drifts less and suits heavy reeds.") : "Low is safe. Steep flies far but needs a steady hand.";
        string choice = b.GetCount(Reed) == 0 ? "" : $" Your reed has {b.GetCount(b.GetCount(Reed) - 1)} knots.";
        if (b.Variant == StringAndFoot && b.GetCount(Leader) > 0)
            choice += $" The best throw is {b.GetCount(7 + b.GetCount(Leader)) / 1000.0:F2} m.";
        return $"{(Side(p) == 0 ? "Blue" : "Red")} throws.{choice} {task} {breeze} Blue has {b.GetCount(Score)} and red has {b.GetCount(Score + 1)}. The first to {Goal(b)} wins.";
    }

    public override string Describe(Board before, Board after, int from, int to, Player mover) =>
        from >= DealFrom ? "Shared the reeds" : from < Point ? $"Chose {before.GetCount(from - Pick)} knots" :
        from < Throw ? $"Aimed {Directions[from - Point].ToLowerInvariant()}" :
        (before.Variant == StringAndFoot ? ThrowName(before, from / 100 - 3) : "Threw") +
        (after.GetCount(Range) == 1 ? " out of bounds" : $" {after.GetCount(Range) / 1000.0:F2} m");

    public override int Columns(int size) => 4;
    public override int Rows(int size) => 4;
    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible) =>
        cell < 8 ? $"{owner}, {count} knots" : Distance(cell, count);
    private static string Distance(int cell, int count) =>
        cell >= 16 || count == 0 ? "" : count == 1 ? "Out" : $"{count / 1000.0:F2}";
    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible) =>
        cell < 8 ? (count.ToString(), LookOf(owner)) :
        cell < 16 && count > 0 ? (Distance(cell, count), LookOf(cell < 12 ? Player.X : Player.O)) : ("", "look-off");
}
