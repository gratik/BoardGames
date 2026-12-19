using System;
using System.Collections.Generic;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Mak-yek, from Thailand: sixteen pieces each on an 8×8 board, on the first and third rows.
/// <list type="bullet">
/// <item>A piece moves like a rook: any distance across or up and down, over empty squares only.</item>
/// <item><b>Custodian capture:</b> moving so that a single enemy piece sits between the piece moved and
/// another of yours, across or up and down, takes it.</item>
/// <item><b>Intervention:</b> moving in between two enemy pieces, across or up and down, takes both.</item>
/// <item>Take every enemy piece to win. After <see cref="SandwichRules.QuietLimit"/> moves without a
/// capture, or if neither side can move, whoever has more pieces wins (the app's rule, to end a game
/// that would go on for ever).</item>
/// </list>
/// The engine is <see cref="SandwichRules"/>, on a 9×9 grid whose bottom eight rows and left eight
/// columns hold the board. White moves first, from the bottom.
/// </summary>
public sealed class MakYekRules : SandwichRules
{
    public override GameType Type => GameType.MakYek;

    public const int Size = 9, Columns = 8;

    protected override int N => Columns;
    protected override bool LinesCapture => false;
    protected override bool Intervention => true;
    protected override int LosingCount => 0;
    protected override string Prompt => "Move a piece like a rook. Trap one enemy between two of yours, or step in between two of theirs, to take them.";

    // The sides start three rows apart and, left alone, both computers wait for the other to come.
    protected override int AdvanceWeight => 4;

    // Two computers that can't see a trade through each think any contact loses a piece, and never meet.
    protected override int CaptureFollowUp => 4;

    protected override IEnumerable<int> StartRows(Player side) => side == Player.X ? [Columns - 1, Columns - 3] : [0, 2];

    public MakYekRules() : this(new Random()) { }

    public MakYekRules(Random random) : base(random) { }

    /// <summary>The cell for board row <paramref name="row"/> (0 = top) and column <paramref name="col"/>.</summary>
    public static new int Cell(int row, int col) => (row + 1) * Size + col;

    public static bool IsSquare(int cell) => cell >= Size && cell < Size * Size && cell % Size < Columns;
}
