using System;
using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Services;

/// <summary>
/// The physics of Rattletrap's wall: marbles falling under gravity, rolling, spinning and knocking into things
/// that turn on a pin (seesaws, windmills and mallets, which knock back).
/// <para>
/// A unit is the width of one cup; x runs from 0 (left) to 9, y up from the cups. Mirrored line for line by
/// wwwroot/js/board3d/rattletrapPhysics.js: both use only + − × ÷ and square roots in the same order, so the
/// board replays exactly the run worked out here. A test runs both and compares them.
/// </para>
/// </summary>
public static class RattletrapPhysics
{
    public const double Width = 9, Top = 9.35, Radius = 0.21, Dt = 0.001, Gravity = 55;
    public const int Cups = 9, Places = 18, Hatches = 9, MostBalls = 6, MaxSteps = 14000;

    private const double PlankC = 0.9205048534524404, PlankS = 0.39073112848927377; // 23 degrees
    private const double TiltC = 0.9135454576426009, TiltS = 0.4067366430758002;    // 24 degrees
    // A windmill comes to rest at one of six angles, 15 degrees apart (it looks the same every 90).
    private static readonly double[] MillC = [1, 0.9659258262890683, 0.8660254037844387, 0.7071067811865476, 0.5, 0.25881904510252074];
    private static readonly double[] MillS = [0, 0.25881904510252074, 0.5, 0.7071067811865476, 0.8660254037844386, 0.9659258262890683];
    private const double LeanC = 0.9998476951563913, LeanS = 0.01745240643728351;   // a mallet leans 1 degree
    private static readonly double[] Ledges = [6.2, 3.2];

    public enum Part { Empty = 0, Plank = 1, Seesaw = 2, Spring = 3, Windmill = 4, Mallet = 5, Spare = 6, Bell = 7 }

    private sealed class Ball { public double X, Y, Vx, Vy, W; public bool Live = true, Asleep; public int Cup = -1, Still; }
    private readonly record struct Bar(double Ax, double Ay, double Bx, double By, double R, double Y0, double Y1);
    private readonly record struct Round(double X, double Y, double R, int Place, double Bounce, double Kick);
    private sealed class Rotor
    {
        public double X, Y, C, S, W, Inertia, Drag;
        public Part Kind;
        public int Place;
        public bool Asleep = true;
        public required Bar[] Arms;
    }

    private sealed class Run
    {
        public readonly List<Ball> Balls = [];
        public readonly List<Bar> Bars = [];
        public readonly List<Round> Rounds = [];
        public readonly List<Rotor> Rotors = [];
        public readonly List<int> Rung = [], Landed = [];
    }

    /// <summary>How a run ended: each marble's cup in the order they came down, the bells rung, the wall as it is left and the steps taken.</summary>
    public sealed record Outcome(IReadOnlyList<int> Cups, int Bells, int[] Wall, int Steps);

    /// <summary>Where a place on the wall is: rows of 4, 3, 4, 3 and 4 from the top.</summary>
    public static (double X, double Y, int Row) PlaceAt(int place)
    {
        int row = 0, left = place;
        while (left >= (row % 2 == 0 ? 4 : 3)) { left -= row % 2 == 0 ? 4 : 3; row++; }
        return ((row % 2 == 0 ? 1.5 : 2.5) + left * 2, 7.7 - row * 1.5, row);
    }

    private static Bar Arm(double ax, double ay, double bx, double by, double r) => new(ax, ay, bx, by, r, 0, 0);

