using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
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
/// <see cref="QuietLimit"/> moves in a row without a capture, whoever has more pieces wins; equal is a draw.</item>
/// </list>
///
/// Board cells: a 10×10 grid whose bottom nine rows and left nine columns hold the board, so squares read
/// a1–i9 as on the other grids. The top row keeps <see cref="TurnCell"/> (1 while White is to move) and
/// <see cref="QuietCell"/>.
/// </summary>
public sealed class HasamiShogiRules : IGameRules, IAiMoveProvider, IPhaseDescriber
{
    public GameType Type => GameType.HasamiShogi;

    public const int Size = 10, Columns = 9, N = 9;
    public const int TurnCell = 0, QuietCell = 1;
    public const int QuietLimit = 60;
    public const Player Black = Player.X, White = Player.O;

    private static readonly (int dr, int dc)[] Directions = [(-1, 0), (1, 0), (0, -1), (0, 1)];
    private static readonly int[] AllSquares = Enumerable.Range(0, N * N).Select(k => Cell(k / N, k % N)).ToArray();

    private readonly Random _random;

    public HasamiShogiRules() : this(new Random()) { }

    public HasamiShogiRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    /// <summary>The cell for board row <paramref name="row"/> (0 = top) and column <paramref name="col"/>.</summary>
    public static int Cell(int row, int col) => (row + 1) * Size + col;
    private static int Row(int cell) => cell / Size - 1;
    private static int Col(int cell) => cell % Size;

    public static bool IsSquare(int cell) => cell >= Size && cell < Size * Size && Col(cell) < N;

    private static int Step(int cell, int dr, int dc)
    {
        int r = Row(cell) + dr, c = Col(cell) + dc;
        return r >= 0 && r < N && c >= 0 && c < N ? Cell(r, c) : -1;
    }

    // ── State ───────────────────────────────────────────────────────

    public static Player ToMove(Board board) => board.GetCount(TurnCell) == 1 ? White : Black;

    private static Player Other(Player p) => p == Black ? White : Black;

