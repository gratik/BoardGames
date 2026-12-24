using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Mancala, in three rule sets chosen by <see cref="Board.Variant"/>:
/// <list type="bullet">
/// <item><b>Kalah</b> (0): 6 pits a side, 4 seeds each; sow into your own store, a last seed in your
/// store earns another turn, and a last seed in one of your own empty pits captures the pit opposite.</item>
/// <item><b>Oware</b> (1, Abapa rules): 6 pits, 4 seeds; stores only hold captures and are never sown
/// into, a sowing of 12 or more skips the pit it came from, and a last seed that makes 2 or 3 in an
/// enemy pit takes it and any unbroken run of 2s and 3s before it. A capture that would take every
/// enemy seed takes nothing; an opponent with no seeds must be fed if possible. Over 24 wins.</item>
/// <item><b>Congkak / Sungka</b> (2): 7 pits, 7 seeds, Kalah's store and capture rules with relay
/// sowing: a last seed in a pit that already held seeds picks them all up and sows on.</item>
/// <item><b>Toguz Korgool</b> (its own game, <see cref="ToguzKorgoolRules"/>, told apart by its 6×6
/// board): 9 pits, 9 stones. Sowing drops the first stone back in the pit it came from (a lone stone
/// moves on). A last stone that makes an even number in an enemy pit takes it; one that makes exactly
/// 3 there may turn the pit into your <i>tuzdyk</i>, which banks every stone that lands in it for you
/// for the rest of the game. More than 81 wins.</item>
/// </list>
/// Seeds are stored with <see cref="Board.GetCount"/>; a non-empty cell is also marked with its side.
///
/// Cell layout, for P pits a side (6 on a 4×4 board, 7 on a 5×5 for Congkak):
/// <code>
///   0 … P−1        X's pits, left to right from X's seat
///   P              X's store
///   P+1 … 2P       O's pits, continuing counter-clockwise
///   2P+1           O's store
///   2P+2           "extra turn" marker: owned by the player whose last seed landed in their own store
///   2P+3, 2P+4     Toguz Korgool only: X's and O's tuzdyk, as the pit's index + 1 (0 for none)
/// </code>
/// Sowing runs counter-clockwise (increasing index, wrapping to 0) and skips the opponent's store.
/// The marker makes the opponent have no legal move, so the engine's normal "keep the turn if the
/// opponent can't move" rule gives the extra turn.
/// </summary>
public class MancalaRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IPositionHistoryRules
{
    public virtual GameType Type => GameType.Mancala;

    public const int Kalah = 0, Oware = 1, Congkak = 2, Toguz = 3;

    /// <summary>Toguz Korgool's board: big enough for 9 pits a side, the stores and the tuzdyks.</summary>
    public const int ToguzBoardDimension = 6;

    /// <summary>Toguz Korgool: more than half the 162 stones wins.</summary>
    public const int ToguzWinning = 82;

    /// <summary>The rules variants, in <see cref="Board.Variant"/> order, with the board size each needs.</summary>
    public static readonly IReadOnlyList<(string Name, int BoardSize)> Variants =
        [("Kalah", 4), ("Oware", 4), ("Congkak / Sungka", 5)];

    // Kalah's layout, kept as constants for the callers that only know standard Mancala.
    public const int PitsPerSide = 6;
    public const int StartingSeeds = 4;
    public const int XStore = 6;
    public const int OStore = 13;
    public const int Ring = 14;
    public const int ExtraTurnCell = 14;
    public const int BoardDimension = 4;

    /// <summary>Oware: more than half the 48 seeds wins.</summary>
    public const int OwareWinning = 25;

    private readonly Random _random;

    public MancalaRules() : this(new Random()) { }

    public MancalaRules(Random random) => _random = random;

