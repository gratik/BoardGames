using System;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Lafo's discs sliding on their mat: millimetres and seconds, x across and y along it, the near end at y = 0.
/// <c>modern/lafo.js</c> does the same steps to show a pitch, and the two must agree to the last bit: only + - * / and
/// square roots, in the same order. Change one and change the other.
/// </summary>
public static class LafoPhysics
{
    public const double HalfWidth = 300, Length = 3000, Radius = 32, Decel = 900, Dt = 0.002, DiscBounce = 0.8;
    public const int MaxSteps = 5000;

    public sealed class Disc(double x, double y)
    {
        public double X = x, Y = y, Vx, Vy;
        /// <summary>Still on the mat. A disc is out as soon as its centre is.</summary>
        public bool Live = true;
    }

    /// <summary>Sends a disc off with the speed at which it stops at the target, or <paramref name="extra"/> mm beyond it.</summary>
    public static void Launch(Disc disc, double targetX, double targetY, double extra)
    {
        double dx = targetX - disc.X, dy = targetY - disc.Y;
        double distance = Math.Sqrt(dx * dx + dy * dy);
        if (distance <= 0) return;
        double speed = Math.Sqrt(2 * Decel * (distance + extra));
        disc.Vx = speed * dx / distance;
        disc.Vy = speed * dy / distance;
    }

    public static void Run(Disc[] discs)
    {
        for (int step = 0; step < MaxSteps && Step(discs); step++) { }
    }

    /// <summary>One step of time. False once nothing moves.</summary>
    public static bool Step(Disc[] discs)
    {
        bool moving = false;
        foreach (var d in discs)
        {
            if (!d.Live) continue;
            double speed = Math.Sqrt(d.Vx * d.Vx + d.Vy * d.Vy);
            if (speed <= 0) continue;
            moving = true;
            double next = speed - Decel * Dt;
            if (next <= 0) { d.Vx = 0; d.Vy = 0; continue; }
            double f = next / speed;
            d.Vx = d.Vx * f;
            d.Vy = d.Vy * f;
            d.X = d.X + d.Vx * Dt;
            d.Y = d.Y + d.Vy * Dt;
        }
        if (!moving) return false;

        foreach (var d in discs)
            if (d.X < -HalfWidth || d.X > HalfWidth || d.Y < 0 || d.Y > Length) d.Live = false;

        for (int i = 0; i < discs.Length; i++)
        {
            var a = discs[i];
            if (!a.Live) continue;
            for (int j = i + 1; j < discs.Length; j++)
            {
                var b = discs[j];
                if (!b.Live) continue;
                double dx = b.X - a.X, dy = b.Y - a.Y;
                double d2 = dx * dx + dy * dy;
                if (d2 >= 4 * Radius * Radius || d2 <= 0) continue;
                double dist = Math.Sqrt(d2);
                double nx = dx / dist, ny = dy / dist;
                double closing = (a.Vx - b.Vx) * nx + (a.Vy - b.Vy) * ny;
                if (closing > 0)
                {
                    double push = (1 + DiscBounce) * closing / 2;
                    a.Vx = a.Vx - push * nx;
                    a.Vy = a.Vy - push * ny;
                    b.Vx = b.Vx + push * nx;
                    b.Vy = b.Vy + push * ny;
                }
                double apart = (2 * Radius - dist) / 2;
                a.X = a.X - nx * apart;
                a.Y = a.Y - ny * apart;
                b.X = b.X + nx * apart;
                b.Y = b.Y + ny * apart;
            }
        }
        return true;
    }
}
