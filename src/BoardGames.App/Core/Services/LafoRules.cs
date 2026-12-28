using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using static BoardGames.App.Core.Services.LafoPhysics;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Lafo, Tonga's game of pitching coconut-shell discs along a mat. Five discs each, in turn; then only the side whose
/// disc lies farthest scores, a point for each of its discs beyond the other side's best.
/// </summary>
/// <remarks>
/// Rows 0-17 of columns 0-10 are the places to aim at, always empty. Column 12 holds the discs, X's five and then O's:
/// a count of 0 is still in hand, <see cref="Out"/> is off the mat or kept back, anything else is its place
/// (<see cref="EncodePos"/>). Column 13 holds the points, the end, the aim and the last pitch, which the board plays again.
/// </remarks>
public sealed class LafoRules(Random random) : TableGame(random)
{
    public LafoRules() : this(new Random()) { }

    public const int Size = 24, PerSide = 5, Discs = 2 * PerSide, AimRows = 18, AimColumns = 11, DiscColumn = 12, StateColumn = 13;
    public const int Out = 100_000_000;
    /// <summary>Pitches add the steady hand's result, 0 to 20.</summary>
    public const int PitchFrom = 2000, HardFrom = 2100, KeepFrom = 2200, ClearFrom = 2300;
    /// <summary>How far beyond the aim a hard pitch would go.</summary>
    public const int HardExtra = 500;
    public const int TurnCell = Size * Size - 1;

    public const int XPointsCell = StateColumn, OPointsCell = Size + StateColumn, EndCell = 2 * Size + StateColumn, FirstCell = 3 * Size + StateColumn,
        AimCell = 4 * Size + StateColumn, ShotsCell = 5 * Size + StateColumn, LastDiscCell = 6 * Size + StateColumn, LastTargetCell = 7 * Size + StateColumn,
        LastExtraCell = 8 * Size + StateColumn, ScorerCell = 9 * Size + StateColumn, ScoredCell = 10 * Size + StateColumn;

    /// <summary>The points that win, by variant.</summary>
    public static readonly int[] Targets = [10, 5, 15];

    private static readonly HandControl Hand = new("drop", "Let go over the mark", "Dead on, and the disc goes just where you aimed", 0.3, 2.4, 13, "A clean pitch!", "A little off…");

    public override GameType Type => GameType.Lafo;
    protected override int GridSize => Size;
    protected override int MostPlayers => 2;
    protected override string DealLabel => "Roll out the mat";

    // ── Places ──────────────────────────────────────────────────────

    public static int DiscCell(int disc) => disc * Size + DiscColumn;
    public static int AimCellAt(int row, int column) => row * Size + column;
    public static (double X, double Y) AimPoint(int row, int column) => ((column - AimColumns / 2) * 50, 1750 - row * 100);

    /// <summary>A place to a tenth of a millimetre, as a count above 0.</summary>
    public static int EncodePos(double x, double y) => ((int)Math.Round(x * 10) + 4000) * 100_000 + (int)Math.Round(y * 10) + 1;
    public static (double X, double Y) DecodePos(int count) => ((count / 100_000 - 4000) / 10.0, (count % 100_000 - 1) / 10.0);

    private static Player OwnerOf(int disc) => disc < PerSide ? Player.X : Player.O;
    private static Player Other(Player p) => p == Player.X ? Player.O : Player.X;
    private static IEnumerable<int> DiscsOf(Player p) => Enumerable.Range(p == Player.X ? 0 : PerSide, PerSide);
    private static int InHand(Board board, Player p) => DiscsOf(p).Count(d => board.GetCount(DiscCell(d)) == 0);
    /// <summary>Every place on the mat counts for more than <see cref="Out"/>.</summary>
    public static bool OnMat(Board board, int disc) => board.GetCount(DiscCell(disc)) > Out;
    private static bool EndIsOver(Board board) => board.GetCount(ShotsCell) == Discs;