    /// <summary>Sets up a run. wall[p] is a part's kind × 10 + how it is turned; the marble is let go at dropX.</summary>
    private static Run SetUp(IReadOnlyList<int> wall, double dropX)
    {
        var run = new Run();
        run.Balls.Add(new Ball { X = dropX, Y = Top });
        for (int k = 1; k < Cups; k++) run.Bars.Add(new(k, 0, k, 0.55, 0.06, -1, 0.9));
        void Fixed(double ax, double ay, double bx, double by, double r, double y) => run.Bars.Add(new(ax, ay, bx, by, r, y - 1.1, y + 1.1));
        // Ledges on the side walls, or most marbles would run straight down the sides.
        foreach (double y in Ledges) { Fixed(0, y + 0.3, 0.62, y - 0.1, 0.07, y); Fixed(9, y + 0.3, 8.38, y - 0.1, 0.07, y); }
        for (int p = 0; p < Places; p++)
        {
            var (x, y, _) = PlaceAt(p);
            int way = wall[p] % 10;
            var kind = (Part)(wall[p] / 10);
            switch (kind)
            {
                case Part.Plank:
                    double s = way == 0 ? PlankS : -PlankS; // way 0 runs down to the left
                    Fixed(x - 0.72 * PlankC, y - 0.72 * s, x + 0.72 * PlankC, y + 0.72 * s, 0.07, y);
                    break;
                case Part.Spring: run.Rounds.Add(new(x, y, 0.36, p, 0.6, 11)); break;
                case Part.Bell: run.Rounds.Add(new(x, y, 0.3, p, 0.3, 0)); break;
                case Part.Spare:
                    Fixed(x - 0.3, y + 0.05, x - 0.05, y - 0.05, 0.05, y); Fixed(x + 0.05, y - 0.05, x + 0.3, y + 0.05, 0.05, y);
                    if (run.Balls.Count < MostBalls) run.Balls.Add(new Ball { X = x, Y = y + 0.26, Asleep = true });
                    break;
                case Part.Seesaw:
                    run.Rotors.Add(new Rotor { X = x, Y = y, Kind = kind, Place = p, C = TiltC, S = way == 0 ? TiltS : -TiltS, Inertia = 0.9, Drag = 1.5, Arms = [Arm(-0.78, 0, 0.78, 0, 0.07)] });
                    break;
                case Part.Windmill:
                    run.Rotors.Add(new Rotor { X = x, Y = y, Kind = kind, Place = p, C = MillC[way], S = MillS[way], Inertia = 0.7, Drag = 0.8, Arms = [Arm(-0.62, 0, 0.62, 0, 0.06), Arm(0, -0.62, 0, 0.62, 0.06)] });
                    break;
                case Part.Mallet:
                    run.Rotors.Add(new Rotor { X = x, Y = y, Kind = kind, Place = p, C = LeanC, S = way == 0 ? LeanS : -LeanS, Inertia = 1.6, Drag = 0.6, Arms = [Arm(0, 0, 0, 0.6, 0.05), Arm(-0.2, 0.62, 0.2, 0.62, 0.14)] });
                    break;
            }
        }
        return run;
    }

    /// <summary>A marble against a thing: bounces it off with friction. The thing's surface moves at (ux, uy); a rotor is pushed back.</summary>
    private static void Hit(Ball b, double nx, double ny, double depth, double ux, double uy, double bounce, double kick, Rotor? rotor, double px, double py)
    {
        b.X = b.X + nx * depth; b.Y = b.Y + ny * depth;
        double rvx = b.Vx - ux, rvy = b.Vy - uy;
        double vn = rvx * nx + rvy * ny;
        if (vn >= 0) return;
        // Marbles weigh 1; a solid ball's spin has 2/5 of r² behind it.
        double push = 1, arm = 0;
        if (rotor is not null) { arm = (px - rotor.X) * ny - (py - rotor.Y) * nx; push = 1 + arm * arm / rotor.Inertia; }
        double back = -vn * bounce;
        if (-vn < 1.2) back = 0;
        if (kick > 0 && back < kick) back = kick;
        double j = (back - vn) / push;
        b.Vx = b.Vx + j * nx; b.Vy = b.Vy + j * ny;
        if (rotor is not null) { rotor.W = rotor.W - arm * j / rotor.Inertia; rotor.Asleep = false; }
        // Friction along the surface, up to a third of the push: it sets the marble spinning, and so rolling.
        double tx = -ny, ty = nx;
        double vt = rvx * tx + rvy * ty - b.W * Radius;
        double give = 3.5, armT = 0;
        if (rotor is not null) { armT = (px - rotor.X) * ty - (py - rotor.Y) * tx; give = 3.5 + armT * armT / rotor.Inertia; }
        double f = -vt / give;
        double most = 0.33 * j;
        if (f > most) f = most; else if (f < -most) f = -most;
        b.Vx = b.Vx + f * tx; b.Vy = b.Vy + f * ty;
        b.W = b.W - f * 2.5 / Radius;
        if (rotor is not null) rotor.W = rotor.W - armT * f / rotor.Inertia;
    }

