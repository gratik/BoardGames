using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Peg solitaire, the board puzzle for one from 17th-century France: a cross of holes full of pegs
/// but one. A peg jumps over a neighbour, straight along a row or a column, into an empty hole just
/// beyond, and the peg jumped over comes off. Win by leaving one peg; the classic aim is to leave it
/// in the middle. Lost when no jump is left and more than one peg remains.
///
/// Two boards (the variant): the <b>English</b> cross of 33 holes, started with the middle hole empty,
/// and the <b>European</b> (French) board of 37, which adds a hole in each inner corner. On that board one
/// peg can't be left from an empty middle, so it starts with the hole at d6 empty, just inside the top of
/// the cross (<see cref="EuropeanStart"/>), from where one peg can be left.
///
/// The board is a 7×7 grid; cells off the cross are never holes. Pegs are X's pawns. O never moves, so
/// every turn comes back to X. The computer searches for a way down to one peg (<see cref="Solve"/>) and
/// keeps the way it found.
/// </summary>
public sealed class PegSolitaireRules : IGameRules, IAiMoveProvider, IMoveNotation, IPhaseDescriber
{
    public GameType Type => GameType.PegSolitaire;

    public const int Size = 7;
    public const int Centre = 3 * Size + 3;
    public static readonly IReadOnlyList<string> Variants = ["English (33 holes)", "European (37 holes)"];
    /// <summary>The empty hole a European game starts with.</summary>
    public const int EuropeanStart = 1 * Size + 3;

    private readonly Random _random;

    public PegSolitaireRules() : this(new Random()) { }
    public PegSolitaireRules(Random random) => _random = random;

    // ── The boards ──────────────────────────────────────────────────

    public static bool IsEuropean(Board board) => board.Variant == 1;

    /// <summary>Whether <paramref name="cell"/> is a hole on the English (0) or European (1) board.</summary>
    public static bool IsHole(int variant, int cell)
    {
        if (cell < 0 || cell >= Size * Size) return false;
        int r = cell / Size, c = cell % Size;
        bool arm = (r is >= 2 and <= 4) || (c is >= 2 and <= 4);
        return arm || (variant == 1 && r is 1 or 5 && c is 1 or 5);
    }

    public static IReadOnlyList<int> Holes(int variant) => Enumerable.Range(0, Size * Size).Where(c => IsHole(variant, c)).ToList();

    private static readonly (int From, int Over, int To)[][] Jumps = [BuildJumps(0), BuildJumps(1)];

    private static (int, int, int)[] BuildJumps(int variant)
    {
        var jumps = new List<(int, int, int)>();
        foreach (var from in Holes(variant))
        {
            int r = from / Size, c = from % Size;
            foreach (var (dr, dc) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
            {
                int r2 = r + 2 * dr, c2 = c + 2 * dc;
                if (r2 < 0 || r2 >= Size || c2 < 0 || c2 >= Size) continue;
                int over = (r + dr) * Size + c + dc, to = r2 * Size + c2;
                if (IsHole(variant, over) && IsHole(variant, to)) jumps.Add((from, over, to));
            }
        }
        return jumps.ToArray();
    }

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    private static int VariantOf(Board board) => IsEuropean(board) ? 1 : 0;

    /// <summary>The pegs as a bit mask (bit = cell).</summary>
    public static ulong Mask(Board board)
    {
        ulong m = 0;
        for (int i = 0; i < Size * Size; i++) if (board[i] == Player.X) m |= 1UL << i;
        return m;
    }

    public static int Pegs(Board board) => BitOperations.PopCount(Mask(board));

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        int variant = VariantOf(board);
        int empty = variant == 1 ? EuropeanStart : Centre;
        foreach (var hole in Holes(variant))
            if (hole != empty) board.MakeMove(hole, Player.X, PieceType.Pawn);
    }

