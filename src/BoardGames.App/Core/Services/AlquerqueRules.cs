using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Alquerque (from the Arabic <em>al-qirkat</em>), the ancestor of draughts, as Alfonso X's <em>Libro de los
/// juegos</em> (1283) gives it and R. C. Bell's rules play it: 12 pieces each on the 5×5 alquerque board
/// (<see cref="AlquerqueGrid"/>).
/// <list type="bullet">
/// <item>Each side fills its two nearest rows and the two points on its right of the middle row,
/// leaving only the centre empty. X starts at the bottom and moves first.</item>
/// <item>A piece steps along a line to the next empty point: forward, diagonally forward or sideways,
/// never back.</item>
/// <item>A piece may instead jump an enemy piece next to it along a line (in any direction, back
/// included) to the empty point straight beyond, taking it, and must keep jumping with the same piece
/// while it can. Capturing is compulsory: a side that can capture must.</item>
/// <item>A side with no pieces, or no move on its turn, loses. 50 moves in a row without a capture
/// is a draw.</item>
/// </list>
///
/// Board cells: a 6×6 grid, the board in its bottom-left 5×5 (points a1–e5, like Bagh Chal). The
/// top row keeps the turn, the chain and the quiet count (<see cref="JumpChainRules"/>, the engine).
/// </summary>
public sealed class AlquerqueRules : JumpChainRules
{
    public override GameType Type => GameType.Alquerque;

    public const int BoardDimension = 6, Columns = 5, Points = 5;
    public const int PiecesEach = 12, DrawAfter = 50;

    public static readonly AlquerqueGrid Grid = new(Points, BoardDimension, firstRow: 1);

    public AlquerqueRules() : this(new Random()) { }

    public AlquerqueRules(Random random) : base(random) { }

    protected override IPointGraph Graph => Grid;
    protected override int BoardSize => BoardDimension;
    protected override int DrawAfterMoves => DrawAfter;
    protected override int Depth(Difficulty difficulty) => difficulty == Difficulty.Medium ? 4 : base.Depth(difficulty);
    protected override string StepPrompt => "Move a piece one step along a line: forward, diagonally forward or sideways, never back.";

    private static int Row(int cell) => cell / BoardDimension;
    private static int At(int row, int col) => (row + 1) * BoardDimension + col;

    /// <summary>Which way is forward: X starts at the bottom and moves up the board (to lower rows), O down.</summary>
    private static int Forward(Player p) => p == Player.X ? -1 : 1;

    protected override void SetUp(Board board)
    {
        for (int col = 0; col < Points; col++)
        {
            board.MakeMove(At(0, col), Player.O, PieceType.Pawn);
            board.MakeMove(At(1, col), Player.O, PieceType.Pawn);
            board.MakeMove(At(3, col), Player.X, PieceType.Pawn);
            board.MakeMove(At(4, col), Player.X, PieceType.Pawn);
        }
        // The middle row: each side's two points on its right (X faces up the board, O down it).
        board.MakeMove(At(2, 3), Player.X, PieceType.Pawn);
        board.MakeMove(At(2, 4), Player.X, PieceType.Pawn);
        board.MakeMove(At(2, 0), Player.O, PieceType.Pawn);
        board.MakeMove(At(2, 1), Player.O, PieceType.Pawn);
    }

    /// <summary>Forward, diagonally forward or sideways, never back.</summary>
    protected override bool CanStep(int from, int to, Player player) => (Row(to) - Row(from)) * Forward(player) >= 0;

    /// <summary>
    /// Advancing counts for little, since a piece can't come back and one on the far row can only move
    /// sideways: keep some room to move.
    /// </summary>
    protected override int Placement(int point, Player owner)
    {
        int back = owner == Player.X ? Row(point) - 1 : Points - Row(point); // rows behind it: 0 on the far row
        return Math.Min(back, 2) * 3;
    }
}
