using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Bagh Chal ("move the tiger"), Nepal's hunt game: 4 tigers against 20 goats on the 5×5 alquerque
/// board (<see cref="AlquerqueGrid"/>). The tigers start on the corners; the goats (X) move first.
/// <list type="bullet">
/// <item>While goats remain in hand, the goats' turn is to place one on any empty point. Only once
/// all 20 are on the board (less any taken) may goats move.</item>
/// <item>A piece moves one step along a line to an empty point.</item>
/// <item>A tiger may instead jump a goat next to it along a line, to the empty point straight
/// beyond, taking it. One capture a turn, and capturing is never compulsory. Goats can't capture.</item>
/// <item>The tigers win by taking 5 goats; the goats win by leaving no tiger a move. A side that
/// can't move on its turn loses.</item>
/// <item>Once every goat is placed, 60 moves in a row without a capture is a draw (the traditional
/// game forbids repeating a position instead).</item>
/// </list>
///
/// Board cells: a 6×6 grid, the board in its bottom-left 5×5 (<see cref="BoardShape"/> keeps 5 columns
/// in play), so the points read a1–e5 like the other boards. The top row keeps count: <see cref="PlacedCell"/> (goats placed), <see cref="TakenCell"/>
/// (goats taken), <see cref="QuietCell"/> and <see cref="TurnCell"/> (1 while the tigers are to move).
/// A placement is a move from -1.
/// </summary>
public sealed class BaghChalRules : IGameRules, IAiMoveProvider, IPhaseDescriber
{
    public GameType Type => GameType.BaghChal;

    public const int BoardDimension = 6, Columns = 5, Points = 5;
    public const int PlacedCell = 0, TakenCell = 1, QuietCell = 2, TurnCell = 3;
    public const int GoatCount = 20, TigersWinAt = 5, DrawAfter = 60;
    public const Player Goats = Player.X, Tigers = Player.O;

    public static readonly AlquerqueGrid Grid = new(Points, BoardDimension, firstRow: 1);
    private static readonly int[] AllPoints = Grid.Points.ToArray();

    private readonly Random _random;

    public BaghChalRules() : this(new Random()) { }

    public BaghChalRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == BoardDimension && board.Depth == 1;

    // ── State ───────────────────────────────────────────────────────

    public static int Placed(Board board) => board.GetCount(PlacedCell);
    public static int Taken(Board board) => board.GetCount(TakenCell);
    public static int InHand(Board board) => GoatCount - Placed(board);
    public static Player ToMove(Board board) => board.GetCount(TurnCell) == 1 ? Tigers : Goats;

