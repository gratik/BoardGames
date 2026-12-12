using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Senet, the race game of ancient Egypt, in Timothy Kendall's reconstruction of the rules (with
/// R. C. Bell's): no rulebook survives, only boards, pieces and paintings. Two players each race five
/// pieces along the 30 squares, which snake across three rows of ten, and off the end.
/// Four throwing sticks, white on one side, score the white sides up (1–4) or 5 when none is.
/// 1, 4 and 5 throw again. Pieces start alternating on squares 1–10.
///
/// Moving: a piece moves forward the full throw; if no piece can, one must move back instead.
/// It can't land on its own side's piece. Landing on a lone opponent swaps the two pieces; two of a
/// side's pieces next to each other guard each other, and three in a row also can't be passed.
/// Every piece must stop on square 26, the House of Beauty; from there 1 goes into the House of
/// Water (27), which washes it back to square 15 (or the nearest free square before it); 2, 3 and 4
/// reach squares 28–30, and 5 bears it off. From 28, 29 and 30 a piece leaves with exactly 3, 2 or 1.
/// Pieces on 26 and 28–30 can't be attacked. The first to bear off all five wins.
///
/// Board cells: a 10×10 grid with 4 columns in play (<see cref="BoardShape"/>): row = place along the
/// board, columns 0–2 the board's three rows (square n is in column (n-1)/10, running down the rows in
/// column 0, back up in column 1, down in column 2), column 3 holds each side's borne-off pieces as a
/// count (<see cref="OffCell"/>). <see cref="SticksCell"/> (a hidden column) shows the last throw:
/// owner = thrower, count = the sticks as a bit mask + 1 (bit k: stick k white side up).
/// <see cref="ThrowerCell"/> says who throws next (count 1 when it's an extra throw); while it's
/// empty the throw is waiting to be used. A throw is a move <c>from = <see cref="ThrowFrom"/> + mask</c>.
/// </summary>
public sealed class SenetRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.Senet;

    public const int BoardDimension = 10;
    public const int Columns = 4;
    public const int Squares = 30, OffSquare = 31;
    public const int Pieces = 5;
    public const int Sticks = 4;
    public const int SticksCell = 4, ThrowerCell = 5;
    public const int ThrowFrom = 100_000;
    public const int Rebirth = 15, Beauty = 26, Water = 27;
    /// <summary>Squares where a piece can't be attacked.</summary>
    public static readonly int[] SafeSquares = [26, 28, 29, 30];

    /// <summary>The chance of each throw (1–5) out of 16.</summary>
    private static readonly int[] Chances = [0, 4, 6, 4, 1, 1];

    private readonly Random _random;

    public SenetRules() : this(new Random()) { }

    public SenetRules(Random random) => _random = random;

    // ── Geometry ────────────────────────────────────────────────────

    /// <summary>The cell of square 1–30, or <paramref name="p"/>'s borne-off pile for 31.</summary>
    public static int CellOf(int square, Player p = Player.X)
    {
        if (square >= OffSquare) return OffCell(p);
        int row = (square - 1) / 10, j = (square - 1) % 10;
        int along = row % 2 == 0 ? j : 9 - j;
        return along * BoardDimension + row;
    }

    /// <summary>The square (1–30) at <paramref name="cell"/>, 31 for a borne-off pile, or 0.</summary>
    public static int SquareAt(int cell)
    {
        if (cell == OffCell(Player.X) || cell == OffCell(Player.O)) return OffSquare;
        int along = cell / BoardDimension, row = cell % BoardDimension;
        if (cell < 0 || cell >= BoardDimension * BoardDimension || row > 2) return 0;
        return row * 10 + (row % 2 == 0 ? along : 9 - along) + 1;
    }

    /// <summary>Where <paramref name="p"/>'s borne-off pieces go: beside square 30 (column 3).</summary>
    public static int OffCell(Player p) => (p == Player.O ? 8 : 9) * BoardDimension + 3;

    public static bool IsSafe(int square) => SafeSquares.Contains(square);

    // ── State ───────────────────────────────────────────────────────

    private static bool IsValidBoard(Board board) => board.Size == BoardDimension && board.Depth == 1;
    private static bool InGame(Player p) => p is Player.X or Player.O;

    public static Player Thrower(Board board) => board[ThrowerCell];

    private static void SetThrower(Board board, Player p, bool again)
    {
        board.MakeMove(ThrowerCell, p, PieceType.Mark);
        board.SetCount(ThrowerCell, again ? 1 : 0);
    }

    public static bool ThrowsAgain(Board board) => board[ThrowerCell] != Player.None && board.GetCount(ThrowerCell) == 1;

    /// <summary>The sticks as last thrown (bit k: stick k white side up), or -1 before the first throw.</summary>
    public static int Mask(Board board) => board.GetCount(SticksCell) - 1;
    /// <summary>White sides up, or 5 when none is.</summary>
    public static int Score(int mask) => BitOperations.PopCount((uint)mask) is var n and > 0 ? n : 5;
    public static bool ThrowAgainFor(int score) => score is 1 or 4 or 5;

    /// <summary>The throw <paramref name="p"/> has to use, or -1.</summary>
    public static int ThrowInHand(Board board, Player p) =>
        board[ThrowerCell] == Player.None && board[SticksCell] == p && Mask(board) >= 0 ? Score(Mask(board)) : -1;

    public static bool IsThrow(int from) => from >= ThrowFrom && from < ThrowFrom + (1 << Sticks);

    public static int Off(Board board, Player p) => board.GetCount(OffCell(p));
    public static Player At(Board board, int square) => square is >= 1 and <= Squares ? board[CellOf(square)] : Player.None;

    /// <summary>The squares of <paramref name="p"/>'s pieces still on the board.</summary>
    public static IEnumerable<int> SquaresOf(Board board, Player p)
    {
        for (int s = 1; s <= Squares; s++) if (board[CellOf(s)] == p) yield return s;
    }

    private bool MustThrow(Board board, Player p) =>
        IsValidBoard(board) && InGame(p) && Thrower(board) == p && CheckResult(board) == GameResult.InProgress;

    /// <summary>A piece on <paramref name="square"/> with a piece of its own side next to it on the path.</summary>
    private static bool Guarded(Board board, int square)
    {
        var p = At(board, square);
        return p != Player.None && (At(board, square - 1) == p || At(board, square + 1) == p);
    }

    /// <summary>Whether <paramref name="square"/> is part of three or more of one side's pieces in a row.</summary>
    private static bool InBlockade(Board board, int square, Player side)
    {
        if (At(board, square) != side) return false;
        int run = 1;
        for (int s = square - 1; At(board, s) == side; s--) run++;
        for (int s = square + 1; At(board, s) == side; s++) run++;
        return run >= 3;
    }

    /// <summary>A legal move: <paramref name="Land"/> is where the piece ends up (after the House of Water).</summary>
    public readonly record struct SenetMove(int From, int To, int Land, bool Back);

    public static List<SenetMove> LegalMoves(Board board, Player p)
    {
        int n = ThrowInHand(board, p);
        if (n <= 0) return [];
        var forward = Moves(board, p, n, back: false);
        return forward.Count > 0 ? forward : Moves(board, p, n, back: true);
    }

    private static List<SenetMove> Moves(Board board, Player p, int n, bool back)
    {
        var moves = new List<SenetMove>();
        var them = p.Next();
        foreach (int s in SquaresOf(board, p))
        {
            int t = back ? s - n : s + n;
            if (t < 1 || t > OffSquare) continue;
            if (!back && s < Beauty && t > Beauty) continue; // every piece stops on the House of Beauty
            if (t == OffSquare) { moves.Add(new SenetMove(s, t, t, false)); continue; }
            var there = At(board, t);
            if (there == p) continue;
            if (there == them && (IsSafe(t) || Guarded(board, t))) continue;
            int lo = Math.Min(s, t), hi = Math.Max(s, t);
            bool blocked = false;
            for (int q = lo + 1; q < hi && !blocked; q++) blocked = InBlockade(board, q, them);
            if (blocked) continue;
            moves.Add(new SenetMove(s, t, t == Water ? WaterLanding(board, s) : t, back));
        }
        return moves;
    }

    /// <summary>Where the House of Water washes a piece: square 15, or the nearest free square before it.</summary>
    private static int WaterLanding(Board board, int leaving)
    {
        for (int q = Rebirth; q >= 1; q--)
            if (At(board, q) == Player.None || q == leaving) return q;
        return leaving;
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        for (int s = 1; s <= 10; s++) board.MakeMove(CellOf(s), s % 2 == 1 ? Player.X : Player.O, PieceType.Pawn);
        SetThrower(board, Player.X, false);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) => Result(board);

    private static GameResult Result(Board board)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        if (Off(board, Player.X) >= Pieces) return GameResult.XWins;
        if (Off(board, Player.O) >= Pieces) return GameResult.OWins;
        return GameResult.InProgress;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || !InGame(player)) return [];
        if (MustThrow(board, player)) return [-1];
        return LegalMoves(board, player).Select(m => CellOf(m.From)).Distinct().ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board) || !InGame(player)) return [];
        if (MustThrow(board, player)) return from == -1 || IsThrow(from) ? [SticksCell] : [];
        int s = SquareAt(from);
        return LegalMoves(board, player).Where(m => m.From == s).Select(m => CellOf(m.To, player)).ToList();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (IsThrow(from))
        {
            if (!MustThrow(board, player)) throw new InvalidOperationException("It isn't this player's throw.");
            board.MakeMove(SticksCell, player, PieceType.Hit);
            board.SetCount(SticksCell, from - ThrowFrom + 1);
            board.UndoMove(ThrowerCell);
            if (LegalMoves(board, player).Count == 0) EndTurn(board, player);
            return;
        }
        if (from == -1) throw new ArgumentException("Throw the sticks with an encoded throw move.", nameof(from));
        int s = SquareAt(from), t = SquareAt(to);
        var move = LegalMoves(board, player).FirstOrDefault(m => m.From == s && m.To == t);
        if (move == default) throw new ArgumentOutOfRangeException(nameof(to), "Not a legal Senet move with this throw.");

        board.UndoMove(CellOf(s));
        if (move.To == OffSquare)
        {
            board.MakeMove(OffCell(player), player, PieceType.Pawn);
            board.SetCount(OffCell(player), Off(board, player) + 1);
        }
        else
        {
            var victim = At(board, move.To);
            if (victim != Player.None) board.MakeMove(CellOf(s), victim, PieceType.Pawn); // the two pieces swap places
            if (move.Land != move.To) board.UndoMove(CellOf(move.To));
            board.MakeMove(CellOf(move.Land), player, PieceType.Pawn);
        }
        EndTurn(board, player);
    }

    /// <summary>The throw is used (or can't be): 1, 4 and 5 throw again, 2 and 3 pass the sticks.</summary>
    private static void EndTurn(Board board, Player player)
    {
        if (Result(board) != GameResult.InProgress) return;
        int n = Score(Mask(board));
        if (ThrowAgainFor(n)) SetThrower(board, player, true);
        else SetThrower(board, player.Next(), false);
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        return (int)(Progress(board, maximizer) - Progress(board, maximizer.Next()));
    }

    private static double Progress(Board board, Player p) => Off(board, p) * 36 + SquaresOf(board, p).Sum(s => s);

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer play ───────────────────────────────────────────────

    private int ThrowSticks() => _random.Next(1 << Sticks);

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board)) return null;
        if (MustThrow(board, player)) return (ThrowFrom + ThrowSticks() + 1) * 10000 + SticksCell;
        var moves = LegalMoves(board, player);
        if (moves.Count == 0) return null;
        var pick = difficulty == Difficulty.Easy
            ? moves[_random.Next(moves.Count)]
            : moves.OrderByDescending(m => MoveScore(board, player, m, difficulty == Difficulty.Hard) + _random.NextDouble() * 0.5).First();
        return (CellOf(pick.From) + 1) * 10000 + CellOf(pick.To, player);
    }

    /// <summary>The chance the opponent can swap with a lone piece of <paramref name="me"/> on <paramref name="square"/> next turn.</summary>
    private static double Danger(Board after, Player me, int square)
    {
        if (square >= OffSquare || IsSafe(square) || Guarded(after, square)) return 0;
        double hit = 0;
        foreach (int d in SquaresOf(after, me.Next()).Select(o => square - o).Where(d => d is >= 1 and <= 5).Distinct())
            hit += Chances[d] / 16.0;
        return Math.Min(1, hit);
    }

    private static double MoveScore(Board board, Player me, SenetMove m, bool hard)
    {
        var after = board.Clone();
        var them = me.Next();
        bool swap = m.To <= Squares && At(board, m.To) == them;
        // Play it out on a copy (the sticks in hand stay, so EndTurn isn't needed).
        after.UndoMove(CellOf(m.From));
        if (m.To <= Squares)
        {
            if (swap) after.MakeMove(CellOf(m.From), them, PieceType.Pawn);
            if (m.Land != m.To) after.UndoMove(CellOf(m.To));
            after.MakeMove(CellOf(m.Land), me, PieceType.Pawn);
        }

        double score = (m.Land == OffSquare ? 36 : m.Land) - m.From;
        if (m.To == OffSquare) score += 8;
        if (swap) score += 6 + (m.To - m.From) * (hard ? 1.5 : 1);
        if (m.Land == Beauty) score += 5;
        if (m.To == Water) score -= 6;
        if (m.Land <= Squares && Guarded(after, m.Land)) score += hard ? 4 : 2;
        if (Guarded(board, m.From) && !swap) score -= hard ? 2 : 1;
        if (m.Land <= Squares) score -= (hard ? 10 + m.Land * 0.3 : 6) * Danger(after, me, m.Land);
        if (hard)
        {
            score += (8 + m.From * 0.3) * Danger(board, me, m.From);
            // Leaving another piece of ours unguarded.
            foreach (int q in new[] { m.From - 1, m.From + 1 })
                if (q is >= 1 and <= Squares && At(after, q) == me) score -= 6 * (Danger(after, me, q) - Danger(board, me, q));
        }
        return score;
    }

    // ── Prompts and notation ────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || CheckResult(board) != GameResult.InProgress) return null;
        if (MustThrow(board, toMove))
        {
            const string sticks = "Throw the four sticks: count the white sides up; none up scores 5.";
            return ThrowsAgain(board) ? $"Throw again. {sticks}" : sticks;
        }
        int n = ThrowInHand(board, toMove);
        if (n <= 0) return null;
        var moves = LegalMoves(board, toMove);
        string what = moves.Count > 0 && moves[0].Back
            ? $"No piece can move forward, so move one back {n} {(n == 1 ? "square" : "squares")}"
            : $"Move a piece {n} {(n == 1 ? "square" : "squares")}";
        return $"Threw {n}. {what}{(ThrowAgainFor(n) ? "; then throw again" : "")}.";
    }

    /// <summary>"Threw 4", "9 → 13", "9 → 13 ⇄" (swapped), "24 → 27 → 15" (washed back), "26 → off".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (IsThrow(from)) return $"Threw {Score(from - ThrowFrom)}";
        if (from < 0 || !IsValidBoard(before)) return null;
        int s = SquareAt(from), t = SquareAt(to);
        var move = LegalMoves(before, mover).FirstOrDefault(m => m.From == s && m.To == t);
        if (move == default) return null;
        string text = $"{s} → {(t == OffSquare ? "off" : t.ToString())}";
        if (move.Land != move.To) text += $" → {move.Land}";
        if (t <= Squares && At(before, t) == mover.Next()) text += " ⇄";
        return text;
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player) =>
        MustThrow(board, player) ? [new GameAction("🥢 Throw sticks", ThrowFrom + ThrowSticks(), SticksCell, Primary: true, Cell: SticksCell)] : [];
}