    /// <summary>Where the aim is: a disc on the mat, or a point. Null when there is none.</summary>
    public static (double X, double Y)? Aimed(Board board) => board.GetCount(AimCell) == 0 ? null : PlaceOf(board, board.GetCount(AimCell) - 1);
    private static (double X, double Y) PlaceOf(Board board, int cell) =>
        cell % Size == DiscColumn ? DecodePos(board.GetCount(cell)) : AimPoint(cell / Size, cell % Size);

    /// <summary>Who would score, and how much, as the discs lie.</summary>
    public static (Player Side, int Points) ScoreLying(Board board)
    {
        // The tenths of a millimetre along the mat, so that level means level.
        int[] Along(Player p) => [.. DiscsOf(p).Where(d => OnMat(board, d)).Select(d => board.GetCount(DiscCell(d)) % 100_000)];
        int[] x = Along(Player.X), o = Along(Player.O);
        int bestX = x.DefaultIfEmpty(0).Max(), bestO = o.DefaultIfEmpty(0).Max();
        return bestX == bestO ? (Player.None, 0) : bestX > bestO ? (Player.X, x.Count(y => y > bestO)) : (Player.O, o.Count(y => y > bestX));
    }

    // ── The table ───────────────────────────────────────────────────

    protected override void LayOut(Board board)
    {
        for (int d = 0; d < Discs; d++) Set(board, DiscCell(d), OwnerOf(d), PieceType.Pawn, 0);
        Set(board, XPointsCell, Player.X, PieceType.Mark, 0);
        Set(board, OPointsCell, Player.O, PieceType.Mark, 0);
        Set(board, EndCell, Player.None, PieceType.Mark, 1);
        for (int cell = FirstCell; cell <= ScoredCell; cell += Size) board.SetCount(cell, 0);
        board.SetCount(FirstCell, (int)Player.X);
        Set(board, AimCell, Player.None, PieceType.Mark, 0);
    }

