using System;

namespace BoardGames.App.Core.Services;

// Metres and seconds. Keep in step with tikaPhysics.js.
public static class TikaPhysics
{
    public record struct Rest(double X, double Z);
    public static Rest Run(int knots, int aim, int pitch, int error, int wind,
        Func<double, double, bool>? stops = null, Action<double, double, double>? frame = null)
    {
        double slope = pitch == 4 ? 0.48 : pitch == 3 ? 0.62 : 0.28 + pitch * 0.17;
        double speed = (pitch == 4 ? 21.20 - 0.005 * (knots - 3) - 0.018 * error * error
            : (pitch == 3 ? 22.77 : 21) - 0.17 * (knots - 3) - 0.045 * error * error) / Math.Sqrt(1 + slope * slope);
        double side = aim * 0.066 + error * (pitch == 4 ? 0.011 : pitch == 3 ? 0.105 : 0.017 + pitch * 0.008);
        double v = speed / Math.Sqrt(1 + side * side);
        double u = side * v;
        double h = pitch == 4 ? 0 : slope, x = -side, z = -1;
        for (int i = 0; i < 5; i++)
        {
            x += side / 5;
            z += 0.2;
            if (pitch != 4) h -= slope / 5;
            frame?.Invoke(x, z, h);
        }
        // One strike. The steeper the dash the higher and farther the reed goes, and the more a poor release turns it.
        x = z = h = 0;
        double lift = speed * slope * 0.62;
        v *= 1 - 0.28 * slope;
        u *= 1 - 0.28 * slope;
        bool flying = true;
        while (true)
        {
            x += u * 0.02;
            z += v * 0.02;
            if (flying)
            {
                h += lift * 0.02;
                lift -= 0.1962;
                u += wind * (pitch == 4 ? 0.006 : pitch == 3 ? 0.05 : 0.024);
                v -= 0.012;
                if (h <= 0)
                {
                    h = 0;
                    flying = false;
                    v *= 0.42;
                    u *= 0.42;
                }
            }
            else
            {
                double length = Math.Sqrt(u * u + v * v);
                if (length <= 0.12) break;
                u *= 1 - 0.12 / length;
                v *= 1 - 0.12 / length;
            }
            frame?.Invoke(x, z, h);
            if (x < -2 || x > 2 || z > 26) return new(x, 0);
            if (!flying && stops != null && stops(x, z)) break;
        }
        return new(x, z);
    }
}
