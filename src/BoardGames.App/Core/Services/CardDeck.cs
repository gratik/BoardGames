using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// A shuffled deck kept on the board, so undo, replays and online games see the same cards: one cell
/// per kind of card holds how many of it are still in the pile, and a pile cell holds the total.
/// Drawing takes one card of a kind out; when the last card is drawn the deck is gathered and
/// reshuffled. Which card comes next is picked at random when the move is offered and recorded in
/// the move itself (as dice rolls are), so nothing random happens while a move is replayed.
/// </summary>
public sealed class CardDeck
{
    private readonly int[] _full;
    private readonly int[] _cells;

    /// <param name="firstCell">The cell holding the count of card kind 0; kind k uses firstCell + k.</param>
    /// <param name="pileCell">The cell showing the deck (count = cards left).</param>
    /// <param name="full">How many of each kind a full deck has.</param>
    public CardDeck(int firstCell, int pileCell, IReadOnlyList<int> full)
        : this(Enumerable.Range(firstCell, full.Count).ToArray(), pileCell, full) { }

    /// <param name="countCells">The cell holding the count of each card kind, in order.</param>
    public CardDeck(IReadOnlyList<int> countCells, int pileCell, IReadOnlyList<int> full)
    {
        if (countCells.Count != full.Count) throw new ArgumentException("One count cell per kind of card.", nameof(countCells));
        _cells = countCells.ToArray();
        PileCell = pileCell;
        _full = full.ToArray();
    }

    public int PileCell { get; }
    public IReadOnlyList<int> CountCells => _cells;
    public int Kinds => _full.Length;
    public int Size => _full.Sum();

    public int Remaining(Board board, int kind) => board.GetCount(_cells[kind]);
    public int Left(Board board) => board.GetCount(PileCell);
    public bool IsDeckCell(int cell) => cell == PileCell || _cells.Contains(cell);

    /// <summary>Gathers every card back into the pile.</summary>
    public void Fill(Board board)
    {
        for (int k = 0; k < Kinds; k++) Set(board, _cells[k], _full[k]);
        Set(board, PileCell, Size);
    }

    public bool CanDraw(Board board, int kind) => kind >= 0 && kind < Kinds && Remaining(board, kind) > 0;

    /// <summary>Takes a card of <paramref name="kind"/> out of the pile, reshuffling when it was the last.</summary>
    public void Draw(Board board, int kind)
    {
        if (!CanDraw(board, kind)) throw new InvalidOperationException("That card isn't in the pile.");
        Set(board, _cells[kind], Remaining(board, kind) - 1);
        Set(board, PileCell, Left(board) - 1);
        if (Left(board) == 0) Fill(board);
    }

    /// <summary>A card from the pile, each card in it equally likely.</summary>
    public int Pick(Board board, Random random)
    {
        int n = random.Next(Math.Max(1, Left(board)));
        for (int k = 0; k < Kinds; k++)
        {
            n -= Remaining(board, k);
            if (n < 0) return k;
        }
        return Enumerable.Range(0, Kinds).First(k => Remaining(board, k) > 0);
    }

    private static void Set(Board board, int cell, int n)
    {
        // Deck cells are bookkeeping, marked so they are never mistaken for pieces.
        board.MakeMove(cell, Player.X, PieceType.Mark);
        board.SetCount(cell, n);
    }
}