    /// <summary>The rule set and pit count a board is played with.</summary>
    private readonly record struct Kind(int Rules, int Pits)
    {
        public int XStore => Pits;
        public int OStore => 2 * Pits + 1;
        public int Ring => 2 * Pits + 2;
        public int ExtraTurnCell => Ring;
        /// <summary>Toguz Korgool: where each side's tuzdyk is kept (the state array is this much longer).</summary>
        public int TuzdykCell(Player p) => Ring + (p == Player.X ? 1 : 2);
        public int StateLength => Rules == Toguz ? Ring + 3 : Ring;
        public int Seeds => Rules switch { Congkak => 7, Toguz => 9, _ => 4 };
        public int StoreOf(Player p) => p == Player.X ? XStore : OStore;
        public int FirstPit(Player p) => p == Player.X ? 0 : Pits + 1;
        public bool IsPitOf(int cell, Player p) => cell >= FirstPit(p) && cell < FirstPit(p) + Pits;
        public bool IsStore(int cell) => cell == XStore || cell == OStore;
        public int Opposite(int pit) => 2 * Pits - pit;
        public Player SideOf(int cell) => cell <= XStore ? Player.X : Player.O;
    }

    private static Kind KindOf(Board board)
    {
        if (board.Size >= ToguzBoardDimension) return new Kind(Toguz, 9);
        int rules = board.Variant is Oware or Congkak ? board.Variant : Kalah;
        return new Kind(rules, rules == Congkak ? 7 : 6);
    }

    /// <summary>Pits a side for a board of <paramref name="size"/> (the renderer and grid use this).</summary>
    public static int PitsFor(int size) => size >= ToguzBoardDimension ? 9 : size >= 5 ? 7 : 6;

    /// <summary>Toguz Korgool: the pit that is <paramref name="side"/>'s tuzdyk, or -1.</summary>
    public static int TuzdykOf(Board board, Player side)
    {
        if (board.Size < ToguzBoardDimension) return -1;
        var k = KindOf(board);
        return board.GetCount(k.TuzdykCell(side)) - 1;
    }
    public static int RingFor(int size) => 2 * PitsFor(size) + 2;

