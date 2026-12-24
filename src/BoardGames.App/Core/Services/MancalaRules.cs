using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Mancala, in six rule sets chosen by <see cref="Board.Variant"/>:
/// <list type="bullet">
/// <item><b>Kalah</b> (0): 6 pits a side, 4 seeds each; sow into your own store, a last seed in your
/// store earns another turn, and a last seed in one of your own empty pits captures the pit opposite.</item>
/// <item><b>Oware</b> (1, Abapa rules): 6 pits, 4 seeds; stores only hold captures and are never sown
/// into, a sowing of 12 or more skips the pit it came from, and a last seed that makes 2 or 3 in an
/// enemy pit takes it and any unbroken run of 2s and 3s before it. A capture that would take every
/// enemy seed takes nothing; an opponent with no seeds must be fed if possible. Over 24 wins.</item>
/// <item><b>Congkak / Sungka</b> (2): 7 pits, 7 seeds, Kalah's store and capture rules with relay
/// sowing: a last seed in a pit that already held seeds picks them all up and sows on.</item>
/// <item><b>Songo</b> (3), the sowing game of the Fang and their neighbours: 7 pits, 5 seeds, sown
/// clockwise and never into the stores. A last seed that makes 2, 3 or 4 in an enemy pit other than the
/// first takes it and any unbroken run of 2s, 3s and 4s before it; 14 seeds or more go once round and
/// then only along the enemy row. The last pit of your row needs 3 seeds to be played. Over 35 wins.</item>
/// <item><b>Ohvalhu</b> (4), from the Maldives: Congkak's sowing with 8 pits and 8 shells, over several
/// rounds. Each side refills its pits from its own shells, and pits it can't fill are closed with a
/// leaf. A side that can't fill one pit has lost. Stopped after 12 rounds, or (6) played to the end; also
/// on 6, 7 and 10 pits (7 to 9), with as many shells to a pit as there are pits in a row.</item>
/// <item><b>Congkak, starting together</b> (5): Congkak, but both sides choose their first pit unseen and
/// sow at the same time, seed for seed. A hand that ends in its store takes another pit at once; whoever
/// comes to rest first has the next turn.</item>
/// <item><b>Anywoli</b> (10), the Anuak's game in South Sudan and Ethiopia: 12 pits, 4 seeds, relay sowing. A pit
/// that comes to hold four is taken by the side it belongs to, or by the mover if the last seed made it so.</item>
/// <item><b>Toguz Korgool</b> (its own game, <see cref="ToguzKorgoolRules"/>, told apart by its 6×6
/// board): 9 pits, 9 stones. Sowing drops the first stone back in the pit it came from (a lone stone
/// moves on). A last stone that makes an even number in an enemy pit takes it; one that makes exactly
/// 3 there may turn the pit into your <i>tuzdyk</i>, which banks every stone that lands in it for you
/// for the rest of the game. More than 81 wins.</item>
/// </list>
/// Seeds are stored with <see cref="Board.GetCount"/>; a non-empty cell is also marked with its side.
///
/// Cell layout, for P pits a side (6 on a 4×4 board, 7 on a 5×5 for Congkak and Songo, 8 on a 7×7 for Ohvalhu,
/// which has 6 on an 8×8, 7 on a 9×9 and 10 on a 10×10 as well, and 12 on an 11×11 for Anywoli):
/// <code>
///   0 … P−1        X's pits, left to right from X's seat
///   P              X's store
///   P+1 … 2P       O's pits, continuing counter-clockwise
///   2P+1           O's store
///   2P+2           "extra turn" marker: owned by the player whose last seed landed in their own store
///   2P+3, 2P+4     Toguz Korgool only: X's and O's tuzdyk, as the pit's index + 1 (0 for none)
///   2P+3 … 2P+5    Ohvalhu only: the pits closed by a leaf (a bit each), the round (from 1), who opened it (1 X, 2 O)
///   2P+3, 2P+4     Congkak starting together: X's first pit + 1 while O chooses; 1 once the start is over
///   2P+5 … 2P+10   the same, during the start: where X's hand is and what it holds, the same for O, who came
///                  to rest first (1 X, 2 O), and who must take another pit (1 X, 2 O, 3 both)
/// </code>
/// Sowing runs counter-clockwise (increasing index, wrapping to 0) and skips the opponent's store
/// (Songo runs the other way, and into neither store).
/// The marker makes the opponent have no legal move, so the engine's normal "keep the turn if the
/// opponent can't move" rule gives the extra turn.
/// </summary>
public class MancalaRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IPositionHistoryRules, IConcealing
{
    public virtual GameType Type => GameType.Mancala;

