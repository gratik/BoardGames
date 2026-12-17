using System;
using System.Collections.Generic;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Hasami Shogi ("sandwich shogi"), the Japanese children's game played with shogi pawns on a shogi board.
/// <list type="bullet">
/// <item>Each player has nine pieces on their back row. Black (歩, moving first) starts at the bottom,
/// White (と) at the top.</item>
/// <item>A piece moves like a rook: any distance across or up and down, over empty squares only.</item>
/// <item>Moving so that enemy pieces lie in an unbroken line between the piece moved and another of yours,
/// across or up and down, captures them all. A piece in a corner is also taken by holding the two squares
/// beside it. Several directions can capture at once; moving in between two enemies is safe.</item>
/// <item>A player left with one piece or none loses: one piece can never capture. After
/// <see cref="SandwichRules.QuietLimit"/> moves in a row without a capture, whoever has more pieces wins; equal is a draw.</item>
/// </list>
/// The engine is <see cref="SandwichRules"/>, on a 10×10 grid whose bottom nine rows and left nine
/// columns hold the board.
/// </summary>
public sealed class HasamiShogiRules : SandwichRules
{
    public override GameType Type => GameType.HasamiShogi;

    public const int Size = 10, Columns = 9;
    public const Player Black = Player.X, White = Player.O;

    protected override int N => Columns;
    protected override bool CornerCaptures => true;
    protected override string Prompt => "Move a piece like a rook. Trap enemy pieces in a line between two of yours to take them.";

    protected override IEnumerable<int> StartRows(Player side) => side == Black ? [Columns - 1] : [0];

    public HasamiShogiRules() : this(new Random()) { }

    public HasamiShogiRules(Random random) : base(random) { }

    /// <summary>The cell for board row <paramref name="row"/> (0 = top) and column <paramref name="col"/>.</summary>
    public static new int Cell(int row, int col) => (row + 1) * Size + col;

    public static bool IsSquare(int cell) => cell >= Size && cell < Size * Size && cell % Size < Columns;
}
