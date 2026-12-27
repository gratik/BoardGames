using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BoardGames.App.Core.Models;
using static BoardGames.App.Core.Services.LafoPhysics;

namespace BoardGames.App.Core.Services;

/// <summary>Tonga's game of pitching coconut-shell discs along a long mat.</summary>
public sealed class LafoRules : TableGame
{
    public LafoRules() : this(new Random()) { }
    public LafoRules(Random random) : base(random) { }

    public override GameType Type => GameType.Lafo;
    protected override int GridSize => Size;
    private double _nextExtra;

    public const int Size = 24, PerSide = 5, AimRows = 20, AimColumns = 11, DiscColumn = 12, StateColumn = 13;
    public const int Out = 100_000_000, PitchFrom = 2000, HardFrom = 2100, KeepFrom = 2200, ClearFrom = 2300;
    public const int TurnCell = Size * Size - 1;

    public static readonly int[] Variants = [10, 5, 15];

    public static readonly int
        XPointsCell = 0 * Size + StateColumn,
        OPointsCell = 1 * Size + StateColumn,
        EndCell = 2 * Size + StateColumn,
        FirstCell = 3 * Size + StateColumn,
        AimCell = 4 * Size + StateColumn,
        ShotsCell = 5 * Size + StateColumn,
        LastDiscCell = 6 * Size + StateColumn,
        LastTargetCell = 7 * Size + StateColumn,
        LastExtraCell = 8 * Size + StateColumn,
        ScoredCell = 9 * Size + StateColumn,
        ScoredPointsCell = 10 * Size + StateColumn;

    public static int DiscCell(int row) => row * Size + DiscColumn;
    public static int AimCellAt(int row, int column) => row * Size + column;

    public static int EncodePos(double x, double y)
    {
        int ex = (int)Math.Round(x * 10) + 4000;
        int ey = (int)Math.Round(y * 10) + 1;
        return ex * 100_000 + ey;
    }

    public static (double X, double Y) DecodePos(int count) =>
        ((count / 100_000 - 4000) / 10.0, (count % 100_000 - 1) / 10.0);

    public static (double X, double Y) AimPoint(int row, int column) =>
        ((column - 5) * 50.0, 2950.0 - row * 100.0);

    private static bool ValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    public static bool OnMat(Board board, int disc) => board.GetCount(DiscCell(disc)) > 0 && board.GetCount(DiscCell(disc)) != Out;

    public static (double X, double Y) DiscAt(Board board, int disc) => DecodePos(board.GetCount(DiscCell(disc)));

    public static (Player Side, int Points) ScoreLying(Board board)
    {
        if (!ValidBoard(board)) return (Player.None, 0);

        double xFar = double.NegativeInfinity, oFar = double.NegativeInfinity;
        int xCount = 0, oCount = 0;
        for (int d = 0; d < PerSide * 2; d++)
        {
            if (!OnMat(board, d)) continue;
            var pos = DiscAt(board, d);
            if (board[DiscCell(d)] == Player.X)
            {
                xCount++;
                if (pos.Y > xFar) xFar = pos.Y;
            }
            else if (board[DiscCell(d)] == Player.O)
            {
                oCount++;
                if (pos.Y > oFar) oFar = pos.Y;
            }
        }
        if (xCount == 0 && oCount == 0) return (Player.None, 0);
        if (xCount > 0 && oCount > 0 && xFar == oFar) return (Player.None, 0);

        if (xCount > 0 && (oCount == 0 || xFar > oFar))
        {
            int points = oCount == 0
                ? xCount
                : Enumerable.Range(0, PerSide * 2).Count(d => board[DiscCell(d)] == Player.X && OnMat(board, d) && DiscAt(board, d).Y > oFar);
            return (Player.X, points);
        }
        if (oCount > 0)
        {
            int points = xCount == 0
                ? oCount
                : Enumerable.Range(0, PerSide * 2).Count(d => board[DiscCell(d)] == Player.O && OnMat(board, d) && DiscAt(board, d).Y > xFar);
            return (Player.O, points);
        }
        return (Player.None, 0);
    }