    public const int Kalah = 0, Oware = 1, Congkak = 2, Songo = 3, Ohvalhu = 4, CongkakTogether = 5, OhvalhuToTheEnd = 6, Anywoli = 10;

    /// <summary>Anywoli's board (12 pits a side), its 96 seeds' majority, and the last seeds, which go to whoever began.</summary>
    public const int AnywoliBoardDimension = 11, AnywoliWinning = 49, AnywoliLast = 8;
    private const int Toguz = 100; // its own game, never a Board.Variant

    /// <summary>Toguz Korgool's board: big enough for 9 pits a side, the stores and the tuzdyks.</summary>
    public const int ToguzBoardDimension = 6;

    /// <summary>Ohvalhu's board: the size that tells its 8 pits a side apart.</summary>
    public const int OhvalhuBoardDimension = 7;

    /// <summary>Songo: more than half the 70 seeds wins.</summary>
    public const int SongoWinning = 36;

    /// <summary>
    /// Ohvalhu: the last round, after which the shells are counted. Played to the end there is no set limit,
    /// only a stop far beyond where games finish.
    /// </summary>
    public const int OhvalhuRounds = 12, OhvalhuLongestGame = 100;

    /// <summary>Toguz Korgool: more than half the 162 stones wins.</summary>
    public const int ToguzWinning = 82;

    /// <summary>The rules variants, in <see cref="Board.Variant"/> order, with the board size each needs.</summary>
    public static readonly IReadOnlyList<(string Name, int BoardSize)> Variants =
        [("Kalah", 4), ("Oware", 4), ("Congkak / Sungka", 5), ("Songo", 5), ("Ohvalhu", OhvalhuBoardDimension), ("Congkak, starting together", 5),
         ("Ohvalhu, played to the end", OhvalhuBoardDimension), ("Ohvalhu, 6 pits, to the end", 8), ("Ohvalhu, 7 pits, to the end", 9), ("Ohvalhu, 10 pits, to the end", 10), ("Anywoli", AnywoliBoardDimension)];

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
    private readonly record struct Kind(int Rules, int Pits, bool Together = false, int Rounds = 0)
    {
        public int XStore => Pits;
        public int OStore => 2 * Pits + 1;
        public int Ring => 2 * Pits + 2;
        public int ExtraTurnCell => Ring;
        /// <summary>Toguz Korgool: where each side's tuzdyk is kept (the state array is this much longer).</summary>
        public int TuzdykCell(Player p) => Ring + (p == Player.X ? 1 : 2);
        public int StateLength => Together ? Ring + 9 : Rules == Toguz ? Ring + 3 : Rules == Ohvalhu ? Ring + 4 : Ring;
        public int Seeds => Rules switch { Congkak => 7, Toguz => 9, Songo => 5, Ohvalhu => Pits, _ => 4 };
        /// <summary>More than half the seeds, where that ends the game at once; 0 where it doesn't.</summary>
        public int Winning => Rules switch { Oware => OwareWinning, Toguz => ToguzWinning, Songo => SongoWinning, Anywoli => AnywoliWinning, _ => 0 };
        /// <summary>A last seed in an occupied pit lifts it and sows on.</summary>
        public bool Relay => Rules is Congkak or Ohvalhu;
        /// <summary>Ohvalhu: the pits closed by a leaf (a bit each), the round, and who opened it (1 X, 2 O).</summary>
        public int LeafCell => Ring + 1;
        public int RoundCell => Ring + 2;
        public int OpenerCell => Ring + 3;
        /// <summary>Congkak starting together: X's first pit + 1 while O chooses, and 1 once the start is over.</summary>
        public int PickCell => Ring + 1;
        public int StartedCell => Ring + 2;
        /// <summary>During that start: each hand's place and seeds, who came to rest first, and who must take another pit.</summary>
        public int AtCell(Player p) => Ring + (p == Player.X ? 3 : 5);
        public int HandCell(Player p) => AtCell(p) + 1;
        public int FirstCell => Ring + 7;
        public int AgainCell => Ring + 8;
        public int StoreOf(Player p) => p == Player.X ? XStore : OStore;
        public int FirstPit(Player p) => p == Player.X ? 0 : Pits + 1;
        public bool IsPitOf(int cell, Player p) => cell >= FirstPit(p) && cell < FirstPit(p) + Pits;
        public bool IsStore(int cell) => cell == XStore || cell == OStore;
        public int Opposite(int pit) => 2 * Pits - pit;
        public Player SideOf(int cell) => cell <= XStore ? Player.X : Player.O;
    }

