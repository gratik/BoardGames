using System;
using System.Collections.Generic;

namespace BoardGames.App.Core.Services;

/// <summary>
/// The physics of a Carrom shot: discs sliding on a powdered board, slowing at a constant rate,
/// bouncing off each other and the cushions, and dropping into the corner pockets.
///
/// Millimetres and seconds, the board's centre at (0, 0), +y towards the top (O's side). It uses
/// only + − × ÷ and square roots in a fixed order, so the same shot worked out in JavaScript
/// (wwwroot/js/board3d/carromPhysics.js, which must be kept in step with this file) lands every
/// disc in exactly the same place: the board can then replay the shot it is shown.
/// </summary>
public static class CarromPhysics
{
    public const double Half = 370;           // the playing surface is 740 mm square
    public const double CoinRadius = 15.1, StrikerRadius = 20.65;
    public const double CoinMass = 5.5, StrikerMass = 15;
    public const double PocketRadius = 22.25, PocketCentre = 347.75;
    public const double Decel = 1200, Dt = 0.002, DiscBounce = 0.9, WallBounce = 0.75;
    public const int MaxSteps = 15000;
    public static readonly double[] Speeds = [700, 1100, 1600, 2300, 3200]; // power 1 to 5

    public sealed class Disc
    {
        public double X, Y, Vx, Vy, R, M;
        public bool Live = true;
        /// <summary>The pocket it fell in (0–3), or -1.</summary>
        public int Pocket = -1;
        public int PocketedAtStep = -1;
    }

    /// <summary>The pocket centres: bottom-left, bottom-right, top-left, top-right.</summary>
    public static readonly (double X, double Y)[] Pockets =
        [(-PocketCentre, -PocketCentre), (PocketCentre, -PocketCentre), (-PocketCentre, PocketCentre), (PocketCentre, PocketCentre)];

    /// <summary>Sets the striker (the last disc) moving from (sx, sy) towards (tx, ty) at power 1–5.</summary>
    public static void Launch(Disc striker, double tx, double ty, int power)
    {
        double dx = tx - striker.X, dy = ty - striker.Y;
        double len = Math.Sqrt(dx * dx + dy * dy);
        double speed = Speeds[Math.Clamp(power, 1, 5) - 1];
        if (len <= 0) return;
        striker.Vx = speed * dx / len;
        striker.Vy = speed * dy / len;
    }

    /// <summary>Runs the discs until they all stop (or a limit). <paramref name="record"/>, if given, is called after each step.</summary>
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

    /// <summary>One step; false once nothing is moving.</summary>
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
            if (next <= 0) { d.Vx = 0; d.Vy = 0; continue; }
            double f = next / speed;
            d.Vx = d.Vx * f;
            d.Vy = d.Vy * f;
            d.X = d.X + d.Vx * Dt;
            d.Y = d.Y + d.Vy * Dt;
        }
        if (!moving) return false;

        for (int i = 0; i < n; i++)
        {
            var d = discs[i];
            if (!d.Live) continue;
            for (int p = 0; p < 4; p++)
            {
                double px = d.X - Pockets[p].X, py = d.Y - Pockets[p].Y;
                if (px * px + py * py < PocketRadius * PocketRadius)
                {
                    d.Live = false; d.Pocket = p; d.PocketedAtStep = step;
                    d.X = Pockets[p].X; d.Y = Pockets[p].Y; d.Vx = 0; d.Vy = 0;
                    break;
                }
            }
            if (!d.Live) continue;
            double lo = -Half + d.R, hi = Half - d.R;
            if (d.X < lo) { d.X = lo + lo - d.X; d.Vx = -d.Vx * WallBounce; }
            else if (d.X > hi) { d.X = hi + hi - d.X; d.Vx = -d.Vx * WallBounce; }
            if (d.Y < lo) { d.Y = lo + lo - d.Y; d.Vy = -d.Vy * WallBounce; }
            else if (d.Y > hi) { d.Y = hi + hi - d.Y; d.Vy = -d.Vy * WallBounce; }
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
                    a.Vx = a.Vx - impulse / a.M * nx; a.Vy = a.Vy - impulse / a.M * ny;
                    b.Vx = b.Vx + impulse / b.M * nx; b.Vy = b.Vy + impulse / b.M * ny;
                }
                double push = rr - dist;
                a.X = a.X - nx * push * b.M / total; a.Y = a.Y - ny * push * b.M / total;
                b.X = b.X + nx * push * a.M / total; b.Y = b.Y + ny * push * a.M / total;
            }
        }
        return true;
    }
}
