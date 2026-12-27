using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Go on a 9×9, 13×13 or 19×19 board (the board size picks the rules variant). X plays black (first);
/// O plays white and receives komi: 6.5 on 9×9, 7.5 on the bigger boards.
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
public sealed class GoRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions, IPositionHistoryRules
{
    public GameType Type => GameType.Go;

    /// <summary>The default (and online) board.</summary>
    public const int Size = 9;
    /// <summary>The boards on offer, in the order of the rules choice.</summary>
    public static IReadOnlyList<int> Sizes { get; } = [9, 13, 19];
    public const double Komi = 6.5;
    /// <summary>White's compensation for moving second on a board of <paramref name="size"/>.</summary>
    public static double KomiFor(int size) => size == Size ? Komi : 7.5;
    /// <summary>Encoded "from" of a pass; clear of Code Breaker codes (1000+) and Battleship fleets (100000–199999).</summary>
    public const int PassFrom = 200_000;
    private const int KoFlag = 1, PassUnit = 100;

    private readonly Random _random;

    public GoRules() : this(new Random()) { }

    public GoRules(Random random) => _random = random;

    private static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;
    private static bool IsValidBoard(Board board) => Sizes.Contains(board.Size) && board.Depth == 1;
    private static int SizeOf(Player[] s) => (int)Math.Round(Math.Sqrt(s.Length));

    public void InitializeBoard(Board board) { }

    // ── Board state stored in counts ────────────────────────────────

    public static int Passes(Board board) => board.GetCount(0) / PassUnit;

    /// <summary>
    /// The simple ko rule stops a single stone being retaken at once, but longer cycles (a triple ko)
    /// can repeat for ever. As in traditional rules, that game has no result: the third time the same
    /// stones come round with the same side to play, it ends drawn. Found by the computer-vs-computer
    /// checker, where Medium and Hard looped through six captures until the move cap.
    /// </summary>
    public (GameResult Result, string Reason)? CheckHistory(IReadOnlyList<Board> positions, Player toMove)
    {
        if (positions.Count < 9 || !IsValidBoard(positions[^1])) return null;
        var last = positions[^1];
        int seen = 1;
        for (int i = positions.Count - 3; i >= 0; i -= 2)
            if (SameStones(positions[i], last) && ++seen == 3)
                return (GameResult.Draw, "No result: the same position came round three times");
        return null;
    }

    private static bool SameStones(Board a, Board b)
    {
        if (a.CellCount != b.CellCount) return false;
        for (int i = 0; i < a.CellCount; i++)
            if (a[i] != b[i]) return false;
        return true;
    }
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

    private static int[][] BuildNeighbours(int size) => Enumerable.Range(0, size * size).Select(i =>
    {
        int r = i / size, c = i % size;
        var list = new List<int>(4);
        if (r > 0) list.Add(i - size);
        if (r < size - 1) list.Add(i + size);
        if (c > 0) list.Add(i - 1);
        if (c < size - 1) list.Add(i + 1);
        return list.ToArray();
    }).ToArray();

    private static readonly int[][] Neighbours9 = BuildNeighbours(9), Neighbours13 = BuildNeighbours(13), Neighbours19 = BuildNeighbours(19);

