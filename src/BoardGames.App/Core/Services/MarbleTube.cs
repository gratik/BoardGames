using System;
using System.Collections.Generic;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Clatter's tube: round marbles under gravity in a glass tube, held up by thin round sticks, by the glass and by each
/// other. Nothing is glued in place: a marble on top of a single stick rolls off it, one between two sticks sinks
/// until both hold it, and a heap slumps when what carried it goes.
/// <para>
/// Lengths are in marbles (1 is a marble across), y upwards from the lowest layer of sticks. The same start always
/// falls the same way. The browser repeats this sum to show the fall (<c>clatterTube.js</c>), so change both together.
/// </para>
/// </summary>
public sealed class MarbleTube
{
    public const int Lines = 5, MostLayers = 6;
    public const double Radius = 0.5, StickRadius = 0.09, Glass = 2.62, LayerGap = 1.0, Out = -1.2;
    /// <summary>Places are kept in thousandths, so that they can lie on the grid.</summary>
    public const int Scale = 1000;
    private const double Reach = Radius + StickRadius, Step = 1.0 / 60, Gravity = 14, Drag = 0.985, Touch = 0.03, Nudge = 0.03, Shove = 0.25;
    private const int Passes = 5, Window = 40, Longest = 1800, Patience = 900;

    public readonly double[] X, Y, Z;
    public readonly bool[] In;
    public uint Sticks;
    private readonly double[] _px, _py, _pz;

    public MarbleTube(int marbles)
    {
        X = new double[marbles]; Y = new double[marbles]; Z = new double[marbles]; In = new bool[marbles];
        _px = new double[marbles]; _py = new double[marbles]; _pz = new double[marbles];
    }

    public int Room => X.Length;
    public int Count { get { int n = 0; foreach (bool b in In) if (b) n++; return n; } }

    public MarbleTube Copy()
    {
        var t = new MarbleTube(Room) { Sticks = Sticks };
        X.CopyTo(t.X, 0); Y.CopyTo(t.Y, 0); Z.CopyTo(t.Z, 0); In.CopyTo(t.In, 0);
        return t;
    }

    // ── The sticks ──────────────────────────────────────────────────

    /// <summary>Even layers run from side to side, odd ones from front to back.</summary>
    public static bool RunsAcross(int stick) => stick / Lines % 2 == 0;
    public static double HeightOf(int stick) => stick / Lines * LayerGap;
    public static double OffsetOf(int stick) => stick % Lines - 2;
    public bool Has(int stick) => (Sticks >> stick & 1) != 0;

    private double Distance(int marble, int stick)
    {
        double side = (RunsAcross(stick) ? Z[marble] : X[marble]) - OffsetOf(stick), up = Y[marble] - HeightOf(stick);
        return Math.Sqrt(side * side + up * up);
    }

    public bool Touches(int marble, int stick) => In[marble] && Distance(marble, stick) < Reach + Touch;

    /// <summary>How many marbles lie on a stick or lean on it.</summary>
    public int Resting(int stick)
    {
        int n = 0;
        for (int m = 0; m < Room; m++) if (Touches(m, stick)) n++;
        return n;
    }

    /// <summary>How many things carry a marble from below or beside: sticks, the glass and other marbles.</summary>
    public int Supports(int marble)
    {
        int n = Math.Sqrt(X[marble] * X[marble] + Z[marble] * Z[marble]) > Glass - Radius - Touch ? 1 : 0;
        for (int s = 0; s < Lines * MostLayers; s++) if (Has(s) && Touches(marble, s) && Y[marble] > HeightOf(s) - Radius) n++;
        for (int o = 0; o < Room; o++)
        {
            if (o == marble || !In[o]) continue;
            double x = X[o] - X[marble], y = Y[o] - Y[marble], z = Z[o] - Z[marble];
            if (x * x + y * y + z * z < (1 + Touch) * (1 + Touch) && y < Radius) n++;
        }
        return n;
    }

    /// <summary>Takes a stick out and lets everything come to rest; returns how many marbles came out at the bottom.</summary>
    public int Pull(int stick)
    {
        bool idle = Resting(stick) == 0;
        Sticks &= ~(1u << stick);
        return idle ? 0 : Settle();
    }

    // ── The fall ────────────────────────────────────────────────────

