using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Omweso and its relatives: the four-row sowing games of East and Southern Africa, each played here with
/// its own rule set (the variant) on four rows of eight pits. Each player owns the two rows on their side
/// and sows round them counter-clockwise, never into the other side. X (South) moves first.
/// <list type="bullet">
/// <item><b>Omweso</b> (Uganda): 4 seeds in each outer pit. Sow a pit of 2 or more. A last seed that lands in an
/// occupied pit of your inner row, with both of the opponent's pits in that column occupied, captures them;
/// the captured seeds are sown from the pit where that lap began. Otherwise a last seed in an occupied pit
/// is lifted with the rest and sown on (relay), until one lands in an empty pit. From the four leftmost pits
/// you may sow clockwise, if that first lap captures.</item>
/// <item><b>Igisoro</b> (Rwanda and Burundi): as Omweso, but captured seeds are sown again from the pit the
/// turn started from.</item>
/// <item><b>Owela</b> (Namibia): 2 seeds in every outer pit and in the four rightmost inner pits; captures as
/// Omweso, sown on from the next pit; no clockwise sowing.</item>
/// <item><b>Tsoro</b> (Zimbabwe): 2 seeds in every pit. A last seed in the outer row relays if the pit was
/// occupied. In the inner row it captures both of the opponent's pits in that column if their inner pit is
/// occupied (sown on from the next pit); otherwise the turn ends.</item>
/// <item><b>Tchouba</b> (Mozambique): 2 seeds in every pit. A last seed in an <i>empty</i> inner pit, facing
/// seeds, captures the opponent's two pits in that column and two more (here the two fullest); captured
/// seeds leave the game. A single seed may be moved only when no pit holds two, and only into an empty pit.</item>
/// </list>
/// A player who can't move on their turn loses. 300 turns without a result is a draw, and a turn stops
/// after 2,000 seeds sown, so that no game runs on for ever.
/// <para>
/// Board cells: an 8×8 grid laid out as <see cref="BaoRules"/> (rows 0–3: North's outer and inner rows,
/// then South's inner and outer rows), so the same board is drawn. Row 4 holds the turn and turn count.
/// A move is a pit and the pit next to it in the direction to sow.
/// </para>
/// </summary>
public sealed class OmwesoRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.Omweso;

    public const int Size = 8, TurnCell = 32, TurnsCell = 33, DrawAfter = 300, SowCap = 2000;

    public enum Set { Omweso = 0, Igisoro = 1, Owela = 2, Tsoro = 3, Tchouba = 4 }

    public static readonly string[] Variants =
        ["Omweso (Uganda)", "Igisoro (Rwanda and Burundi)", "Owela (Namibia)", "Tsoro (Zimbabwe)", "Tchouba (Mozambique)"];

    private readonly Random _random;

    public OmwesoRules() : this(new Random()) { }
    public OmwesoRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    public static Set RuleSet(Board board) => (Set)Math.Clamp(board.Variant, 0, Variants.Length - 1);

    // Each player's 16 pits as a loop, as in Bao: 0–7 the inner row from right to left (as the player sees
    // it), 8–15 the outer row from left to right; +1 is counter-clockwise.
    public static int CellOf(int p, int k) => BaoRules.CellOf(p, k);
    public static (int Player, int K)? PitOf(int cell) => BaoRules.PitOf(cell);
    private static int Wrap(int k) => ((k % 16) + 16) % 16;
    private static Player PlayerOf(int p) => p == 0 ? Player.X : Player.O;
    public static Player ToMove(Board board) => board.GetCount(TurnCell) == 1 ? Player.O : Player.X;

    /// <summary>The seeds on a player's side.</summary>
    public static int Seeds(Board board, int p) => Enumerable.Range(0, 16).Sum(k => board.GetCount(CellOf(p, k)));

    // ── Setting up ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        var set = RuleSet(board);
        for (int p = 0; p < 2; p++)
            for (int k = 0; k < 16; k++)
            {
                bool outer = k >= 8;
                int n = set switch
                {
                    Set.Omweso or Set.Igisoro => outer ? 4 : 0,
                    Set.Owela => outer || k < 4 ? 2 : 0,
                    _ => 2,
                };
                SetPit(board, CellOf(p, k), n);
            }
        board.SetCount(TurnCell, 0);
        board.SetCount(TurnsCell, 0);
    }

    private static void SetPit(Board board, int cell, int n)
    {
        board.UndoMove(cell);
        if (n > 0) board.MakeMove(cell, Player.None, PieceType.Pawn);
        board.SetCount(cell, n);
    }

    // ── Sowing ──────────────────────────────────────────────────────

    /// <summary>What a turn did, for the move list.</summary>
    public readonly record struct Outcome(int Captured, int Laps, bool Capped);

    private static int[] Read(Board board)
    {
        var pits = new int[32];
        for (int p = 0; p < 2; p++) for (int k = 0; k < 16; k++) pits[p * 16 + k] = board.GetCount(CellOf(p, k));
        return pits;
    }

    private static bool CanReverse(Set set, int k) => set is Set.Omweso or Set.Igisoro && k is 6 or 7 or 8 or 9;

    /// <summary>The turns open to player <paramref name="p"/>: a start pit and a direction (+1 or −1).</summary>
    public static List<(int K, int Dir)> Starts(int[] pits, int p, Set set)
    {
        var starts = new List<(int, int)>();
        bool any2 = Enumerable.Range(0, 16).Any(k => pits[p * 16 + k] >= 2);
        for (int k = 0; k < 16; k++)
        {
            int n = pits[p * 16 + k];
            if (n >= 2)
            {
                starts.Add((k, 1));
                if (CanReverse(set, k) && FirstLapCaptures(pits, p, set, k, -1)) starts.Add((k, -1));
            }
            else if (n == 1 && set == Set.Tchouba && !any2 && pits[p * 16 + Wrap(k + 1)] == 0)
                starts.Add((k, 1));
        }
        return starts;
    }

    private static bool FirstLapCaptures(int[] pits, int p, Set set, int k, int dir) =>
        Turn((int[])pits.Clone(), p, set, k, dir, firstLapOnly: true).Captured > 0;

    private static bool Capturable(int[] pits, int p, int k, Set set)
    {
        int o = 1 - p, inner = pits[o * 16 + 7 - k], outer = pits[o * 16 + 8 + k];
        return set is Set.Tsoro or Set.Tchouba ? inner > 0 : inner > 0 && outer > 0;
    }

    /// <summary>Plays a whole turn on <paramref name="pits"/>; with <paramref name="firstLapOnly"/>, stops after the first lap (to test a reverse capture).</summary>
    public static Outcome Turn(int[] pits, int p, Set set, int start, int dir, bool firstLapOnly = false)
    {
        int o = 1 - p, captured = 0, laps = 0, sown = 0;
        int hand = pits[p * 16 + start];
        pits[p * 16 + start] = 0;
        int lapStart = start, next = Wrap(start + dir);
        while (true)
        {
            laps++;
            int last = next;
            for (int s = 0; s < hand; s++)
            {
                last = next;
                pits[p * 16 + last]++;
                next = Wrap(next + dir);
            }
            sown += hand;
            hand = 0;
            if (sown > SowCap) return new(captured, laps, true);
            int here = pits[p * 16 + last];
            bool inner = last < 8;
            int take = 0;
            bool relay = false;
            switch (set)
            {
                case Set.Tsoro:
                    if (inner) { if (Capturable(pits, p, last, set)) take = Take(pits, o, last, 0); }
                    else relay = here > 1;
                    break;
                case Set.Tchouba:
                    if (inner && here == 1 && Capturable(pits, p, last, set)) take = Take(pits, o, last, 2);
                    else relay = here > 1;
                    break;
                default:
                    if (inner && here > 1 && Capturable(pits, p, last, set)) take = Take(pits, o, last, 0);
                    else relay = here > 1;
                    break;
            }
            if (firstLapOnly) return new(take, laps, false);
            if (take > 0)
            {
                captured += take;
                if (set == Set.Tchouba) return new(captured, laps, false); // captured seeds leave the game
                // Sow the captured seeds on: from where this lap began (Omweso), where the turn began (Igisoro),
                // or the next pit (the others). After a capture, sowing goes counter-clockwise.
                dir = 1;
                hand = take;
                next = set switch { Set.Omweso => lapStart, Set.Igisoro => start, _ => Wrap(last + 1) };
                lapStart = next;
                continue;
            }
            if (!relay) return new(captured, laps, false);
            hand = here;
            pits[p * 16 + last] = 0;
            lapStart = last;
            next = Wrap(last + dir);
        }
    }

    /// <summary>Takes the opponent's two pits in column <paramref name="k"/>, and <paramref name="extra"/> more of their fullest pits.</summary>
    private static int Take(int[] pits, int o, int k, int extra)
    {
        int taken = 0;
        foreach (int j in new[] { 7 - k, 8 + k })
        {
            taken += pits[o * 16 + j];
            pits[o * 16 + j] = 0;
        }
        for (int e = 0; e < extra; e++)
        {
            int best = Enumerable.Range(0, 16).MaxBy(j => pits[o * 16 + j]);
            if (pits[o * 16 + best] == 0) break;
            taken += pits[o * 16 + best];
            pits[o * 16 + best] = 0;
        }
        return taken;
    }

    // ── Moves ───────────────────────────────────────────────────────

    private bool Turn(Board board, Player player) =>
        IsValidBoard(board) && player is Player.X or Player.O && ToMove(board) == player && CheckResult(board) == GameResult.InProgress;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!Turn(board, player)) return [];
        int p = player == Player.X ? 0 : 1;
        return Starts(Read(board), p, RuleSet(board)).Select(st => CellOf(p, st.K)).Distinct().ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!Turn(board, player) || PitOf(from) is not { } pit) return [];
        int p = player == Player.X ? 0 : 1;
        if (pit.Player != p) return [];
        return Starts(Read(board), p, RuleSet(board)).Where(st => st.K == pit.K).Select(st => CellOf(p, Wrap(st.K + st.Dir))).ToList();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        int p = player == Player.X ? 0 : 1, k = PitOf(from)!.Value.K;
        int dir = PitOf(to)!.Value.K == Wrap(k + 1) ? 1 : -1;
        var pits = Read(board);
        Turn(pits, p, RuleSet(board), k, dir);
        for (int q = 0; q < 2; q++) for (int j = 0; j < 16; j++) SetPit(board, CellOf(q, j), pits[q * 16 + j]);
        board.SetCount(TurnCell, 1 - p);
        board.SetCount(TurnsCell, board.GetCount(TurnsCell) + 1);
    }

    // ── Result ──────────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        int p = board.GetCount(TurnCell);
        if (Starts(Read(board), p, RuleSet(board)).Count == 0) return p == 0 ? GameResult.OWins : GameResult.XWins;
        if (board.GetCount(TurnsCell) >= DrawAfter) return GameResult.Draw;
        return GameResult.InProgress;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Notation and prompts ────────────────────────────────────────

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before) || PitOf(from) is not { } pit) return null;
        int p = pit.Player;
        int dir = PitOf(to)!.Value.K == Wrap(pit.K + 1) ? 1 : -1;
        var pits = Read(before);
        int n = pits[p * 16 + pit.K];
        var outcome = Turn(pits, p, RuleSet(before), pit.K, dir);
        string text = $"{BaoRules.PitName(from)}{(dir < 0 ? ", clockwise" : "")}: sows {n}";
        if (outcome.Laps > 1) text += $" in {outcome.Laps} laps";
        if (outcome.Captured > 0) text += $", captures {outcome.Captured}";
        if (outcome.Capped) text += " (stopped at 2,000 seeds)";
        return text;
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || ToMove(board) != toMove || CheckResult(board) != GameResult.InProgress) return null;
        int p = toMove == Player.X ? 0 : 1;
        var set = RuleSet(board);
        string seeds = $"Seeds: yours {Seeds(board, p)}, theirs {Seeds(board, 1 - p)}. ";
        string how = set == Set.Tchouba && !Enumerable.Range(0, 16).Any(k => board.GetCount(CellOf(p, k)) >= 2)
            ? "No pit has two seeds, so move a single seed into an empty pit: pick it, then the pit after it."
            : "Pick a pit with two or more seeds, then the pit next to it counter-clockwise to sow.";
        if (CanReverse(set, 6) && Starts(Read(board), p, set).Any(st => st.Dir < 0))
            how += " From your four leftmost pits you may sow clockwise, when that captures.";
        return seeds + how;
    }

    // ── Computer player ─────────────────────────────────────────────
    //
    // Every turn is fully decided by its start pit and direction, so the computer can play turns out exactly.
    // Easy picks at random. Medium takes the turn that leaves it most seeds ahead. Hard looks three turns
    // deep (its own, the reply, its own again) with alpha-beta, scoring seeds and how many moves each side has.

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        int p = maximizer == Player.X ? 0 : 1;
        return Seeds(board, p) - Seeds(board, 1 - p);
    }

    private static int Score(int[] pits, int p, Set set)
    {
        int mine = 0, theirs = 0;
        for (int k = 0; k < 16; k++) { mine += pits[p * 16 + k]; theirs += pits[(1 - p) * 16 + k]; }
        int myMoves = Starts(pits, p, set).Count, theirMoves = Starts(pits, 1 - p, set).Count;
        if (theirMoves == 0) return 10_000;
        if (myMoves == 0) return -10_000;
        return 10 * (mine - theirs) + myMoves - theirMoves;
    }

    private static int Search(int[] pits, int mover, int me, Set set, int depth, int alpha, int beta)
    {
        var starts = Starts(pits, mover, set);
        if (starts.Count == 0) return mover == me ? -10_000 - depth : 10_000 + depth;
        if (depth == 0) return Score(pits, me, set);
        bool max = mover == me;
        int best = max ? int.MinValue : int.MaxValue;
        foreach (var (k, dir) in starts)
        {
            var copy = (int[])pits.Clone();
            Turn(copy, mover, set, k, dir);
            int v = Search(copy, 1 - mover, me, set, depth - 1, alpha, beta);
            if (max) { best = Math.Max(best, v); alpha = Math.Max(alpha, v); }
            else { best = Math.Min(best, v); beta = Math.Min(beta, v); }
            if (beta <= alpha) break;
        }
        return best;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!Turn(board, player)) return null;
        int p = player == Player.X ? 0 : 1;
        var set = RuleSet(board);
        var pits = Read(board);
        var starts = Starts(pits, p, set);
        if (starts.Count == 0) return null;
        (int K, int Dir) pick;
        if (difficulty == Difficulty.Easy) pick = starts[_random.Next(starts.Count)];
        else
        {
            int depth = difficulty == Difficulty.Hard ? 3 : 1;
            var scored = starts.Select(st =>
            {
                var copy = (int[])pits.Clone();
                Turn(copy, p, set, st.K, st.Dir);
                return (st, v: Search(copy, 1 - p, p, set, depth - 1, int.MinValue, int.MaxValue));
            }).ToList();
            int best = scored.Max(x => x.v);
            var pool = scored.Where(x => x.v == best).ToList();
            pick = pool[_random.Next(pool.Count)].st;
        }
        int from = CellOf(p, pick.K), to = CellOf(p, Wrap(pick.K + pick.Dir));
        return (from + 1) * 10000 + to;
    }
}
