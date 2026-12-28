using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace BoardGames.App.Core.Services;

/// <summary>
/// The working parts of The Penny Drops: five wheels, each with notches on both faces, and the pennies riding in
/// them. Shared by the rules and the computer's search, so it is a value that copies cheaply.
/// <para>
/// Places on a wheel are clock positions 0 to 11, <b>as the side looking at that face sees them</b>. Seen from
/// behind, left and right change places and clockwise turns anticlockwise, so both faces use the same numbers for
/// the wheels (0 top left, 1 top right, 2 middle, 3 bottom left, 4 bottom right) and the same drops between them.
/// A wheel itself is named by its place on the first side's face (<see cref="Seen"/> converts).
/// The same steps are in wwwroot/js/board3d/modern/pennyDrops.js, which shows a turn while it is being made.
/// </para>
/// </summary>
public struct PennyTable
{
    public const int Wheels = 5, Pennies = 5, Clock = 12, MostClicks = 6;

    /// <summary>Where the notches are on each wheel's face when it stands at nought.</summary>
    public static readonly int[][] Notches = [[0, 3, 7], [0, 5, 7], [0, 2, 5, 8], [0, 4], [0, 7]];

    /// <summary>The places where a penny can fall from one wheel to the next: from wheel, at, to wheel, at. The lowest first.</summary>
    public static readonly (int From, int At, int To, int Into)[] Drops =
        [(2, 8, 3, 2), (2, 4, 4, 10), (0, 6, 3, 0), (1, 6, 4, 0), (0, 4, 2, 10), (1, 8, 2, 2)];

    [InlineArray(2 * Wheels)] private struct Faces { private ulong _first; }
    [InlineArray(2)] private struct Pair { private int _first; }
    [InlineArray(2)] private struct Lines { private ulong _first; }

    private const ulong Round = (1UL << 4 * Clock) - 1;

    // Four bits a place: a penny's number, or 0 for none; and 15 where there is a notch.
    private Faces _pennies, _notches;
    private Lines _waiting;
    private Pair _home, _copperHome, _fell;

    /// <summary>Pennies must come home in the order 1 to 5; any other goes back to the top.</summary>
    public bool InOrder;
    /// <summary>A penny that comes home out of its order loses the game at once.</summary>
    public bool Strict;
    /// <summary>Ten pennies a side: 1 to 5 are copper and 6 to 10 the silver 1 to 5, each colour with its own order.</summary>
    public bool TwoColours;
    /// <summary>A bit for each side that has lost that way.</summary>
    public int Lost;
    /// <summary>The wheel turned last, which rests, or -1.</summary>
    public int Resting;
    /// <summary>Whose turn it is: 0 or 1.</summary>
    public int Turn;

    /// <summary>A wheel's place as <paramref name="side"/> sees it, or back again.</summary>
    public static int Seen(int side, int wheel) => side == 0 ? wheel : wheel switch { 0 => 1, 1 => 0, 3 => 4, 4 => 3, _ => 2 };

    private static ulong Turned(ulong v, int k) => k == 0 ? v : (v << 4 * k | v >> 4 * (Clock - k)) & Round;
    private static int Nibble(ulong v, int at) => (int)(v >> 4 * at & 15);

    public readonly int Home(int side) => _home[side];
    /// <summary>How many copper pennies are home on this side.</summary>
    public readonly int CopperHome(int side) => _copperHome[side];
    /// <summary>How many times a penny of this side has fallen (or come home) since <see cref="ForgetFalls"/>.</summary>
    public readonly int Fell(int side) => _fell[side];
    public void ForgetFalls() => _fell = default;
    public readonly int Penny(int side, int seenWheel, int at) => Nibble(_pennies[side * Wheels + seenWheel], at);
    public readonly bool IsNotch(int side, int seenWheel, int at) => Nibble(_notches[side * Wheels + seenWheel], at) != 0;
    public readonly int Waiting(int side, int place) => Nibble(_waiting[side], place);

    public void SetHome(int side, int n) => _home[side] = n;
    public void SetCopperHome(int side, int n) => _copperHome[side] = n;
    public void SetPenny(int side, int seenWheel, int at, int penny) => _pennies[side * Wheels + seenWheel] |= (ulong)(uint)penny << 4 * at;
    public void SetWaiting(int side, int place, int penny) => _waiting[side] |= (ulong)(uint)penny << 4 * place;

    /// <summary>Puts a wheel's notches where a turn of <paramref name="clicks"/> clockwise (as the first side sees it) leaves them.</summary>
    public void SetWheel(int wheel, int clicks)
    {
        for (int side = 0; side < 2; side++)
        {
            ulong m = 0;
            foreach (int n in Notches[Seen(side, wheel)]) m |= 15UL << 4 * (((side == 0 ? n + clicks : n - clicks) % Clock + Clock) % Clock);
            _notches[side * Wheels + Seen(side, wheel)] = m;
        }
    }

