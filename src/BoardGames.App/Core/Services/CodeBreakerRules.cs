using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Code Breaker (Mastermind-style). O is the code maker, X is the code breaker.
///
/// Board layout (11 × 11 grid, most cells unused):
/// <list type="bullet">
///   <item>Rows 0–9: guesses. Columns 0–3 are the guess pegs; column 4 is the submit button
///   until the row is submitted, then columns 4–7 hold the black/white feedback pegs;
///   column 10 marks the row as submitted.</item>
///   <item>Row 10: the secret code in columns 0–3; column 4 is the maker's "lock code" button.</item>
/// </list>
///
/// The game opens with a setup phase where O sets the secret (clicking pegs, then lock).
/// Computer players instead play a whole code or guess in one move, encoded as
/// <c>from = <see cref="EncodedMoveBase"/> + code</c>.
/// </summary>
public sealed class CodeBreakerRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.CodeBreaker;

    public const int RowSize = 11;
    public const int CodeSize = 4;
    public const int GuessRows = 10;
    public const int SecretCodeStart = GuessRows * RowSize;      // 110
    public const int LockCell = SecretCodeStart + CodeSize;      // 114
    public const int EncodedMoveBase = 1000;
    private const int SubmitColumn = 4;
    private const int SubmittedMarkerColumn = 10;

    /// <summary>Peg colours in cycle order; index = solver colour.</summary>
    public static readonly PieceType[] Colours =
    [
        PieceType.Mark,     // red
        PieceType.Pawn,     // blue
        PieceType.King,     // green
        PieceType.Brain,    // yellow
        PieceType.Numskull, // orange
        PieceType.Ninny,    // purple
    ];

    private readonly Random _random;

    public CodeBreakerRules() : this(new Random()) { }

    public CodeBreakerRules(Random random) => _random = random;

    /// <summary>The board starts empty: the code maker sets the secret as their first move(s).</summary>
    public void InitializeBoard(Board board) { }

    public static bool IsCodeLocked(Board board) => board.GetPiece(LockCell) != PieceType.None;

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsCodeLocked(board)) return GameResult.InProgress;

        int currentRow = GetCurrentRow(board);
        if (currentRow > 0 && IsRowWin(board, currentRow - 1)) return GameResult.XWins;
        if (currentRow >= GuessRows) return GameResult.OWins; // out of attempts
        return GameResult.InProgress;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsCodeLocked(board))
            return player == Player.O ? [-1] : [];

        if (player != Player.X || GetCurrentRow(board) >= GuessRows) return [];
        return [-1];
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (from != -1) return [];

        if (!IsCodeLocked(board))
        {
            if (player != Player.O) return [];
            var setup = Enumerable.Range(SecretCodeStart, CodeSize).ToList();
            if (IsFull(board, SecretCodeStart)) setup.Add(LockCell);
            return setup;
        }

        if (player != Player.X) return [];
        int currentRow = GetCurrentRow(board);
        if (currentRow >= GuessRows) return [];

        int rowStart = currentRow * RowSize;
        var moves = Enumerable.Range(rowStart, CodeSize).ToList();
        moves.Add(rowStart + SubmitColumn);
        return moves;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (from >= EncodedMoveBase)
        {
            ExecuteWholeCode(board, from - EncodedMoveBase, to, player);
            return;
        }
        if (from != -1) throw new ArgumentException("Code Breaker requires from == -1 or an encoded code.");

        if (!IsCodeLocked(board))
        {
            if (player != Player.O) throw new ArgumentException("The code maker (O) must set the code first.");
            if (to >= SecretCodeStart && to < SecretCodeStart + CodeSize) { CycleColour(board, to, player); return; }
            if (to == LockCell && IsFull(board, SecretCodeStart)) { board.MakeMove(LockCell, Player.O, PieceType.Hit); return; }
            throw new ArgumentOutOfRangeException(nameof(to), "Not a code-setting cell.");
        }

        if (player != Player.X) throw new ArgumentException("Only the code breaker (X) can guess.");
        int rowStart = GetCurrentRow(board) * RowSize;

        if (to >= rowStart && to < rowStart + CodeSize)
        {
            CycleColour(board, to, player);
            return;
        }

        if (to == rowStart + SubmitColumn && IsFull(board, rowStart))
            SubmitRow(board, GetCurrentRow(board));
    }

    private void ExecuteWholeCode(Board board, int code, int to, Player player)
    {
        if (code < 0 || code >= CodeBreakerSolver.CodeCount) throw new ArgumentOutOfRangeException(nameof(code));
        var pegs = CodeBreakerSolver.Decode(code);

        if (!IsCodeLocked(board) && player == Player.O && to == LockCell)
        {
            for (int i = 0; i < CodeSize; i++) board.MakeMove(SecretCodeStart + i, Player.O, Colours[pegs[i]]);
            board.MakeMove(LockCell, Player.O, PieceType.Hit);
            return;
        }

        int row = GetCurrentRow(board);
        if (IsCodeLocked(board) && player == Player.X && row < GuessRows && to == row * RowSize + SubmitColumn)
        {
            for (int i = 0; i < CodeSize; i++) board.MakeMove(row * RowSize + i, Player.X, Colours[pegs[i]]);
            SubmitRow(board, row);
            return;
        }

        throw new ArgumentException("Encoded code move does not match the current phase.");
    }

    private static void CycleColour(Board board, int cell, Player player)
    {
        int next = (Array.IndexOf(Colours, board.GetPiece(cell)) + 1) % Colours.Length;
        board.UndoMove(cell);
        board.MakeMove(cell, player, Colours[next]);
    }

    private static bool IsFull(Board board, int start)
    {
        for (int i = 0; i < CodeSize; i++)
            if (board[start + i] == Player.None) return false;
        return true;
    }

    private static void SubmitRow(Board board, int row)
    {
        int rowStart = row * RowSize;
        int guess = ReadCode(board, rowStart);
        int secret = ReadCode(board, SecretCodeStart);
        var (black, white) = CodeBreakerSolver.Score(guess, secret);

        for (int i = 0; i < black; i++) board.MakeMove(rowStart + SubmitColumn + i, Player.O, PieceType.BlackPeg);
        for (int i = 0; i < white; i++) board.MakeMove(rowStart + SubmitColumn + black + i, Player.O, PieceType.WhitePeg);
        board.MakeMove(rowStart + SubmittedMarkerColumn, Player.O, PieceType.Hit);
    }

    private static int ReadCode(Board board, int start)
    {
        var pegs = new int[CodeSize];
        for (int i = 0; i < CodeSize; i++) pegs[i] = Math.Max(0, Array.IndexOf(Colours, board.GetPiece(start + i)));
        return CodeBreakerSolver.Encode(pegs);
    }

    private static bool IsRowWin(Board board, int row)
    {
        int feedbackStart = row * RowSize + SubmitColumn;
        for (int i = 0; i < CodeSize; i++)
            if (board.GetPiece(feedbackStart + i) != PieceType.BlackPeg) return false;
        return true;
    }

    private static int GetCurrentRow(Board board)
    {
        for (int r = 0; r < GuessRows; r++)
            if (board.GetPiece(r * RowSize + SubmittedMarkerColumn) == PieceType.None) return r;
        return GuessRows;
    }

    /// <summary>Past guesses and their feedback, as the code breaker sees them.</summary>
    public static List<(int Guess, int Black, int White)> ReadHistory(Board board)
    {
        var history = new List<(int, int, int)>();
        int rows = GetCurrentRow(board);
        for (int r = 0; r < rows; r++)
        {
            int rowStart = r * RowSize;
            int black = 0, white = 0;
            for (int i = 0; i < CodeSize; i++)
            {
                var peg = board.GetPiece(rowStart + SubmitColumn + i);
                if (peg == PieceType.BlackPeg) black++;
                else if (peg == PieceType.WhitePeg) white++;
            }
            history.Add((ReadCode(board, rowStart), black, white));
        }
        return history;
    }

    /// <summary>Computer play: a random secret for the maker, a solver guess for the breaker.</summary>
    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsCodeLocked(board))
        {
            if (player != Player.O) return null;
            int secret = _random.Next(CodeBreakerSolver.CodeCount);
            return (EncodedMoveBase + secret + 1) * 10000 + LockCell;
        }

        int row = GetCurrentRow(board);
        if (player != Player.X || row >= GuessRows) return null;
        int guess = CodeBreakerSolver.NextGuess(ReadHistory(board), difficulty, _random);
        return (EncodedMoveBase + guess + 1) * 10000 + row * RowSize + SubmitColumn;
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsCodeLocked(board))
            return toMove == Player.O
                ? "Set the secret code: click each hole in the shielded row to cycle its colour, then press ✓ to lock it in."
                : null;
        return toMove == Player.X
            ? "Click the holes in the glowing row to choose colours, then ✓ to submit. Black peg = right colour, right place; white = right colour, wrong place."
            : null;
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => 0;
    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Notation ────────────────────────────────────────────────────

    private static readonly string[] ColourNames = ["red", "blue", "green", "yellow", "orange", "purple"];

    /// <summary>Guesses show their colours; the code maker's moves never reveal the secret.</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (mover == Player.O)
            return from >= EncodedMoveBase || to == LockCell ? "Set the secret code" : $"Secret peg {to - SecretCodeStart + 1}";
        if (from >= EncodedMoveBase)
            return "Guessed " + string.Join(" ", CodeBreakerSolver.Decode(from - EncodedMoveBase).Select(c => ColourNames[c]));
        if (from != -1) return null;
        int column = to % RowSize;
        if (column == SubmitColumn) return "Submitted the guess";
        int colour = Array.IndexOf(Colours, after.GetPiece(to));
        return $"Peg {column + 1}: {(colour >= 0 ? ColourNames[colour] : "empty")}";
    }
}