    private static Kind KindOf(Board board)
    {
        if (board.Size >= AnywoliBoardDimension) return new Kind(Anywoli, 12);
        if (board.Size >= OhvalhuBoardDimension)
            return new Kind(Ohvalhu, PitsFor(board.Size), Rounds: board.Variant < OhvalhuToTheEnd ? OhvalhuRounds : OhvalhuLongestGame);
        if (board.Size == ToguzBoardDimension) return new Kind(Toguz, 9);
        return board.Variant switch
        {
            Oware => new Kind(Oware, 6),
            Congkak => new Kind(Congkak, 7),
            Songo => new Kind(Songo, 7),
            CongkakTogether => new Kind(Congkak, 7, Together: true),
            _ => new Kind(Kalah, 6),
        };
    }

    /// <summary>Pits a side for a board of <paramref name="size"/> (the renderer and grid use this).</summary>
    public static int PitsFor(int size) => size switch { ToguzBoardDimension => 9, OhvalhuBoardDimension => 8, 5 or 9 => 7, 10 => 10, AnywoliBoardDimension => 12, _ => 6 };

    /// <summary>Toguz Korgool: the pit that is <paramref name="side"/>'s tuzdyk, or -1.</summary>
    public static int TuzdykOf(Board board, Player side)
    {
        if (board.Size != ToguzBoardDimension) return -1;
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
        if (k.Rules != Ohvalhu) return;
        SetState(board, k.RoundCell, 1);
        SetState(board, k.OpenerCell, 1);
    }

