using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Puluc (also Bul), a Maya race-and-capture game from Guatemala and Belize, recorded in the 1900s in
/// several versions. This is the common one with a track of nine spaces:
/// <list type="bullet">
/// <item>Each side has five warriors waiting at its own end. X's end is the left, O's the right; each
/// side runs towards the other's end.</item>
/// <item>Throw four corn kernels, each marked on one side: the marked sides up are the score, and none
/// up counts 5. Then enter a warrior that many spaces in from your end, or move one of your stacks
/// that many spaces on.</item>
/// <item>Landing on your own stack joins it. Landing on an enemy stack captures it: its warriors become
/// your prisoners and travel under your stack, and any of your warriors it held prisoner are freed and
/// go back to your end.</item>
/// <item>A stack that runs past the enemy's end comes off: your warriors in it go back to your end to
/// enter again, and its prisoners are killed.</item>
/// <item>A side with no warriors waiting and none on the track (all killed or held prisoner) loses.</item>
/// </list>
///
/// Board cells: a 4×4 grid. Cells 0–8 are the track, left to right; a stack is owned by the side on top,
/// with count <c>8 × its own warriors + prisoners</c>. <see cref="HomeCell"/>s hold the waiting warriors
/// (count 8 × how many), <see cref="ThrowerCell"/> whose throw it is, and <see cref="KernelsCell"/> the
/// kernels as thrown (owner the thrower, count the marks as a bit mask + 1).
/// A throw is a move <c>from = <see cref="ThrowFrom"/> + mask</c>, <c>to = <see cref="KernelsCell"/></c>.
/// </summary>
public sealed class PulucRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.Puluc;

    public const int Size = 4, TrackLength = 9, Warriors = 5, Kernels = 4;
    public const int ThrowFrom = 100_000;
    public const int XHome = 9, OHome = 10, ThrowerCell = 11, KernelsCell = 12;

    private readonly Random _random;

    public PulucRules() : this(new Random()) { }
    public PulucRules(Random random) => _random = random;

    // ── Geometry and state ──────────────────────────────────────────

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    private static bool InGame(Player p) => p is Player.X or Player.O;

    public static int HomeCell(Player p) => p == Player.X ? XHome : OHome;

    /// <summary>The track cell <paramref name="step"/> spaces (1–9) in from <paramref name="p"/>'s end.</summary>
    public static int CellAt(Player p, int step) => p == Player.X ? step - 1 : TrackLength - step;

    /// <summary>How far <paramref name="p"/> has come to reach track cell <paramref name="cell"/> (1–9).</summary>
    public static int StepOf(Player p, int cell) => p == Player.X ? cell + 1 : TrackLength - cell;

    public static bool IsTrack(int cell) => cell is >= 0 and < TrackLength;

    public static int Home(Board board, Player p) => board.GetCount(HomeCell(p)) / 8;

    /// <summary>A stack's own warriors and prisoners (0, 0 if the cell is empty).</summary>
    public static (int Own, int Prisoners) Stack(Board board, int cell) =>
        board[cell] == Player.None ? (0, 0) : (board.GetCount(cell) / 8, board.GetCount(cell) % 8);

    public static Player Thrower(Board board) => board[ThrowerCell];
    public static int Mask(Board board) => board.GetCount(KernelsCell) - 1;

    /// <summary>The marked sides up, with none counting 5.</summary>
    public static int Score(int mask) => BitOperations.PopCount((uint)mask) is var n && n == 0 ? 5 : n;

    public static int ThrowInHand(Board board, Player p) =>
        board[ThrowerCell] == Player.None && board[KernelsCell] == p && Mask(board) >= 0 ? Score(Mask(board)) : -1;

    public static bool IsThrow(int from) => from >= ThrowFrom && from < ThrowFrom + (1 << Kernels);

    private static void SetHome(Board board, Player p, int n)
    {
        int cell = HomeCell(p);
        if (board[cell] != Player.None) board.UndoMove(cell);
        board.SetCount(cell, n * 8);
        if (n > 0) board.MakeMove(cell, p, PieceType.Pawn);
    }

    private static void SetStack(Board board, int cell, Player owner, int own, int prisoners)
    {
        if (board[cell] != Player.None) board.UndoMove(cell);
        board.SetCount(cell, 0);
        if (own <= 0) return;
        board.MakeMove(cell, owner, PieceType.Pawn);
        board.SetCount(cell, own * 8 + prisoners);
    }

    private static void SetThrower(Board board, Player p)
    {
        if (board[ThrowerCell] != Player.None) board.UndoMove(ThrowerCell);
        board.MakeMove(ThrowerCell, p, PieceType.Mark);
    }

    private static IEnumerable<int> StacksOf(Board board, Player p) => Enumerable.Range(0, TrackLength).Where(c => board[c] == p);

    private bool MustThrow(Board board, Player p) =>
        IsValidBoard(board) && InGame(p) && Thrower(board) == p && CheckResult(board) == GameResult.InProgress;

    /// <summary>A move: from a home (entering) or a track cell, to a track cell or the mover's home (coming off).</summary>
    private readonly record struct PulucMove(int From, int To);

    private static List<PulucMove> LegalMoves(Board board, Player p) => LegalMoves(board, p, ThrowInHand(board, p));

    private static List<PulucMove> LegalMoves(Board board, Player p, int n)
    {
        var moves = new List<PulucMove>();
        if (n <= 0) return moves;
        if (Home(board, p) > 0) moves.Add(new PulucMove(HomeCell(p), CellAt(p, n)));
        foreach (int cell in StacksOf(board, p))
        {
            int t = StepOf(p, cell) + n;
            moves.Add(new PulucMove(cell, t > TrackLength ? HomeCell(p) : CellAt(p, t)));
        }
        return moves;
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        SetHome(board, Player.X, Warriors);
        SetHome(board, Player.O, Warriors);
        SetThrower(board, Player.X);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        bool xOut = Home(board, Player.X) == 0 && !StacksOf(board, Player.X).Any();
        bool oOut = Home(board, Player.O) == 0 && !StacksOf(board, Player.O).Any();
        if (xOut && oOut) return GameResult.Draw;
        if (oOut) return GameResult.XWins;
        if (xOut) return GameResult.OWins;
        return GameResult.InProgress;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || !InGame(player)) return [];
        if (MustThrow(board, player)) return [-1];
        return LegalMoves(board, player).Select(m => m.From).Distinct().ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board) || !InGame(player)) return [];
        if (MustThrow(board, player)) return from == -1 || IsThrow(from) ? [KernelsCell] : [];
        return LegalMoves(board, player).Where(m => m.From == from).Select(m => m.To).ToList();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (IsThrow(from))
        {
            if (!MustThrow(board, player)) throw new InvalidOperationException("It isn't this player's throw.");
            if (board[KernelsCell] != Player.None) board.UndoMove(KernelsCell);
            board.MakeMove(KernelsCell, player, PieceType.Hit);
            board.SetCount(KernelsCell, from - ThrowFrom + 1);
            board.UndoMove(ThrowerCell);
            if (LegalMoves(board, player).Count == 0) SetThrower(board, player.Next());
            return;
        }
        if (!LegalMoves(board, player).Contains(new PulucMove(from, to)))
            throw new ArgumentOutOfRangeException(nameof(to), "Not a legal Puluc move with this throw.");
        Apply(board, from, to, player);
        if (CheckResult(board) == GameResult.InProgress) SetThrower(board, player.Next());
    }

    private static void Apply(Board board, int from, int to, Player player)
    {
        var them = player.Next();
        int own, prisoners;
        if (from == HomeCell(player))
        {
            SetHome(board, player, Home(board, player) - 1);
            (own, prisoners) = (1, 0);
        }
        else
        {
            (own, prisoners) = Stack(board, from);
            SetStack(board, from, player, 0, 0);
        }

        if (to == HomeCell(player))
        {
            // Off the end: your warriors go back to enter again; the prisoners are killed.
            SetHome(board, player, Home(board, player) + own);
            return;
        }

        var (theirOwn, theirPrisoners) = Stack(board, to);
        if (board[to] == player)
        {
            SetStack(board, to, player, own + theirOwn, prisoners + theirPrisoners);
        }
        else if (board[to] == them)
        {
            // Capture: their warriors become prisoners; yours that they held go free, back to your end.
            SetHome(board, player, Home(board, player) + theirPrisoners);
            SetStack(board, to, player, own, prisoners + theirOwn);
        }
        else
        {
            SetStack(board, to, player, own, prisoners);
        }
    }

    public int HeuristicEvaluate(Board board, Player maximizer) =>
        IsValidBoard(board) ? Strength(board, maximizer) - Strength(board, maximizer.Next()) : 0;

    /// <summary>Free warriors count most, then prisoners held (each is a warrior the other side can't use).</summary>
    private static int Strength(Board board, Player p)
    {
        int s = Home(board, p) * 10;
        foreach (int c in StacksOf(board, p))
        {
            var (own, prisoners) = Stack(board, c);
            s += own * 10 + prisoners * 8 + StepOf(p, c);
        }
        return s;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer play ───────────────────────────────────────────────

    private int ThrowKernels() => _random.Next(1 << Kernels);

    /// <summary>The chance of each throw 1–5 with four kernels, out of 16 (none up counts 5).</summary>
    private static readonly int[] Chances = [0, 4, 6, 4, 1, 1];

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board)) return null;
        if (MustThrow(board, player)) return (ThrowFrom + ThrowKernels() + 1) * 10000 + KernelsCell;
        var moves = LegalMoves(board, player);
        if (moves.Count == 0) return null;
        var pick = difficulty == Difficulty.Easy
            ? moves[_random.Next(moves.Count)]
            : difficulty == Difficulty.Hard
                ? moves.OrderByDescending(m => LookAhead(board, player, m) + _random.NextDouble() * 0.01).First()
                : moves.OrderByDescending(m => MoveScore(board, player, m, false) + _random.NextDouble() * 0.5).First();
        return (pick.From + 1) * 10000 + pick.To;
    }

    /// <summary>
    /// Hard: how the strengths stand, on average over the other side's next throw, once they have made
    /// their best reply to it (as Medium would choose it) and then over this side's throw after that.
    /// </summary>
    private static double LookAhead(Board board, Player me, PulucMove m)
    {
        var them = me.Next();
        var mine = board.Clone();
        Apply(mine, m.From, m.To, me);
        if (Home(mine, them) == 0 && !StacksOf(mine, them).Any()) return 100_000;
        double total = 0;
        for (int n = 1; n <= 5; n++)
        {
            var replies = LegalMoves(mine, them, n);
            double value;
            if (replies.Count == 0) value = Strength(mine, me) - Strength(mine, them);
            else
            {
                var reply = replies.MaxBy(r => Greedy(mine, them, r));
                var after = mine.Clone();
                Apply(after, reply.From, reply.To, them);
                if (Home(after, me) == 0 && !StacksOf(after, me).Any()) value = -100_000;
                else
                {
                    // Then my best answer to each of my throws.
                    double next = 0;
                    for (int k = 1; k <= 5; k++)
                    {
                        var answers = LegalMoves(after, me, k);
                        next += Chances[k] / 16.0 * (answers.Count == 0
                            ? Strength(after, me) - Strength(after, them)
                            : answers.Max(a => { var b = after.Clone(); Apply(b, a.From, a.To, me); return (double)(Strength(b, me) - Strength(b, them)); }));
                    }
                    value = next;
                }
            }
            total += Chances[n] / 16.0 * value;
        }
        return total;
    }

    /// <summary>A reply's gain in strength, as Medium judges it.</summary>
    private static double Greedy(Board board, Player p, PulucMove m) => MoveScore(board, p, m, false);

    /// <summary>The chance that the other side lands on <paramref name="cell"/> with its next throw.</summary>
    private static double Danger(Board board, Player me, int cell)
    {
        var them = me.Next();
        int target = StepOf(them, cell);
        var gaps = StacksOf(board, them).Select(c => target - StepOf(them, c)).Where(d => d is >= 1 and <= 5).ToHashSet();
        if (Home(board, them) > 0 && target <= 5) gaps.Add(target);
        return gaps.Sum(d => Chances[d] / 16.0);
    }

    private static double MoveScore(Board board, Player me, PulucMove m, bool hard)
    {
        var copy = board.Clone();
        Apply(copy, m.From, m.To, me);
        bool theyreOut = Home(copy, me.Next()) == 0 && !StacksOf(copy, me.Next()).Any();
        if (theyreOut) return 1000;
        double score = Strength(copy, me) - Strength(copy, me.Next()) - (Strength(board, me) - Strength(board, me.Next()));
        if (m.To != HomeCell(me))
        {
            var (own, prisoners) = Stack(copy, m.To);
            score -= (hard ? 1.0 : 0.5) * Danger(copy, me, m.To) * (own * 10 + prisoners * 8);
        }
        if (hard && m.From != HomeCell(me))
        {
            var (own, prisoners) = Stack(board, m.From);
            score += Danger(board, me, m.From) * (own * 10 + prisoners * 8) * 0.8;
        }
        return score;
    }

    // ── Prompts and notation ────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || CheckResult(board) != GameResult.InProgress) return null;
        if (MustThrow(board, toMove)) return "Throw the four kernels: count the marked sides up (none counts 5).";
        int n = ThrowInHand(board, toMove);
        if (n <= 0) return null;
        return $"Threw {n}. Enter a warrior {n} {(n == 1 ? "space" : "spaces")} in, or move a stack {n} on.";
    }

    /// <summary>"Threw 3", "Enters at 3", "4 → 7", "6 → off", with "×" for a capture.</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (IsThrow(from)) return $"Threw {Score(from - ThrowFrom)}";
        if (!IsValidBoard(before)) return null;
        string text = from == HomeCell(mover) ? $"Enters at {StepOf(mover, to)}"
            : to == HomeCell(mover) ? $"{StepOf(mover, from)} → off"
            : $"{StepOf(mover, from)} → {StepOf(mover, to)}";
        if (IsTrack(to) && before[to] == mover.Next()) text += " ×";
        return text;
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player) =>
        MustThrow(board, player) ? [new GameAction("🌽 Throw", ThrowFrom + ThrowKernels(), KernelsCell, Primary: true, Cell: KernelsCell)] : [];
}
