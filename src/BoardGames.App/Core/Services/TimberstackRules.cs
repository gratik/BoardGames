using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Timberstack, this app's own stacking-tower game (in the family of Leslie Scott's Jenga, 1983), for two to six.
/// The tower starts 18 levels high, three wooden blocks to a level, each level crossing the one below.
/// On your turn, pick a block below the top (and below the level under the top while the top is
/// unfinished), push it out with a steady hand, and lay it on top wherever you choose. Whoever topples
/// the tower loses, and the player before them, the last to lay a block safely, wins.
///
/// It is a game of balance and a steady hand, with no dice:
/// <list type="bullet">
/// <item><b>Balance.</b> Everything above a level rests on where that level's blocks cross the level
/// above them. The weight of it all has to sit over that patch: a full level, or one with both edge
/// blocks, holds the whole width; an edge and the middle, or the middle alone, holds only part of it;
/// a lone edge block never holds. Where you lay your block on top moves the weight.</item>
/// <item><b>A steady hand.</b> A block comes out in three pushes, each timed against a swaying marker.
/// How far each push was from the centre, 0 (dead centre) to 9, goes in the move. Pushes outside the
/// steady zone shake the tower; a tight block (some are wedged, and every block is held harder by the
/// weight above it) has a smaller zone and a faster marker, and you feel how tight it is when you pick it.
/// The shake sways the weight above each level, more for taller stacks above, and half of it is still
/// there on the next turn. Picking another block instead jiggles the tower a little.</item>
/// </list>
///
/// In the second rule set (<see cref="Drags"/>) blocks also slide and twist: a pull drags the level resting on
/// the block, and everything above that, the way the block goes; an edge block's drag also turns it; and
/// the block beside it slides along too (<see cref="Drag"/>). A block can be pushed out either way, and the
/// balance is worked out from where every block really lies (<see cref="Patch"/>).
///
/// The board is a 16-wide grid:
/// <list type="bullet">
/// <item>cells 0–143: the tower, level <c>L</c> (0 the bottom), place <c>p</c> (0, 1 the middle, 2) at
/// <c>3L + p</c>, holding a block whose count is its id + 1, plus 1000 × where it has slid to (<see cref="PackLie"/>);</item>
/// <item>cells 144–156: the state (<see cref="TurnCell"/> and the rest), and <see cref="HandCell"/>, where the
/// pulled block lies on the table until it is laid on top;</item>
/// <item>cells 160–213: each block's grip, 1–100 (<see cref="IsSecret"/>, never sent to the browser).</item>
/// </list>
/// Stacking the tower (which deals the grips) is <c>from = <see cref="StackFrom"/> + a seed</c>; picking a block
/// or a place on top is a click (<c>from = -1</c>); a pull is <c>from = <see cref="PullFrom"/> + the three
/// pushes as digits</c>, and <see cref="OtherWay"/> more to push it out the other way.
/// </summary>
public sealed class TimberstackRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.Timberstack;

    public const int Size = 16, Levels = 48, StartLevels = 18, Blocks = StartLevels * 3, TowerCells = Levels * 3;
    public const int TurnCell = 144, SelectedCell = 145, ShakeCell = 146, FallenCell = 147, LastCell = 148, MarginCell = 149,
        HandCell = 150, StackCell = 151, TightCell = 152, LastShakeCell = 153, LeanCell = 154, PicksCell = 155, WayCell = 156;
    public const int SecretStart = 160;
    public const int StackFrom = 100_000, Seeds = 20_000, PullFrom = 130_000, OtherWay = 1000;

    public static readonly int[] PlayerCounts = [2, 3, 4, 5, 6];
    public static readonly IReadOnlyList<string> Variants = ["Classic", "Blocks drag and twist"];

    /// <summary>The shake from feeling a second (or later) block in one turn.</summary>
    public const double PickShake = 0.03;

    /// <summary>The pushes used when the steady-hand control can't run: middling.</summary>
    public const int PlainPull = 333;

    private readonly Random _random;

    public TimberstackRules() : this(new Random()) { }
    public TimberstackRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    private static int PlayersIn(Board board) => Math.Clamp(board.Players, 2, PlayerTurns.Max);

    /// <summary>Whether blocks slide, twist and drag their neighbours in this rule set.</summary>
    public static bool Drags(Board board) => board.Variant == 1;

    // ── Cells ───────────────────────────────────────────────────────

    public static int Cell(int level, int place) => level * 3 + place;
    public static int LevelOf(int cell) => cell / 3;
    public static int PlaceOf(int cell) => cell % 3;
    public static bool IsTower(int cell) => cell >= 0 && cell < TowerCells;
    public static bool IsSecret(int index) => index >= SecretStart && index < SecretStart + Blocks;
    public static bool Has(Board board, int cell) => board.GetPiece(cell) != PieceType.None;
    public static int BlockAt(Board board, int cell) => board.GetCount(cell) % 1000 - 1;

    /// <summary>A block's grip, 0 (slides out) to 1 (wedged): for the rules, never for display.</summary>
    private static double Grip(Board board, int block) => (board.GetCount(SecretStart + block) - 1) / 99.0;

    public static bool Stacked(Board board) => board.GetCount(TurnCell) > 0;
    public static int Pulls(Board board) => Math.Max(0, board.GetCount(TurnCell) - 1);
    public static Player ToAct(Board board) => board[TurnCell];
    public static Player Toppler(Board board) => board[FallenCell];
    public static bool Fallen(Board board) => board.GetCount(FallenCell) > 0;
    public static int? Selected(Board board) => board.GetCount(SelectedCell) > 0 ? board.GetCount(SelectedCell) - 1 : null;
    public static bool Holding(Board board) => Has(board, HandCell);

    /// <summary>How much the tower is swaying, in block widths at a dozen levels up.</summary>
    public static double Shake(Board board) => board.GetCount(ShakeCell) / 1000.0;

    /// <summary>How tight the picked block is, 0 (slides out) to 1 (wedged): felt once it's picked.</summary>
    public static double Tightness(Board board) => board.GetCount(TightCell) / 1000.0;

    /// <summary>The narrowest balance margin after the last move, in block widths.</summary>
    public static double LastMargin(Board board) => board.GetCount(MarginCell) / 1000.0;

    /// <summary>The shake the last pull added (null before any pull this turn).</summary>
    public static double? LastShake(Board board) => board.GetCount(LastShakeCell) > 0 ? (board.GetCount(LastShakeCell) - 1) / 1000.0 : null;

    /// <summary>How many blocks a level holds.</summary>
    public static int InLevel(Board board, int level) =>
        (Has(board, Cell(level, 0)) ? 1 : 0) + (Has(board, Cell(level, 1)) ? 1 : 0) + (Has(board, Cell(level, 2)) ? 1 : 0);

    /// <summary>The highest level with a block in it.</summary>
    public static int Top(Board board)
    {
        for (int l = Levels - 1; l >= 0; l--) if (InLevel(board, l) > 0) return l;
        return -1;
    }

    // ── Setting up ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        for (int b = 0; b < Blocks; b++)
        {
            board.MakeMove(b, Player.None, PieceType.Pawn);
            board.SetCount(b, b + 1);
        }
        board.MakeMove(TurnCell, Player.X, PieceType.Mark);
        board.SetCount(MarginCell, (int)Math.Round(Balance(board, 0).Margin * 1000));
    }

    private static void Stack(Board board, int seed)
    {
        var rng = new Random(seed);
        for (int b = 0; b < Blocks; b++)
        {
            // Most blocks are middling; a few slide right out and a few are wedged.
            double g = (rng.NextDouble() + rng.NextDouble() + rng.NextDouble()) / 3;
            g = Math.Clamp((g - 0.5) * 1.6 + 0.5, 0, 1);
            board.SetCount(SecretStart + b, 1 + (int)Math.Round(g * 99));
        }
        board.SetCount(TurnCell, 1);
    }

    // ── Balance ─────────────────────────────────────────────────────

    /// <summary>
    /// Where a block's middle sits, in block widths from the tower's centre line: even levels run along x,
    /// their three blocks side by side across z; odd levels run along z.
    /// </summary>
    public static (double X, double Z) Centre(int cell)
    {
        int off = PlaceOf(cell) - 1;
        return LevelOf(cell) % 2 == 0 ? (0, off) : (off, 0);
    }

    /// <summary>The rectangle a level's blocks cover from above (empty when x0 &gt; x1).</summary>
    private static (double X0, double X1, double Z0, double Z1) Footprint(Board board, int level)
    {
        int lo = 3, hi = -1;
        for (int p = 0; p < 3; p++) if (Has(board, Cell(level, p))) { lo = Math.Min(lo, p); hi = Math.Max(hi, p); }
        if (hi < 0) return (1, -1, 1, -1);
        double a = lo - 1.5, b = hi - 0.5;
        return level % 2 == 0 ? (-1.5, 1.5, a, b) : (a, b, -1.5, 1.5);
    }

    /// <summary>
    /// The tower's balance. For every level, the weight of everything above it must sit over the patch
    /// where it crosses the level above (the bottom level over its own blocks); the shake sways that
    /// weight by <paramref name="shake"/> × the height above, in twelves of levels (up to 1.6). Returns
    /// the narrowest margin, in block widths (below 0 the tower falls), the level it's at (−1 the table),
    /// and the side it's leaning to (0 +x, 1 −x, 2 +z, 3 −z).
    /// </summary>
    public static (double Margin, int Level, int Direction) Balance(Board board, double shake)
    {
        if (Drags(board)) return Narrowest(Margins(board), Top(board), shake);
        int top = Top(board);
        double best = 10;
        int level = -1, dir = 0;
        double sx = 0, sz = 0;
        int n = 0;
        for (int l = top; l >= -1; l--)
        {
            if (n > 0)
            {
                var (x0, x1, z0, z1) = Footprint(board, l + 1);
                if (x0 > x1) return (-1, l + 1, 0);
                if (l >= 0)
                {
                    var f = Footprint(board, l);
                    if (f.X0 > f.X1) return (-1, l, 0);
                    (x0, x1, z0, z1) = (Math.Max(x0, f.X0), Math.Min(x1, f.X1), Math.Max(z0, f.Z0), Math.Min(z1, f.Z1));
                }
                double cx = sx / n, cz = sz / n;
                double sway = shake * (top - l) / 6.0;
                Span(x1 - cx - sway, 0);
                Span(cx - x0 - sway, 1);
                Span(z1 - cz - sway, 2);
                Span(cz - z0 - sway, 3);

                void Span(double m, int d)
                {
                    if (m < best) { best = m; level = l; dir = d; }
                }
            }
            if (l < 0) break;
            for (int p = 0; p < 3; p++)
                if (Has(board, Cell(l, p))) { var c = Centre(Cell(l, p)); sx += c.X; sz += c.Z; n++; }
        }
        return (best, level, dir);
    }

    // ── Sliding and twisting ────────────────────────────────────────

    /// <summary>
    /// Where a block lies: how far its middle has moved from its place, in block widths (<paramref name="X"/>,
    /// <paramref name="Z"/>), and how far it has turned, in radians from x towards z.
    /// </summary>
    public readonly record struct Lie(double X, double Z, double Turn);

    /// <summary>The furthest a block's lie is kept: 0.6 of a block width either way, and 0.3 radians.</summary>
    private const int SlideSteps = 60, TurnSteps = 30;

    /// <summary>A lie as a number, in hundredths: 0 for a block squarely in its place.</summary>
    public static int PackLie(Lie lie)
    {
        static int Step(double v, int max) => Math.Clamp((int)Math.Round(v * 100), -max, max);
        int x = Step(lie.X, SlideSteps), z = Step(lie.Z, SlideSteps), t = Step(lie.Turn, TurnSteps);
        const int w = 2 * SlideSteps + 1;
        return x == 0 && z == 0 && t == 0 ? 0 : 1 + (x + SlideSteps) + w * ((z + SlideSteps) + w * (t + TurnSteps));
    }

    public static Lie LieAt(Board board, int cell)
    {
        int n = board.GetCount(cell) / 1000 - 1;
        if (n < 0) return default;
        const int w = 2 * SlideSteps + 1;
        return new((n % w - SlideSteps) / 100.0, (n / w % w - SlideSteps) / 100.0, (n / w / w - TurnSteps) / 100.0);
    }

    private static void SetLie(Board board, int cell, Lie lie) => board.SetCount(cell, board.GetCount(cell) % 1000 + 1000 * PackLie(lie));

    /// <summary>The way a block comes out: towards the player (+x, or −z on the crossing levels), or away from them.</summary>
    private static (double X, double Z) WayOut(int cell, bool other)
    {
        double s = other ? -1 : 1;
        return LevelOf(cell) % 2 == 0 ? (s, 0) : (0, -s);
    }

    /// <summary>How far a pull drags what rests on the block, in block widths.</summary>
    public static double DragOf(double addedShake, double tightness) => 0.03 * tightness + 0.25 * addedShake;

    /// <summary>
    /// The drag of a pull, on the tower with the block already out: the level that rested on it, and all that
    /// stands on that level, move <paramref name="far"/> the way the block went. An edge block pulls off
    /// centre, so it turns them as well. The block next to it slides half as far along with it.
    /// </summary>
    private static void Drag(Board board, int cell, bool other, double far)
    {
        var way = WayOut(cell, other);
        var at = Centre(cell);
        double turn = 0.5 * far * (at.X * way.Z - at.Z * way.X);
        for (int c = Cell(LevelOf(cell) + 1, 0); c < TowerCells; c++)
        {
            if (!Has(board, c)) continue;
            var lie = LieAt(board, c);
            var home = Centre(c);
            double x = home.X + lie.X, z = home.Z + lie.Z;
            SetLie(board, c, new(lie.X + way.X * far - turn * z, lie.Z + way.Z * far + turn * x, lie.Turn + turn));
        }
        for (int p = 0; p < 3; p++)
        {
            int c = Cell(LevelOf(cell), p);
            if (Math.Abs(p - PlaceOf(cell)) != 1 || !Has(board, c)) continue;
            var lie = LieAt(board, c);
            SetLie(board, c, lie with { X = lie.X + way.X * far / 2, Z = lie.Z + way.Z * far / 2 });
        }
    }

    /// <summary>How a block laid on top lies: in line with the blocks beside it, or on a new level with the level under it.</summary>
    private static Lie LieOnTop(Board board, int cell)
    {
        foreach (int level in new[] { LevelOf(cell), LevelOf(cell) - 1 })
        {
            var lies = Enumerable.Range(0, 3).Select(p => Cell(level, p)).Where(c => IsTower(c) && c != cell && Has(board, c)).Select(c => LieAt(board, c)).ToList();
            if (lies.Count > 0) return new(lies.Average(l => l.X), lies.Average(l => l.Z), lies.Average(l => l.Turn));
        }
        return default;
    }

    /// <summary>The corners of a block seen from above, in order round it.</summary>
    private static (double X, double Z)[] Corners(Board board, int cell)
    {
        var lie = LieAt(board, cell);
        var home = Centre(cell);
        bool alongX = LevelOf(cell) % 2 == 0;
        double hx = alongX ? 1.5 : 0.5, hz = alongX ? 0.5 : 1.5;
        double cos = Math.Cos(lie.Turn), sin = Math.Sin(lie.Turn), cx = home.X + lie.X, cz = home.Z + lie.Z;
        (double X, double Z) At(double x, double z) => (cx + x * cos - z * sin, cz + x * sin + z * cos);
        return [At(-hx, -hz), At(hx, -hz), At(hx, hz), At(-hx, hz)];
    }

    /// <summary>The part of one convex shape inside another (both with their corners in order, turning the same way).</summary>
    private static List<(double X, double Z)> Overlap((double X, double Z)[] a, (double X, double Z)[] b)
    {
        var shape = a.ToList();
        for (int i = 0; i < b.Length && shape.Count > 0; i++)
        {
            var (p, q) = (b[i], b[(i + 1) % b.Length]);
            double Side((double X, double Z) c) => (q.X - p.X) * (c.Z - p.Z) - (q.Z - p.Z) * (c.X - p.X);
            var cut = new List<(double, double)>(shape.Count + 1);
            for (int k = 0; k < shape.Count; k++)
            {
                var (s, e) = (shape[k], shape[(k + 1) % shape.Count]);
                double ds = Side(s), de = Side(e);
                if (ds >= 0) cut.Add(s);
                if (ds >= 0 != de >= 0) { double t = ds / (ds - de); cut.Add((s.X + (e.X - s.X) * t, s.Z + (e.Z - s.Z) * t)); }
            }
            shape = cut;
        }
        return shape;
    }

    /// <summary>The outline round a set of points, corners in order.</summary>
    private static List<(double X, double Z)> Outline(List<(double X, double Z)> points)
    {
        points.Sort();
        if (points.Count < 3) return points;
        var hull = new List<(double X, double Z)>();
        for (int pass = 0; pass < 2; pass++)
        {
            int start = hull.Count;
            foreach (var p in points)
            {
                while (hull.Count >= start + 2)
                {
                    var (a, b) = (hull[^2], hull[^1]);
                    if ((b.X - a.X) * (p.Z - a.Z) - (b.Z - a.Z) * (p.X - a.X) > 1e-12) break;
                    hull.RemoveAt(hull.Count - 1);
                }
                hull.Add(p);
            }
            hull.RemoveAt(hull.Count - 1);
            points.Reverse();
        }
        return hull;
    }

    /// <summary>What carries everything above <paramref name="level"/>: the outline round every spot where its blocks touch the level above (level −1 is the table).</summary>
    private static List<(double X, double Z)> Patch(Board board, int level, (double X, double Z)[]?[] corners)
    {
        var points = new List<(double X, double Z)>();
        for (int p = 0; p < 3; p++)
        {
            if (corners[Cell(level + 1, p)] is not { } above) continue;
            if (level < 0) { points.AddRange(above); continue; }
            for (int q = 0; q < 3; q++)
                if (corners[Cell(level, q)] is { } below) points.AddRange(Overlap(above, below));
        }
        return Outline(points);
    }

    /// <summary>For the dragging rules: each level's margin with the tower still (index level + 1), and the side it is narrowest on.</summary>
    private static (double Margin, int Direction)[] Margins(Board board)
    {
        int top = Top(board);
        var corners = new (double X, double Z)[]?[TowerCells + 3];
        for (int c = 0; c <= Cell(top, 2); c++) if (Has(board, c)) corners[c] = Corners(board, c);
        var margins = new (double, int)[top + 1];
        double sx = 0, sz = 0;
        int n = 0;
        for (int l = top - 1; l >= -1; l--)
        {
            for (int p = 0; p < 3; p++)
            {
                int c = Cell(l + 1, p);
                if (!Has(board, c)) continue;
                var (home, lie) = (Centre(c), LieAt(board, c));
                sx += home.X + lie.X; sz += home.Z + lie.Z; n++;
            }
            var patch = Patch(board, l, corners);
            if (patch.Count < 3) { margins[l + 1] = (-1, 0); continue; }
            double best = 10;
            int dir = 0;
            for (int i = 0; i < patch.Count; i++)
            {
                var (a, b) = (patch[i], patch[(i + 1) % patch.Count]);
                double ex = b.X - a.X, ez = b.Z - a.Z, len = Math.Sqrt(ex * ex + ez * ez);
                if (len < 1e-9) continue;
                double m = (ex * (sz / n - a.Z) - ez * (sx / n - a.X)) / len;
                if (m >= best) continue;
                best = m;
                // The way out over this edge is to its right: (ez, −ex).
                dir = Math.Abs(ez) >= Math.Abs(ex) ? (ez > 0 ? 0 : 1) : (ex < 0 ? 2 : 3);
            }
            margins[l + 1] = (best, dir);
        }
        return margins;
    }

    private static (double Margin, int Level, int Direction) Narrowest((double Margin, int Direction)[] margins, int top, double shake)
    {
        (double, int, int) best = (10, -1, 0);
        for (int i = margins.Length - 1; i >= 0; i--)
        {
            double m = margins[i].Margin - shake * (top - (i - 1)) / 6.0;
            if (m < best.Item1) best = (m, i - 1, margins[i].Direction);
        }
        return best;
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        if (Fallen(board)) return LastSafe(board).WinFor();
        if (Stacked(board) && (Holding(board) ? PlacesOnTop(board).Count == 0 : Pullable(board).Count == 0)) return GameResult.Draw;
        return GameResult.InProgress;
    }

    /// <summary>Who wins when the tower falls: the player before the one who toppled it.</summary>
    private static Player LastSafe(Board board)
    {
        var players = PlayerTurns.InPlay(PlayersIn(board));
        return players.First(p => p.Next(players.Count) == Toppler(board));
    }

    private bool CanAct(Board board, Player p) =>
        IsValidBoard(board) && p != Player.None && ToAct(board) == p && CheckResult(board) == GameResult.InProgress;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => CanAct(board, player) ? [-1] : [];

    /// <summary>The blocks that may be pulled now: below the top level, and below the level under it while the top is unfinished.</summary>
    public static List<int> Pullable(Board board)
    {
        int top = Top(board);
        int below = InLevel(board, top) == 3 ? top : top - 1;
        var list = new List<int>();
        for (int l = 0; l < below; l++)
            for (int p = 0; p < 3; p++)
                if (Has(board, Cell(l, p))) list.Add(Cell(l, p));
        return list;
    }

    /// <summary>Where the block in hand may go: a free place on the top level, or on a new level once the top is full.</summary>
    public static List<int> PlacesOnTop(Board board)
    {
        int top = Top(board);
        int level = InLevel(board, top) == 3 ? top + 1 : top;
        if (level >= Levels) return [];
        return Enumerable.Range(0, 3).Select(p => Cell(level, p)).Where(c => !Has(board, c)).ToList();
    }

    public static bool IsStack(int from) => from >= StackFrom && from < StackFrom + Seeds;
    public static bool IsPull(int from) => from >= PullFrom && from < PullFrom + 2 * OtherWay;

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!CanAct(board, player)) return [];
        if (!Stacked(board)) return from == -1 || IsStack(from) ? [StackCell] : [];
        if (Holding(board)) return from == -1 ? PlacesOnTop(board) : [];
        if (IsPull(from)) return Selected(board) is int s && (from < PullFrom + OtherWay || Drags(board)) ? [s] : [];
        return from == -1 ? Pullable(board) : [];
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That isn't a move open now.");
        if (IsStack(from)) { Stack(board, from - StackFrom); return; }
        if (IsPull(from)) { Pull(board, to, player, (from - PullFrom) % OtherWay, from >= PullFrom + OtherWay); return; }
        if (Holding(board)) { Place(board, to, player); return; }
        Pick(board, to);
    }

    /// <summary>
    /// How hard the block in <paramref name="cell"/> is held: its own grip, and the weight above it. In a
    /// full level the middle block is pinched hardest; once a level has lost a block, the rest carry more.
    /// </summary>
    public static double TightnessOf(Board board, int cell) => Math.Clamp(0.55 * Grip(board, BlockAt(board, cell)) + Pinch(board, cell), 0, 1);

    /// <summary>The part of a block's tightness that anyone can see coming: the weight on it.</summary>
    public static double Pinch(Board board, int cell)
    {
        double load = Math.Clamp((Top(board) - LevelOf(cell)) / 24.0, 0, 1);
        bool full = InLevel(board, LevelOf(cell)) == 3;
        double share = full ? (PlaceOf(cell) == 1 ? 1.0 : 0.55) : 1.25;
        return 0.45 * load * share + (full && PlaceOf(cell) == 1 ? 0.1 : 0);
    }

    private static void Pick(Board board, int cell)
    {
        if (Selected(board) is int old && old == cell) return;
        int picks = board.GetCount(PicksCell);
        if (picks > 0) board.SetCount(ShakeCell, board.GetCount(ShakeCell) + (int)Math.Round(PickShake * 1000));
        board.SetCount(PicksCell, picks + 1);
        board.SetCount(SelectedCell, cell + 1);
        board.SetCount(TightCell, (int)Math.Round(TightnessOf(board, cell) * 1000));
    }

    /// <summary>The half-width of the steady zone, as a share of the marker's swing, for a block this tight.</summary>
    public static double Zone(double tightness) => 0.4 - 0.25 * tightness;

    /// <summary>How fast the marker swings, in radians a second, for a block this tight.</summary>
    public static double Swing(double tightness) => 2.0 + 2.0 * tightness;

    /// <summary>The steady-hand control for a block this tight.</summary>
    public static HandControl Hand(double tightness) =>
        new("steady", "Push it out: catch the marker in the green", $"It feels {Feel(tightness)}", Zone(tightness), Swing(tightness), PlainPull);

    /// <summary>The three pushes of a pull code, each 0 (dead centre) to 9 (the end of the swing).</summary>
    public static int[] Pushes(int code) => [code / 100 % 10, code / 10 % 10, code % 10];

    /// <summary>Whether a push landed in the steady zone.</summary>
    public static bool InZone(int push, double tightness) => (push + 0.5) / 10 <= Zone(tightness);

    /// <summary>
    /// How much a pull shakes the tower: a little for every push off centre (more the further off), much
    /// more for each push outside the steady zone, and more for a tight block.
    /// </summary>
    public static double ShakeOf(int code, double tightness)
    {
        double zone = Zone(tightness), total = 0;
        foreach (int d in Pushes(code))
        {
            double a = (d + 0.5) / 10.0;
            total += 0.6 * a * a + 0.8 * Math.Max(0, a - zone);
        }
        double raw = 0.3 * total * (0.6 + 0.8 * tightness);
        // However wild the pushes, one pull only shakes the tower so far.
        return raw / (1 + raw / 1.2);
    }

    private static void Pull(Board board, int cell, Player player, int code, bool other)
    {
        double added = ShakeOf(code, Tightness(board));
        double shake = Shake(board) + added;
        int count = board.GetCount(cell) % 1000;
        board.UndoMove(cell);
        if (Drags(board)) Drag(board, cell, other, DragOf(added, Tightness(board)));
        board.SetCount(WayCell, other ? 1 : 0);
        board.MakeMove(HandCell, player, PieceType.Pawn);
        board.SetCount(HandCell, count);
        board.SetCount(SelectedCell, 0);
        board.SetCount(ShakeCell, (int)Math.Round(shake * 1000));
        board.SetCount(LastShakeCell, (int)Math.Round(added * 1000) + 1);
        board.SetCount(LastCell, (cell + 1) * 1000 + HandCell + 1);
        Settle(board, player, shake);
    }

    private static void Place(Board board, int cell, Player player)
    {
        int count = board.GetCount(HandCell);
        board.UndoMove(HandCell);
        board.MakeMove(cell, Player.None, PieceType.Pawn);
        board.SetCount(cell, count);
        if (Drags(board)) SetLie(board, cell, LieOnTop(board, cell));
        board.SetCount(LastCell, (HandCell + 1) * 1000 + cell + 1);
        double shake = Shake(board);
        if (Settle(board, player, shake)) return;
        // The turn is over: the tower settles to half its sway.
        board.SetCount(ShakeCell, board.GetCount(ShakeCell) / 2);
        board.SetCount(TightCell, 0);
        board.SetCount(PicksCell, 0);
        board.SetCount(LastShakeCell, 0);
        board.SetCount(TurnCell, board.GetCount(TurnCell) + 1);
        board.MakeMove(TurnCell, player.Next(PlayersIn(board)), PieceType.Mark);
    }

    /// <summary>Checks the balance; if the tower falls, the mover loses. Returns whether it fell.</summary>
    private static bool Settle(Board board, Player player, double shake)
    {
        var (margin, _, dir) = Balance(board, shake);
        board.SetCount(MarginCell, (int)Math.Round(Math.Max(0, margin) * 1000));
        board.SetCount(LeanCell, dir + 1);
        if (margin >= 0) return false;
        board.MakeMove(FallenCell, player, PieceType.Mark);
        board.SetCount(FallenCell, 1);
        return true;
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => 0;
    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Actions ─────────────────────────────────────────────────────

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!CanAct(board, player)) return [];
        if (!Stacked(board)) return [new GameAction("🪵 Stack the tower", StackFrom + _random.Next(Seeds), StackCell, Primary: true, Cell: StackCell)];
        // The pushes are added to From by the steady-hand control (PlainPull where it can't run).
        if (!Holding(board) && Selected(board) is int sel && Drags(board))
            return
            [
                new GameAction("✋ Push it out towards you", PullFrom, sel, Primary: true, Cell: sel, Steady: Tightness(board)),
                new GameAction("🤚 Push it out the far side", PullFrom + OtherWay, sel, Steady: Tightness(board)),
            ];
        if (!Holding(board) && Selected(board) is int only)
            return [new GameAction("✋ Push it out", PullFrom, only, Primary: true, Cell: only, Steady: Tightness(board))];
        return [];
    }

    // ── Computer play ───────────────────────────────────────────────

    public static int Encode(int from, int to) => (from + 1) * 10000 + to;

    /// <summary>How unsteady each level's hand is: the spread of its pushes about the centre.</summary>
    public static double HandSpread(Difficulty difficulty) => difficulty switch { Difficulty.Easy => 0.34, Difficulty.Medium => 0.25, _ => 0.16 };

    private int AiPush(Difficulty difficulty, double tightness)
    {
        // A tight block's faster marker is harder for anyone to catch.
        double gauss = Math.Sqrt(-2 * Math.Log(1 - _random.NextDouble())) * Math.Cos(2 * Math.PI * _random.NextDouble());
        double a = Math.Abs(gauss) * HandSpread(difficulty) * (1 + 0.6 * tightness);
        return Math.Clamp((int)(a * 10), 0, 9);
    }

    /// <summary>
    /// The computer pulls the block least likely to bring the tower down with its own hand: it knows how
    /// much shake the tower can take after each pull, and how steady its hand is on a block as tight as it
    /// guesses that one to be. If the block it picks feels tighter than it hoped, it may try another. It
    /// lays its block where the tower stays steadiest; Hard, once that's safe, leaves the next player as
    /// little room as it can. Easy reads the tower roughly and has the shakiest hand; Hard the steadiest.
    /// </summary>
    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!CanAct(board, player)) return null;
        if (!Stacked(board)) return Encode(StackFrom + _random.Next(Seeds), StackCell);
        double shake = Shake(board);

        if (Holding(board))
        {
            var places = PlacesOnTop(board);
            var scored = places.Select(c => (Cell: c, Margin: Balance(Placed(board, c), shake).Margin)).ToList();
            if (difficulty == Difficulty.Easy) return Encode(-1, scored[_random.Next(scored.Count)].Cell);
            if (difficulty == Difficulty.Medium) return Encode(-1, scored.MaxBy(s => s.Margin).Cell);
            // Hard: safe first; then the riskier the next player's best pull, the better.
            double next = shake / 2;
            return Encode(-1, scored.MaxBy(s => s.Margin < 0.1 ? s.Margin - 10 : BestRisk(Placed(board, s.Cell), next, Difficulty.Medium) + 0.05 * Math.Min(s.Margin, 1)).Cell);
        }

        var ranked = Ranked(board, shake, difficulty);
        if (Selected(board) is int s)
        {
            double t = Tightness(board);
            // Felt it: if another block now looks clearly safer, try that instead (which jiggles the tower a little).
            if (difficulty != Difficulty.Easy && board.GetCount(PicksCell) < 3)
            {
                double here = FallChance(board, s, t, difficulty, shake);
                var other = ranked.FirstOrDefault(o => o.Cell != s);
                if (ranked.Count > 1 && FallChance(board, other.Cell, Guess(board, other.Cell), difficulty, shake + PickShake) < here - 0.03)
                    return Encode(-1, other.Cell);
            }
            int code = AiPush(difficulty, t) * 100 + AiPush(difficulty, t) * 10 + AiPush(difficulty, t);
            bool far = Drags(board) && (difficulty == Difficulty.Easy
                ? _random.Next(2) == 1
                : FallChance(board, s, t, difficulty, shake, true) < FallChance(board, s, t, difficulty, shake, false));
            return Encode(PullFrom + code + (far ? OtherWay : 0), s);
        }
        int pick = difficulty switch
        {
            Difficulty.Easy => ranked[_random.Next(Math.Min(ranked.Count, 8))].Cell,
            Difficulty.Medium => ranked[_random.Next(Math.Min(ranked.Count, 3))].Cell,
            _ => ranked[0].Cell,
        };
        return Encode(-1, pick);
    }

    /// <summary>What a player can guess of a block's tightness before feeling it: an average grip, and the weight on it.</summary>
    private static double Guess(Board board, int cell) => Math.Clamp(0.55 * 0.5 + Pinch(board, cell), 0, 1);

    private static Board Placed(Board board, int cell)
    {
        var trial = board.Clone();
        int count = trial.GetCount(HandCell);
        trial.UndoMove(HandCell);
        trial.MakeMove(cell, Player.None, PieceType.Pawn);
        trial.SetCount(cell, count);
        if (Drags(trial)) SetLie(trial, cell, LieOnTop(trial, cell));
        return trial;
    }

    /// <summary>How much more shake the tower can take, on top of <paramref name="shake"/>, before it falls.</summary>
    public static double Tolerance(Board board, double shake)
    {
        if (Drags(board))
        {
            // Every level's margin shrinks steadily with the shake, so this can be read off.
            var margins = Margins(board);
            int top = Top(board);
            double least = 4;
            for (int i = 0; i < margins.Length; i++) least = Math.Min(least, margins[i].Margin * 6 / (top - (i - 1)) - shake);
            return Math.Max(0, least);
        }
        if (Balance(board, shake).Margin < 0) return 0;
        double lo = 0, hi = 4;
        if (Balance(board, shake + hi).Margin >= 0) return hi;
        for (int i = 0; i < 14; i++)
        {
            double mid = (lo + hi) / 2;
            if (Balance(board, shake + mid).Margin >= 0) lo = mid; else hi = mid;
        }
        return lo;
    }

    /// <summary>The chance that this level's hand topples the tower pulling the block in <paramref name="cell"/>, as tight as given.</summary>
    private static double FallChance(Board board, int cell, double tightness, Difficulty difficulty, double shake) =>
        Drags(board)
            ? Math.Min(FallChance(board, cell, tightness, difficulty, shake, false), FallChance(board, cell, tightness, difficulty, shake, true))
            : FallChance(board, cell, tightness, difficulty, shake, false);

    private static double FallChance(Board board, int cell, double tightness, Difficulty difficulty, double shake, bool other)
    {
        var trial = board.Clone();
        trial.UndoMove(cell);
        var samples = ShakeSamples(difficulty, tightness);
        // The drag is judged for a pull a little worse than this hand's usual one.
        if (Drags(board)) Drag(trial, cell, other, DragOf(samples[samples.Length * 2 / 3], tightness));
        double tol = Tolerance(trial, shake);
        if (tol <= 0) return 1;
        int i = Array.BinarySearch(samples, tol);
        if (i < 0) i = ~i;
        return (samples.Length - i) / (double)samples.Length;
    }

    private static readonly double[][][] ShakeTables = new double[3][][];

    /// <summary>The shakes a hand of this level makes on a block this tight, sorted: 400 samples, the same every run.</summary>
    private static double[] ShakeSamples(Difficulty difficulty, double tightness)
    {
        int d = difficulty switch { Difficulty.Easy => 0, Difficulty.Medium => 1, _ => 2 };
        var table = ShakeTables[d];
        if (table is null)
        {
            table = new double[11][];
            var rng = new Random(1983 + d);
            var hand = new TimberstackRules(rng);
            for (int b = 0; b <= 10; b++)
            {
                double t = b / 10.0;
                var list = new double[400];
                for (int k = 0; k < list.Length; k++)
                    list[k] = ShakeOf(hand.AiPush(difficulty, t) * 100 + hand.AiPush(difficulty, t) * 10 + hand.AiPush(difficulty, t), t);
                Array.Sort(list);
                table[b] = list;
            }
            ShakeTables[d] = table;
        }
        return table[(int)Math.Round(Math.Clamp(tightness, 0, 1) * 10)];
    }

    /// <summary>The blocks to pull, safest first, by the chance of a fall as this level judges it (Easy misjudges).</summary>
    private List<(int Cell, double Risk)> Ranked(Board board, double shake, Difficulty difficulty) =>
        Pullable(board)
            .Select(c => (Cell: c, Risk: FallChance(board, c, Guess(board, c), difficulty, shake) + (difficulty == Difficulty.Easy ? _random.NextDouble() * 0.15 : _random.NextDouble() * 0.002)))
            .OrderBy(o => o.Risk)
            .ToList();

    /// <summary>The lowest chance of a fall the next player's pull could have, for a hand of the given level.</summary>
    private static double BestRisk(Board board, double shake, Difficulty difficulty)
    {
        double best = 1;
        foreach (int c in Pullable(board)) best = Math.Min(best, FallChance(board, c, Guess(board, c), difficulty, shake));
        return best;
    }

    // ── Words ───────────────────────────────────────────────────────

    public static string PlaceName(int cell) => PlaceOf(cell) switch { 1 => "middle", 0 => "left", _ => "right" };
    public static string Where(int cell) => $"the {PlaceName(cell)} block of level {LevelOf(cell) + 1}";

    /// <summary>How a block feels: 1 loose, 2 snug, 3 tight, 4 wedged.</summary>
    public static int FeelClass(double tightness) => tightness switch { < 0.3 => 1, < 0.5 => 2, < 0.7 => 3, _ => 4 };
    public static string Feel(double tightness) => FeelClass(tightness) switch { 1 => "loose", 2 => "snug", 3 => "tight", _ => "wedged" };

    public static string HandWord(double added) => added switch { < 0.06 => "a steady hand", < 0.2 => "a slight shake", < 0.45 => "a shaky hand", _ => "a very shaky hand" };

    /// <summary>How steady the tower looks: how much more shake it could take before it fell.</summary>
    public static string Steadiness(Board board) => Tolerance(board, Shake(board)) switch
    {
        > 0.4 => "steady",
        > 0.22 => "a little wobbly",
        > 0.1 => "wobbly",
        _ => "teetering",
    };

    public string? DescribePhase(Board board, Player toMove) => DescribePhase(board, toMove, PlayerTurns.DefaultName);

    public string? DescribePhase(Board board, Player toMove, Func<Player, string> name)
    {
        if (!IsValidBoard(board) || CheckResult(board) != GameResult.InProgress) return null;
        if (!Stacked(board)) return "Stack the tower to start: 18 levels of three blocks.";
        string tower = $"The tower is {Steadiness(board)}.";
        if (Holding(board)) return $"Lay the block on top: click where it goes. Where the weight sits matters. {tower}";
        if (Selected(board) is int s)
            return $"{Cap(Where(s))} feels {Feel(Tightness(board))}. {(Drags(board) ? "Push it out either way: what rests on it is dragged along" : "Click it again to push it out")}, or pick another (that jiggles the tower a little). {tower}";
        return $"Pick a block to pull from below the top. {tower}";
    }

    public string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (Fallen(board)) return $"{name(Toppler(board))} toppled the tower on pull {Pulls(board) + 1}." + (PlayersIn(board) > 2 ? $" {name(LastSafe(board))} laid the last block safely and wins." : "");
        if (CheckResult(board) == GameResult.Draw) return "No block left that can be moved: a draw.";
        return null;
    }

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (IsStack(from)) return "Stacked the tower";
        if (IsPull(from))
        {
            string hand = HandWord(LastShake(after) ?? 0) + (from >= PullFrom + OtherWay ? ", out the far side" : "");
            return Fallen(after) ? $"Pulled {Where(to)} with {hand}: the tower fell" : $"Pulled {Where(to)} with {hand}";
        }
        if (from == -1 && Holding(before)) return Fallen(after) ? $"Laid it on top, {PlaceName(to)}: the tower fell" : $"Laid it on top, {PlaceName(to)}";
        if (from == -1) return $"Felt {Where(to)}: {Feel(Tightness(after))}";
        return null;
    }

    private static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