    /// <summary>The neighbour table for the board <paramref name="s"/> is played on.</summary>
    private static int[][] Nb(Player[] s) => s.Length switch
    {
        81 => Neighbours9,
        169 => Neighbours13,
        361 => Neighbours19,
        _ => throw new ArgumentException($"No Go board has {s.Length} points."),
    };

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
            foreach (var n in Nb(s)[stones[k]])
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
        foreach (var n in Nb(s)[at])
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
        int libs = Nb(s)[at].Count(n => s[n] == Player.None);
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
                foreach (var n in Nb(s)[region[k]])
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
        double margin = black - white - (board.Komi ?? KomiFor(board.Size));
        return margin == 0 ? GameResult.Draw : margin > 0 ? GameResult.XWins : GameResult.OWins;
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
        double diff = black - white - (board.Komi ?? KomiFor(board.Size));
        return (int)Math.Round(maximizer == Player.X ? diff : -diff);
    }

    // ── Computer play: Monte-Carlo playouts ─────────────────────────

    /// <summary>An empty point surrounded by one colour on every side: filling it is almost always bad.</summary>
    private static bool IsOwnEye(Player[] s, int i, Player p)
    {
        foreach (var n in Nb(s)[i])
            if (s[n] != p) return false;
        return true;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board) || CheckResult(board) != GameResult.InProgress) return null;
        var s = Snapshot(board);
        int ko = KoPoint(board);
        var candidates = GetValidDestinations(board, -1, player).Where(i => !IsOwnEye(s, i, player)).ToList();
        int pass = (PassFrom + 1) * 10000;

        // Pass when nothing sensible is left, or when the opponent passed and we're ahead.
        var (black, white, _) = Score(s);
        double lead = (black - white - (board.Komi ?? KomiFor(board.Size))) * (player == Player.X ? 1 : -1);
        if (candidates.Count == 0 || (Passes(board) == 1 && lead > 0)) return pass;

        bool big = board.Size > Size;
        if (big) candidates = Shortlist(s, candidates, player, ko, difficulty == Difficulty.Hard ? 30 : 20);
        if (difficulty == Difficulty.Easy) return EasyMove(s, candidates, player);

        // Playouts on a big board are longer and noisier, so fewer candidates each get a fair sample.
        int playoutsPerMove = difficulty == Difficulty.Medium ? (big ? 10 : 12) : (big ? 24 : 40);
        // Random playouts say little about one stone on a big board, so trust the tactics more there.
        double tacticsWeight = big ? 2 : 1;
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
                if (Playout(sim, Opponent(player), NewKo(sim, move, captured), board.Komi ?? KomiFor(board.Size)) == player) wins++;
            }
            double rate = wins / (double)playoutsPerMove + tacticsWeight * Tactics(s, move, player, ko) + _random.NextDouble() * 0.001;
            if (rate > bestRate) { bestRate = rate; best = move; }
        }
        // Hopeless and the opponent already passed: give up the fight gracefully.
        if (bestRate < 0.02 && Passes(board) == 1) return pass;
        return best;
    }

    /// <summary>
    /// On the bigger boards, only moves worth a playout: near the stones already played, or on the
    /// star points (where the openings go). The best <paramref name="max"/> by tactics are kept, with
    /// moves on the first two lines last.
    /// </summary>
    private List<int> Shortlist(Player[] s, List<int> candidates, Player p, int ko, int max)
    {
        int size = SizeOf(s);
        var stars = StarPoints(size);
        bool Near(int i)
        {
            int r = i / size, c = i % size;
            for (int dr = -2; dr <= 2; dr++)
                for (int dc = -2; dc <= 2; dc++)
                {
                    int rr = r + dr, cc = c + dc;
                    if (rr >= 0 && rr < size && cc >= 0 && cc < size && s[rr * size + cc] != Player.None) return true;
                }
            return false;
        }
        int Line(int i) => Math.Min(Math.Min(i / size, size - 1 - i / size), Math.Min(i % size, size - 1 - i % size));
        var pool = candidates.Where(i => stars.Contains(i) || Near(i)).ToList();
        if (pool.Count == 0) pool = candidates;
        return pool
            .OrderByDescending(i => Tactics(s, i, p, ko) + (Line(i) < 2 ? -0.2 : 0) + (stars.Contains(i) ? 0.05 : 0) + _random.NextDouble() * 0.1)
            .Take(max)
            .ToList();
    }

    /// <summary>The marked points: corners on the 3rd line (4th on 13×13 and up), the centre, and on 19×19 the side middles.</summary>
    public static IReadOnlySet<int> StarPoints(int size)
    {
        int edge = size >= 13 ? 3 : 2, far = size - 1 - edge, mid = (size - 1) / 2;
        var points = new HashSet<int> { edge * size + edge, edge * size + far, far * size + edge, far * size + far, mid * size + mid };
        if (size >= 19)
        {
            points.Add(edge * size + mid); points.Add(far * size + mid);
            points.Add(mid * size + edge); points.Add(mid * size + far);
        }
        return points;
    }

    private static int Liberties(Player[] s, List<int> stones) =>
        stones.SelectMany(st => Nb(s)[st]).Where(n => s[n] == Player.None).Distinct().Count();

    /// <summary>
    /// Tactical priors added to a move's playout win rate, so short playout budgets still see the
    /// obvious: capturing is good, rescuing a group in atari is good, putting yourself in atari is bad.
    /// </summary>
    private static double Tactics(Player[] s, int move, Player p, int ko)
    {
        double bonus = 0;
        var before = Nb(s)[move].Where(n => s[n] == p).Select(n => Group(s, n).Stones).ToList();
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
        var near = candidates.Where(c => Nb(s)[c].Any(n => s[n] != Player.None)).ToList();
        var pool = near.Count > 0 && _random.Next(3) > 0 ? near : candidates;
        return pool[_random.Next(pool.Count)];
    }

    /// <summary>Random game to the end (no eye filling), then area-scores it.</summary>
    private Player Playout(Player[] s, Player toMove, int ko, double komi)
    {
        var nb = Nb(s);
        var scratch = new Scratch(s.Length);
        int passes = 0, maxTurns = Math.Max(200, s.Length * 5 / 2);
        for (int turn = 0; turn < maxTurns && passes < 2; turn++)
        {
            int start = _random.Next(s.Length);
            int played = -1;
            for (int k = 0; k < s.Length; k++)
            {
                int i = start + k < s.Length ? start + k : start + k - s.Length;
                if (s[i] != Player.None || i == ko || IsOwnEye(s, i, toMove)) continue;
                int newKo = FastPlay(s, nb, scratch, i, toMove);
                if (newKo == Illegal) continue;
                ko = newKo;
                played = i;
                break;
            }
            passes = played < 0 ? passes + 1 : 0;
            if (played < 0) ko = -1;
            toMove = Opponent(toMove);
        }
        var (black, white, _) = Score(s);
        return black == white + komi ? Player.None : black > white + komi ? Player.X : Player.O;
    }

    // ── Allocation-free play for playouts ───────────────────────────

    private const int Illegal = -2;

    /// <summary>Reusable flood-fill buffers for one playout: a visit stamp per point and a stack.</summary>
    private sealed class Scratch(int points)
    {
        public readonly int[] Mark = new int[points];
        public readonly int[] Stack = new int[points];
        public int Stamp;
    }

    /// <summary>Whether the group at <paramref name="start"/> has a liberty; stops at the first one found.</summary>
    private static bool HasLiberty(Player[] s, int[][] nb, Scratch w, int start)
    {
        var colour = s[start];
        int stamp = ++w.Stamp, top = 0;
        w.Mark[start] = stamp;
        w.Stack[top++] = start;
        while (top > 0)
        {
            foreach (var n in nb[w.Stack[--top]])
            {
                if (s[n] == Player.None) return true;
                if (s[n] == colour && w.Mark[n] != stamp) { w.Mark[n] = stamp; w.Stack[top++] = n; }
            }
        }
        return false;
    }

    /// <summary>Lifts the group at <paramref name="start"/>; returns how many stones it held.</summary>
    private static int Remove(Player[] s, int[][] nb, Scratch w, int start)
    {
        var colour = s[start];
        int top = 0, count = 0;
        s[start] = Player.None;
        w.Stack[top++] = start;
        while (top > 0)
        {
            count++;
            foreach (var n in nb[w.Stack[--top]])
                if (s[n] == colour) { s[n] = Player.None; w.Stack[top++] = n; }
        }
        return count;
    }

    /// <summary>
    /// <see cref="Play"/> without allocating: plays at an empty, non-ko point and returns the new ko
    /// point (-1 for none), or <see cref="Illegal"/> (suicide, board left unchanged).
    /// </summary>
    private static int FastPlay(Player[] s, int[][] nb, Scratch w, int at, Player p)
    {
        s[at] = p;
        var them = Opponent(p);
        int captured = 0, lastCaptured = -1;
        foreach (var n in nb[at])
        {
            if (s[n] != them || HasLiberty(s, nb, w, n)) continue;
            captured += Remove(s, nb, w, n);
            lastCaptured = n;
        }
        if (captured == 0)
        {
            if (HasLiberty(s, nb, w, at)) return -1;
            s[at] = Player.None;
            return Illegal;
        }
        if (captured != 1) return -1;
        // Ko: one stone taken by a lone stone that now has a single liberty (the point just emptied).
        foreach (var n in nb[at])
            if (s[n] == p || (s[n] == Player.None && n != lastCaptured)) return -1;
        return lastCaptured;
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || toMove == Player.None) return null;
        var (black, white, _) = Score(Snapshot(board));
        string count = $"Area count now: X {black} · O {white} + {(board.Komi ?? KomiFor(board.Size))} komi.";
        return Passes(board) == 1
            ? $"Your opponent passed. Pass too to end the game and count, or keep playing. {count}"
            : $"{count} Pass when there's nothing useful left to play; two passes in a row end the game.";
    }

    // ── Notation ────────────────────────────────────────────────────

    /// <summary>A point in Go coordinates ("K10"): columns from A skipping I, rows from 1 at the bottom.</summary>
    public static string PointName(int index, int size) => $"{"ABCDEFGHJKLMNOPQRST"[index % size]}{size - index / size}";

    /// <summary>Go coordinates: columns from A skipping I, rows from 1 at the bottom; "D5 (×2)" for captures.</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (from == PassFrom) return "Pass";
        if (from != -1) return null;
        var point = PointName(to, before.Size);
        var them = mover == Player.X ? Player.O : Player.X;
        int captured = before.Cells.Count(c => c == them) - after.Cells.Count(c => c == them);
        return captured > 0 ? $"{point} (×{captured})" : point;
    }

    // ── Actions ─────────────────────────────────────────────────────

    public IReadOnlyList<GameAction> GetActions(Board board, Player player) =>
        GetValidDestinations(board, PassFrom, player).Count > 0 ? [new GameAction("Pass", PassFrom, 0)] : [];
}