    public static int StoreOf(Player p) => p == Player.X ? XStore : OStore;
    public static int FirstPit(Player p) => p == Player.X ? 0 : 7;
    public static bool IsPitOf(int cell, Player p) => cell >= FirstPit(p) && cell < FirstPit(p) + PitsPerSide;
    public static int Opposite(int pit) => 12 - pit;
    private static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;
    private static bool IsValidBoard(Board board) => board.CellCount >= KindOf(board).StateLength;

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        var k = KindOf(board);
        foreach (var p in new[] { Player.X, Player.O })
            for (int i = 0; i < k.Pits; i++)
                Set(board, k, k.FirstPit(p) + i, k.Seeds);
    }

    /// <summary>Sets a cell's seed count and keeps its owner marking in sync.</summary>
    private static void Set(Board board, Kind k, int cell, int seeds)
    {
        if (seeds == 0)
        {
            board.UndoMove(cell);
            return;
        }
        board.MakeMove(cell, k.SideOf(cell), PieceType.Mark);
        board.SetCount(cell, seeds);
    }

    /// <summary>The seeds in <paramref name="p"/>'s store, on any of the boards.</summary>
    public static int Banked(Board board, Player p) => board.GetCount(KindOf(board).StoreOf(p));

    private static Player ExtraTurnFor(Board board) => board[KindOf(board).ExtraTurnCell];

    // ── IGameRules ──────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        return Result(Read(board), KindOf(board));
    }

    private static GameResult Result(int[] s, Kind k)
    {
        int x = s[k.XStore], o = s[k.OStore];
        if (k.Rules is Oware or Toguz)
        {
            int winning = k.Rules == Oware ? OwareWinning : ToguzWinning;
            if (x >= winning) return GameResult.XWins;
            if (o >= winning) return GameResult.OWins;
        }
        if (!IsOver(s, k)) return GameResult.InProgress;
        return x > o ? GameResult.XWins : o > x ? GameResult.OWins : GameResult.Draw;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        GetValidDestinations(board, -1, player).Count > 0 ? [-1] : [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (from != -1 || !IsValidBoard(board) || player == Player.None) return [];
        var extra = ExtraTurnFor(board);
        if (extra != Player.None && extra != player) return [];   // opponent is taking an extra turn
        var k = KindOf(board);
        var s = Read(board);
        if (Result(s, k) != GameResult.InProgress) return [];
        return Moves(s, k, player);
    }

    /// <summary>Your non-empty pits; in Oware, only those that feed an opponent with no seeds, if any do.</summary>
    private static List<int> Moves(int[] s, Kind k, Player p)
    {
        var moves = new List<int>(k.Pits);
        for (int i = 0; i < k.Pits; i++)
            if (s[k.FirstPit(p) + i] > 0) moves.Add(k.FirstPit(p) + i);
        if (k.Rules != Oware || RowSeeds(s, k, Opponent(p)) > 0) return moves;
        var feeding = moves.Where(m => Feeds(s, k, m, p)).ToList();
        return feeding.Count > 0 ? feeding : moves;
    }

    /// <summary>Oware: does sowing <paramref name="pit"/> put a seed on the opponent's row?</summary>
    private static bool Feeds(int[] s, Kind k, int pit, Player p)
    {
        int lastOwnPit = k.FirstPit(p) + k.Pits - 1;
        return s[pit] > lastOwnPit - pit;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (from != -1) throw new ArgumentException("Mancala requires from == -1 (pick a pit).");
        if (!GetValidDestinations(board, -1, player).Contains(to))
            throw new ArgumentOutOfRangeException(nameof(to), "Pick one of your own non-empty pits.");

        var k = KindOf(board);
        var state = Read(board);
        var outcome = Sow(state, k, to, player);
        Write(board, k, state, outcome.ExtraTurn ? player : Player.None);
    }

    // ── Core simulation on a plain array (shared with the AI search) ──

    private readonly record struct SowOutcome(bool ExtraTurn, bool Captured);

    private static int[] Read(Board board)
    {
        var k = KindOf(board);
        var s = new int[k.StateLength];
        for (int i = 0; i < k.Ring; i++) s[i] = board.GetCount(i);
        if (k.Rules == Toguz)
            foreach (var p in new[] { Player.X, Player.O }) s[k.TuzdykCell(p)] = board.GetCount(k.TuzdykCell(p));
        return s;
    }

    private static void Write(Board board, Kind k, int[] s, Player extraTurn)
    {
        for (int i = 0; i < k.Ring; i++) Set(board, k, i, s[i]);
        if (extraTurn == Player.None) board.UndoMove(k.ExtraTurnCell);
        else board.MakeMove(k.ExtraTurnCell, extraTurn, PieceType.Hit);
        if (k.Rules != Toguz) return;
        foreach (var p in new[] { Player.X, Player.O })
        {
            int cell = k.TuzdykCell(p);
            if (s[cell] == 0) { board.UndoMove(cell); continue; }
            board.MakeMove(cell, p, PieceType.Hit);
            board.SetCount(cell, s[cell]);
        }
    }

    private static int RowSeeds(int[] s, Kind k, Player p)
    {
        int n = 0;
        for (int i = 0; i < k.Pits; i++) n += s[k.FirstPit(p) + i];
        return n;
    }

    /// <summary>Plays one sowing move in place, including captures and the end-of-game sweep.</summary>
    private static SowOutcome Sow(int[] s, Kind k, int pit, Player player) => k.Rules switch
    {
        Oware => SowOware(s, k, pit, player),
        Toguz => SowToguz(s, k, pit, player),
        _ => SowKalah(s, k, pit, player),
    };

    /// <summary>
    /// Toguz Korgool. The first stone goes back in the pit it came from (a lone stone moves on to the
    /// next); stores are never sown into, and a stone that lands in a tuzdyk is banked by its owner.
    /// </summary>
    private static SowOutcome SowToguz(int[] s, Kind k, int pit, Player player)
    {
        var them = Opponent(player);
        int Owner(int cell) =>
            s[k.TuzdykCell(Player.X)] == cell + 1 ? k.StoreOf(Player.X)
            : s[k.TuzdykCell(Player.O)] == cell + 1 ? k.StoreOf(Player.O)
            : cell;
        int Next(int cell) { do cell = (cell + 1) % k.Ring; while (k.IsStore(cell)); return cell; }

        int stones = s[pit];
        s[pit] = 0;
        int i = stones == 1 ? Next(pit) : pit;
        for (; ; i = Next(i))
        {
            s[Owner(i)]++;
            if (--stones == 0) break;
        }

        bool captured = false;
        if (k.IsPitOf(i, them) && Owner(i) == i)
        {
            if (s[i] % 2 == 0)
            {
                s[k.StoreOf(player)] += s[i];
                s[i] = 0;
                captured = true;
            }
            else if (s[i] == 3 && CanMakeTuzdyk(s, k, i, player))
            {
                s[k.StoreOf(player)] += 3;
                s[i] = 0;
                s[k.TuzdykCell(player)] = i + 1;
                captured = true;
            }
        }

        // A player left with nothing to sow ends the game: the other banks the stones on their row.
        if (Result(s, k) == GameResult.InProgress && RowSeeds(s, k, them) == 0)
            for (int c = 0; c < k.Pits; c++)
            {
                int cell = k.FirstPit(player) + c;
                s[k.StoreOf(player)] += s[cell];
                s[cell] = 0;
            }
        return new SowOutcome(false, captured);
    }

    /// <summary>
    /// A tuzdyk: one each, never the opponent's ninth pit, and never the pit matching the opponent's
    /// own tuzdyk (their 3rd pit if theirs is your 3rd).
    /// </summary>
    private static bool CanMakeTuzdyk(int[] s, Kind k, int pit, Player player)
    {
        var them = Opponent(player);
        if (s[k.TuzdykCell(player)] != 0) return false;
        int number = pit - k.FirstPit(them);
        if (number == k.Pits - 1) return false;
        int theirs = s[k.TuzdykCell(them)] - 1;
        return theirs < 0 || theirs - k.FirstPit(player) != number;
    }

    /// <summary>Kalah, and Congkak with relay sowing.</summary>
    private static SowOutcome SowKalah(int[] s, Kind k, int pit, Player player)
    {
        int ownStore = k.StoreOf(player), skip = k.StoreOf(Opponent(player));
        int seeds = s[pit];
        s[pit] = 0;
        int i = pit;
        for (int laps = 0; ; laps++)
        {
            while (seeds > 0)
            {
                i = (i + 1) % k.Ring;
                if (i == skip) continue;
                s[i]++;
                seeds--;
            }
            // Congkak: a last seed in a pit that already held seeds lifts them all and sows on.
            // (Every lap past your own store banks a seed, so this always ends; the cap is a backstop.)
            if (k.Rules != Congkak || k.IsStore(i) || s[i] <= 1 || laps > 500) break;
            seeds = s[i];
            s[i] = 0;
        }

        bool extra = i == ownStore;
        bool captured = false;
        int opposite = k.IsStore(i) ? -1 : k.Opposite(i);
        if (!extra && k.IsPitOf(i, player) && s[i] == 1 && s[opposite] > 0)
        {
            s[ownStore] += s[opposite] + 1;
            s[i] = 0;
            s[opposite] = 0;
            captured = true;
        }

        // When either row is empty the game ends: each side banks what is left on its own row.
        if (RowSeeds(s, k, Player.X) == 0 || RowSeeds(s, k, Player.O) == 0)
        {
            Sweep(s, k);
            extra = false;
        }
        return new SowOutcome(extra, captured);
    }

    private static void Sweep(int[] s, Kind k)
    {
        for (int i = 0; i < k.Pits; i++)
        {
            s[k.XStore] += s[i]; s[i] = 0;
            s[k.OStore] += s[k.Pits + 1 + i]; s[k.Pits + 1 + i] = 0;
        }
    }

    private static SowOutcome SowOware(int[] s, Kind k, int pit, Player player)
    {
        int seeds = s[pit];
        s[pit] = 0;
        int i = pit;
        while (seeds > 0)
        {
            i = (i + 1) % k.Ring;
            if (k.IsStore(i) || i == pit) continue; // stores aren't sown into; a big sowing skips its own pit
            s[i]++;
            seeds--;
        }

        var them = Opponent(player);
        bool captured = false;
        if (k.IsPitOf(i, them) && s[i] is 2 or 3)
        {
            // Take this pit and any unbroken run of 2s and 3s before it on the opponent's row…
            int taken = 0, j = i;
            var run = new List<int>();
            while (k.IsPitOf(j, them) && s[j] is 2 or 3) { run.Add(j); taken += s[j]; j--; }
            // …unless that would leave them with nothing (a "grand slam" takes nothing).
            if (taken < RowSeeds(s, k, them))
            {
                foreach (var c in run) s[c] = 0;
                s[k.StoreOf(player)] += taken;
                captured = true;
            }
        }

        // An opponent left with no seeds must be fed. If they have none and you can't feed them,
        // or you have none and they can't feed you, the one with seeds keeps them and the game ends.
        foreach (var starving in new[] { them, player })
        {
            var feeder = Opponent(starving);
            if (RowSeeds(s, k, starving) > 0) continue;
            bool canFeed = Enumerable.Range(k.FirstPit(feeder), k.Pits).Any(c => s[c] > 0 && Feeds(s, k, c, feeder));
            if (canFeed) continue;
            for (int c = 0; c < k.Pits; c++)
            {
                int cell = k.FirstPit(feeder) + c;
                s[k.StoreOf(feeder)] += s[cell];
                s[cell] = 0;
            }
        }
        return new SowOutcome(false, captured);
    }

    private static bool IsOver(int[] s, Kind k)
    {
        if (k.Rules == Oware && (s[k.XStore] >= OwareWinning || s[k.OStore] >= OwareWinning)) return true;
        if (k.Rules == Toguz && (s[k.XStore] >= ToguzWinning || s[k.OStore] >= ToguzWinning)) return true;
        return RowSeeds(s, k, Player.X) == 0 && RowSeeds(s, k, Player.O) == 0;
    }

    // ── Oware's endless cycles ──────────────────────────────────────

    /// <summary>
    /// Oware: when the same position comes round a third time (with few seeds left the game can
    /// cycle forever), each player takes the seeds on their own row and the totals decide.
    /// </summary>
    public (GameResult Result, string Reason)? CheckHistory(IReadOnlyList<Board> positions, Player toMove)
    {
        if (positions.Count < 9 || KindOf(positions[^1]).Rules != Oware) return null;
        var k = KindOf(positions[^1]);
        var now = Read(positions[^1]);
        if (Result(now, k) != GameResult.InProgress) return null;
        string key = string.Join(',', now);
        // The same side is to move every second position back.
        int seen = 0;
        for (int i = positions.Count - 1; i >= 0; i -= 2)
            if (string.Join(',', Read(positions[i])) == key) seen++;
        if (seen < 3) return null;
        int x = now[k.XStore] + RowSeeds(now, k, Player.X), o = now[k.OStore] + RowSeeds(now, k, Player.O);
        var result = x > o ? GameResult.XWins : o > x ? GameResult.OWins : GameResult.Draw;
        return (result, FormattableString.Invariant($"Repeated position: each side keeps its own row, {x} to {o}"));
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
        var k = KindOf(board);
        var s = Read(board);
        // Relay sowing makes each Congkak move long, and Toguz Korgool has 9 pits to choose from,
        // so they search less deep.
        int depth = k.Rules switch { Congkak => 6, Toguz => 6, _ => 9 };

        int pick = difficulty switch
        {
            Difficulty.Easy => moves[_random.Next(moves.Count)],
            Difficulty.Medium => BestBy(moves, m => Greedy(s, k, m, player)),
            _ => BestBy(moves, m => SearchMove(s, k, m, player, depth)),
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

    private static int Greedy(int[] s, Kind k, int pit, Player me)
    {
        var next = (int[])s.Clone();
        var outcome = Sow(next, k, pit, me);
        return Evaluate(next, k, me) + (outcome.ExtraTurn ? 3 : 0) + (outcome.Captured ? 2 : 0);
    }

    private static int SearchMove(int[] s, Kind k, int pit, Player me, int depth)
    {
        var next = (int[])s.Clone();
        var outcome = Sow(next, k, pit, me);
        var toMove = outcome.ExtraTurn ? me : Opponent(me);
        return Search(next, k, toMove, me, depth - 1, int.MinValue + 1, int.MaxValue - 1);
    }

    private static int Search(int[] s, Kind k, Player toMove, Player me, int depth, int alpha, int beta)
    {
        if (IsOver(s, k)) return 1000 * Math.Sign(s[k.StoreOf(me)] - s[k.StoreOf(Opponent(me))]) + Evaluate(s, k, me);
        if (depth == 0) return Evaluate(s, k, me);

        var moves = Moves(s, k, toMove);
        if (moves.Count == 0) return Evaluate(s, k, me);
        bool maximising = toMove == me;
        int best = maximising ? int.MinValue + 1 : int.MaxValue - 1;

        // Try moves that end in the store first: they are usually best and prune well.
        if (k.Rules != Oware)
            moves.Sort((a, b) => ((b + s[b]) % k.Ring == k.StoreOf(toMove) ? 1 : 0) - ((a + s[a]) % k.Ring == k.StoreOf(toMove) ? 1 : 0));

        foreach (var pit in moves)
        {
            var next = (int[])s.Clone();
            var outcome = Sow(next, k, pit, toMove);
            var nextToMove = outcome.ExtraTurn ? toMove : Opponent(toMove);
            int v = Search(next, k, nextToMove, me, depth - 1, alpha, beta);
            if (maximising) { best = Math.Max(best, v); alpha = Math.Max(alpha, v); }
            else { best = Math.Min(best, v); beta = Math.Min(beta, v); }
            if (beta <= alpha) break;
        }
        return best;
    }

    /// <summary>
    /// Banked seeds count most; seeds still on your row are a smaller asset in Kalah and Congkak
    /// (they're swept to you at the end). In Oware they aren't yours, so only captures count, plus
    /// a little for pits the opponent could capture from (enemy pits holding 1 or 2).
    /// </summary>
    private static int Evaluate(int[] s, Kind k, Player me)
    {
        var them = Opponent(me);
        int banked = s[k.StoreOf(me)] - s[k.StoreOf(them)];
        if (k.Rules == Toguz)
        {
            // A tuzdyk keeps paying for the rest of the game, more so early on.
            int tuzdyks = (s[k.TuzdykCell(me)] != 0 ? 1 : 0) - (s[k.TuzdykCell(them)] != 0 ? 1 : 0);
            return 4 * banked + 12 * tuzdyks;
        }
        if (k.Rules == Oware)
        {
            int targets = 0;
            for (int i = 0; i < k.Pits; i++)
            {
                if (s[k.FirstPit(them) + i] is 1 or 2) targets++;
                if (s[k.FirstPit(me) + i] is 1 or 2) targets--;
            }
            return 4 * banked + targets;
        }
        return 4 * banked + (RowSeeds(s, k, me) - RowSeeds(s, k, them));
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => Evaluate(Read(board), KindOf(board), maximizer);

    // ── Misc ────────────────────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (toMove == Player.None || !IsValidBoard(board)) return null;
        if (ExtraTurnFor(board) == toMove) return "Your last seed landed in your store, so you go again!";
        var k = KindOf(board);
        if (k.Rules is not (Oware or Toguz)) return null;
        var s = Read(board);
        if (Result(s, k) != GameResult.InProgress) return null;
        if (k.Rules == Toguz)
        {
            int mine = s[k.TuzdykCell(toMove)] - 1;
            string tuzdyk = mine < 0 ? "" : FormattableString.Invariant($" Your tuzdyk is their pit {mine - k.FirstPit(Opponent(toMove)) + 1}.");
            return FormattableString.Invariant($"Banked: you {s[k.StoreOf(toMove)]}, them {s[k.StoreOf(Opponent(toMove))]}. {ToguzWinning} wins.{tuzdyk}");
        }
        if (RowSeeds(s, k, Opponent(toMove)) == 0) return "Your opponent has no seeds: you must sow into their row.";
        return FormattableString.Invariant($"Captured: you {s[k.StoreOf(toMove)]}, them {s[k.StoreOf(Opponent(toMove))]}. {OwareWinning} wins.");
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Notation ────────────────────────────────────────────────────

    /// <summary>Pits numbered from the mover's left, with the seeds sown: "Pit 3 (4 seeds)".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (from != -1) return null;
        var k = KindOf(before);
        int pit = to - k.FirstPit(mover) + 1;
        int seeds = before.GetCount(to);
        return $"Pit {pit} ({seeds} seed{(seeds == 1 ? "" : "s")})";
    }
}