    /// <summary>A marble against a bar with round ends.</summary>
    private static void HitBar(Ball b, double ax, double ay, double bx, double by, double r, double bounce, Rotor? rotor)
    {
        double dx = bx - ax, dy = by - ay;
        double t = ((b.X - ax) * dx + (b.Y - ay) * dy) / (dx * dx + dy * dy);
        if (t < 0) t = 0; else if (t > 1) t = 1;
        double px = ax + dx * t, py = ay + dy * t, ox = b.X - px, oy = b.Y - py, rr = Radius + r, d2 = ox * ox + oy * oy;
        if (d2 >= rr * rr || d2 <= 0) return;
        double d = Math.Sqrt(d2), nx = ox / d, ny = oy / d, qx = px + nx * r, qy = py + ny * r;
        b.Asleep = false;
        if (rotor is not null) Hit(b, nx, ny, rr - d, -rotor.W * (qy - rotor.Y), rotor.W * (qx - rotor.X), bounce, 0, rotor, qx, qy);
        else Hit(b, nx, ny, rr - d, 0, 0, bounce, 0, null, 0, 0);
    }

    /// <summary>One step; false once every marble let go is in a cup.</summary>
    private static bool Step(Run run)
    {
        var balls = run.Balls;
        bool going = false;
        foreach (var q in run.Rotors)
        {
            if (q.Asleep) continue;
            double pull = 0;
            if (q.Kind == Part.Seesaw) pull = q.S > 0 ? 3 : -3;            // it always lies one way or the other
            else if (q.Kind == Part.Mallet) pull = q.S * Gravity * 0.9;    // the head is heavy
            q.W = q.W + (pull - q.W * q.Drag) * Dt;
            double a = q.W * Dt, c = q.C - q.S * a, s = q.S + q.C * a, len = Math.Sqrt(c * c + s * s);
            q.C = c / len; q.S = s / len;
            if (q.Kind == Part.Seesaw)
            {
                if (q.S > TiltS) { q.S = TiltS; q.C = TiltC; q.W = -q.W * 0.25; }
                else if (q.S < -TiltS) { q.S = -TiltS; q.C = TiltC; q.W = -q.W * 0.25; }
            }
        }
        for (int i = 0; i < balls.Count; i++)
        {
            var b = balls[i];
            if (!b.Live || b.Asleep) continue;
            going = true;
            b.Vy = b.Vy - Gravity * Dt;
            b.X = b.X + b.Vx * Dt; b.Y = b.Y + b.Vy * Dt;
            if (b.X < Radius) Hit(b, 1, 0, Radius - b.X, 0, 0, 0.4, 0, null, 0, 0);
            else if (b.X > Width - Radius) Hit(b, -1, 0, b.X - (Width - Radius), 0, 0, 0.4, 0, null, 0, 0);
            foreach (var w in run.Bars)
            {
                if (b.Y < w.Y0 || b.Y > w.Y1) continue;
                HitBar(b, w.Ax, w.Ay, w.Bx, w.By, w.R, 0.18, null);
            }
            foreach (var o in run.Rounds)
            {
                double ox = b.X - o.X, oy = b.Y - o.Y, rr = Radius + o.R, d2 = ox * ox + oy * oy;
                if (d2 >= rr * rr || d2 <= 0) continue;
                double d = Math.Sqrt(d2);
                Hit(b, ox / d, oy / d, rr - d, 0, 0, o.Bounce, o.Kick, null, 0, 0);
                if (o.Kick == 0 && !run.Rung.Contains(o.Place)) run.Rung.Add(o.Place);
            }
            foreach (var q in run.Rotors)
            {
                double fx = b.X - q.X, fy = b.Y - q.Y;
                if (fx * fx + fy * fy > 1.44) continue;
                foreach (var m in q.Arms)
                    HitBar(b, q.X + m.Ax * q.C - m.Ay * q.S, q.Y + m.Ax * q.S + m.Ay * q.C, q.X + m.Bx * q.C - m.By * q.S, q.Y + m.Bx * q.S + m.By * q.C, m.R, 0.15, q);
            }
            for (int k = 0; k < balls.Count; k++)
            {
                var o = balls[k];
                if (k == i || !o.Live || k < i && !o.Asleep) continue;
                double ox = b.X - o.X, oy = b.Y - o.Y, rr = Radius * 2, d2 = ox * ox + oy * oy;
                if (d2 >= rr * rr || d2 <= 0) continue;
                double d = Math.Sqrt(d2), nx = ox / d, ny = oy / d, half = (rr - d) / 2;
                b.X = b.X + nx * half; b.Y = b.Y + ny * half; o.X = o.X - nx * half; o.Y = o.Y - ny * half;
                o.Asleep = false;
                double vn = (b.Vx - o.Vx) * nx + (b.Vy - o.Vy) * ny;
                if (vn >= 0) continue;
                double j = -vn * 0.9;
                b.Vx = b.Vx + j * nx; b.Vy = b.Vy + j * ny; o.Vx = o.Vx - j * nx; o.Vy = o.Vy - j * ny;
            }
            // One that has come to rest somewhere it shouldn't is shaken loose.
            if (b.Vx * b.Vx + b.Vy * b.Vy < 0.25) { b.Still = b.Still + 1; if (b.Still > 350) { b.Still = 0; b.Vx = b.X < Width / 2 ? 3 : -3; b.Vy = 7; } } else b.Still = 0;
            if (b.Y < 0.1)
            {
                int cup = (int)Math.Floor(b.X);
                if (cup < 0) cup = 0; else if (cup > Cups - 1) cup = Cups - 1;
                b.Live = false; b.Cup = cup; run.Landed.Add(cup);
            }
        }
        return going;
    }