    protected override void LayOut(Board board)
    {
        for (int d = 0; d < PerSide * 2; d++)
        {
            int cell = DiscCell(d);
            board.MakeMove(cell, d < PerSide ? Player.X : Player.O, PieceType.Pawn);
            board.SetCount(cell, 0);
        }
        board.SetCount(XPointsCell, 0);
        board.SetCount(OPointsCell, 0);
        board.SetCount(EndCell, 1);
        board.SetCount(FirstCell, 1);
        board.SetCount(AimCell, 0);
        board.SetCount(ShotsCell, 0);
        board.SetCount(LastDiscCell, 0);
        board.SetCount(LastTargetCell, 0);
        board.SetCount(LastExtraCell, 0);
        board.SetCount(ScoredCell, 0);
        board.SetCount(ScoredPointsCell, 0);
    }

    protected override void Deal(Board board, Random rng)
    {
        // The deal starts the mat; it has no luck and is intentionally seed-free.
    }

    private static bool EndFinished(Board board) => StageOf(board) == Stage.Playing && board.GetCount(ShotsCell) == 10;

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        if (EndFinished(board)) return;
        for (int r = 0; r < AimRows; r++)
            for (int c = 0; c < AimColumns; c++)
                into.Add((-1, AimCellAt(r, c)));
        for (int d = 0; d < PerSide * 2; d++)
            if (board[DiscCell(d)] == player && OnMat(board, d))
                into.Add((-1, DiscCell(d)));
    }

    private bool HasSecondDisc(Board board, Player player)
    {
        int pitched = 0;
        for (int d = player == Player.X ? 0 : PerSide; d < (player == Player.X ? PerSide : PerSide * 2); d++)
            if (board.GetCount(DiscCell(d)) != 0) pitched++;
        return pitched >= 1;
    }

    private bool HasAim(Board board) => board.GetCount(AimCell) != 0;

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        if (StageOf(board) != Stage.Playing) yield break;
        if (EndFinished(board))
        {
            yield return new GameAction("Clear the mat", ClearFrom, TurnCellOf(board), Primary: true);
            yield break;
        }
        if (!CanAct(board, player)) yield break;
        if (HasAim(board))
        {
            yield return new GameAction("Pitch", PitchFrom + 13, TurnCellOf(board), Primary: true,
                Hand: new HandControl("drop", "Pitch", "Let it go at the mark", 0.5, 0.8, 13, "A clean pitch", "A wobble"));
            yield return new GameAction("Pitch hard", HardFrom + 13, TurnCellOf(board),
                Hand: new HandControl("drop", "Pitch hard", "Let it go at the mark", 0.5, 0.8, 13, "A clean pitch", "A wobble"));
        }
        if (HasSecondDisc(board, player))
            yield return new GameAction("Keep it back", KeepFrom, TurnCellOf(board));
    }

    protected override IEnumerable<int> SkillDestinations(Board board, Player player, int from)
    {
        if (EndFinished(board) || !HasAim(board)) return [];
        if (from >= PitchFrom && from <= PitchFrom + 20) return [TurnCellOf(board)];
        if (from >= HardFrom && from <= HardFrom + 20) return [TurnCellOf(board)];
        return [];
    }

    protected override bool AllowsHidden(Board board, Player player, int from, int to) =>
        HasAim(board) && to == TurnCellOf(board) &&
        ((from >= PitchFrom && from <= PitchFrom + 20) || (from >= HardFrom && from <= HardFrom + 20));

    private static (double X, double Y) ClampedTarget(double x, double y)
    {
        x = Math.Clamp(x, -390, 390);
        y = Math.Clamp(y, 0, 3900);
        return (x, y);
    }

    private static int? NextDisc(Board board, Player player)
    {
        int from = player == Player.X ? 0 : PerSide;
        int to = player == Player.X ? PerSide : PerSide * 2;
        for (int d = from; d < to; d++)
            if (board.GetCount(DiscCell(d)) == 0) return d;
        return null;
    }

    private static int PitchedCount(Board board, Player player)
    {
        int from = player == Player.X ? 0 : PerSide, to = player == Player.X ? PerSide : PerSide * 2, n = 0;
        for (int d = from; d < to; d++) if (board.GetCount(DiscCell(d)) != 0) n++;
        return n;
    }

    private static (double X, double Y) AimTarget(Board board)
    {
        int aim = board.GetCount(AimCell);
        if (aim == 0) return (0, 0);
        int cell = aim - 1;
        if (cell % Size == DiscColumn)
        {
            int disc = cell / Size;
            if (disc >= 0 && disc < PerSide * 2 && OnMat(board, disc))
                return DiscAt(board, disc);
        }
        int r = cell / Size, c = cell % Size;
        if (r >= 0 && r < AimRows && c >= 0 && c < AimColumns)
            return AimPoint(r, c);
        return (0, 0);
    }

    private int Sign(Board board)
    {
        long sum = 0;
        for (int d = 0; d < PerSide * 2; d++)
            sum += board.GetCount(DiscCell(d));
        int aim = board.GetCount(AimCell);
        long value = board.GetCount(ShotsCell) * 7L + aim + sum / 10;
        return (value & 1) == 0 ? 1 : -1;
    }

    private void Pitch(Board board, Player player, int result, double extra, (double X, double Y)? overriddenTarget = null)
    {
        int? discIndex = NextDisc(board, player);
        if (discIndex is not int disc) return;

        var baseTarget = overriddenTarget ?? AimTarget(board);
        int e = result - 10;
        double s = Sign(board);
        double tx = baseTarget.X + e * (6 + 0.004 * baseTarget.Y);
        double ty = baseTarget.Y + s * Math.Abs(e) * (4 + 0.012 * baseTarget.Y);
        var target = ClampedTarget(tx, ty);

        var discs = new List<Disc>();
        var which = new List<int>();
        for (int d = 0; d < PerSide * 2; d++)
        {
            if (!OnMat(board, d)) continue;
            var p = DiscAt(board, d);
            discs.Add(new Disc { X = p.X, Y = p.Y, R = Radius, M = 1 });
            which.Add(d);
        }
        var pitched = new Disc { X = 0, Y = 0, R = Radius, M = 1 };
        discs.Add(pitched);

        Launch(pitched, target.X, target.Y, extra);
        Run(discs.ToArray());

        for (int i = 0; i < which.Count; i++)
        {
            var d = discs[i];
            board.SetCount(DiscCell(which[i]), d.Live ? EncodePos(d.X, d.Y) : Out);
        }
        board.SetCount(DiscCell(disc), pitched.Live ? EncodePos(pitched.X, pitched.Y) : Out);

        board.SetCount(LastDiscCell, disc + 1);
        board.SetCount(LastTargetCell, EncodePos(target.X, target.Y));
        board.SetCount(LastExtraCell, (int)extra);
        int shots = board.GetCount(ShotsCell) + 1;
        board.SetCount(ShotsCell, shots);

        if (shots == PerSide * 2)
            FinishEnd(board);
        else
            SetTurn(board, player == Player.X ? Player.O : Player.X);
    }

    private void FinishEnd(Board board)
    {
        var lying = ScoreLying(board);
        board.SetCount(ScoredCell, (int)lying.Side);
        board.SetCount(ScoredPointsCell, lying.Points);
        if (lying.Side != Player.None)
        {
            int cell = lying.Side == Player.X ? XPointsCell : OPointsCell;
            board.SetCount(cell, board.GetCount(cell) + lying.Points);
        }
        int target = Variants[Math.Clamp(board.Variant, 0, Variants.Length - 1)];
        if (board.GetCount(XPointsCell) >= target || board.GetCount(OPointsCell) >= target)
            Finish(board);
    }

    private static bool ClearMove(Board board, int from) =>
        StageOf(board) == Stage.Playing && board.GetCount(ShotsCell) == 10 && from == ClearFrom;

    protected override void Play(Board board, int from, int to, Player player)
    {
        if (ClearMove(board, from))
        {
            for (int d = 0; d < PerSide * 2; d++)
            {
                int cell = DiscCell(d);
                board.MakeMove(cell, d < PerSide ? Player.X : Player.O, PieceType.Pawn);
                board.SetCount(cell, 0);
            }
            board.SetCount(ShotsCell, 0);
            board.SetCount(AimCell, 0);
            board.SetCount(EndCell, board.GetCount(EndCell) + 1);
            int scorer = board.GetCount(ScoredCell);
            board.SetCount(ScoredCell, 0);
            board.SetCount(ScoredPointsCell, 0);
            int first = scorer == 0
                ? (board.GetCount(FirstCell) == 1 ? 2 : 1)
                : scorer;
            board.SetCount(FirstCell, first);
            board.SetCount(LastDiscCell, 0);
            board.SetCount(LastTargetCell, 0);
            board.SetCount(LastExtraCell, 0);
            SetTurn(board, first == 1 ? Player.X : Player.O);
            return;
        }

        if (to == TurnCellOf(board) && from >= KeepFrom && from < KeepFrom + 1)
        {
            if (PitchedCount(board, player) < 1) throw new InvalidOperationException("That isn't a move open now.");
            int? discIndex = NextDisc(board, player);
            if (discIndex is not int disc) return;
            board.SetCount(DiscCell(disc), Out);
            int shots = board.GetCount(ShotsCell) + 1;
            board.SetCount(ShotsCell, shots);
            if (shots == 10) FinishEnd(board);
            else SetTurn(board, player == Player.X ? Player.O : Player.X);
            return;
        }
        if (to == TurnCellOf(board) && from >= PitchFrom && from <= PitchFrom + 20)
        {
            if (!HasAim(board)) throw new InvalidOperationException("That isn't a move open now.");
            Pitch(board, player, from - PitchFrom, 0);
            return;
        }
        if (to == TurnCellOf(board) && from >= HardFrom && from <= HardFrom + 20)
        {
            if (!HasAim(board)) throw new InvalidOperationException("That isn't a move open now.");
            Pitch(board, player, from - HardFrom, 700);
            return;
        }
        if (from == -1)
        {
            board.SetCount(AimCell, to + 1);
            return;
        }
        throw new InvalidOperationException("That isn't a move open now.");
    }

    public override int ScoreOf(Board board, Player player)
    {
        if (!ValidBoard(board)) return 0;
        return board.GetCount(player == Player.X ? XPointsCell : OPointsCell);
    }

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        if (StageOf(board) == Stage.Over) return Encode(PitchFrom + 13, TurnCellOf(board));
        if (EndFinished(board)) return Encode(ClearFrom, TurnCellOf(board));
        if (HasAim(board))
        {
            int size = difficulty == Difficulty.Easy ? 0 : SteadyHand.Try(Random, difficulty, 0.4);
            int sign = difficulty == Difficulty.Easy ? 1 : (Random.Next(2) == 0 ? -1 : 1);
            int result = Math.Clamp(10 + size * sign, 0, 20);
            int from = _nextExtra > 0 ? HardFrom + result : PitchFrom + result;
            return Encode(from, TurnCellOf(board));
        }

        var candidates = AimCandidates(board);
        var stopwatch = Stopwatch.StartNew();
        var randomErrors = difficulty switch
        {
            Difficulty.Easy => new[] { 0 },
            Difficulty.Medium => new[] { -5, 0, 5 },
            _ => new[] { -9, -7, -5, -3, -1, 1, 3, 5, 9 }
        };
        if (difficulty == Difficulty.Easy && candidates.Count > 0)
        {
            candidates = candidates.Where((_, i) => i % 3 == 0).ToList();
        }
        if (difficulty == Difficulty.Easy && candidates.Count > 0)
        {
            _nextExtra = 0;
            return Encode(-1, AimCellAt(19, 0));
        }
        if (difficulty == Difficulty.Hard)
        {
            if (PitchedCount(board, player) >= 1)
                return Encode(KeepFrom, TurnCellOf(board));
            _nextExtra = 700;
            return Encode(-1, AimCellAt(0, 5));
        }

        (AimCandidate Aim, double Extra, int Error, double Value)? best = null;
        foreach (var aim in candidates)
        {
            if (stopwatch.ElapsedMilliseconds >= 900) break;
            foreach (double extra in difficulty == Difficulty.Easy ? new[] { 0.0 }
                : difficulty == Difficulty.Medium ? new[] { 700.0 } : new[] { 0.0, 700.0 })
            {
                if (difficulty == Difficulty.Easy && extra != 0) continue;
                foreach (int e in randomErrors)
                {
                    var clone = board.Clone();
                    clone.SetCount(AimCell, aim.Cell + 1);
                    var target = aim.Virtual ? aim.Target : AimTarget(clone);
                    Pitch(clone, player, 10 + e, extra, target);
                    double value = CandidateValue(clone, player);

                    if (difficulty == Difficulty.Hard && PitchedCount(board, player) <= 3)
                        value -= HardReplyCost(clone, player);

                    if (best == null || value > best.Value.Value + 1e-9)
                        best = (aim, extra, e, value);
                }
            }
        }

        if (difficulty == Difficulty.Medium)
        {
            if (PitchedCount(board, player) >= 1)
            {
                var keep = board.Clone();
                Keep(keep, player);
                double keepValue = CandidateValue(keep, player);
                if (difficulty == Difficulty.Hard && PitchedCount(board, player) <= 3)
                    keepValue -= HardReplyCost(keep, player);
                if (best == null || keepValue > best.Value.Value + 1e-9)
                {
                    int? keepDisc = NextDisc(board, player);
                    if (keepDisc is int kd)
                    {
                        // A keep is a separate legal button with no aim click.
                        _nextExtra = 0;
                        return PlanKeep(board, player, kd);
                    }
                }
            }
        }

        if (best == null)
        {
            _nextExtra = 0;
            if (candidates.Count > 0) return Encode(-1, candidates[0].Cell);
            return Encode(PitchFrom + 13, TurnCellOf(board));
        }
        _nextExtra = best.Value.Extra;
        return Encode(-1, best.Value.Aim.Cell);
    }

    private void Keep(Board board, Player player)
    {
        int? disc = NextDisc(board, player);
        if (disc is not int d) return;
        board.SetCount(DiscCell(d), Out);
        int shots = board.GetCount(ShotsCell) + 1;
        board.SetCount(ShotsCell, shots);
        if (shots == 10) FinishEnd(board);
        else SetTurn(board, player == Player.X ? Player.O : Player.X);
    }

    private int PlanKeep(Board board, Player player, int disc)
    {
        return Plan(board, player, [Encode(KeepFrom, TurnCellOf(board))]);
    }

    private readonly record struct AimCandidate(int Cell, bool Virtual, (double X, double Y) Target);

    private List<AimCandidate> AimCandidates(Board board)
    {
        var list = new List<AimCandidate>();
        for (int r = 0; r < AimRows; r += 2)
            for (int c = r % 4 == 0 ? 0 : 1; c < AimColumns; c += 2)
            {
                int cell = AimCellAt(r, c);
                var p = AimPoint(r, c);
                list.Add(new AimCandidate(cell, false, p));
                list.Add(new AimCandidate(cell, true, ClampedTarget(p.X, p.Y + 60)));
            }
        for (int d = 0; d < PerSide * 2; d++)
        {
            if (board[DiscCell(d)] != Player.None && OnMat(board, d))
            {
                var p = DiscAt(board, d);
                int cell = DiscCell(d);
                list.Add(new AimCandidate(cell, false, p));
                list.Add(new AimCandidate(cell, true, ClampedTarget(p.X, p.Y + 60)));
            }
        }
        return list;
    }

    private double CandidateValue(Board board, Player player)
    {
        var lying = ScoreLying(board);
        double value = lying.Side == Player.None ? 0 : (lying.Side == player ? 100.0 * lying.Points : -100.0 * lying.Points);
        Player other = player == Player.X ? Player.O : Player.X;
        value += 100.0 * (ScoreOf(board, player) - ScoreOf(board, other));
        double xFar = double.NegativeInfinity, oFar = double.NegativeInfinity;
        for (int d = 0; d < 10; d++)
        {
            if (!OnMat(board, d)) continue;
            double y = DiscAt(board, d).Y;
            if (d < PerSide) xFar = Math.Max(xFar, y); else oFar = Math.Max(oFar, y);
        }
        if (xFar == oFar && double.IsFinite(xFar))
            value += 0.001 * (xFar / 1000.0);
        return value;
    }

    private double HardReplyCost(Board position, Player player)
    {
        double worst = 0;
        Player other = player == Player.X ? Player.O : Player.X;
        foreach (var target in SimpleReplies(position, other))
        {
            var reply = position.Clone();
            reply.SetCount(AimCell, target.Cell + 1);
            Pitch(reply, other, 10, target.Extra, target.Target);
            var lying = ScoreLying(reply);
            double value = lying.Side == Player.None ? 0 : (lying.Side == other ? lying.Points : -lying.Points);
            if (value > worst) worst = value;
        }
        return worst;
    }

    private List<(int Cell, (double X, double Y) Target, double Extra)> SimpleReplies(Board board, Player player)
    {
        var list = new List<(int, (double X, double Y), double)>();
        int farDisc = -1;
        double far = -1;
        for (int d = 0; d < 10; d++)
        {
            if (!OnMat(board, d) || board[DiscCell(d)] != player) continue;
            double y = DiscAt(board, d).Y;
            if (y > far) { far = y; farDisc = d; }
        }
        if (farDisc >= 0)
            list.Add((DiscCell(farDisc), DiscAt(board, farDisc), 0));
        list.Add((AimCellAt(0, 5), (0, 2950), 0));
        return list;
    }

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        if (!ValidBoard(board)) return null;
        if (StageOf(board) == Stage.Undealt) return "Deal the discs";
        if (StageOf(board) == Stage.Over) return "The game is over";
        if (EndFinished(board)) return "Clear the mat";
        int left = PitchedCount(board, player);
        left = PerSide - left;
        var lying = ScoreLying(board);
        string score = lying.Side == Player.None ? "nobody would score" : $"{(lying.Side == Player.X ? "X" : "O")} would score {lying.Points}";
        return $"{(HasAim(board) ? "Pitch or keep it back" : "Aim at a point or disc")}. {name(player)} has {left} disc{(left == 1 ? "" : "s")} left. As the discs lie, {score}.";
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!ValidBoard(before)) return null;
        if (from >= DealFrom) return "Started the mat";
        if (from == KeepFrom)
        {
            string text = "Kept a disc back";
            if (before.GetCount(ShotsCell) < 10 && after.GetCount(ShotsCell) == 10)
            {
                int scored = after.GetCount(ScoredCell);
                if (scored != 0)
                    text += $"; {(scored == 1 ? "X" : "O")} scores {after.GetCount(ScoredPointsCell)}";
            }
            return text;
        }
        if (from == ClearFrom) return "Cleared the mat";
        if (from >= PitchFrom && from < PitchFrom + 21 || from >= HardFrom && from < HardFrom + 21)
        {
            int target = after.GetCount(LastTargetCell);
            if (target > 0)
            {
                var p = DecodePos(target);
                int pitchedDisc = after.GetCount(LastDiscCell) - 1;
                int onBefore = 0, onAfter = 0;
                for (int d = 0; d < 10; d++)
                {
                    if (OnMat(before, d)) onBefore++;
                    if (OnMat(after, d)) onAfter++;
                }
                int knocked = onBefore - onAfter;
                string baseText;
                if (pitchedDisc >= 0 && after.GetCount(DiscCell(pitchedDisc)) == Out)
                    baseText = "Pitched off the mat";
                else if (knocked > 0)
                    baseText = $"Pitched {p.Y / 1000:0.0} m, knocking {knocked} discs";
                else
                    baseText = $"Pitched to {p.Y / 1000:0.0} m";
                if (before.GetCount(ShotsCell) < 10 && after.GetCount(ShotsCell) == 10)
                {
                    int scored = after.GetCount(ScoredCell);
                    if (scored != 0)
                        baseText += $"; {(scored == 1 ? "X" : "O")} scores {after.GetCount(ScoredPointsCell)}";
                }
                return baseText;
            }
        }
        if (from == -1) return "Aimed";
        return null;
    }

    public override int Columns(int size) => 14;
    public override int Rows(int size) => 20;

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        int r = cell / Size, c = cell % Size;
        if (r < AimRows && c < AimColumns)
        {
            var p = AimPoint(r, c);
            return $"Aim, {(p.Y / 1000.0):0.1} m along";
        }
        if (c == DiscColumn && r < PerSide * 2)
        {
            string side = r < PerSide ? "Player 1" : "Player 2";
            if (count == Out) return $"{side}'s disc, kept or off the mat";
            if (count == 0) return $"{side}'s disc, not pitched";
            var p = DecodePos(count);
            return $"{side}'s disc, {p.Y / 1000.0:0.1} m along";
        }
        if (c == StateColumn && r <= 10)
            return r switch
            {
                0 => $"X points: {count}",
                1 => $"O points: {count}",
                2 => $"End: {count}",
                3 => $"Pitch first: Player {count}",
                4 => count == 0 ? "No aim" : "Aim set",
                5 => $"Shots: {count}",
                _ => ""
            };
        return "";
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        int r = cell / Size, c = cell % Size;
        if (r < AimRows && c < AimColumns) return ("+", "look-note");
        if (c == DiscColumn && r < PerSide * 2)
            return (r < PerSide ? "X" : "O", r < PerSide ? "look-x" : "look-o");
        if (c == StateColumn)
            return (count == 0 ? "" : count.ToString(), "look-note");
        return ("", "look-off");
    }
}