    /// <summary>There is no luck in the game: the deal only starts it.</summary>
    protected override void Deal(Board board, Random rng) { }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        if (EndIsOver(board)) return;
        for (int row = 0; row < AimRows; row++)
            for (int column = 0; column < AimColumns; column++) into.Add((-1, AimCellAt(row, column)));
        for (int d = 0; d < Discs; d++) if (OnMat(board, d)) into.Add((-1, DiscCell(d)));
    }

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        if (EndIsOver(board)) { yield return new GameAction("Clear the mat", ClearFrom, TurnCell, Primary: true); yield break; }
        if (Aimed(board) is not null)
        {
            yield return new GameAction("Pitch", PitchFrom, TurnCell, Primary: true, Hand: Hand);
            yield return new GameAction("Pitch hard", HardFrom, TurnCell, Hand: Hand);
        }
        if (InHand(board, player) < PerSide) yield return new GameAction("Keep it back", KeepFrom, TurnCell);
    }

    protected override IEnumerable<int> SkillDestinations(Board board, Player player, int from) =>
        !EndIsOver(board) && Aimed(board) is not null && from is >= PitchFrom and <= PitchFrom + 20 or >= HardFrom and <= HardFrom + 20 ? [TurnCell] : [];

    protected override void Play(Board board, int from, int to, Player player)
    {
        if (from == -1) { board.SetCount(AimCell, to + 1); return; }
        if (from == ClearFrom) { ClearMat(board); return; }
        int disc = DiscsOf(player).First(d => board.GetCount(DiscCell(d)) == 0);
        if (from == KeepFrom)
        {
            board.SetCount(DiscCell(disc), Out);
            board.SetCount(LastDiscCell, 0);
        }
        else
        {
            bool hard = from >= HardFrom;
            int error = from - (hard ? HardFrom : PitchFrom) - 10;
            Pitch(board, disc, Target(Aimed(board)!.Value, error, DriftsLong(board)), hard ? HardExtra : 0);
        }
        board.SetCount(AimCell, 0);
        board.SetCount(ShotsCell, board.GetCount(ShotsCell) + 1);
        if (EndIsOver(board)) CountEnd(board); else SetTurn(board, Other(player));
    }

    /// <summary>Whether a poor pitch runs long or short: nobody can foresee it, but it is the same whenever the game is played again.</summary>
    private static bool DriftsLong(Board board)
    {
        long sum = board.GetCount(ShotsCell) * 7L + board.GetCount(AimCell) - 1;
        for (int d = 0; d < Discs; d++) sum += board.GetCount(DiscCell(d)) / 10;
        return sum % 2 == 0;
    }

    /// <summary>Where a pitch really goes: the farther the aim, the more a hand's error (-10 to 10) tells.</summary>
    public static int Target((double X, double Y) aim, int error, bool tooLong)
    {
        double x = aim.X + error * (6 + 0.004 * aim.Y);
        double y = aim.Y + (tooLong ? 1 : -1) * Math.Abs(error) * (4 + 0.012 * aim.Y);
        return EncodePos(Math.Clamp(x, -390, 390), Math.Clamp(y, 0, 2700));
    }

    /// <summary>Slides a disc along the mat, and records how for the board to show.</summary>
    private static void Pitch(Board board, int disc, int target, int extra)
    {
        var lying = Enumerable.Range(0, Discs).Where(d => OnMat(board, d)).ToList();
        var discs = lying.Select(d => DecodePos(board.GetCount(DiscCell(d)))).Select(p => new Disc(p.X, p.Y)).Append(new Disc(0, 0)).ToArray();
        var (x, y) = DecodePos(target);
        Launch(discs[^1], x, y, extra);
        Run(discs);
        lying.Add(disc);
        for (int k = 0; k < discs.Length; k++) board.SetCount(DiscCell(lying[k]), discs[k].Live ? EncodePos(discs[k].X, discs[k].Y) : Out);
        board.SetCount(LastDiscCell, disc + 1);
        board.SetCount(LastTargetCell, target);
        board.SetCount(LastExtraCell, extra);
    }

    private static void CountEnd(Board board)
    {
        var (side, points) = ScoreLying(board);
        board.SetCount(ScorerCell, (int)side);
        board.SetCount(ScoredCell, points);
        // The scorer pitches first in the next end. If nobody scored, the other player does.
        SetTurn(board, side != Player.None ? side : Other((Player)board.GetCount(FirstCell)));
        if (side == Player.None) return;
        int cell = side == Player.X ? XPointsCell : OPointsCell, total = board.GetCount(cell) + points;
        board.SetCount(cell, total);
        if (total >= Targets[board.Variant]) Finish(board);
    }

    private static void ClearMat(Board board)
    {
        for (int d = 0; d < Discs; d++) board.SetCount(DiscCell(d), 0);
        foreach (int cell in new[] { ShotsCell, LastDiscCell, LastTargetCell, LastExtraCell, ScorerCell, ScoredCell }) board.SetCount(cell, 0);
        board.SetCount(EndCell, board.GetCount(EndCell) + 1);
        board.SetCount(FirstCell, (int)ToAct(board));
    }

    public override int ScoreOf(Board board, Player player) => board.GetCount(player == Player.X ? XPointsCell : OPointsCell);

    // ── The computer ────────────────────────────────────────────────

    /// <summary>How hard the game is on a computer's hand (see <see cref="SteadyHand.Try"/>).</summary>
    private const double Difficult = 0.4;

    /// <summary>Errors to expect of its own hand, spread evenly from its best to its worst, and turned to either side in turn.</summary>
    private static int[] Expected(Difficulty difficulty, int many)
    {
        var tries = SteadyHand.Samples(200, rng => SteadyHand.Try(rng, difficulty, Difficult));
        return [.. Enumerable.Range(0, many).Select(k => (int)tries[(2 * k + 1) * tries.Length / (2 * many)] * (k % 2 == 0 ? 1 : -1))];
    }

    private readonly record struct Choice(int Aim, bool Hard, double Value);

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        if (EndIsOver(board)) return Encode(ClearFrom, TurnCell);
        var moves = new List<(int From, int To)>();
        AddMoves(board, player, moves);
        var all = moves.SelectMany(m => new[] { new Choice(m.To, false, 0), new Choice(m.To, true, 0) }).ToList();

        Choice best;
        if (difficulty == Difficulty.Easy)
        {
            // A handful of ideas, each judged as if the hand never erred.
            best = Best(all.OrderBy(_ => Random.Next()).Take(12), c => Expect(board, player, c, [0], false));
        }
        else
        {
            // Every other point is enough. A first look, as if the hand never erred, leaves the likely ones for a closer one.
            bool hard = difficulty == Difficulty.Hard;
            List<Choice> Likely(IEnumerable<Choice> from, int keep, int[] errors) =>
                [.. from.Select(c => c with { Value = Expect(board, player, c, errors, false) }).OrderByDescending(c => c.Value).Take(keep)];
            var likely = Likely(Likely(all.Where(c => c.Aim % Size == DiscColumn || (c.Aim / Size + c.Aim % Size) % 2 == 0), 40, [0]), hard ? 10 : 1, Expected(difficulty, 3));
            best = hard ? Best(likely, c => Expect(board, player, c, Expected(difficulty, 9), true)) : likely[0];
            // A disc that would more likely spoil the lie than better it stays in the hand.
            if (InHand(board, player) < PerSide && Lie(board, player, hard) >= best.Value) return Encode(KeepFrom, TurnCell);
        }
        int error = SteadyHand.Try(Random, difficulty, Difficult) * (Random.Next(2) == 0 ? 1 : -1);
        int pitch = Encode((best.Hard ? HardFrom : PitchFrom) + 10 + error, TurnCell);
        return board.GetCount(AimCell) == best.Aim + 1 ? pitch : Plan(board, player, [Encode(-1, best.Aim), pitch]);
    }

    private static Choice Best(IEnumerable<Choice> choices, Func<Choice, double> value) =>
        choices.Select(c => c with { Value = value(c) }).MaxBy(c => c.Value);

    /// <summary>What a pitch comes to on average over these errors, half of them long and half short.</summary>
    private static double Expect(Board board, Player player, Choice choice, int[] errors, bool answered)
    {
        var aim = PlaceOf(board, choice.Aim);
        double sum = 0;
        for (int k = 0; k < errors.Length; k++) sum += Lie(After(board, player, Target(aim, errors[k], k / 2 % 2 == 0), choice.Hard ? HardExtra : 0), player, answered);
        return sum / errors.Length;
    }

    private static Board After(Board board, Player player, int target, int extra)
    {
        var after = board.Clone();
        Pitch(after, DiscsOf(player).First(d => board.GetCount(DiscCell(d)) == 0), target, extra);
        return after;
    }

    /// <summary>How good the lie is for a player: the points as they are, how far its best disc is, and (when asked) after the other's best simple answer.</summary>
    private static double Lie(Board board, Player player, bool answered)
    {
        var (side, points) = ScoreLying(board);
        int[] mine = [.. DiscsOf(player).Where(d => OnMat(board, d))], theirs = [.. DiscsOf(Other(player)).Where(d => OnMat(board, d))];
        double Farthest(int[] discs) => discs.Length == 0 ? 0 : discs.Max(d => DecodePos(board.GetCount(DiscCell(d))).Y);
        double now = (side == player ? points : -points) + 0.0005 * (Farthest(mine) - Farthest(theirs));
        if (!answered || InHand(board, Other(player)) == 0) return now;

        double worst = now;
        if (mine.Length > 0)
        {
            var (x, y) = DecodePos(board.GetCount(DiscCell(mine.MaxBy(d => board.GetCount(DiscCell(d)) % 100_000))));
            worst = Math.Min(worst, Lie(After(board, Other(player), EncodePos(x, y), HardExtra), player, false));
            if (y < Length - 100) worst = Math.Min(worst, Lie(After(board, Other(player), EncodePos(x > 0 ? x - 100 : x + 100, y + 90), 0), player, false));
        }
        else worst = Math.Min(worst, Lie(After(board, Other(player), EncodePos(0, Length - 250), 0), player, false));
        // The answer won't always come off.
        return (now + worst) / 2;
    }

    // ── Words ───────────────────────────────────────────────────────

    private static string Metres(double y) => FormattableString.Invariant($"{y / 1000:0.00} m");

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        var (side, points) = ScoreLying(board);
        if (StageOf(board) == Stage.Over || EndIsOver(board))
            return (side == Player.None ? "Nobody scores in this end." : $"{name(side)} scores {points}.") + (StageOf(board) == Stage.Over ? "" : " Clear the mat for the next end.");
        string todo = Aimed(board) is { } aim ? $"Aiming {Metres(aim.Y)} along. Pitch, or click somewhere else" : "Click a place on the mat, or a disc, to aim at";
        int left = InHand(board, player);
        string lie = board.GetCount(ShotsCell) == 0 ? "" : side == Player.None ? " Nobody would score as they lie." : $" As they lie, {name(side)} would score {points}.";
        return $"{todo}. {left} {(left == 1 ? "disc" : "discs")} left.{lie}";
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (from >= DealFrom) return "Rolled out the mat";
        if (from == ClearFrom) return "Cleared the mat";
        if (from == -1) return "Took aim";
        string text = "Kept a disc back";
        if (from != KeepFrom)
        {
            int place = after.GetCount(DiscCell(after.GetCount(LastDiscCell) - 1));
            int gone = Enumerable.Range(0, Discs).Count(d => OnMat(before, d) && !OnMat(after, d));
            text = (place == Out ? "Pitched off the mat" : $"Pitched to {Metres(DecodePos(place).Y)}")
                + (gone == 0 ? "" : $", knocking {gone} {(gone == 1 ? "disc" : "discs")} off");
        }
        if (!EndIsOver(after)) return text;
        var scorer = (Player)after.GetCount(ScorerCell);
        return text + (scorer == Player.None ? "; nobody scores" : $"; {scorer} scores {after.GetCount(ScoredCell)}");
    }

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        int row = cell / Size, column = cell % Size;
        if (column < AimColumns && row < AimRows)
        {
            var (x, y) = AimPoint(row, column);
            return $"{Metres(y)} along, {(x == 0 ? "in the middle" : $"{Math.Abs(x) / 10:0} cm {(x < 0 ? "left" : "right")}")}";
        }
        if (column == DiscColumn && row < Discs)
            return $"Player {(int)OwnerOf(row)}'s disc, " + (count == 0 ? "in hand" : count == Out ? "out" : $"{Metres(DecodePos(count).Y)} along");
        return cell switch
        {
            XPointsCell => $"Player 1: {Counted.Of(count, "point")}",
            OPointsCell => $"Player 2: {Counted.Of(count, "point")}",
            EndCell => $"End {count}",
            _ => "",
        };
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible) => (cell / Size, cell % Size) switch
    {
        ( < AimRows, < AimColumns) => ("", "look-note"),
        ( < Discs, DiscColumn) => (count == Out ? "–" : "●", owner == Player.X ? "look-x" : "look-o"),
        _ when cell is XPointsCell or OPointsCell or EndCell => ($"{count}", "look-note"),
        _ => ("", "look-off"),
    };
    public override int Columns(int size) => StateColumn + 1;
    public override int Rows(int size) => AimRows;
}
