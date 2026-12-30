using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace BoardGames.App.Core.Models;

/// <summary>
/// Represents a game board of arbitrary size and depth.
/// Stores player ownership and piece types.
/// </summary>
public sealed class Board
{
    private readonly Player[] _cells;
    private readonly PieceType[] _pieces;
    private readonly int[] _counts;
    private ImmutableHashSet<string> _seen = [];
    private ImmutableDictionary<int, string> _text = ImmutableDictionary<int, string>.Empty;

    // Free-text table entries are rebuilt from moves and shared immutably by snapshots.
    internal string TextAt(int cell) => _text.GetValueOrDefault(cell, "");
    internal void SetText(int cell, string text) =>
        _text = text.Length == 0 ? _text.Remove(cell) : _text.SetItem(cell, text);

    /// <summary>Initialises an empty board with the default 3×3 configuration.</summary>
    public Board() : this(BoardConfiguration.Default)
    {
    }

    /// <summary>Initialises an empty board using the provided configuration.</summary>
    public Board(BoardConfiguration configuration)
    {
        Size = configuration.Size;
        Depth = configuration.Depth;
        WinLength = configuration.WinLength;
        Players = configuration.Players;
        Variant = configuration.Variant;
        Komi = configuration.Komi;
        _cells = new Player[configuration.CellCount];
        _pieces = new PieceType[configuration.CellCount];
        _counts = new int[configuration.CellCount];
    }

    private Board(Player[] cells, PieceType[] pieces, int[] counts, int size, int depth, int winLength, int players, int variant, double? komi)
    {
        Players = players;
        Variant = variant;
        Komi = komi;
        Size = size;
        Depth = depth;
        WinLength = winLength;
        _cells = (Player[])cells.Clone();
        _pieces = (PieceType[])pieces.Clone();
        _counts = (int[])counts.Clone();
    }

    /// <summary>Gets the board dimension (side of the square).</summary>
    public int Size { get; }

    /// <summary>Gets the board depth (number of layers).</summary>
    public int Depth { get; }

    /// <summary>Gets the win length (specific to some games like Tic-Tac-Toe).</summary>
    public int WinLength { get; }

    /// <summary>How many players take part; turns go X, O, P3… in order.</summary>
    public int Players { get; }

    /// <summary>The rules variant being played (see <see cref="BoardConfiguration.Variant"/>).</summary>
    public int Variant { get; }
    public double? Komi { get; }

    /// <summary>Gets the total number of cells on the board.</summary>
    public int CellCount => _cells.Length;

    /// <summary>Gets the underlying configuration.</summary>
    public BoardConfiguration Configuration => new(Size, WinLength, Depth) { Players = Players, Variant = Variant, Komi = Komi };

    /// <summary>Gets the <see cref="Player"/> occupying the cell at <paramref name="index"/>.</summary>
    public Player this[int index] => _cells[index];

    /// <summary>Gets the <see cref="PieceType"/> at <paramref name="index"/>.</summary>
    public PieceType GetPiece(int index) => _pieces[index];

    /// <summary>
    /// Optional per-cell quantity for games that stack many items in one place
    /// (e.g. seeds in a Mancala pit). Zero for games that don't use it.
    /// </summary>
    public int GetCount(int index) => _counts[index];

    /// <summary>Sets the per-cell quantity at <paramref name="index"/>.</summary>
    public void SetCount(int index, int count)
    {
        if (index < 0 || index >= _counts.Length)
            throw new ArgumentOutOfRangeException(nameof(index));
        if (count < 0)
            throw new ArgumentOutOfRangeException(nameof(count), "Count cannot be negative.");
        _counts[index] = count;
    }

    /// <summary>
    /// Places <paramref name="player"/> and <paramref name="piece"/> on the cell at <paramref name="index"/>.
    /// </summary>
    public void MakeMove(int index, Player player, PieceType piece)
    {
        if (index < 0 || index >= _cells.Length)
            throw new ArgumentOutOfRangeException(nameof(index));
        _cells[index] = player;
        _pieces[index] = piece;
    }

    /// <summary>Clears the cell at <paramref name="index"/>.</summary>
    public void UndoMove(int index)
    {
        if (index < 0 || index >= _cells.Length)
            throw new ArgumentOutOfRangeException(nameof(index));
        _cells[index] = Player.None;
        _pieces[index] = PieceType.None;
        _counts[index] = 0;
    }

    /// <summary>Returns all unoccupied cell indices.</summary>
    public IReadOnlyList<int> GetAvailableMoves()
    {
        var moves = new List<int>(CellCount);
        for (int i = 0; i < _cells.Length; i++)
            if (_cells[i] == Player.None)
                moves.Add(i);
        return moves;
    }

    /// <summary>Creates a deep copy of this board.</summary>
    public Board Clone() => new(_cells, _pieces, _counts, Size, Depth, WinLength, Players, Variant, Komi) { _seen = _seen, _text = _text };

    // Positions the game has been through, for rules that forbid going back to one (Bagh Chal). Rebuilt
    // with everything else when the moves are replayed.

    /// <summary>Notes that the game has been in the position <paramref name="key"/> describes.</summary>
    public void RememberPosition(string key) => _seen = _seen.Add(key);

    /// <summary>Whether the game has already been in the position <paramref name="key"/> describes.</summary>
    public bool HasBeenIn(string key) => _seen.Contains(key);

    /// <summary>Forgets every remembered position, once none of them can come back.</summary>
    public void ForgetPositions() => _seen = [];

    /// <summary>Exposes a read-only view of all cells.</summary>
    public IReadOnlyList<Player> Cells => Array.AsReadOnly(_cells);
}