    /// <summary>How a part is left after a run, as the digit that goes with its kind.</summary>
    private static int RestOf(Rotor q)
    {
        if (q.Kind == Part.Seesaw) return q.S > 0 ? 0 : 1;
        if (q.Kind == Part.Mallet) return q.S > 0 ? 1 : 0; // it is stood up again, leaning the other way to the side it fell
        int best = 0;
        double most = -1;
        for (int k = 0; k < 6; k++)
        {
            // The cosine of the angle between, squared, for the nearer of the two pairs of arms.
            double c = q.C * MillC[k] + q.S * MillS[k], s = q.S * MillC[k] - q.C * MillS[k];
            double near = c * c > s * s ? c * c : s * s;
            if (near > most) { most = near; best = k; }
        }
        return best;
    }

    /// <summary>Lets a marble go at <paramref name="dropX"/> and runs to the end.</summary>
    public static Outcome RunAll(IReadOnlyList<int> wall, double dropX)
    {
        var run = SetUp(wall, dropX);
        int n = 0;
        for (; n < MaxSteps; n++) if (!Step(run)) break;
        var after = wall.Take(Places).ToArray();
        foreach (var q in run.Rotors) if (!q.Asleep) after[q.Place] = (int)q.Kind * 10 + RestOf(q);
        return new(run.Landed, run.Rung.Count, after, n);
    }
}