    /// <summary>Counter cells are owned by the goats while they count something, so the grid reads them; empty, they are blank.</summary>
    private static void SetCounter(Board board, int cell, int value)
    {
        if (value == 0) { board.UndoMove(cell); return; }
        board.MakeMove(cell, Goats, PieceType.Mark);
        board.SetCount(cell, value);
    }

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (int corner in new[] { BoardDimension, BoardDimension + Points - 1, Points * BoardDimension, Points * BoardDimension + Points - 1 })
            board.MakeMove(corner, Tigers, PieceType.King);
    }

    // ── Moves ───────────────────────────────────────────────────────

    private static IEnumerable<int> Empty(Board board) => AllPoints.Where(p => board[p] == Player.None);

    private static IEnumerable<int> Steps(Board board, int from) => Grid.Neighbours(from).Where(n => board[n] == Player.None);

    public static IEnumerable<(int Over, int To)> Captures(Board board, int tiger) =>
        Grid.Jumps(tiger).Where(j => board[j.Over] == Goats && board[j.To] == Player.None);

    private static bool Placing(Board board) => InHand(board) > 0;

    private static IReadOnlyList<int> MovesOf(Board board, Player player)
    {
        if (player == Goats && Placing(board)) return Empty(board).Any() ? [-1] : [];
        return AllPoints.Where(p => board[p] == player && DestinationsOf(board, p, player).Any()).ToList();
    }

    private static IEnumerable<int> DestinationsOf(Board board, int from, Player player)
    {
        if (from == -1) return player == Goats && Placing(board) ? Empty(board) : [];
        if (!Grid.IsPoint(from) || board[from] != player || (player == Goats && Placing(board))) return [];
        return player == Tigers ? Steps(board, from).Concat(Captures(board, from).Select(c => c.To)) : Steps(board, from);
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        !IsValidBoard(board) || ToMove(board) != player || Over(board) ? [] : MovesOf(board, player);

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        !IsValidBoard(board) || ToMove(board) != player || Over(board) ? [] : DestinationsOf(board, from, player).ToList();

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        Apply(board, from, to, player);
    }

    private static void Apply(Board board, int from, int to, Player player)
    {
        bool capture = false;
        if (from == -1)
        {
            board.MakeMove(to, Goats, PieceType.Pawn);
            SetCounter(board, PlacedCell, Placed(board) + 1);
        }
        else
        {
            var piece = board.GetPiece(from);
            board.UndoMove(from);
            board.MakeMove(to, player, piece);
            int dr = to / BoardDimension - from / BoardDimension, dc = to % BoardDimension - from % BoardDimension;
            if (Math.Abs(dr) == 2 || Math.Abs(dc) == 2)
            {
                board.UndoMove(from + (to - from) / 2);
                SetCounter(board, TakenCell, Taken(board) + 1);
                capture = true;
            }
        }
        SetCounter(board, QuietCell, capture || Placing(board) ? 0 : board.GetCount(QuietCell) + 1);
        if (player == Goats) board.SetCount(TurnCell, 1); else board.SetCount(TurnCell, 0);
    }

    // ── Result ──────────────────────────────────────────────────────

    private static bool Over(Board board) => Result(board) != GameResult.InProgress;

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) => IsValidBoard(board) ? Result(board) : GameResult.InProgress;

    private static GameResult Result(Board board)
    {
        if (Taken(board) >= TigersWinAt) return GameResult.OWins;
        var mover = ToMove(board);
        if (MovesOf(board, mover).Count == 0) return mover == Tigers ? GameResult.XWins : GameResult.OWins;
        if (board.GetCount(QuietCell) >= DrawAfter) return GameResult.Draw;
        return GameResult.InProgress;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer player ─────────────────────────────────────────────

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int s = Score(board);
        return maximizer == Goats ? s : -s;
    }

    /// <summary>From the goats' side: goats kept, tigers penned in, no goat left where a tiger can jump it.</summary>
    private static int Score(Board board)
    {
        var result = Result(board);
        if (result == GameResult.Draw) return 0;
        if (result == GameResult.XWins) return 100_000;
        if (result == GameResult.OWins) return -100_000;
        int freedom = 0, threats = 0, trapped = 0;
        foreach (int p in AllPoints)
        {
            if (board[p] != Tigers) continue;
            int steps = Steps(board, p).Count(), jumps = Captures(board, p).Count();
            freedom += steps + jumps;
            threats += jumps;
            if (steps + jumps == 0) trapped++;
        }
        return -Taken(board) * 300 - freedom * 8 - threats * 60 + trapped * 70;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var moves = AllMoves(board, player);
        if (moves.Count == 0) return null;
        if (difficulty == Difficulty.Easy && _random.Next(3) == 0) return Encode(moves[_random.Next(moves.Count)]);
        // Even depths end on the other side's reply, so a goat never walks into a jump it can't see.
        int depth = difficulty switch { Difficulty.Easy => 1, Difficulty.Medium => 2, _ => 4 };
        int best = int.MinValue;
        var bestMoves = new List<(int, int)>();
        foreach (var m in moves)
        {
            var copy = board.Clone();
            Apply(copy, m.From, m.To, player);
            int v = Search(copy, depth - 1, int.MinValue + 1, int.MaxValue - 1, player);
            if (v > best) { best = v; bestMoves.Clear(); }
            if (v == best) bestMoves.Add(m);
        }
        return Encode(bestMoves[_random.Next(bestMoves.Count)]);
    }

    private static int Encode((int From, int To) m) => (m.From + 1) * 10000 + m.To;

    private static List<(int From, int To)> AllMoves(Board board, Player p) =>
        Over(board) || ToMove(board) != p ? [] : MovesOf(board, p).SelectMany(f => DestinationsOf(board, f, p).Select(t => (f, t))).ToList();

    private static int Search(Board board, int depth, int alpha, int beta, Player me)
    {
        if (depth <= 0 || Over(board))
        {
            int s = Score(board);
            if (s is 100_000 or -100_000) s += Math.Sign(s) * depth; // win sooner, lose later
            return me == Goats ? s : -s;
        }
        var toMove = ToMove(board);
        bool maximise = toMove == me;
        int best = maximise ? int.MinValue + 1 : int.MaxValue - 1;
        // Captures first, so alpha-beta cuts sooner.
        foreach (var m in AllMoves(board, toMove).OrderByDescending(m => m.From >= 0 && Math.Abs(m.To - m.From) is 2 or 10 or 12 or 14))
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
        string taken = Taken(board) switch { 0 => "no goats taken yet", 1 => "1 goat taken", var n => $"{n} goats taken" };
        if (toMove == Goats)
            return Placing(board)
                ? $"Goats: place a goat on any empty point ({InHand(board)} still to place, {taken})."
                : $"Goats: move a goat one step along a line. Leave the tigers no move to win ({taken}).";
        return $"Tigers: step along a line, or jump a goat to take it. Take {TigersWinAt} to win ({taken}).";
    }
}
