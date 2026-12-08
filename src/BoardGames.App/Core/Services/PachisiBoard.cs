using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Geometry of the traditional Pachisi cloth on a 19×19 grid: four arms of 3×8 squares round the
/// central Charkoni (3×3). Pieces start in the Charkoni, go down the middle of their own arm, round
/// the 68-square outer loop anticlockwise, and back up the middle of their arm to the centre.
///
/// Seats are numbered anticlockwise from the bottom arm (0 = bottom, 1 = right, 2 = top, 3 = left);
/// each seat is the one before it turned a quarter anticlockwise. A piece's progress is counted from
/// the Charkoni: -1 waiting there, 0–6 going down its middle column, 7–74 round the loop (7 is its
/// arm's end square), 75–81 coming back up the middle column, 82 home.
/// </summary>
public static class PachisiBoard
{
    public const int Size = 19;
    public const int LoopLength = 68;
    public const int OutSteps = 7, LoopStart = 7, LastLoopStep = 74, HomeStep = 82;
    public const int CentreCell = 9 * Size + 9;

    private static int Cell(int r, int c) => r * Size + c;

    /// <summary>Seat <paramref name="k"/>'s copy of a bottom-seat cell: turned a quarter anticlockwise k times.</summary>
    public static int Rotate(int cell, int k)
    {
        int r = cell / Size, c = cell % Size;
        for (int i = 0; i < ((k % 4) + 4) % 4; i++) (r, c) = (Size - 1 - c, r);
        return Cell(r, c);
    }

    /// <summary>The outer loop, anticlockwise, starting at the end square of the bottom arm.</summary>
    public static readonly int[] Loop = BuildLoop();

    private static int[] BuildLoop()
    {
        // A quarter (17 squares): the bottom arm's end square, up its right-hand column towards the centre (8),
        // then out along the lower row of the right arm (8). The other three quarters are turns of it.
        var quarter = new List<int> { Cell(18, 9) };
        for (int r = 18; r >= 11; r--) quarter.Add(Cell(r, 10));
        for (int c = 11; c <= 18; c++) quarter.Add(Cell(10, c));
        return Enumerable.Range(0, 4).SelectMany(k => quarter.Select(c => Rotate(c, k))).ToArray();
    }

    /// <summary>Castles: each arm's end square and the squares four in from the end on its two outer columns.</summary>
    public static readonly HashSet<int> Castles = Enumerable.Range(0, 4)
        .SelectMany(k => new[] { Cell(18, 9), Cell(15, 8), Cell(15, 10) }.Select(c => Rotate(c, k))).ToHashSet();

    public static int LoopIndexOfEnd(int seat) => 17 * seat;

    public static int WaitingCell(int seat) => Rotate(Cell(10, 8), seat);
    public static int HomeCell(int seat) => Rotate(Cell(10, 9), seat);

    /// <summary>The middle-column cell <paramref name="k"/> squares out from the Charkoni (1–7; 8 is the end square).</summary>
    private static int Middle(int seat, int k) => Rotate(Cell(10 + k, 9), seat);

    /// <summary>The cell at <paramref name="step"/> (0–82) of a piece belonging to <paramref name="seat"/>.</summary>
    public static int CellAt(int seat, int step) => step switch
    {
        < OutSteps => Middle(seat, step + 1),
        <= LastLoopStep => Loop[(LoopIndexOfEnd(seat) + step - LoopStart) % LoopLength],
        < HomeStep => Middle(seat, HomeStep - step),
        _ => HomeCell(seat),
    };

    /// <summary>Pieces coming back up their middle column are kept apart from those going out.</summary>
    public static bool Returning(int step) => step > LastLoopStep && step < HomeStep;

    /// <summary>Seats: opposite arms for two, then anticlockwise round the board.</summary>
    public static int[] Seats(int players) => players switch
    {
        2 => [0, 2],
        3 => [0, 1, 2],
        _ => [0, 1, 2, 3],
    };

    public static int SeatOf(Player p, int players)
    {
        var seats = Seats(players);
        int i = (int)p - 1;
        return i >= 0 && i < seats.Length ? seats[i] : -1;
    }

    /// <summary>With four players, opposite seats play as partners: X with player 3, O with player 4.</summary>
    public static Player PartnerOf(Player p, int players) => players == 4
        ? p switch { Player.X => Player.P3, Player.P3 => Player.X, Player.O => Player.P4, Player.P4 => Player.O, _ => Player.None }
        : Player.None;

    /// <summary>Cowrie throws: how many of the six shells land mouth up, and what that scores.</summary>
    public static int Score(int mouthsUp) => mouthsUp switch { 0 => 25, 1 => 10, _ => mouthsUp };

    /// <summary>6, 10 and 25 are grace throws: they bring a piece out and earn another throw.</summary>
    public static bool IsGrace(int mouthsUp) => mouthsUp is 0 or 1 or 6;
}