    /// <summary>Keeps a number that isn't seeds (a round, a mask) in a cell past the stores.</summary>
    private static void SetState(Board board, int cell, int value)
    {
        if (value == 0) { board.UndoMove(cell); return; }
        board.MakeMove(cell, Player.X, PieceType.Hit);
        board.SetCount(cell, value);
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
        if (k.Winning > 0)
        {
            if (x >= k.Winning) return GameResult.XWins;
            if (o >= k.Winning) return GameResult.OWins;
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
        if (k.Rules == Songo) return SongoMoves(s, k, p, moves);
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
        var again = outcome.ExtraTurn ? player : Player.None;
        if (k.Rules == Ohvalhu && RowSeeds(state, k, Player.X) + RowSeeds(state, k, Player.O) == 0 && NextRound(state, k) is { } opener)
            again = opener;
        Write(board, k, state, again);
    }

    // ── Core simulation on a plain array (shared with the AI search) ──

    private readonly record struct SowOutcome(bool ExtraTurn, bool Captured);

    private static int[] Read(Board board)
    {
        var k = KindOf(board);
        var s = new int[k.StateLength];
        for (int i = 0; i < k.Ring; i++) s[i] = board.GetCount(i);
        for (int i = k.Ring + 1; i < k.StateLength; i++) s[i] = board.GetCount(i);
        return s;
    }

    private static void Write(Board board, Kind k, int[] s, Player extraTurn)
    {
        for (int i = 0; i < k.Ring; i++) Set(board, k, i, s[i]);
        if (extraTurn == Player.None) board.UndoMove(k.ExtraTurnCell);
        else board.MakeMove(k.ExtraTurnCell, extraTurn, PieceType.Hit);
        if (k.Rules != Toguz)
        {
            for (int i = k.Ring + 1; i < k.StateLength; i++) SetState(board, i, s[i]);
            return;
        }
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
        Songo => SowSongo(s, k, pit, player),
        Anywoli => SowAnywoli(s, k, pit, player),
        Congkak when k.Together && s[k.StartedCell] == 0 => StartTogether(s, k, pit, player),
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

    /// <summary>Kalah, and Congkak and Ohvalhu with relay sowing.</summary>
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
                if (i == skip || IsClosed(s, k, i)) continue;
                s[i]++;
                seeds--;
            }
            // Congkak: a last seed in a pit that already held seeds lifts them all and sows on.
            // (Every lap past your own store banks a seed, so this always ends; the cap is a backstop.)
            if (!k.Relay || k.IsStore(i) || s[i] <= 1 || laps > 500) break;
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

    /// <summary>Ohvalhu: is this pit closed by a leaf for the round?</summary>
    private static bool IsClosed(int[] s, Kind k, int cell) => k.Rules == Ohvalhu && (s[k.LeafCell] >> cell & 1) != 0;

    /// <summary>
    /// Ohvalhu: with a round's shells all banked, each side refills its pits from its left with
    /// <see cref="Kind.Seeds"/> each, closing those it can't fill, and the sides take turns to open. Null
    /// (and nothing laid out) once somebody can't fill a single pit, or after the last round.
    /// </summary>
    private static Player? NextRound(int[] s, Kind k)
    {
        if (Math.Min(s[k.XStore], s[k.OStore]) < k.Seeds || s[k.RoundCell] >= k.Rounds) return null;
        s[k.LeafCell] = 0;
        foreach (var p in new[] { Player.X, Player.O })
            for (int c = 0; c < k.Pits; c++)
            {
                int cell = k.FirstPit(p) + c;
                if (s[k.StoreOf(p)] < k.Seeds) { s[k.LeafCell] |= 1 << cell; continue; }
                s[k.StoreOf(p)] -= k.Seeds;
                s[cell] = k.Seeds;
            }
        s[k.RoundCell]++;
        s[k.OpenerCell] = 3 - s[k.OpenerCell];
        return s[k.OpenerCell] == 1 ? Player.X : Player.O;
    }

    /// <summary>
    /// Congkak starting together. X's pit is only noted; when O has chosen too, both hands sow at once, a
    /// seed each at a time, with the usual relays. A hand that ends in its store stops both until its
    /// owner has taken another pit. The hand that comes to rest first has the next turn.
    /// </summary>
    private static SowOutcome StartTogether(int[] s, Kind k, int pit, Player player)
    {
        if (s[k.AgainCell] != 0)
        {
            Lift(player, pit);
            s[k.AgainCell] &= ~Bit(player);
        }
        else if (s[k.PickCell] == 0) { s[k.PickCell] = pit + 1; return default; }
        else
        {
            Lift(Player.X, s[k.PickCell] - 1);
            Lift(Player.O, pit);
            s[k.PickCell] = 0;
        }
        while (s[k.AgainCell] == 0 && s[k.HandCell(Player.X)] + s[k.HandCell(Player.O)] > 0)
        {
            Drop(Player.X);
            Drop(Player.O);
        }
        if (s[k.AgainCell] != 0) return new SowOutcome(((s[k.AgainCell] & 1) != 0 ? Player.X : Player.O) == player, false);

        bool first = s[k.FirstCell] == Bit(player);
        for (int i = k.PickCell; i < k.StateLength; i++) s[i] = 0;
        s[k.StartedCell] = 1;
        if (RowSeeds(s, k, Player.X) == 0 || RowSeeds(s, k, Player.O) == 0) Sweep(s, k);
        return new SowOutcome(first, false);

        static int Bit(Player p) => p == Player.X ? 1 : 2;

        void Lift(Player p, int from)
        {
            s[k.AtCell(p)] = from;
            s[k.HandCell(p)] = s[from];
            s[from] = 0;
        }

        void Drop(Player p)
        {
            if (s[k.HandCell(p)] == 0) return;
            int at = s[k.AtCell(p)];
            do at = (at + 1) % k.Ring; while (at == k.StoreOf(Opponent(p)));
            s[k.AtCell(p)] = at;
            s[at]++;
            if (--s[k.HandCell(p)] > 0) return;
            if (at == k.StoreOf(p) && RowSeeds(s, k, p) > 0) { s[k.AgainCell] |= Bit(p); return; }
            if (!k.IsStore(at) && s[at] > 1) { Lift(p, at); return; }
            if (s[k.FirstCell] == 0) s[k.FirstCell] = Bit(p);
            if (!k.IsPitOf(at, p) || s[k.Opposite(at)] == 0) return;
            s[k.StoreOf(p)] += s[k.Opposite(at)] + 1;
            s[k.Opposite(at)] = 0;
            s[at] = 0;
        }
    }

    /// <summary>Whether a side has chosen its first pit and the other, who mustn't know which, has yet to.</summary>
    private static bool HasSecretPick(Board board) => KindOf(board) is { Together: true } k && board.GetCount(k.PickCell) != 0;

    public Board SeenBy(Board board, Player viewer)
    {
        if (viewer == Player.X || !IsValidBoard(board) || !HasSecretPick(board)) return board;
        var seen = board.Clone();
        seen.SetCount(KindOf(board).PickCell, 0);
        return seen;
    }

    // ── Songo ───────────────────────────────────────────────────────

    /// <summary>
    /// Songo: the pits <paramref name="seeds"/> seeds from <paramref name="pit"/> fall in, in order. Clockwise,
    /// never into a store or back where they came from; past one full round they go only along the enemy's row.
    /// </summary>
    private static List<int> SongoPath(Kind k, int pit, int seeds, Player p)
    {
        var path = new List<int>(seeds);
        int i = pit;
        while (path.Count < seeds)
        {
            i = (i + k.Ring - 1) % k.Ring;
            if (k.IsStore(i) || i == pit || path.Count >= 2 * k.Pits - 1 && k.IsPitOf(i, p)) continue;
            path.Add(i);
        }
        return path;
    }

    /// <summary>The last pit of your row in the direction of play, which 1 or 2 seeds may not normally leave.</summary>
    private static int SongoLastPit(Kind k, Player p) => k.FirstPit(p);

    private static List<int> SongoMoves(int[] s, Kind k, Player p, List<int> moves)
    {
        var them = Opponent(p);
        int Given(int m) => SongoPath(k, m, s[m], p).Count(c => k.IsPitOf(c, them));
        bool starving = RowSeeds(s, k, them) == 0;
        int last = SongoLastPit(k, p);
        if (moves.Count > 1 && s[last] is 1 or 2)
        {
            bool allowed = s[last] == 2 && (starving ? moves.All(m => Given(m) < 3) : SowSongo((int[])s.Clone(), k, last, p).Captured);
            if (!allowed) moves = moves.Where(m => m != last).ToList();
        }
        if (!starving || moves.Count < 2) return moves;
        // An empty row must be given seven seeds, or as many as can be.
        int target = Math.Min(7, moves.Max(Given));
        return moves.Where(m => Given(m) >= target).ToList();
    }

    private static SowOutcome SowSongo(int[] s, Kind k, int pit, Player player)
    {
        var them = Opponent(player);
        int seeds = s[pit], first = k.FirstPit(them) + k.Pits - 1; // the enemy pit the sowing reaches first
        s[pit] = 0;
        var path = SongoPath(k, pit, seeds, player);
        foreach (int c in path) s[c]++;

        int end = path[^1];
        bool captured = false;
        if (end == first && seeds >= 2 * k.Pits)
        {
            // 14, 21 or 28 seeds come to rest in the first pit: only the last seed is taken.
            s[end]--;
            s[k.StoreOf(player)]++;
            captured = true;
        }
        else if (k.IsPitOf(end, them) && end != first)
        {
            var run = new List<int>();
            for (int j = end; k.IsPitOf(j, them) && s[j] is >= 2 and <= 4; j++) run.Add(j);
            int taken = run.Sum(c => s[c]);
            if (taken > 0 && taken < RowSeeds(s, k, them)) // taking everything takes nothing
            {
                foreach (int c in run) s[c] = 0;
                s[k.StoreOf(player)] += taken;
                captured = true;
            }
        }

        // A lone seed in the last pit of their row is theirs; a side with nothing to sow ends the game,
        // and the other keeps what is on its own row.
        int lone = SongoLastPit(k, them);
        if (RowSeeds(s, k, them) == 1 && s[lone] == 1) { s[lone] = 0; s[k.StoreOf(them)]++; }
        if (RowSeeds(s, k, them) == 0) Sweep(s, k);
        return new SowOutcome(false, captured);
    }

    // ── Anywoli ─────────────────────────────────────────────────────

    /// <summary>
    /// Anywoli: a last seed in an occupied pit lifts it and sows on. A pit that comes to hold four on the way
    /// goes to the side whose row it is in; one filled to four by the last seed goes to the mover, wherever it
    /// is, and ends the turn. The last eight seeds go to the side that began.
    /// </summary>
    private static SowOutcome SowAnywoli(int[] s, Kind k, int pit, Player player)
    {
        int i = pit, seeds = s[pit];
        bool captured = false;
        s[pit] = 0;
        for (int laps = 0; seeds > 0; laps++)
        {
            for (; seeds > 0; seeds--)
            {
                do i = (i + 1) % k.Ring; while (k.IsStore(i));
                if (++s[i] != 4) continue;
                s[k.StoreOf(seeds == 1 ? player : k.SideOf(i))] += 4;
                s[i] = 0;
                captured |= seeds == 1;
            }
            if (s[i] <= 1 || laps > 200) break;
            seeds = s[i];
            s[i] = 0;
        }
        if (RowSeeds(s, k, Player.X) + RowSeeds(s, k, Player.O) <= AnywoliLast)
            for (int c = 0; c < k.Ring; c++)
                if (!k.IsStore(c)) { s[k.XStore] += s[c]; s[c] = 0; }
        return new SowOutcome(false, captured);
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
        if (k.Together && s[k.StartedCell] == 0) return false; // seeds are still in the hands
        if (k.Winning > 0 && Math.Max(s[k.XStore], s[k.OStore]) >= k.Winning) return true;
        return RowSeeds(s, k, Player.X) == 0 && RowSeeds(s, k, Player.O) == 0;
    }

    // ── Oware's endless cycles ──────────────────────────────────────

    /// <summary>
    /// Oware: when the same position comes round a third time (with few seeds left the game can
    /// cycle forever), each player takes the seeds on their own row and the totals decide. Songo ends the
    /// first time a position returns, and the seeds still on the board belong to nobody.
    /// </summary>
    public (GameResult Result, string Reason)? CheckHistory(IReadOnlyList<Board> positions, Player toMove)
    {
        if (positions.Count < 9 || KindOf(positions[^1]).Rules is not (Oware or Songo or Anywoli)) return null;
        var k = KindOf(positions[^1]);
        var now = Read(positions[^1]);
        if (Result(now, k) != GameResult.InProgress) return null;
        string key = string.Join(',', now);
        // The same side is to move every second position back.
        int seen = 0;
        for (int i = positions.Count - 1; i >= 0; i -= 2)
            if (string.Join(',', Read(positions[i])) == key) seen++;
        if (seen < (k.Rules == Songo ? 2 : 3)) return null;
        if (k.Rules == Songo)
        {
            int xs = now[k.XStore], os = now[k.OStore];
            return (xs > os ? GameResult.XWins : os > xs ? GameResult.OWins : GameResult.Draw,
                FormattableString.Invariant($"Repeated position: the seeds left on the board count for nobody, {xs} to {os}"));
        }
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
        int depth = k.Rules switch { Congkak => 6, Ohvalhu => 5, Toguz => 6, Songo => 7, Anywoli => 5, _ => 9 };

        int pick = difficulty switch
        {
            Difficulty.Medium or Difficulty.Hard when k.Together && s[k.StartedCell] == 0 && s[k.AgainCell] == 0
                => BestBy(moves, m => FirstPit(s, k, m, player, difficulty == Difficulty.Hard ? 4 : 1)),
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

    /// <summary>
    /// The worth of a first pit when both sides start together: over every pit the other side might
    /// choose, as what it did choose is a secret from the computer too.
    /// </summary>
    private static int FirstPit(int[] s, Kind k, int pit, Player me, int depth)
    {
        int sum = 0;
        var them = Opponent(me);
        for (int i = 0; i < k.Pits; i++)
        {
            int theirs = k.FirstPit(them) + i;
            var next = (int[])s.Clone();
            next[k.PickCell] = (me == Player.X ? pit : theirs) + 1;
            var outcome = Sow(next, k, me == Player.X ? theirs : pit, Player.O);
            sum += Search(next, k, outcome.ExtraTurn ? Player.O : Player.X, me, depth, int.MinValue + 1, int.MaxValue - 1);
        }
        return sum;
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
        if (k.Rules is not (Oware or Songo or Anywoli))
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
        if (k.Rules is Songo or Anywoli) return 4 * banked;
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
        if (PhaseOfStart(board, toMove) is { } start) return start;
        if (ExtraTurnFor(board) == toMove) return "Your last seed landed in your store, so you go again!";
        var k = KindOf(board);
        if (k.Winning == 0) return null;
        var s = Read(board);
        if (Result(s, k) != GameResult.InProgress) return null;
        if (k.Rules == Toguz)
        {
            int mine = s[k.TuzdykCell(toMove)] - 1;
            string tuzdyk = mine < 0 ? "" : FormattableString.Invariant($" Your tuzdyk is their pit {mine - k.FirstPit(Opponent(toMove)) + 1}.");
            return FormattableString.Invariant($"Banked: you {s[k.StoreOf(toMove)]}, them {s[k.StoreOf(Opponent(toMove))]}. {ToguzWinning} wins.{tuzdyk}");
        }
        if (RowSeeds(s, k, Opponent(toMove)) == 0) return "Your opponent has no seeds: you must sow into their row.";
        return FormattableString.Invariant($"Captured: you {s[k.StoreOf(toMove)]}, them {s[k.StoreOf(Opponent(toMove))]}. {k.Winning} wins.");
    }

    /// <summary>The start both sides of Congkak sow together, and Ohvalhu's rounds as they open.</summary>
    private static string? PhaseOfStart(Board board, Player toMove)
    {
        var k = KindOf(board);
        var s = Read(board);
        if (k.Together && s[k.StartedCell] == 0)
            return s[k.AgainCell] != 0
                ? FormattableString.Invariant($"Your last seed fell in your store: take another pit and keep sowing. Your opponent has {s[k.HandCell(Opponent(toMove))]} in hand.")
                : s[k.PickCell] == 0
                ? "Both sides sow together to start. Choose your first pit; your opponent won't see which."
                : "Your opponent has chosen a first pit in secret. Choose yours, and both are sown at once.";
        if (k.Rules != Ohvalhu || Result(s, k) != GameResult.InProgress) return null;
        int closed = System.Numerics.BitOperations.PopCount((uint)s[k.LeafCell]);
        bool fresh = Enumerable.Range(0, k.Ring).All(c => k.IsStore(c) || IsClosed(s, k, c) || s[c] == k.Seeds);
        if (!fresh) return null;
        return s[k.RoundCell] == 1 ? "Round 1: pick a pit to sow from."
            : FormattableString.Invariant($"Round {s[k.RoundCell]}: the pits are filled again, and {closed} {(closed == 1 ? "is" : "are")} closed with a leaf. You open.");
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
        if (k.Together && before.GetCount(k.StartedCell) == 0 && before.GetCount(k.AgainCell) == 0)
            return before.GetCount(k.PickCell) is var theirs and > 0 ? $"Pit {pit}, sown together with pit {theirs}" : "chooses a first pit in secret";
        return $"Pit {pit} ({seeds} seed{(seeds == 1 ? "" : "s")})";
    }
}
