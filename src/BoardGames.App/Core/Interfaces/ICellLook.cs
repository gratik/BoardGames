using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Interfaces;

/// <summary>
/// Optional interface for rulesets that say themselves how their cells read and look: the screen-reader
/// label, the flat board's face, which rows and columns show, and what is hidden from whom. The app asks
/// through <see cref="Services.CellLooks"/>, so a game that implements this needs no branch of its own in
/// <c>CellDescription</c>, <c>GameCell</c>, <c>PieceVisibility</c>, <c>BoardShape</c> or <c>BoardSceneState</c>.
/// Members must not depend on instance state: one shared instance answers for every game being played.
/// </summary>
public interface ICellLook
{
    /// <summary>The cell at a flat-grid row and column, using the game's board arithmetic.</summary>
    int CellAt(int row, int col, int size) => row * size + col;

    /// <summary>How many rows the flat grid shows for this board.</summary>
    int RowsOf(Board board) => Rows(board.Size);

    /// <summary>How many columns of the grid the flat board shows.</summary>
    int Columns(int size) => size;

    /// <summary>How many rows of the grid the flat board shows; the rest keep the game's bookkeeping.</summary>
    int Rows(int size) => size;

    /// <summary>Whether players hold things the others mustn't see (such a game isn't shared or saved half-way).</summary>
    bool HidesInformation => false;

    /// <summary>Whether only its owner may see what lies in <paramref name="cell"/>; others see a back.</summary>
    bool IsPrivate(int cell, PieceType piece) => false;

    /// <summary>Whether a private piece may be seen by <paramref name="viewer"/> as well as its owner (a partner's hand laid open to you).</summary>
    bool IsSharedWith(Player owner, PieceType piece, Player viewer) => false;

    /// <summary>Whether the cell's count must never reach the browser (a shuffled stack).</summary>
    bool IsSecret(int cell) => false;

    /// <summary>Whether to mark every place that can be clicked, not only the one under the pointer.</summary>
    bool MarksEveryChoice => true;

    /// <summary>Whether hovering over a move shows a see-through preview of what it would put on the board.</summary>
    bool ShowsGhost => false;

    /// <summary>What a side is called ("Red"), or null for X, O, player 3…</summary>
    string? SideWord(Player side) => null;

    /// <summary>The status bar's icon for a side; <c>Tinted</c> icons take the player's colour.</summary>
    (string Glyph, bool Tinted) TurnIcon(Player side) => ("●", true);

    /// <summary>The cell in words, for screen readers. <paramref name="visible"/> is false when the viewer mustn't be told.</summary>
    string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible);

    /// <summary>The flat board's text for the cell and a CSS class for it ("" for none).</summary>
    (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible);
}
