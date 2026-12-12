using System;
using System.Collections.Generic;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Bagh Chal ("move the tiger"), Nepal's hunt game: 4 tigers against 20 goats on the 5×5 alquerque
/// board (<see cref="AlquerqueGrid"/>). The tigers start on the corners and win by taking 5 goats.
/// The rules are <see cref="TigersAndGoatsRules"/>'.
///
/// Board cells: a 6×6 grid, the board in its bottom-left 5×5 (<see cref="BoardShape"/> keeps 5 columns
/// in play), so the points read a1–e5 like the other boards; the top row keeps count.
/// </summary>
public sealed class BaghChalRules(Random random) : TigersAndGoatsRules(random)
{
    public const int BoardDimension = 6, Columns = 5, Points = 5;
    public const int GoatCount = 20;

    public static readonly AlquerqueGrid Grid = new(Points, BoardDimension, firstRow: 1);
    public static readonly HuntBoard Layout = HuntBoard.From(Grid);

    public BaghChalRules() : this(new Random()) { }

    public override GameType Type => GameType.BaghChal;
    protected override int Dimension => BoardDimension;
    public override HuntBoard Shape => Layout;
    public override int GoatTotal => GoatCount;

    protected override IReadOnlyList<int> TigerStarts { get; } =
        [BoardDimension, BoardDimension + Points - 1, Points * BoardDimension, Points * BoardDimension + Points - 1];

    public static int InHand(Board board) => GoatCount - Placed(board);

    /// <summary>The goats a tiger on <paramref name="tiger"/> could take.</summary>
    public static IEnumerable<(int Over, int To)> Captures(Board board, int tiger) => new BaghChalRules().CapturesFrom(board, tiger);
}
