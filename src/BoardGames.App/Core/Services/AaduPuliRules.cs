using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Aadu Puli Aattam ("goats and tigers"), South India's hunt game: 3 tigers against 15 goats on a
/// board of 23 points. Four lines fan down from an apex through four horizontal lines; the upper
/// three are extended at each end to a rectangle's sides. The tigers start on the apex and the two
/// middle points below it. The rules are <see cref="TigersAndGoatsRules"/>'; sources differ on how many
/// goats the tigers need, so it is a rules choice (<see cref="Variants"/>).
///
/// Board cells: a 6×6 grid. The top row keeps count; the apex is cell 8 (row 1); rows 2–4 hold the
/// six points of each long line (columns 0–5, the fan lines at columns 1–4); row 5 holds the base
/// line's four points (columns 1–4).
/// </summary>
public sealed class AaduPuliRules(Random random) : TigersAndGoatsRules(random)
{
    public const int BoardDimension = 6, GoatCount = 15;
    public const int Apex = 8;
    public const int TakeAll = 1;
    public static readonly IReadOnlyList<string> Variants = ["Tigers need 5 goats", "Tigers must take all 15"];

    private static int At(int row, int col) => row * BoardDimension + col;

    /// <summary>The board's lines, point by point: the four fan lines, the four cross lines and the rectangle's two sides.</summary>
    public static readonly IReadOnlyList<int[]> Lines =
    [
        .. Enumerable.Range(1, 4).Select(k => new[] { Apex, At(2, k), At(3, k), At(4, k), At(5, k) }),
        .. Enumerable.Range(2, 3).Select(r => Enumerable.Range(0, 6).Select(c => At(r, c)).ToArray()),
        Enumerable.Range(1, 4).Select(c => At(5, c)).ToArray(),
        [At(2, 0), At(3, 0), At(4, 0)],
        [At(2, 5), At(3, 5), At(4, 5)],
    ];

    public static readonly HuntBoard Layout = HuntBoard.FromLines(Lines);

    public AaduPuliRules() : this(new Random()) { }

    public override GameType Type => GameType.AaduPuli;
    protected override int Dimension => BoardDimension;
    public override HuntBoard Shape => Layout;
    public override int GoatTotal => GoatCount;
    protected override IReadOnlyList<int> TigerStarts { get; } = [Apex, At(2, 2), At(2, 3)];

    public override int TigersWinAt(Board board) => board.Variant == TakeAll ? GoatCount : 5;

    // With 3 tigers and 5 empty points once every goat is down, the shallow search kept every goat safe
    // but never closed the trap: Medium against Medium drew 29 games in 30. Rewarding the goats for
    // shrinking the tigers' roam, looking further ahead and counting a draw as a small loss for both
    // sides took that to 8 goat wins in 30, with Hard's slowest move under a second.
    protected override (int Medium, int Hard) SearchDepths => (4, 6);
    protected override int FreedomWeight => 4;
    protected override int RoamWeight => 15;
    protected override int DrawContempt => 150;
}