    public static int Pieces(Board board, Player player) => AllSquares.Count(p => board[p] == player);

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        for (int c = 0; c < N; c++)
        {
            board.MakeMove(Cell(0, c), White, PieceType.Pawn);
            board.MakeMove(Cell(N - 1, c), Black, PieceType.Pawn);
        }
    }

    private static IEnumerable<int> Destinations(Board board, int from)
    {
        foreach (var (dr, dc) in Directions)
            for (int to = Step(from, dr, dc); to >= 0 && board[to] == Player.None; to = Step(to, dr, dc))
                yield return to;
    }

    private static bool CanMove(Board board, Player player) => AllSquares.Any(p => board[p] == player && Destinations(board, p).Any());

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        !IsValidBoard(board) || ToMove(board) != player || Over(board) ? []
            : AllSquares.Where(p => board[p] == player && Destinations(board, p).Any()).ToList();

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        !IsValidBoard(board) || ToMove(board) != player || Over(board) || !IsSquare(from) || board[from] != player
            ? [] : Destinations(board, from).ToList();

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        Apply(board, from, to, player);
    }

    /// <summary>The enemy pieces a piece of <paramref name="player"/> arriving on <paramref name="to"/> would take.</summary>
    public static List<int> Captures(Board board, int to, Player player)
    {
        var enemy = Other(player);
        var taken = new List<int>();
        foreach (var (dr, dc) in Directions)
        {
            var line = new List<int>();
            int c = Step(to, dr, dc);
            while (c >= 0 && board[c] == enemy) { line.Add(c); c = Step(c, dr, dc); }
            if (line.Count > 0 && c >= 0 && board[c] == player) taken.AddRange(line);
        }
        // A corner piece is taken by holding both squares beside it.
        foreach (var corner in Corners)
        {
            if (board[corner] != enemy || taken.Contains(corner)) continue;
            var beside = Directions.Select(d => Step(corner, d.dr, d.dc)).Where(n => n >= 0).ToList();
            if (beside.Contains(to) && beside.All(n => n == to || board[n] == player)) taken.Add(corner);
        }
        return taken;
    }

    private static readonly int[] Corners = [Cell(0, 0), Cell(0, N - 1), Cell(N - 1, 0), Cell(N - 1, N - 1)];

    private static int Apply(Board board, int from, int to, Player player)
    {
        board.UndoMove(from);
        board.MakeMove(to, player, PieceType.Pawn);
        var taken = Captures(board, to, player);
        foreach (var c in taken) board.UndoMove(c);
        board.SetCount(QuietCell, taken.Count > 0 ? 0 : board.GetCount(QuietCell) + 1);
        // A side with no move passes: the mover goes again.
        var next = CanMove(board, Other(player)) ? Other(player) : player;
        board.SetCount(TurnCell, next == White ? 1 : 0);
        return taken.Count;
    }

    // ── Result ──────────────────────────────────────────────────────

    private static bool Over(Board board) => Result(board) != GameResult.InProgress;

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) => IsValidBoard(board) ? Result(board) : GameResult.InProgress;

    private static GameResult Result(Board board)
    {
        int black = Pieces(board, Black), white = Pieces(board, White);
        if (white <= 1 && black > 1) return GameResult.XWins;
        if (black <= 1 && white > 1) return GameResult.OWins;
        if (black <= 1 && white <= 1) return GameResult.Draw;
        bool stuck = !CanMove(board, Black) && !CanMove(board, White);
        if (board.GetCount(QuietCell) >= QuietLimit || stuck)
            return black > white ? GameResult.XWins : white > black ? GameResult.OWins : GameResult.Draw;
        return GameResult.InProgress;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer player ─────────────────────────────────────────────

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int s = Score(board);
        return maximizer == Black ? s : -s;
    }

    /// <summary>From Black's side: pieces, then the captures each side has ready.</summary>
    private static int Score(Board board)
    {
        var result = Result(board);
        if (result == GameResult.Draw) return 0;
        if (result == GameResult.XWins) return 100_000;
        if (result == GameResult.OWins) return -100_000;
        int material = (Pieces(board, Black) - Pieces(board, White)) * 100;
        int blackThreats = Threats(board, Black), whiteThreats = Threats(board, White);
        // The side to move can cash in one threat; the other side's threats can mostly be dodged.
        int threats = ToMove(board) == Black ? blackThreats * 40 - whiteThreats * 15 : blackThreats * 15 - whiteThreats * 40;
        return material + threats + (Mobility(board, Black) - Mobility(board, White));
    }

    /// <summary>The most pieces <paramref name="player"/> could take with one move now.</summary>
    private static int Threats(Board board, Player player)
    {
        int best = 0;
        foreach (var from in AllSquares.Where(p => board[p] == player))
            foreach (var to in Destinations(board, from))
            {
                board.UndoMove(from);
                board.MakeMove(to, player, PieceType.Pawn);
                best = Math.Max(best, Captures(board, to, player).Count);
                board.UndoMove(to);
                board.MakeMove(from, player, PieceType.Pawn);
            }
        return best;
    }

    private static int Mobility(Board board, Player player) =>
        AllSquares.Where(p => board[p] == player).Sum(p => Destinations(board, p).Count()) / 4;

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var moves = AllMoves(board, player);
        if (moves.Count == 0) return null;
        if (difficulty == Difficulty.Easy && _random.Next(3) == 0) return Encode(moves[_random.Next(moves.Count)]);
        int depth = difficulty switch { Difficulty.Easy => 1, Difficulty.Medium => 2, _ => 3 };
        int best = int.MinValue;
        var bestMoves = new List<(int, int)>();
        foreach (var m in Ordered(board, moves, player))
        {
            var copy = board.Clone();
            Apply(copy, m.From, m.To, player);
            int v = Search(copy, depth - 1, best == int.MinValue ? int.MinValue + 1 : best - 1, int.MaxValue - 1, player);
            if (v > best) { best = v; bestMoves.Clear(); }
            if (v == best) bestMoves.Add(m);
        }
        return Encode(bestMoves[_random.Next(bestMoves.Count)]);
    }

    private static int Encode((int From, int To) m) => (m.From + 1) * 10000 + m.To;

    private static List<(int From, int To)> AllMoves(Board board, Player p) =>
        Over(board) || ToMove(board) != p ? [] : AllSquares.Where(c => board[c] == p).SelectMany(f => Destinations(board, f).Select(t => (f, t))).ToList();

    /// <summary>Captures first, so alpha-beta cuts sooner.</summary>
    private static List<(int From, int To)> Ordered(Board board, List<(int From, int To)> moves, Player p) =>
        moves.Select(m =>
        {
            board.UndoMove(m.From);
            board.MakeMove(m.To, p, PieceType.Pawn);
            int n = Captures(board, m.To, p).Count;
            board.UndoMove(m.To);
            board.MakeMove(m.From, p, PieceType.Pawn);
            return (m, n);
        }).OrderByDescending(x => x.n).Select(x => x.m).ToList();

    private static int Search(Board board, int depth, int alpha, int beta, Player me)
    {
        if (depth <= 0 || Over(board))
        {
            int s = Score(board);
            if (s is 100_000 or -100_000) s += Math.Sign(s) * depth; // win sooner, lose later
            return me == Black ? s : -s;
        }
        var toMove = ToMove(board);
        bool maximise = toMove == me;
        int best = maximise ? int.MinValue + 1 : int.MaxValue - 1;
        foreach (var m in Ordered(board, AllMoves(board, toMove), toMove))
        {
            var copy = board.Clone();
            Apply(copy, m.From, m.To, toMove);
            int v = Search(copy, depth - 1, alpha, beta, me);
            if (maximise) { best = Math.Max(best, v); alpha = Math.Max(alpha, v); }
            else { best = Math.Min(best, v); beta = Math.Min(beta, v); }
            if (alpha >= beta) break;
        }
        return best;
    }

    // ── Prompts ─────────────────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || Over(board) || ToMove(board) != toMove) return null;
        int quiet = board.GetCount(QuietCell);
        string clock = quiet >= QuietLimit - 10 ? $" {QuietLimit - quiet} moves left without a capture before the game is decided on pieces." : "";
        return "Move a piece like a rook. Trap enemy pieces in a line between two of yours to take them." + clock;
    }
}
