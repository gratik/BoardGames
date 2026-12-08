using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Geometry of the cross-shaped Ludo board on a 15×15 grid: a 52-square track round the three-wide
/// arms, four corner yards, a coloured home column up the middle of each arm, and the centre.
///
/// Seats are numbered clockwise from the top-left yard (0 = top-left, 1 = top-right, 2 = bottom-right,
/// 3 = bottom-left). Each seat is the one before it turned a quarter clockwise. A token's progress is
/// counted from its own start square: 0–50 on the track, 51–55 up its home column, 56 home.
/// </summary>
public static class LudoBoard
{
    public const int Size = 15;
    public const int TrackLength = 52;
    public const int LastTrackStep = 50, HomeStep = 56;
    public const int CentreCell = 7 * Size + 7;

    private static int Cell(int r, int c) => r * Size + c;

    /// <summary>Seat <paramref name="k"/>'s copy of a top-left-seat cell: turned a quarter clockwise k times.</summary>
    public static int Rotate(int cell, int k)
    {
        int r = cell / Size, c = cell % Size;
        for (int i = 0; i < ((k % 4) + 4) % 4; i++) (r, c) = (c, Size - 1 - r);
        return Cell(r, c);
    }

    /// <summary>The track, clockwise, starting at the top-left seat's start square.</summary>
    public static readonly int[] Track = BuildTrack();

    private static int[] BuildTrack()
    {
        // One arm's worth (13 squares) for the top-left seat; the other three are quarter turns of it.
        var quarter = new List<int>();
        for (int c = 1; c <= 5; c++) quarter.Add(Cell(6, c));   // along the left arm towards the centre
        for (int r = 5; r >= 0; r--) quarter.Add(Cell(r, 6));   // up the top arm
        quarter.Add(Cell(0, 7));
        quarter.Add(Cell(0, 8));                                 // across its end
        return Enumerable.Range(0, 4).SelectMany(k => quarter.Select(c => Rotate(c, k))).ToArray();
    }

    public static int StartIndex(int seat) => 13 * seat;

    /// <summary>Start squares and the star squares eight steps on from them are safe.</summary>
    public static bool IsSafe(int trackIndex) => trackIndex % 13 == 0 || trackIndex % 13 == 8;

    public static readonly HashSet<int> SafeCells = Enumerable.Range(0, TrackLength).Where(IsSafe).Select(i => Track[i]).ToHashSet();

    public static int[] YardCells(int seat) => new[] { Cell(2, 2), Cell(2, 3), Cell(3, 2), Cell(3, 3) }.Select(c => Rotate(c, seat)).ToArray();

    public static int HomeCell(int seat) => Rotate(Cell(7, 6), seat);

    /// <summary>The cell at <paramref name="step"/> (0–56) of a token belonging to <paramref name="seat"/>.</summary>
    public static int CellAt(int seat, int step) => step switch
    {
        <= LastTrackStep => Track[(StartIndex(seat) + step) % TrackLength],
        < HomeStep => Rotate(Cell(7, step - LastTrackStep), seat),
        _ => HomeCell(seat),
    };

    /// <summary>Which seat each player sits in: opposite corners for two, then round the table.</summary>
    public static int[] Seats(int players) => players switch
    {
        2 => [3, 1],
        3 => [3, 0, 1],
        _ => [3, 0, 1, 2],
    };

    public static int SeatOf(Player p, int players)
    {
        var seats = Seats(players);
        int i = (int)p - 1;
        return i >= 0 && i < seats.Length ? seats[i] : -1;
    }
}
