using System;

namespace BoardGames.App.Core.Services;

/// <summary>Physics for Lafo's coconut-shell discs on a 600 mm by 3000 mm mat.</summary>
public static class LafoPhysics
{
    public const double Radius = 32, Decel = 900, Dt = 0.002, DiscBounce = 0.8;
    public const int MaxSteps = 5000;

    public sealed class Disc
    {
        public double X, Y, Vx, Vy, R = Radius, M = 1;
        public bool Live = true;
    }

    public static void Launch(Disc disc, double targetX, double targetY, double extra)
    {
        double dx = targetX - disc.X, dy = targetY - disc.Y;
        double distance = Math.Sqrt(dx * dx + dy * dy);
        double speed = Math.Sqrt(2 * Decel * (distance + Math.Max(0, extra)));
        if (distance <= 0) { disc.Vx = 0; disc.Vy = 0; return; }
        disc.Vx = speed * dx / distance;
        disc.Vy = speed * dy / distance;
    }

    public static int Run(Disc[] discs, Action<int>? record = null)
    {
        int step = 0;
        for (; step < MaxSteps; step++)
        {
            if (!Step(discs, step)) break;
            record?.Invoke(step);
        }
        return step;
    }

    public static bool Step(Disc[] discs, int step)
    {
        bool moving = false;
        double slow = Decel * Dt;
        int n = discs.Length;

        for (int i = 0; i < n; i++)
        {
            var d = discs[i];
            if (!d.Live) continue;
            double speed = Math.Sqrt(d.Vx * d.Vx + d.Vy * d.Vy);
            if (speed <= 0) continue;
            moving = true;
            double next = speed - slow;
            if (next <= 0)
            {
                d.Vx = 0;
                d.Vy = 0;
                continue;
            }
            double f = next / speed;
            d.Vx = d.Vx * f;
            d.Vy = d.Vy * f;
            d.X = d.X + d.Vx * Dt;
            d.Y = d.Y + d.Vy * Dt;
        }

        for (int i = 0; i < n; i++)
        {
            var d = discs[i];
            if (!d.Live) continue;
            if (d.X < -300 || d.X > 300 || d.Y < 0 || d.Y > 3000)
                d.Live = false;
        }

        for (int i = 0; i < n; i++)
        {
            var a = discs[i];
            if (!a.Live) continue;
            for (int j = i + 1; j < n; j++)
            {
                var b = discs[j];
                if (!b.Live) continue;
                double dx = b.X - a.X, dy = b.Y - a.Y;
                double rr = a.R + b.R;
                double d2 = dx * dx + dy * dy;
                if (d2 >= rr * rr || d2 <= 0) continue;
                double dist = Math.Sqrt(d2);
                double nx = dx / dist, ny = dy / dist;
                double rel = (a.Vx - b.Vx) * nx + (a.Vy - b.Vy) * ny;
                double total = a.M + b.M;
                if (rel > 0)
                {
                    double impulse = (1 + DiscBounce) * rel / (1 / a.M + 1 / b.M);
                    a.Vx = a.Vx - impulse / a.M * nx;
                    a.Vy = a.Vy - impulse / a.M * ny;
                    b.Vx = b.Vx + impulse / b.M * nx;
                    b.Vy = b.Vy + impulse / b.M * ny;
                }
                double push = rr - dist;
                a.X = a.X - nx * push * b.M / total;
                a.Y = a.Y - ny * push * b.M / total;
                b.X = b.X + nx * push * a.M / total;
                b.Y = b.Y + ny * push * a.M / total;
            }
        }

        return moving;
    }
}
