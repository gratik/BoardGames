using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Mancala, Kalah rules (6 pits a side, 4 seeds each). Seeds are stored with
/// <see cref="Board.GetCount"/>; a non-empty cell is also marked with its side as owner.
///
/// Cell layout on a 4×4 board (16 cells, the last two spare):
/// <code>
///   0–5   X's pits, left to right from X's seat
///   6     X's store
///   7–12  O's pits, continuing counter-clockwise
///   13    O's store
///   14    "extra turn" marker: owned by the player whose last seed landed in their own store
/// </code>
/// Sowing runs counter-clockwise (increasing index, wrapping 13 → 0) and skips the
/// opponent's store. The marker makes the opponent have no legal move, so the engine's normal
/// "keep the turn if the opponent can't move" rule gives the extra turn.
/// </summary>
public sealed class MancalaRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.Mancala;

    public const int PitsPerSide = 6;
    public const int StartingSeeds = 4;
    public const int XStore = 6;
    public const int OStore = 13;
    public const int Ring = 14;
    public const int ExtraTurnCell = 14;
    public const int BoardDimension = 4;

    private readonly Random _random;

    public MancalaRules() : this(new Random()) { }

    public MancalaRules(Random random) => _random = random;

    public static int StoreOf(Player p) => p == Player.X ? XStore : OStore;
    public static int FirstPit(Player p) => p == Player.X ? 0 : 7;
    public static bool IsPitOf(int cell, Player p) => cell >= FirstPit(p) && cell < FirstPit(p) + PitsPerSide;
    public static int Opposite(int pit) => 12 - pit;
    private static Player SideOf(int cell) => cell <= XStore ? Player.X : Player.O;
    private static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;
    private static bool IsValidBoard(Board board) => board.CellCount >= 15;

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (var p in new[] { Player.X, Player.O })
            for (int i = 0; i < PitsPerSide; i++)
                Set(board, FirstPit(p) + i, StartingSeeds);
    }

    /// <summary>Sets a cell's seed count and keeps its owner marking in sync.</summary>
    private static void Set(Board board, int cell, int seeds)
    {
        if (seeds == 0)
        {
            board.UndoMove(cell);
            return;
        }
        board.MakeMove(cell, SideOf(cell), PieceType.Mark);
        board.SetCount(cell, seeds);
    }

    private static int SideSeeds(Board board, Player p) =>
        Enumerable.Range(FirstPit(p), PitsPerSide).Sum(board.GetCount);

    private static Player ExtraTurnFor(Board board) => board[ExtraTurnCell];

    // ── IGameRules ──────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        if (SideSeeds(board, Player.X) > 0 || SideSeeds(board, Player.O) > 0) return GameResult.InProgress;

        int x = board.GetCount(XStore), o = board.GetCount(OStore);
        return x > o ? GameResult.XWins : o > x ? GameResult.OWins : GameResult.Draw;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        GetValidDestinations(board, -1, player).Count > 0 ? [-1] : [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (from != -1 || !IsValidBoard(board) || player == Player.None) return [];
        var extra = ExtraTurnFor(board);
        if (extra != Player.None && extra != player) return [];   // opponent is taking an extra turn
        return Enumerable.Range(FirstPit(player), PitsPerSide).Where(i => board.GetCount(i) > 0).ToList();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (from != -1) throw new ArgumentException("Mancala requires from == -1 (pick a pit).");
        if (!GetValidDestinations(board, -1, player).Contains(to))
            throw new ArgumentOutOfRangeException(nameof(to), "Pick one of your own non-empty pits.");

        var state = Read(board);
        var outcome = Sow(state, to, player);
        Write(board, state, outcome.ExtraTurn ? player : Player.None);
    }

    // ── Core simulation on a plain array (shared with the AI search) ──

    private readonly record struct SowOutcome(bool ExtraTurn, bool Captured);

    private static int[] Read(Board board)
    {
        var s = new int[Ring];
        for (int i = 0; i < Ring; i++) s[i] = board.GetCount(i);
        return s;
    }

    private static void Write(Board board, int[] s, Player extraTurn)
    {
        for (int i = 0; i < Ring; i++) Set(board, i, s[i]);
        if (extraTurn == Player.None) board.UndoMove(ExtraTurnCell);
        else board.MakeMove(ExtraTurnCell, extraTurn, PieceType.Hit);
    }

    /// <summary>Plays one sowing move in place; also sweeps the board when a side runs empty.</summary>
    private static SowOutcome Sow(int[] s, int pit, Player player)
    {
        int ownStore = StoreOf(player), skip = StoreOf(Opponent(player));
        int seeds = s[pit];
        s[pit] = 0;
        int i = pit;
        while (seeds > 0)
        {
            i = (i + 1) % Ring;
            if (i == skip) continue;
            s[i]++;
            seeds--;
        }

        bool extra = i == ownStore;
        bool captured = false;
        if (!extra && IsPitOf(i, player) && s[i] == 1 && s[Opposite(i)] > 0)
        {
            s[ownStore] += s[Opposite(i)] + 1;
            s[i] = 0;
            s[Opposite(i)] = 0;
            captured = true;
        }

        // When either row is empty the game ends: each side banks what is left on its own row.
        bool xEmpty = true, oEmpty = true;
        for (int k = 0; k < PitsPerSide; k++) { xEmpty &= s[k] == 0; oEmpty &= s[7 + k] == 0; }
        if (xEmpty || oEmpty)
        {
            for (int k = 0; k < PitsPerSide; k++)
            {
                s[XStore] += s[k]; s[k] = 0;
                s[OStore] += s[7 + k]; s[7 + k] = 0;
            }
            extra = false;
        }
        return new SowOutcome(extra, captured);
    }

    private static bool IsOver(int[] s)
    {
        for (int k = 0; k < PitsPerSide; k++) if (s[k] > 0 || s[7 + k] > 0) return false;
        return true;
    }

    // ── Computer play ───────────────────────────────────────────────

    /// <summary>
    /// Easy picks any pit, Medium looks one move ahead (bank seeds, take extra turns, capture),
    /// Hard runs an alpha-beta search that understands extra turns.
    /// </summary>
    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var moves = GetValidDestinations(board, -1, player);
        if (moves.Count == 0) return null;
        var s = Read(board);

        int pick = difficulty switch
        {
            Difficulty.Easy => moves[_random.Next(moves.Count)],
            Difficulty.Medium => BestBy(moves, m => Greedy(s, m, player)),
            _ => BestBy(moves, m => SearchMove(s, m, player, depth: 9)),
        };
        return pick; // from = -1 encodes as (−1 + 1) × 10000 + to = to
    }

    private int BestBy(IReadOnlyList<int> moves, Func<int, int> score)
    {
        int best = moves[0], bestScore = int.MinValue;
        foreach (var m in moves)
        {
            int v = score(m);
            if (v > bestScore || (v == bestScore && _random.Next(2) == 0)) { best = m; bestScore = v; }
        }
        return best;
    }

    private static int Greedy(int[] s, int pit, Player me)
    {
        var next = (int[])s.Clone();
        var outcome = Sow(next, pit, me);
        return Evaluate(next, me) + (outcome.ExtraTurn ? 3 : 0) + (outcome.Captured ? 2 : 0);
    }

    private static int SearchMove(int[] s, int pit, Player me, int depth)
    {
        var next = (int[])s.Clone();
        var outcome = Sow(next, pit, me);
        var toMove = outcome.ExtraTurn ? me : Opponent(me);
        return Search(next, toMove, me, depth - 1, int.MinValue + 1, int.MaxValue - 1);
    }

    private static int Search(int[] s, Player toMove, Player me, int depth, int alpha, int beta)
    {
        if (IsOver(s)) return 1000 * Math.Sign(s[StoreOf(me)] - s[StoreOf(Opponent(me))]) + Evaluate(s, me);
        if (depth == 0) return Evaluate(s, me);

        bool maximising = toMove == me;
        int best = maximising ? int.MinValue + 1 : int.MaxValue - 1;
        int first = FirstPit(toMove);

        // Try moves that end in the store first: they are usually best and prune well.
        Span<int> order = stackalloc int[PitsPerSide];
        int n = 0;
        for (int k = PitsPerSide - 1; k >= 0; k--)
        {
            int pit = first + k;
            if (s[pit] > 0 && (pit + s[pit]) % Ring == StoreOf(toMove)) order[n++] = pit;
        }
        for (int k = 0; k < PitsPerSide; k++)
        {
            int pit = first + k;
            if (s[pit] > 0 && (pit + s[pit]) % Ring != StoreOf(toMove)) order[n++] = pit;
        }

        for (int k = 0; k < n; k++)
        {
            var next = (int[])s.Clone();
            var outcome = Sow(next, order[k], toMove);
            var nextToMove = outcome.ExtraTurn ? toMove : Opponent(toMove);
            int v = Search(next, nextToMove, me, depth - 1, alpha, beta);
            if (maximising) { best = Math.Max(best, v); alpha = Math.Max(alpha, v); }
            else { best = Math.Min(best, v); beta = Math.Min(beta, v); }
            if (beta <= alpha) break;
        }
        return best;
    }

    /// <summary>Banked seeds count most; seeds still on your row are a smaller asset.</summary>
    private static int Evaluate(int[] s, Player me)
    {
        var them = Opponent(me);
        int rowMe = 0, rowThem = 0;
        for (int k = 0; k < PitsPerSide; k++) { rowMe += s[FirstPit(me) + k]; rowThem += s[FirstPit(them) + k]; }
        return 4 * (s[StoreOf(me)] - s[StoreOf(them)]) + (rowMe - rowThem);
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => Evaluate(Read(board), maximizer);

    // ── Misc ────────────────────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove) =>
        ExtraTurnFor(board) == toMove && toMove != Player.None
            ? "Your last seed landed in your store, so you go again!"
            : null;

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Notation ────────────────────────────────────────────────────

    /// <summary>Pits numbered 1–6 from the mover's left, with the seeds sown: "Pit 3 (4 seeds)".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (from != -1) return null;
        int pit = mover == Player.X ? to + 1 : to - XStore;
        int seeds = before.GetCount(to);
        return $"Pit {pit} ({seeds} seed{(seeds == 1 ? "" : "s")})";
    }
}
