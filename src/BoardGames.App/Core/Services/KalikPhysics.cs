using System;

namespace BoardGames.App.Core.Services;

// Millimetres, seconds. Keep the operation order in modern/kalikPhysics.js.
public static class KalikPhysics
{
    public sealed class Bean(double x, double y, int state = 0)
    {
        public double X = x, Y = y, U, V;
        public int State = state; // 0 sliding surface, 1 sunk, 2 out, 3 waiting
        public int Hits;
        public bool Upright;
    }

    public static double Distance(double x, double y) => Math.Sqrt(x * x + y * y);

    public static void Run(Bean[] beans, int shooter, double x, double y, int extra, int error, Action? record = null, int yard = 2600)
    {
        if (yard == 4200 && y > 3700) yard = 8200;
        const double dt = 0.005, drag = 1800;
        var a = beans[shooter];
        double dx = x - a.X, dy = y - a.Y;
        double length = Distance(dx, dy);
        if (length == 0) return;
        // Turn the aim sideways, then normalise to preserve the selected range.
        double skew = (yard == 2600 ? error : error * 0.42) * (0.023 + 9 / length);
        double u = dx - dy * skew, v = dy + dx * skew;
        double scale = Math.Sqrt(2 * drag * (length + extra)) / Distance(u, v);
        a.U = u * scale;
        a.V = v * scale;
        for (int step = 0; step < 1200; step++)
        {
            bool moving = false;
            foreach (var b in beans)
            {
                if (b.State != 0) continue;
                double speed = Distance(b.U, b.V);
                if (speed == 0) continue;
                moving = true;
                double t = speed < drag * dt ? speed / drag : dt;
                double travel = t * (1 - drag * t / (2 * speed));
                b.X += b.U * travel;
                b.Y += b.V * travel;
                double ratio = speed <= drag * dt ? 0 : 1 - drag * dt / speed;
                b.U *= ratio;
                b.V *= ratio;
                if (b.X < 0 || b.X > 2000 || b.Y < 0 || b.Y > yard) b.State = 2;
                else if (yard == 2600 && Distance(b.X - 1000, b.Y - 2300) <= 65 && speed * ratio <= 560) b.State = 1;
            }
            if (!moving) break;
            for (int i = 0; i < beans.Length; i++)
                for (int j = i + 1; j < beans.Length; j++)
                {
                    var p = beans[i];
                    var q = beans[j];
                    if (p.State != 0 || q.State != 0) continue;
                    double rx = q.X - p.X, ry = q.Y - p.Y;
                    double d = Distance(rx, ry);
                    if (d >= 96 || d == 0) continue;
                    double nx = rx / d, ny = ry / d;
                    double offset = (96 - d) / 2;
                    p.X -= offset * nx;
                    p.Y -= offset * ny;
                    q.X += offset * nx;
                    q.Y += offset * ny;
                    double impulse = 0.87 * ((p.U - q.U) * nx + (p.V - q.V) * ny);
                    if (impulse <= 0) continue;
                    if (impulse >= 450) p.Upright = q.Upright = false;
                    p.U -= impulse * nx;
                    p.V -= impulse * ny;
                    q.U += impulse * nx;
                    q.V += impulse * ny;
                    p.Hits |= 1 << j;
                    q.Hits |= 1 << i;
                }
            foreach (var b in beans)
                if (b.State == 0 && (b.X < 0 || b.X > 2000 || b.Y < 0 || b.Y > yard)) b.State = 2;
            record?.Invoke();
        }
    }
}
