using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Mind the Teeth: hook the junk out of a shark's mouth before it snaps shut, for 2 to 4, in the manner of the
/// Ideal shark game of 1975. The weight of the junk holds the jaw down. Every piece you take makes it lighter, and
/// an unsteady hook jerks it. The first to land enough pieces wins; whoever makes the jaw snap is out.
/// <para>
/// No dice and nothing hidden: each piece has a weight, and how it is buried says how hard it is to hook. The jaw
/// snaps when the weight left, less the jerk of the hook, falls below what the spring needs.
/// </para>
/// <para>
/// 16×16 grid. Row 0: the thirteen places in the mouth, count = the piece. Rows 1 to 4: what each player has landed.
/// Row 5: the players' scores, row 6: who is out (1). Row 7: the spring, the piece picked, how often the jaw has
/// snapped, the last jerk and who made it snap.
/// </para>
/// </summary>
public sealed class MindTheTeethRules(Random random) : TableGame(random)
{
    public MindTheTeethRules() : this(new Random()) { }

    public const int Size = 16, Pieces = 13;
    public const int LandedCells = Size, ScoreCells = 5 * Size, OutCells = 6 * Size, SpringCell = 7 * Size, PickedCell = SpringCell + 1, SnapsCell = SpringCell + 2, JerkCell = SpringCell + 3, SnapperCell = SpringCell + 4;
    public const int HookFrom = 5_000, PlainHook = 333;

    public static readonly int[] PlayerCounts = [2, 3, 4];

    /// <summary>The junk, by number from 1.</summary>
    public static readonly (string Name, int Weight)[] Junk =
        [("", 0), ("fish bone", 1), ("old boot", 1), ("tin mug", 2), ("camera", 2), ("bottle", 2), ("cricket bat", 3), ("lantern", 3), ("horseshoe", 3), ("car tyre", 4), ("teapot", 4), ("cartwheel", 5), ("toolbox", 5), ("anchor", 6)];

    /// <summary>The places lying on each place: 0–5 the bottom (two rows of three), 6–9 the middle, 10–12 the top.</summary>
    private static readonly int[][] LyingOn = [[6], [6, 7], [7], [8], [8, 9], [9], [10, 11], [11, 12], [10, 11], [11, 12], [], [], []];

    public override GameType Type => GameType.MindTheTeeth;
    protected override int GridSize => Size;
    protected override string DealLabel => "Fill the shark's mouth";

    // ── Where things lie ────────────────────────────────────────────

    public static int LandedCell(Player p, int k) => LandedCells + ((int)p - 1) * Size + k;
    public static int ScoreCell(Player p) => ScoreCells + (int)p - 1;
    public static int OutCell(Player p) => OutCells + (int)p - 1;
    public static bool IsOut(Board board, Player p) => board.GetCount(OutCell(p)) > 0;
    /// <summary>Pieces to land: five for two players, four for more.</summary>
    public int Goal(Board board) => PlayersIn(board) == 2 ? 5 : 4;

    // ── The jaw ─────────────────────────────────────────────────────

    private static int[] Mouth(Board board) => [.. Enumerable.Range(0, Pieces).Select(board.GetCount)];
    private static int Weight(int[] mouth) => mouth.Sum(j => Junk[j].Weight);
    /// <summary>The weight left in the mouth.</summary>
    public static int Held(Board board) => Weight(Mouth(board));

    /// <summary>How hard a piece is to hook, 0 to 1: by what lies on it, and on that.</summary>
    public static double Tightness(int[] mouth, int place)
    {
        double t = 0.08;
        foreach (int on in LyingOn[place])
        {
            if (mouth[on] > 0) t += 0.24;
            foreach (int above in LyingOn[on]) if (mouth[above] > 0) t += 0.08;
        }
        return Math.Min(1, t);
    }

    /// <summary>How hard a hook jerks the jaw, in weight.</summary>
    public static double Jerk(int code, double tightness) => 14 * TimberstackRules.ShakeOf(code, tightness);

    /// <summary>How much weight there is to spare once the piece in <paramref name="place"/> is out: what the hook may jerk.</summary>
    public static int Spare(Board board, int place) => Held(board) - Junk[board.GetCount(place)].Weight - board.GetCount(SpringCell);

    // ── The deal and the moves ──────────────────────────────────────

    protected override void LayOut(Board board)
    {
        foreach (var p in Everyone(board)) Set(board, ScoreCell(p), p, PieceType.King, 0);
        // Something to look at before the deal: the junk in order.
        for (int k = 0; k < Pieces; k++) Set(board, k, Player.None, PieceType.Pawn, k + 1);
        board.SetCount(SpringCell, 15);
    }