    private static IEnumerable<(int From, int Over, int To)> Legal(int variant, ulong pegs) =>
        Jumps[variant].Where(j => (pegs >> j.From & 1) != 0 && (pegs >> j.Over & 1) != 0 && (pegs >> j.To & 1) == 0);

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        ulong pegs = Mask(board);
        if (BitOperations.PopCount(pegs) <= 1) return GameResult.XWins;
        return Legal(VariantOf(board), pegs).Any() ? GameResult.InProgress : GameResult.OWins;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        player == Player.X && IsValidBoard(board) ? Legal(VariantOf(board), Mask(board)).Select(j => j.From).Distinct().ToList() : [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        player == Player.X && IsValidBoard(board) ? Legal(VariantOf(board), Mask(board)).Where(j => j.From == from).Select(j => j.To).ToList() : [];

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        var jump = Legal(VariantOf(board), Mask(board)).FirstOrDefault(j => j.From == from && j.To == to);
        if (player != Player.X || jump == default) throw new InvalidOperationException("Not a jump open now.");
        board.UndoMove(from);
        board.UndoMove(jump.Over);
        board.MakeMove(to, Player.X, PieceType.Pawn);
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int score = -Pegs(board) * 10 - Isolated(VariantOf(board), Mask(board)) * 15;
        return maximizer == Player.X ? score : -score;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    /// <summary>Pegs with no peg beside them: they can't be jumped until another comes near.</summary>
    private static int Isolated(int variant, ulong pegs)
    {
        int n = 0;
        for (ulong m = pegs; m != 0; m &= m - 1)
        {
            int cell = BitOperations.TrailingZeroCount(m), r = cell / Size, c = cell % Size;
            bool alone = true;
            foreach (var (dr, dc) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
            {
                int rr = r + dr, cc = c + dc;
                if (rr is >= 0 and < Size && cc is >= 0 and < Size && (pegs >> (rr * Size + cc) & 1) != 0) { alone = false; break; }
            }
            if (alone) n++;
        }
        return n;
    }

    // ── The solver ──────────────────────────────────────────────────

    /// <summary>Positions known to lead to no single peg, per board.</summary>
    private static readonly Dictionary<ulong, bool>[] Dead = [new(), new()];
    private static readonly object DeadLock = new();

    /// <summary>
    /// A sequence of jumps from <paramref name="pegs"/> down to one peg, or null if there is none or the
    /// search gives up after <paramref name="budget"/> positions. A plain depth-first search over bit masks,
    /// remembering positions that fail (shared between searches): about ten thousand positions for the
    /// English board from the start, a million or two for the European.
    /// </summary>
    public static List<(int From, int To)>? Solve(int variant, ulong pegs, int budget)
    {
        var jumps = Jumps[variant];
        var from = jumps.Select(j => 1UL << j.From).ToArray();
        var over = jumps.Select(j => 1UL << j.Over).ToArray();
        var to = jumps.Select(j => 1UL << j.To).ToArray();
        var path = new List<(int, int)>();
        var dead = new HashSet<ulong>();
        lock (DeadLock) dead.UnionWith(Dead[variant].Keys);
        int nodes = 0;
        bool Search(ulong p)
        {
            if (BitOperations.PopCount(p) == 1) return true;
            if (dead.Contains(p) || ++nodes > budget) return false;
            for (int k = 0; k < from.Length; k++)
            {
                if ((p & from[k]) == 0 || (p & over[k]) == 0 || (p & to[k]) != 0) continue;
                path.Add((jumps[k].From, jumps[k].To));
                if (Search(p & ~from[k] & ~over[k] | to[k])) return true;
                path.RemoveAt(path.Count - 1);
                if (nodes > budget) return false;
            }
            dead.Add(p);
            return false;
        }
        bool found = Search(pegs);
        lock (DeadLock)
            foreach (var p in dead)
                if (Dead[variant].Count < 500_000) Dead[variant].TryAdd(p, true); else break;
        return found ? path : null;
    }

    /// <summary>The way down the computer found last, by the position it starts from.</summary>
    private readonly Dictionary<ulong, (int From, int To)> _plan = new();

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (player != Player.X || !IsValidBoard(board)) return null;
        int variant = VariantOf(board);
        ulong pegs = Mask(board);
        var legal = Legal(variant, pegs).ToList();
        if (legal.Count == 0) return null;
        static int Encode(int from, int to) => (from + 1) * 10000 + to;

        if (difficulty != Difficulty.Easy)
        {
            if (_plan.TryGetValue(pegs, out var planned)) return Encode(planned.From, planned.To);
            // Easy guesses, Medium searches a little, Hard searches until it finds the way if there is one.
            var path = Solve(variant, pegs, difficulty == Difficulty.Hard ? 3_000_000 : 20_000);
            if (path is { Count: > 0 })
            {
                ulong p = pegs;
                foreach (var (from, to) in path)
                {
                    _plan[p] = (from, to);
                    var j = Jumps[variant].First(x => x.From == from && x.To == to);
                    p = p & ~(1UL << j.From) & ~(1UL << j.Over) | 1UL << j.To;
                }
                return Encode(path[0].From, path[0].To);
            }
        }
        // No way found: the jump that leaves the fewest lonely pegs (Easy: often just any jump).
        if (difficulty == Difficulty.Easy && _random.Next(3) == 0)
        {
            var any = legal[_random.Next(legal.Count)];
            return Encode(any.From, any.To);
        }
        var best = legal.OrderBy(j => Isolated(variant, pegs & ~(1UL << j.From) & ~(1UL << j.Over) | 1UL << j.To))
            .ThenBy(_ => _random.Next()).First();
        return Encode(best.From, best.To);
    }

    // ── Prompts and notation ────────────────────────────────────────

    /// <summary>A hole's name: columns a–g from the left, rows 1–7 from the bottom ("d4" is the middle).</summary>
    public static string HoleName(int cell) => $"{(char)('a' + cell % Size)}{Size - cell / Size}";

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || CheckResult(board) != GameResult.InProgress) return null;
        int n = Pegs(board);
        return $"{n} pegs left. Jump a peg over its neighbour into an empty hole; the one jumped comes off. Leave one peg to win{(IsEuropean(board) ? "" : ", ideally in the middle")}.";
    }

    public string? DescribeResult(Board board, Func<Player, string> name)
    {
        int n = Pegs(board);
        if (n == 1) return Mask(board) == 1UL << Centre ? "One peg left, in the middle: a perfect finish" : "One peg left";
        return $"{n} pegs left";
    }

    /// <summary>"d2×d4" — the hole a peg jumps from, and the hole it lands in.</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover) =>
        IsValidBoard(before) ? $"{HoleName(from)}×{HoleName(to)}" : null;
}
