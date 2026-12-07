using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Go on a 9×9 board. X plays black (first), O plays white and receives 6.5 komi.
/// <list type="bullet">
///   <item>A stone or group with no empty neighbours (liberties) is captured.</item>
///   <item>Suicide is illegal unless the move captures. Simple ko: a single-stone capture that could be
///   immediately recaptured marks that point as forbidden for the very next move.</item>
///   <item>Passing is a move: <c>from = <see cref="PassFrom"/></c>, <c>to = 0</c>. Two passes in a row end the game.</item>
///   <item>Area scoring: stones on the board plus empty regions bordered only by your stones, plus komi.
///   Play until dead stones are captured; nothing is removed by agreement.</item>
/// </list>
/// State in <see cref="Board.GetCount"/>: the ko point has count 1; cell 0's count also carries the
/// number of consecutive passes in its hundreds (so 100/200 = one/two passes).
/// </summary>
public sealed class GoRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.Go;

    public const int Size = 9;
    public const double Komi = 6.5;
    /// <summary>Encoded "from" of a pass; clear of Code Breaker codes (1000+) and Battleship fleets (100000–199999).</summary>
    public const int PassFrom = 200_000;
    private const int KoFlag = 1, PassUnit = 100;

    private readonly Random _random;

    public GoRules() : this(new Random()) { }

    public GoRules(Random random) => _random = random;

    private static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;
    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    public void InitializeBoard(Board board) { }

    // ── Board state stored in counts ────────────────────────────────

    public static int Passes(Board board) => board.GetCount(0) / PassUnit;
    private static int KoPoint(Board board)
    {
        for (int i = 0; i < board.CellCount; i++)
            if (board.GetCount(i) % PassUnit == KoFlag) return i;
        return -1;
    }

    private static void SetState(Board board, int passes, int ko)
    {
        for (int i = 0; i < board.CellCount; i++)
            if (board.GetCount(i) != 0) board.SetCount(i, 0);
        if (ko >= 0) board.SetCount(ko, KoFlag);
        board.SetCount(0, board.GetCount(0) + passes * PassUnit);
    }

    // ── Groups and liberties on a plain array ───────────────────────

    private static readonly int[][] Neighbours = Enumerable.Range(0, Size * Size).Select(i =>
    {
        int r = i / Size, c = i % Size;
        var list = new List<int>(4);
        if (r > 0) list.Add(i - Size);
        if (r < Size - 1) list.Add(i + Size);
        if (c > 0) list.Add(i - 1);
        if (c < Size - 1) list.Add(i + 1);
        return list.ToArray();
    }).ToArray();

    /// <summary>The group containing <paramref name="start"/> and whether it has any liberty.</summary>
    private static (List<int> Stones, bool HasLiberty) Group(Player[] s, int start)
    {
        var colour = s[start];
        var stones = new List<int> { start };
        var seen = new bool[s.Length];
        seen[start] = true;
        bool liberty = false;
        for (int k = 0; k < stones.Count; k++)
        {
            foreach (var n in Neighbours[stones[k]])
            {
                if (s[n] == Player.None) liberty = true;
                else if (s[n] == colour && !seen[n]) { seen[n] = true; stones.Add(n); }
            }
        }
        return (stones, liberty);
    }

    /// <summary>
    /// Plays a stone on a plain position array. Returns the captured stones, or null if illegal
    /// (occupied, suicide, or the ko point).
    /// </summary>
    private static List<int>? Play(Player[] s, int at, Player p, int ko)
    {
        if (s[at] != Player.None || at == ko) return null;
        s[at] = p;
        var captured = new List<int>();
        var them = Opponent(p);
        foreach (var n in Neighbours[at])
        {
            if (s[n] != them) continue;
            var (stones, liberty) = Group(s, n);
            if (liberty) continue;
            foreach (var st in stones) { s[st] = Player.None; captured.Add(st); }
        }
        if (captured.Count == 0 && !Group(s, at).HasLiberty)
        {
            s[at] = Player.None; // suicide
            return null;
        }
        return captured;
    }

    /// <summary>The ko point created by this capture, if any: one stone taken by a lone stone in atari.</summary>
    private static int NewKo(Player[] s, int at, List<int> captured)
    {
        if (captured.Count != 1) return -1;
        var (stones, _) = Group(s, at);
        if (stones.Count != 1) return -1;
        int libs = Neighbours[at].Count(n => s[n] == Player.None);
        return libs == 1 ? captured[0] : -1;
    }

    private static Player[] Snapshot(Board board) => Enumerable.Range(0, board.CellCount).Select(i => board[i]).ToArray();

    // ── Scoring ─────────────────────────────────────────────────────

    /// <summary>Area score: stones plus territory (empty regions bordered by one colour only).</summary>
    public static (int Black, int White, Player[] Territory) Score(Player[] s)
    {
        var territory = new Player[s.Length];
        var seen = new bool[s.Length];
        int black = s.Count(p => p == Player.X), white = s.Count(p => p == Player.O);
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] != Player.None || seen[i]) continue;
            var region = new List<int> { i };
            seen[i] = true;
            bool touchesBlack = false, touchesWhite = false;
            for (int k = 0; k < region.Count; k++)
            {
                foreach (var n in Neighbours[region[k]])
                {
                    if (s[n] == Player.X) touchesBlack = true;
                    else if (s[n] == Player.O) touchesWhite = true;
                    else if (!seen[n]) { seen[n] = true; region.Add(n); }
                }
            }
            var owner = touchesBlack == touchesWhite ? Player.None : touchesBlack ? Player.X : Player.O;
            foreach (var cell in region) territory[cell] = owner;
            if (owner == Player.X) black += region.Count;
            else if (owner == Player.O) white += region.Count;
        }
        return (black, white, territory);
    }

    public static Player[] Territory(Board board) => Score(Snapshot(board)).Territory;

    // ── IGameRules ──────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || Passes(board) < 2) return GameResult.InProgress;
        var (black, white, _) = Score(Snapshot(board));
        return black > white + Komi ? GameResult.XWins : GameResult.OWins;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        IsValidBoard(board) && player != Player.None && CheckResult(board) == GameResult.InProgress ? [-1] : [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board) || player == Player.None || CheckResult(board) != GameResult.InProgress) return [];
        if (from == PassFrom) return [0];
        if (from != -1) return [];
        var s = Snapshot(board);
        int ko = KoPoint(board);
        var legal = new List<int>();
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] != Player.None || i == ko) continue;
            var trial = (Player[])s.Clone();
            if (Play(trial, i, player, ko) is not null) legal.Add(i);
        }
        return legal;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (from == PassFrom)
        {
            SetState(board, Passes(board) + 1, -1);
            return;
        }
        if (from != -1) throw new ArgumentException("Go moves place a stone (from = -1) or pass.");

        var s = Snapshot(board);
        var captured = Play(s, to, player, KoPoint(board)) ?? throw new ArgumentOutOfRangeException(nameof(to), "Illegal move (occupied, suicide or ko).");
        board.MakeMove(to, player, PieceType.Mark);
        foreach (var c in captured) board.UndoMove(c);
        SetState(board, 0, NewKo(s, to, captured));
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        var (black, white, _) = Score(Snapshot(board));
        double diff = black - white - Komi;
        return (int)Math.Round(maximizer == Player.X ? diff : -diff);
    }

    // ── Computer play: Monte-Carlo playouts ─────────────────────────

    /// <summary>An empty point surrounded by one colour on every side: filling it is almost always bad.</summary>
    private static bool IsOwnEye(Player[] s, int i, Player p) => Neighbours[i].All(n => s[n] == p);

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board) || CheckResult(board) != GameResult.InProgress) return null;
        var s = Snapshot(board);
        int ko = KoPoint(board);
        var candidates = GetValidDestinations(board, -1, player).Where(i => !IsOwnEye(s, i, player)).ToList();
        int pass = (PassFrom + 1) * 10000;

        // Pass when nothing sensible is left, or when the opponent passed and we're ahead.
        var (black, white, _) = Score(s);
        double lead = (black - white - Komi) * (player == Player.X ? 1 : -1);
        if (candidates.Count == 0 || (Passes(board) == 1 && lead > 0)) return pass;

        if (difficulty == Difficulty.Easy) return EasyMove(s, candidates, player);

        int playoutsPerMove = difficulty == Difficulty.Medium ? 12 : 40;
        int best = candidates[0];
        double bestRate = -1;
        foreach (var move in candidates)
        {
            int wins = 0;
            for (int k = 0; k < playoutsPerMove; k++)
            {
                var sim = (Player[])s.Clone();
                var captured = Play(sim, move, player, ko);
                if (captured is null) break;
                if (Playout(sim, Opponent(player), NewKo(sim, move, captured)) == player) wins++;
            }
            double rate = wins / (double)playoutsPerMove + Tactics(s, move, player, ko) + _random.NextDouble() * 0.001;
            if (rate > bestRate) { bestRate = rate; best = move; }
        }
        // Hopeless and the opponent already passed: give up the fight gracefully.
        if (bestRate < 0.02 && Passes(board) == 1) return pass;
        return best;
    }

    private static int Liberties(Player[] s, List<int> stones) =>
        stones.SelectMany(st => Neighbours[st]).Where(n => s[n] == Player.None).Distinct().Count();

    /// <summary>
    /// Tactical priors added to a move's playout win rate, so short playout budgets still see the
    /// obvious: capturing is good, rescuing a group in atari is good, putting yourself in atari is bad.
    /// </summary>
    private static double Tactics(Player[] s, int move, Player p, int ko)
    {
        double bonus = 0;
        var before = Neighbours[move].Where(n => s[n] == p).Select(n => Group(s, n).Stones).ToList();
        bool rescuing = before.Any(g => Liberties(s, g) == 1);
        var after = (Player[])s.Clone();
        var captured = Play(after, move, p, ko);
        if (captured is null) return -1;
        bonus += 0.3 * Math.Min(captured.Count, 5);
        int libs = Liberties(after, Group(after, move).Stones);
        if (rescuing && libs >= 2) bonus += 0.3;
        if (libs == 1 && captured.Count == 0) bonus -= 0.3;
        return bonus;
    }

    /// <summary>Capture if possible, otherwise save a group in atari, otherwise play near the action.</summary>
    private int EasyMove(Player[] s, List<int> candidates, Player p)
    {
        foreach (var c in candidates.OrderBy(_ => _random.Next()))
        {
            var trial = (Player[])s.Clone();
            if (Play(trial, c, p, -1) is { Count: > 0 }) return c;
        }
        var near = candidates.Where(c => Neighbours[c].Any(n => s[n] != Player.None)).ToList();
        var pool = near.Count > 0 && _random.Next(3) > 0 ? near : candidates;
        return pool[_random.Next(pool.Count)];
    }

    /// <summary>Random game to the end (no eye filling), then area-scores it.</summary>
    private Player Playout(Player[] s, Player toMove, int ko)
    {
        int passes = 0;
        for (int turn = 0; turn < 200 && passes < 2; turn++)
        {
            int start = _random.Next(s.Length);
            int played = -1;
            for (int k = 0; k < s.Length; k++)
            {
                int i = (start + k) % s.Length;
                if (s[i] != Player.None || i == ko || IsOwnEye(s, i, toMove)) continue;
                var captured = Play(s, i, toMove, ko);
                if (captured is null) continue;
                ko = NewKo(s, i, captured);
                played = i;
                break;
            }
            passes = played < 0 ? passes + 1 : 0;
            if (played < 0) ko = -1;
            toMove = Opponent(toMove);
        }
        var (black, white, _) = Score(s);
        return black > white + Komi ? Player.X : Player.O;
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || toMove == Player.None) return null;
        var (black, white, _) = Score(Snapshot(board));
        string count = $"Area count now: X {black} · O {white} + {Komi} komi.";
        return Passes(board) == 1
            ? $"Your opponent passed. Pass too to end the game and count, or keep playing. {count}"
            : $"{count} Pass when there's nothing useful left to play; two passes in a row end the game.";
    }

    // ── Notation ────────────────────────────────────────────────────

    /// <summary>Go coordinates: columns A–J skipping I, rows 1–9 from the bottom; "D5 (×2)" for captures.</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (from == PassFrom) return "Pass";
        if (from != -1) return null;
        const string columns = "ABCDEFGHJ";
        var point = $"{columns[to % Size]}{Size - to / Size}";
        var them = mover == Player.X ? Player.O : Player.X;
        int captured = before.Cells.Count(c => c == them) - after.Cells.Count(c => c == them);
        return captured > 0 ? $"{point} (×{captured})" : point;
    }

    // ── Actions ─────────────────────────────────────────────────────

    public IReadOnlyList<GameAction> GetActions(Board board, Player player) =>
        GetValidDestinations(board, PassFrom, player).Count > 0 ? [new GameAction("Pass", PassFrom, 0)] : [];
}