    protected override void Deal(Board board, Random rng)
    {
        int[] order = Shuffled(Pieces, rng);
        for (int k = 0; k < Pieces; k++) Set(board, k, Player.None, PieceType.Pawn, order[k] + 1);
        board.SetCount(SpringCell, 15 + rng.Next(6));
        SetTurn(board, (Player)(rng.Next(PlayersIn(board)) + 1));
    }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        for (int k = 0; k < Pieces; k++) if (board.GetCount(k) > 0 && k != board.GetCount(PickedCell) - 1) into.Add((-1, k));
    }

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        if (board.GetCount(PickedCell) is not (var picked and > 0)) yield break;
        double t = Tightness(Mouth(board), picked - 1);
        yield return new GameAction($"🪝 Hook the {Junk[board.GetCount(picked - 1)].Name}", HookFrom, picked - 1, Primary: true, Cell: picked - 1,
            Hand: new HandControl("steady", "Hook it out: catch the marker in the green", Feel(t), TimberstackRules.Zone(t), 0.75 * TimberstackRules.Swing(t), PlainHook, "Easy does it", "The jaw twitches…"), AtOnce: true);
    }

    protected override IEnumerable<int> SkillDestinations(Board board, Player player, int from) =>
        from > HookFrom && from < HookFrom + 1000 && board.GetCount(PickedCell) > 0 ? [board.GetCount(PickedCell) - 1] : [];

    protected override void Play(Board board, int from, int to, Player player)
    {
        if (from == -1) { board.SetCount(PickedCell, to + 1); return; }
        double jerk = Jerk(from - HookFrom, Tightness(Mouth(board), to));
        bool snaps = jerk > Spare(board, to);
        int junk = board.GetCount(to), landed = board.GetCount(ScoreCell(player));
        board.SetCount(PickedCell, 0);
        board.SetCount(JerkCell, (int)Math.Round(jerk * 10));
        board.UndoMove(to);
        if (!snaps)
        {
            Set(board, LandedCell(player, landed), player, PieceType.Pawn, junk);
            board.SetCount(ScoreCell(player), landed + 1);
            if (landed + 1 >= Goal(board)) Finish(board); else SetTurn(board, NextIn(board, player));
            return;
        }
        board.SetCount(SnapsCell, board.GetCount(SnapsCell) + 1);
        board.SetCount(SnapperCell, (int)player);
        board.SetCount(OutCell(player), 1);
        board.SetCount(ScoreCell(player), 0);
        var still = Everyone(board).Where(p => !IsOut(board, p)).ToList();
        // Back in the mouth goes everything the loser had, in the lowest places free.
        var back = new List<int> { junk };
        for (int k = 0; k < landed; k++) { back.Add(board.GetCount(LandedCell(player, k))); board.UndoMove(LandedCell(player, k)); }
        foreach (int j in back.OrderByDescending(j => Junk[j].Weight)) Set(board, Enumerable.Range(0, Pieces).First(k => board.GetCount(k) == 0), Player.None, PieceType.Pawn, j);
        if (still.Count == 1) Finish(board); else SetTurn(board, NextIn(board, player));
    }

    private Player NextIn(Board board, Player p)
    {
        do p = After(board, p); while (IsOut(board, p));
        return p;
    }

    public override int ScoreOf(Board board, Player player) => IsValidBoard(board) ? board.GetCount(ScoreCell(player)) : 0;

    public override GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || StageOf(board) != Stage.Over) return GameResult.InProgress;
        var still = Everyone(board).Where(p => !IsOut(board, p)).ToList();
        return (still.Count == 1 ? still[0] : still.First(p => ScoreOf(board, p) >= Goal(board))).WinFor();
    }

    public override string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (!IsValidBoard(board) || StageOf(board) != Stage.Over) return null;
        var still = Everyone(board).Where(p => !IsOut(board, p)).ToList();
        return still.Count == 1 ? $"Snap! The jaw caught {name((Player)board.GetCount(SnapperCell))}, and {name(still[0])} is the last one with all their fingers."
            : $"{name(still.First(p => ScoreOf(board, p) >= Goal(board)))} landed {Goal(board)} pieces.";
    }

    // ── The computer ────────────────────────────────────────────────

    private static readonly double[][][] Tables = new double[3][][];

    /// <summary>The chance that a hand of this level jerks a piece this tight harder than there is weight to spare.</summary>
    private static double SnapChance(Difficulty difficulty, double tightness, int spare)
    {
        if (spare < 0) return 1;
        int d = difficulty switch { Difficulty.Easy => 0, Difficulty.Medium => 1, _ => 2 };
        var table = Tables[d] ??= [.. Enumerable.Range(0, 11).Select(b => SteadyHand.Samples(600, r => Jerk(Pushes(r, difficulty, b / 10.0), b / 10.0)))];
        return SteadyHand.Above(table[(int)Math.Round(tightness * 10)], spare);
    }

    private static int Pushes(Random r, Difficulty d, double tightness) => SteadyHand.Try(r, d, tightness) * 100 + SteadyHand.Try(r, d, tightness) * 10 + SteadyHand.Try(r, d, tightness);

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        var mouth = Mouth(board);
        var places = Enumerable.Range(0, Pieces).Where(k => mouth[k] > 0).ToList();
        int spring = board.GetCount(SpringCell);
        double Risk(int[] m, int k) => SnapChance(difficulty, Tightness(m, k), Weight(m) - Junk[m[k]].Weight - spring);
        int pick;
        if (difficulty == Difficulty.Easy) pick = places.OrderBy(k => Risk(mouth, k) + Random.NextDouble() * 1.2).First();
        else if (difficulty == Difficulty.Medium) pick = places.MinBy(k => Risk(mouth, k) + Random.NextDouble() * 0.03);
        else if (PlayersIn(board) == 2) pick = Best(mouth, spring, ScoreOf(board, player), ScoreOf(board, After(board, player)));
        else
        {
            // Get a piece out safely, then the harder the next player finds it, the better.
            int goal = Goal(board), mine = ScoreOf(board, player);
            pick = places.MaxBy(k =>
            {
                var next = (int[])mouth.Clone();
                next[k] = 0;
                double trouble = Enumerable.Range(0, Pieces).Where(j => next[j] > 0).Min(j => Risk(next, j));
                return (1 - Risk(mouth, k)) * (mine + 1 >= goal ? 3 : 1 + 0.6 * trouble) + Random.NextDouble() * 0.001;
            });
        }
        var steps = new List<int>();
        if (board.GetCount(PickedCell) - 1 != pick) steps.Add(Encode(-1, pick));
        steps.Add(Encode(HookFrom + Pushes(Random, difficulty, Tightness(mouth, pick)), pick));
        return Plan(board, player, steps);
    }

    /// <summary>Hard against one other: every way the rest of the game can go, both hands taken to be as steady as its own.</summary>
    private int Best(int[] start, int spring, int mine, int theirs)
    {
        var known = new Dictionary<(int Left, int Mine), double>();
        int all = 0;
        for (int k = 0; k < Pieces; k++) if (start[k] > 0) all |= 1 << k;
        int best = BitOperations.TrailingZeroCount(all);
        Chance(all, mine, theirs, true);
        return best;

        // The chance of winning for whoever is to hook, with these places full.
        double Chance(int left, int m, int o, bool first)
        {
            if (!first && known.TryGetValue((left, m), out double was)) return was;
            var mouth = new int[Pieces];
            for (int k = 0; k < Pieces; k++) if ((left >> k & 1) != 0) mouth[k] = start[k];
            int held = Weight(mouth);
            double top = -1;
            for (int k = 0; k < Pieces; k++)
            {
                if (mouth[k] == 0) continue;
                double safe = 1 - SnapChance(Difficulty.Hard, Tightness(mouth, k), held - Junk[mouth[k]].Weight - spring);
                double v = safe <= 0 ? 0 : safe * (m + 1 >= 5 ? 1 : 1 - Chance(left & ~(1 << k), o, m + 1, false));
                if (v > top) { top = v; if (first) best = k; }
            }
            return known[(left, m)] = Math.Max(0, top);
        }
    }

    // ── Words ───────────────────────────────────────────────────────

    public static string Feel(double tightness) => tightness switch { < 0.2 => "Lying loose", < 0.45 => "A bit stuck", < 0.7 => "Well buried", _ => "Wedged in" };
    private static string Cap(string s) => char.ToUpperInvariant(s[0]) + s[1..];

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        int held = Held(board), spring = board.GetCount(SpringCell);
        string jaw = $"The junk weighs {held}, and the jaw snaps below {spring}.";
        if (board.GetCount(PickedCell) is not (var picked and > 0)) return $"Pick something to hook. {jaw}";
        var (what, weight) = Junk[board.GetCount(picked - 1)];
        int spare = Spare(board, picked - 1);
        return $"{Cap(what)}, weight {weight}: {Feel(Tightness(Mouth(board), picked - 1)).ToLowerInvariant()}. {jaw} "
            + spare switch { < 0 => "Without this it will snap, however steady you are.", 0 => "Without this there is nothing to spare: only a perfect hook will do.", _ => $"That leaves {spare} to spare for an unsteady hand." };
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom) return "Filled the shark's mouth";
        string what = Junk[before.GetCount(to)].Name;
        if (from == -1) return $"Eyed the {what}";
        return after.GetCount(SnapsCell) > before.GetCount(SnapsCell) ? $"Hooked the {what}: SNAP!" : $"Hooked out the {what}";
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => Pieces;
    public override int Rows(int size) => 6;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("🪝", false);

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (piece == PieceType.None) return "";
        if (cell < Pieces) return $"In the mouth: {Junk[count].Name}, weight {Junk[count].Weight}";
        return cell < ScoreCells ? $"Landed: {Junk[count].Name}" : $"Player {(int)owner} has landed {count}";
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible) =>
        piece == PieceType.None ? ("", "look-off") : cell < Pieces ? ($"{Junk[count].Name} {Junk[count].Weight}", "look-tile") : (cell < ScoreCells ? Junk[count].Name : $"{count}", LookOf(owner));
}
