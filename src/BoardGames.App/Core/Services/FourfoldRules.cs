using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Fourfold, a four-in-a-row game in the family of Quarto (Blaise Müller, 1991), under its own name as
/// Quarto is a trademark. Sixteen pieces, every one different: tall or short, light or dark, round or
/// square, solid or hollow. Nobody owns them. Your opponent chooses the piece you must place; you put
/// it on any empty square of the 4×4 board, then choose a piece for them. Whoever completes a line of
/// four (row, column or diagonal) that shares at least one trait wins. In the "lines and squares" game,
/// any four in a 2×2 square count too. A full board with no such four is a draw.
///
/// The board is 8 wide and 5 high: the 4×4 board in columns 0–3 of rows 0–3, the pieces not yet
/// played in columns 4–7 (piece k starts at row k / 4, column 4 + k % 4), <see cref="HandCell"/> holds
/// the piece chosen, owned by whoever must place it, and <see cref="GiverCell"/> marks whose turn it is
/// to choose. A piece's count is its traits + 1 (<see cref="Tall"/>, <see cref="Dark"/>, <see cref="Square"/>,
/// <see cref="Hollow"/>). Both halves of a turn are clicks with no piece picked first (from = -1): an
/// empty square to place, then a waiting piece to give.
/// </summary>
public sealed class FourfoldRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.Fourfold;

    public const int Size = 8, Rows = 5, HandCell = 32, GiverCell = 33;
    public const int Tall = 1, Dark = 2, Square = 4, Hollow = 8;
    public static readonly IReadOnlyList<string> Variants = ["Lines", "Lines and squares"];

    private readonly Random _random;

    public FourfoldRules() : this(new Random()) { }
    public FourfoldRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    public static bool IsBoardSquare(int cell) => cell >= 0 && cell < 32 && cell % Size < 4;
    public static bool IsPoolCell(int cell) => cell >= 0 && cell < 32 && cell % Size >= 4;
    public static int BoardCell(int square) => square / 4 * Size + square % 4;
    public static int PoolCell(int piece) => piece / 4 * Size + 4 + piece % 4;
    private static int SquareOf(int cell) => cell / Size * 4 + cell % Size;

    /// <summary>The piece's traits on a cell, or -1.</summary>
    public static int PieceAt(Board board, int cell) => board.GetCount(cell) - 1;

    private static Player Other(Player p) => p == Player.X ? Player.O : Player.X;

    public static string Describe(int piece) =>
        $"{((piece & Tall) != 0 ? "tall" : "short")} {((piece & Dark) != 0 ? "dark" : "light")} {((piece & Square) != 0 ? "square" : "round")} {((piece & Hollow) != 0 ? "hollow" : "solid")}";

    // ── Lines ───────────────────────────────────────────────────────

    private static readonly int[][] LineSquares =
    [
        [0, 1, 2, 3], [4, 5, 6, 7], [8, 9, 10, 11], [12, 13, 14, 15],
        [0, 4, 8, 12], [1, 5, 9, 13], [2, 6, 10, 14], [3, 7, 11, 15],
        [0, 5, 10, 15], [3, 6, 9, 12],
    ];

    private static readonly int[][] BlockSquares =
        [.. from r in Enumerable.Range(0, 3) from c in Enumerable.Range(0, 3) select new[] { r * 4 + c, r * 4 + c + 1, r * 4 + c + 4, r * 4 + c + 5 }];

    private static int[][] Fours(int variant) => variant == 1 ? [.. LineSquares, .. BlockSquares] : LineSquares;

    /// <summary>Whether four pieces share a trait: all have it, or none do.</summary>
    private static bool Share(int a, int b, int c, int d) => (a & b & c & d) != 0 || (~a & ~b & ~c & ~d & 15) != 0;

    private static int[]? WinningFour(int[] squares, int variant)
    {
        foreach (var f in Fours(variant))
        {
            int a = squares[f[0]], b = squares[f[1]], c = squares[f[2]], d = squares[f[3]];
            if (a >= 0 && b >= 0 && c >= 0 && d >= 0 && Share(a, b, c, d)) return f;
        }
        return null;
    }

    /// <summary>Whether placing at <paramref name="square"/> makes a shared four through it.</summary>
    private static bool Wins(int[] squares, int square, int variant)
    {
        foreach (var f in Fours(variant))
        {
            if (Array.IndexOf(f, square) < 0) continue;
            int a = squares[f[0]], b = squares[f[1]], c = squares[f[2]], d = squares[f[3]];
            if (a >= 0 && b >= 0 && c >= 0 && d >= 0 && Share(a, b, c, d)) return true;
        }
        return false;
    }

    private static int[] Squares(Board board)
    {
        var s = new int[16];
        for (int k = 0; k < 16; k++) s[k] = PieceAt(board, BoardCell(k));
        return s;
    }

    private static int Available(Board board)
    {
        int mask = 0;
        for (int k = 0; k < 16; k++) if (PieceAt(board, PoolCell(k)) == k) mask |= 1 << k;
        return mask;
    }

    // ── Setting up and the turn ─────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        for (int k = 0; k < 16; k++)
        {
            board.MakeMove(PoolCell(k), Player.X, PieceType.Pawn);
            board.SetCount(PoolCell(k), k + 1);
        }
        board.MakeMove(GiverCell, Player.X, PieceType.Mark);
    }

    /// <summary>Who must place the piece in hand, or None.</summary>
    public static Player Placer(Board board) => PieceAt(board, HandCell) >= 0 ? board[HandCell] : Player.None;

    /// <summary>Who must choose a piece for the other, or None.</summary>
    public static Player Giver(Board board) => board[GiverCell];

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        var squares = Squares(board);
        if (WinningFour(squares, board.Variant) != null) return Giver(board).WinFor(); // whoever placed last
        return squares.All(p => p >= 0) ? GameResult.Draw : GameResult.InProgress;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        IsValidBoard(board) && player is Player.X or Player.O && CheckResult(board) == GameResult.InProgress
        && (Placer(board) == player || Placer(board) == Player.None && Giver(board) == player) ? [-1] : [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (from != -1 || GetAvailableMoves(board, player).Count == 0) return [];
        if (Placer(board) == player)
            return Enumerable.Range(0, 16).Select(BoardCell).Where(c => PieceAt(board, c) < 0).ToList();
        return Enumerable.Range(0, 16).Where(k => PieceAt(board, PoolCell(k)) == k).Select(PoolCell).ToList();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("Place the piece you were given, then choose one for your opponent.");
        if (IsBoardSquare(to))
        {
            int piece = PieceAt(board, HandCell);
            board.UndoMove(HandCell);
            board.MakeMove(to, player, PieceType.Pawn);
            board.SetCount(to, piece + 1);
            board.MakeMove(GiverCell, player, PieceType.Mark);
        }
        else
        {
            int piece = PieceAt(board, to);
            board.UndoMove(to);
            board.MakeMove(HandCell, Other(player), PieceType.Pawn);
            board.SetCount(HandCell, piece + 1);
            board.UndoMove(GiverCell);
        }
    }

    public int[]? GetWinningLine(Board board) =>
        IsValidBoard(board) && WinningFour(Squares(board), board.Variant) is { } f ? f.Select(BoardCell).ToArray() : null;

    public int GetPointers(int index) => 0;
    public int HeuristicEvaluate(Board board, Player maximizer) => 0;

    // ── The computer ────────────────────────────────────────────────

    private const int Win = 1000;
    private long _nodes, _budget;

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (GetAvailableMoves(board, player).Count == 0) return null;
        var squares = Squares(board);
        int avail = Available(board), variant = board.Variant, empties = squares.Count(p => p < 0);
        int depth = difficulty switch { Difficulty.Hard => empties <= 9 ? 16 : 2, Difficulty.Medium => 1, _ => 0 };
        _budget = difficulty == Difficulty.Hard ? 2_000_000 : 100_000;
        _nodes = 0;

        if (Placer(board) == player)
        {
            int piece = PieceAt(board, HandCell);
            var empty = Enumerable.Range(0, 16).Where(k => squares[k] < 0).OrderBy(_ => _random.Next()).ToList();
            // Easy sees a win only half the time.
            foreach (int s in empty)
            {
                squares[s] = piece;
                bool wins = Wins(squares, s, variant);
                squares[s] = -1;
                if (wins && (difficulty != Difficulty.Easy || _random.Next(2) == 0)) return BoardCell(s);
            }
            if (difficulty == Difficulty.Easy) return BoardCell(empty[0]);
            int best = -Win * 2, choice = empty[0];
            foreach (int s in empty)
            {
                squares[s] = piece;
                int score = avail == 0 ? 0 : BestGive(squares, avail, variant, depth, out _);
                squares[s] = -1;
                if (score > best) { best = score; choice = s; }
            }
            return BoardCell(choice);
        }

        // Choosing a piece for the opponent.
        if (difficulty == Difficulty.Easy)
        {
            var pieces = Enumerable.Range(0, 16).Where(k => (avail & 1 << k) != 0).ToList();
            var safe = pieces.Where(q => !CanWinWith(squares, q, variant)).ToList();
            var from = safe.Count > 0 && _random.Next(2) == 0 ? safe : pieces;
            return PoolCell(from[_random.Next(from.Count)]);
        }
        BestGive(squares, avail, variant, depth, out int give);
        return PoolCell(give);
    }

    private static bool CanWinWith(int[] squares, int piece, int variant)
    {
        for (int s = 0; s < 16; s++)
        {
            if (squares[s] >= 0) continue;
            squares[s] = piece;
            bool w = Wins(squares, s, variant);
            squares[s] = -1;
            if (w) return true;
        }
        return false;
    }

    /// <summary>
    /// The best piece to give from <paramref name="avail"/>, and its score for the giver: minus the
    /// opponent's best result placing it. Pieces that hand over an immediate win come last.
    /// </summary>
    private int BestGive(int[] squares, int avail, int variant, int depth, out int give)
    {
        var pieces = new List<int>();
        for (int k = 0; k < 16; k++) if ((avail & 1 << k) != 0) pieces.Add(k);
        pieces = pieces.OrderBy(_ => _random.Next()).ToList();
        var safe = pieces.Where(q => !CanWinWith(squares, q, variant)).ToList();
        give = safe.Count > 0 ? safe[0] : pieces[0];
        if (safe.Count == 0) return -Win - Empties(squares);
        if (depth <= 1) return 0;
        int best = -Win * 2, alpha = -Win * 2;
        foreach (int q in safe)
        {
            int score = -Place(squares, avail & ~(1 << q), q, variant, depth - 1, -Win * 2, -alpha);
            if (score > best) { best = score; give = q; }
            alpha = Math.Max(alpha, best);
            if (_nodes > _budget) break;
        }
        return best;
    }

    private static int Empties(int[] squares) => squares.Count(p => p < 0);

    /// <summary>The placer's best result with <paramref name="piece"/> in hand: place it, then give.</summary>
    private int Place(int[] squares, int avail, int piece, int variant, int depth, int alpha, int beta)
    {
        _nodes++;
        for (int s = 0; s < 16; s++)
        {
            if (squares[s] >= 0) continue;
            squares[s] = piece;
            bool w = Wins(squares, s, variant);
            squares[s] = -1;
            if (w) return Win + Empties(squares);
        }
        if (avail == 0) return 0; // the last piece fills the board without a four
        if (depth <= 0 || _nodes > _budget) return 0;
        int best = -Win * 2;
        for (int s = 0; s < 16; s++)
        {
            if (squares[s] >= 0) continue;
            squares[s] = piece;
            for (int q = 0; q < 16; q++)
            {
                if ((avail & 1 << q) == 0) continue;
                int score = CanWinWith(squares, q, variant)
                    ? -Win - Empties(squares)
                    : -Place(squares, avail & ~(1 << q), q, variant, depth - 1, -beta, -alpha);
                if (score > best) best = score;
                if (best > alpha) alpha = best;
                if (alpha >= beta) { squares[s] = -1; return best; }
            }
            squares[s] = -1;
        }
        return best;
    }

    // ── Prompts and notation ────────────────────────────────────────

    public static string SquareName(int cell) => $"{(char)('a' + cell % Size)}{4 - cell / Size}";

    public string? DescribePhase(Board board, Player toMove)
    {
        if (GetAvailableMoves(board, toMove).Count == 0) return null;
        string four = board.Variant == 1 ? "a line or a 2×2 square of four" : "a line of four";
        if (Placer(board) == toMove)
            return $"Place the {Describe(PieceAt(board, HandCell))} piece on an empty square. Complete {four} sharing a trait to win.";
        return "Choose a piece for your opponent to place. Don't hand them one that wins!";
    }

    /// <summary>"Tall dark round hollow on b3", or "Gave short light square solid".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (IsBoardSquare(to)) return $"{Capital(Describe(PieceAt(before, HandCell)))} on {SquareName(to)}";
        return $"Gave {Describe(PieceAt(before, to))}";
    }

    private static string Capital(string s) => char.ToUpperInvariant(s[0]) + s[1..];
}