    /// <summary>
    /// Runs until nothing moves, not even when every marble is given a small nudge: so none is left balancing.
    /// </summary>
    public int Settle()
    {
        int before = Count, nudges = 0;
        double[] vx = new double[Room], vy = new double[Room], vz = new double[Room], wx = (double[])X.Clone(), wy = (double[])Y.Clone(), wz = (double[])Z.Clone();
        for (int step = 1; step <= Longest; step++)
        {
            Advance(vx, vy, vz);
            if (step % Window != 0) continue;
            double most = 0;
            for (int m = 0; m < Room; m++)
                if (In[m]) most = Math.Max(most, Math.Max(Math.Abs(X[m] - wx[m]), Math.Max(Math.Abs(Y[m] - wy[m]), Math.Abs(Z[m] - wz[m]))));
            if (most < 0.09)
            {
                bool still = nudges >= 4 || step > Patience; // some only slide to and fro in a dip: that is rest enough
                if (still && !AnyBalancing()) break;
                // Four ways, so that one lying along a stick is nudged across it too. One that balances after all that is pushed off.
                var by = new double[Room];
                for (int m = 0; m < Room; m++) by[m] = !still ? Nudge : In[m] && Supports(m) < 2 ? Shove : 0;
                for (int m = 0; m < Room; m++)
                {
                    int way = (m + nudges) % 4;
                    X[m] += way is 0 or 1 ? by[m] : -by[m];
                    Z[m] += way is 0 or 3 ? by[m] : -by[m];
                }
                nudges++;
            }
            else nudges = 0;
            X.CopyTo(wx, 0); Y.CopyTo(wy, 0); Z.CopyTo(wz, 0);
        }
        for (int m = 0; m < Room; m++) { X[m] = Math.Round(X[m] * Scale) / Scale; Y[m] = Math.Round(Y[m] * Scale) / Scale; Z[m] = Math.Round(Z[m] * Scale) / Scale; }
        return before - Count;
    }

    private bool AnyBalancing()
    {
        for (int m = 0; m < Room; m++) if (In[m] && Supports(m) < 2) return true;
        return false;
    }

    /// <summary>One sixtieth of a second: fall, then push apart whatever overlaps, and take the speed from where that leaves everything.</summary>
    private void Advance(double[] vx, double[] vy, double[] vz)
    {
        for (int m = 0; m < Room; m++)
        {
            if (!In[m]) continue;
            _px[m] = X[m]; _py[m] = Y[m]; _pz[m] = Z[m];
            vy[m] -= Gravity * Step;
            X[m] += vx[m] * Step; Y[m] += vy[m] * Step; Z[m] += vz[m] * Step;
        }
        for (int pass = 0; pass < Passes; pass++)
        {
            for (int m = 0; m < Room; m++)
            {
                if (!In[m]) continue;
                for (int o = m + 1; o < Room; o++)
                {
                    if (!In[o]) continue;
                    double x = X[o] - X[m], y = Y[o] - Y[m], z = Z[o] - Z[m], d = x * x + y * y + z * z;
                    if (d >= 1 || d < 1e-9) continue;
                    d = Math.Sqrt(d);
                    double push = (1 - d) / d / 2;
                    X[m] -= x * push; Y[m] -= y * push; Z[m] -= z * push;
                    X[o] += x * push; Y[o] += y * push; Z[o] += z * push;
                }
                // Only the layers within reach of it.
                int low = Math.Max(0, (int)Math.Ceiling((Y[m] - Reach) / LayerGap)), high = Math.Min(MostLayers - 1, (int)Math.Floor((Y[m] + Reach) / LayerGap));
                for (int layer = low; layer <= high; layer++)
                {
                    bool across = layer % 2 == 0;
                    for (int line = 0; line < Lines; line++)
                    {
                        if (!Has(layer * Lines + line)) continue;
                        double side = (across ? Z[m] : X[m]) - (line - 2), up = Y[m] - layer * LayerGap, d = side * side + up * up;
                        if (d >= Reach * Reach || d < 1e-9) continue;
                        d = Math.Sqrt(d);
                        double push = (Reach - d) / d;
                        if (across) Z[m] += side * push; else X[m] += side * push;
                        Y[m] += up * push;
                    }
                }
                double from = X[m] * X[m] + Z[m] * Z[m], most = Glass - Radius;
                if (from > most * most) { from = most / Math.Sqrt(from); X[m] *= from; Z[m] *= from; }
            }
        }
        for (int m = 0; m < Room; m++)
        {
            if (!In[m]) continue;
            vx[m] = (X[m] - _px[m]) / Step * Drag; vy[m] = (Y[m] - _py[m]) / Step * Drag; vz[m] = (Z[m] - _pz[m]) / Step * Drag;
            if (Y[m] < Out) In[m] = false;
        }
    }

    /// <summary>Which sticks are left and roughly where the marbles lie, for looking up tubes already thought about.</summary>
    public ulong Fingerprint()
    {
        ulong h = 14695981039346656037UL ^ Sticks;
        for (int m = 0; m < Room; m++)
        {
            if (!In[m]) { h = (h ^ 7919) * 1099511628211; continue; }
            foreach (double v in (ReadOnlySpan<double>)[X[m], Y[m], Z[m]]) h = (h ^ (ulong)(long)Math.Round(v * 10 + 100)) * 1099511628211;
        }
        return h;
    }
}
