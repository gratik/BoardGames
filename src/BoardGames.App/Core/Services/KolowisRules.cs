using System;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Kolowis Awithlaknannai ("fighting serpents"), a Zuni game from New Mexico, known from Stewart Culin's
/// 1907 account, which leaves parts of the rules open. This is a common reconstruction:
/// <list type="bullet">
/// <item>The board is a strip of triangles (<see cref="KolowisGrid"/>): 16 points on the top and bottom
/// rows, 15 on the middle row. Each side has 23 pieces: X fills the bottom row and the right half of
/// the middle row, O the top row and the left half, leaving only the centre point empty.</item>
/// <item>A piece steps along a line to the next empty point, any way. Captures are by jumping, in
/// chains, and compulsory, as in Alquerque (<see cref="JumpChainRules"/>).</item>
/// <item>Take every piece, or leave the other side no move, to win. After 50 moves without a capture, whoever has
/// more pieces wins, and level is a draw (the app's rule: Culin's account doesn't say how a game ends).</item>
/// </list>
/// Board cells: an 8×8 grid. Its first row keeps the game's state; the 47 points are cells 8 to 54.
/// </summary>
public sealed class KolowisRules : JumpChainRules
{
    public override GameType Type => GameType.Kolowis;

    public const int BoardDimension = 8, Outer = 16, PiecesEach = 23, DrawAfter = 50;

    public static readonly KolowisGrid Grid = new(Outer, BoardDimension);

    public KolowisRules() : this(new Random()) { }

    public KolowisRules(Random random) : base(random) { }

    protected override IPointGraph Graph => Grid;
    protected override int BoardSize => BoardDimension;
    protected override int DrawAfterMoves => DrawAfter;

    // Even computers trade Kolowis down to a standoff, so a long quiet spell is decided on pieces (the app's rule).
    protected override bool MorePiecesWinAtLimit => true;
    protected override string StepPrompt => "Move a piece one step along a line, any way.";

    // Many pieces and moves: it looks a little less far ahead than Alquerque.
    protected override int Depth(Difficulty difficulty) => difficulty switch { Difficulty.Easy => 1, Difficulty.Medium => 2, _ => 4 };

    protected override void SetUp(Board board)
    {
        int centre = Grid.Middle / 2;
        for (int j = 0; j < Outer; j++)
        {
            board.MakeMove(Grid.At(0, 2 * j), Player.O, PieceType.Pawn);
            board.MakeMove(Grid.At(2, 2 * j), Player.X, PieceType.Pawn);
        }
        for (int j = 0; j < Grid.Middle; j++)
            if (j != centre) board.MakeMove(Grid.At(1, 2 * j + 1), j > centre ? Player.X : Player.O, PieceType.Pawn);
    }

    // A piece is worth a little more for each row it has come towards the other side's home row.
    protected override int Placement(int point, Player owner)
    {
        int row = Grid.Place(point).Row;
        return 6 * (owner == Player.X ? 2 - row : row);
    }

    /// <summary>A point's name: its row and its place from the left, counting from 1.</summary>
    public static string PointName(int cell)
    {
        var (row, x) = Grid.Place(cell);
        string name = row switch { 0 => "Top row", 1 => "Middle row", _ => "Bottom row" };
        return $"{name}, point {(row == 1 ? (x - 1) / 2 : x / 2) + 1}";
    }
}