    /// <summary>The side with all its pennies home, or whose rival has just lost: the one turning, should both win on the same click. -1 for neither.</summary>
    public readonly int Winner => HasWon(Turn) ? Turn : HasWon(1 - Turn) ? 1 - Turn : -1;
    private readonly bool HasWon(int side) => _home[side] == (TwoColours ? 2 * Pennies : Pennies) || (Lost >> 1 - side & 1) != 0;

    /// <summary>The number that must come home next, of the colour this penny has.</summary>
    private readonly int Next(int side, int penny) => 1 + (!TwoColours ? _home[side] : penny <= Pennies ? _copperHome[side] : Pennies + _home[side] - _copperHome[side]);

    /// <summary>
    /// Turns a wheel one click, clockwise or not as the first side sees it, and lets fall whatever is over a gap.
    /// Returns whether anything fell.
    /// </summary>
    public bool Click(int wheel, bool clockwise)
    {
        int near = wheel, far = Wheels + Seen(1, wheel), on = clockwise ? 1 : Clock - 1;
        _pennies[near] = Turned(_pennies[near], on);
        _notches[near] = Turned(_notches[near], on);
        _pennies[far] = Turned(_pennies[far], Clock - on);
        _notches[far] = Turned(_notches[far], Clock - on);
        return Settle(0, near) | Settle(1, far - Wheels);
    }

    /// <summary>Lets everything fall that can. Of the two top wheels, the one just turned takes a waiting penny first.</summary>
    private bool Settle(int side, int turned)
    {
        bool any = false, more = true;
        int first = turned == 1 ? 1 : 0;
        while (more)
        {
            more = ComeHome(side, 3) | ComeHome(side, 4);
            foreach (var d in Drops) more |= Fall(side, d.From, d.At, d.To, d.Into);
            more |= Enter(side, first) | Enter(side, 1 - first);
            any |= more;
        }
        return any;
    }

    private bool Fall(int side, int from, int at, int to, int into)
    {
        int penny = Penny(side, from, at);
        if (penny == 0 || !IsNotch(side, to, into) || Penny(side, to, into) != 0) return false;
        _pennies[side * Wheels + from] &= ~(15UL << 4 * at);
        _pennies[side * Wheels + to] |= (ulong)(uint)penny << 4 * into;
        _fell[side]++;
        return true;
    }

    private bool ComeHome(int side, int wheel)
    {
        int penny = Penny(side, wheel, 6);
        if (penny == 0) return false;
        _pennies[side * Wheels + wheel] &= ~(15UL << 4 * 6);
        _fell[side]++;
        if (!InOrder || penny == Next(side, penny))
        {
            _home[side]++;
            if (TwoColours && penny <= Pennies) _copperHome[side]++;
            return true;
        }
        if (Strict) Lost |= 1 << side;
        int place = 0;
        while (Waiting(side, place) != 0) place++;
        SetWaiting(side, place, penny);
        return true;
    }

    private bool Enter(int side, int wheel)
    {
        int penny = Waiting(side, 0);
        if (penny == 0 || !IsNotch(side, wheel, 0) || Penny(side, wheel, 0) != 0) return false;
        _pennies[side * Wheels + wheel] |= (uint)penny;
        _waiting[side] >>= 4;
        _fell[side]++;
        return true;
    }

    /// <summary>
    /// Every turn open to the side to move: the wheel, the way, the clicks, and how things then stand. Something
    /// has to fall, so a turn that drops nothing counts only when none would drop anything.
    /// </summary>
    public readonly int Turns(Span<PennyTable> after, Span<PennyTurn> how)
    {
        for (int pass = 0; pass < 2; pass++)
        {
            int n = 0;
            for (int wheel = 0; wheel < Wheels; wheel++)
            {
                if (wheel == Resting) continue;
                for (int way = 0; way < 2; way++)
                {
                    var t = this;
                    bool fell = false;
                    for (int clicks = 1; clicks <= MostClicks; clicks++)
                    {
                        fell |= t.Click(wheel, way == 0);
                        if (!fell && pass == 0) continue;
                        after[n] = t;
                        after[n].Resting = wheel;
                        how[n++] = new PennyTurn(wheel, way == 0, clicks);
                        if (t.Winner >= 0) break; // it stops there
                    }
                }
            }
            if (n > 0) return n;
        }
        return 0;
    }

    public const int MostTurns = Wheels * 2 * MostClicks;

    /// <summary>How far down a side's pennies are: the deeper, the more.</summary>
    public readonly int Progress(int side)
    {
        int sum = 100 * _home[side];
        for (int w = 0; w < Wheels; w++)
        {
            int worth = w < 2 ? 30 : w == 2 ? 45 : 65;
            for (ulong c = _pennies[side * Wheels + w]; c != 0; c >>= 4)
            {
                int penny = (int)(c & 15);
                if (penny == 0) continue;
                sum += worth;
                // Out of its order it is on the way to being sent back.
                if (InOrder && w > 2) sum -= (Strict ? 20 : 6) * (penny - Next(side, penny));
            }
        }
        return sum;
    }
}

/// <summary>One turn: a wheel (by its place on the first side's face), which way round as that side sees it, and how many clicks.</summary>
public readonly record struct PennyTurn(int Wheel, bool Clockwise, int Clicks);
