using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Bao la Kiswahili, the East African mancala of Zanzibar and the Swahili coast, as Alex de Voogt
/// recorded it from Zanzibari masters. Four rows of eight pits; each player owns the two rows on their
/// side, sowing round them in a loop. X (South) moves first; O is North.
/// <list type="bullet">
/// <item>Start: 6 seeds in the nyumba (the house, 4th pit from the right of the inner row), 2 in each of
/// the two pits to its right, 22 in hand.</item>
/// <item>Namua phase, while seeds are in hand: put one into a non-empty pit of your inner row. If the
/// opponent's pit opposite holds seeds, take them (a capture) and sow them from a kichwa, an end pit of
/// your inner row. Otherwise (takasa) lift that pit and sow it either way; from a working nyumba only 2
/// seeds are lifted (the tax).</item>
/// <item>Mtaji phase: lift any pit of 2 or more and sow it either way. If the last seed lands in an
/// occupied inner pit facing seeds, it captures; a start of more than 15 seeds never captures.</item>
/// <item>Captures are compulsory. A sowing ending in an occupied pit is lifted and sown on (relay); in an
/// empty pit, the turn ends. Captured seeds go in from the kichwa nearest a capture in the end two pits
/// (kimbi), else, the first time in a namua turn, from the kichwa the player picks, else from the kichwa
/// that keeps the direction. A takasa turn never captures.</item>
/// <item>The nyumba keeps its powers until it is sown in full or captured: a takasa sowing stops there,
/// and a capturing one may stop there or go on (safari).</item>
/// <item>A player with no seeds in their inner row, or no move, loses. 300 turns without a result is a
/// draw (the traditional game has none; this keeps an endless game from running on).</item>
/// </list>
///
/// Board cells: an 8×8 grid. Rows 0–3 are the pits: North's outer and inner rows, then South's inner
/// and outer rows. Row 4 keeps each side's seeds in hand (cells 32 and 33) and the turn's state: what
/// choice is waiting (the sowing direction, the kichwa, or whether to go on from the nyumba), the pit
/// and direction in play, seeds carried, whose turn, the nyumbas' powers, the turn count.
/// </summary>
public sealed class BaoRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IGameActions, IMoveNotation
{
    public GameType Type => GameType.Bao;

    public const int Size = 8;
    public const int HandX = 32, HandO = 33;
    private const int PendingCell = 34, PitCell = 35, DirCell = 36, CarryCell = 37, TurnCell = 38, HouseCell = 39, MtajiCell = 40, TurnsCell = 41;
    public const int SafariFrom = 200_000, StopFrom = 200_001;
    public const int Nyumba = 3, DrawAfter = 300, SowCap = 2000;

    private enum Wait { None, Direction, Kichwa, Safari }

    private readonly Random _random;

    public BaoRules() : this(new Random()) { }
    public BaoRules(Random random) => _random = random;

    /// <summary>The sowing has stopped for the player's choice: a direction, a kichwa, or whether to go on from the nyumba. Each comes at most once a turn.</summary>
    public static bool MidTurn(Board board) => board.GetCount(PendingCell) != (int)Wait.None;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    // ── Pits ────────────────────────────────────────────────────────
    // Each player's 16 pits as a loop, counterclockwise from the right kichwa: 0–7 the inner row from
    // right to left (as the player sees it), 8–15 the outer row from left to right. +1 is
    // counterclockwise. The pit opposite inner pit k is the opponent's inner pit 7 - k.

    public static int CellOf(int p, int k) => p == 0
        ? (k < 8 ? 2 * Size + 7 - k : 3 * Size + k - 8)
        : (k < 8 ? 1 * Size + k : 0 * Size + 15 - k);

    /// <summary>Which player's pit, and where in their loop, <paramref name="cell"/> is; null for any other cell.</summary>
    public static (int Player, int K)? PitOf(int cell)
    {
        if (cell < 0 || cell >= 4 * Size) return null;
        int r = cell / Size, c = cell % Size;
        return r switch
        {
            2 => (0, 7 - c),
            3 => (0, c + 8),
            1 => (1, c),
            _ => (1, 15 - c),
        };
    }

    private static Player PlayerOf(int p) => p == 0 ? Player.X : Player.O;
    private static int IndexOf(Player p) => p == Player.X ? 0 : 1;

    // ── State ───────────────────────────────────────────────────────

    private sealed class State
    {
        public int[] Pits = new int[32]; // player * 16 + k
        public int[] Hand = new int[2];
        public bool[] House = [true, true];
        public int Mover, Pit, Dir, Carry, Turns, Sown;
        public bool Mtaji;
        public Wait Waiting;

        public int this[int p, int k] { get => Pits[p * 16 + k]; set => Pits[p * 16 + k] = value; }

        public State Clone()
        {
            var s = (State)MemberwiseClone();
            s.Pits = (int[])Pits.Clone();
            s.Hand = (int[])Hand.Clone();
            s.House = (bool[])House.Clone();
            return s;
        }
    }

    private static State Read(Board board)
    {
        var s = new State();
        for (int p = 0; p < 2; p++)
            for (int k = 0; k < 16; k++) s[p, k] = board.GetCount(CellOf(p, k));
        s.Hand[0] = board.GetCount(HandX);
        s.Hand[1] = board.GetCount(HandO);
        s.Waiting = (Wait)board.GetCount(PendingCell);
        s.Pit = board.GetCount(PitCell);
        s.Dir = board.GetCount(DirCell) switch { 1 => 1, 2 => -1, _ => 0 };
        s.Carry = board.GetCount(CarryCell);
        s.Mover = board.GetCount(TurnCell);
        int houses = board.GetCount(HouseCell);
        s.House = [(houses & 1) != 0, (houses & 2) != 0];
        s.Mtaji = board.GetCount(MtajiCell) == 1;
        s.Turns = board.GetCount(TurnsCell);
        return s;
    }

    private static void Write(Board board, State s)
    {
        void Set(int cell, Player owner, int n)
        {
            if (board[cell] != Player.None) board.UndoMove(cell);
            board.SetCount(cell, n);
            if (n > 0) board.MakeMove(cell, owner, PieceType.Mark);
        }
        for (int p = 0; p < 2; p++)
            for (int k = 0; k < 16; k++) Set(CellOf(p, k), PlayerOf(p), s[p, k]);
        Set(HandX, Player.X, s.Hand[0]);
        Set(HandO, Player.O, s.Hand[1]);
        board.SetCount(PendingCell, (int)s.Waiting);
        board.SetCount(PitCell, s.Pit);
        board.SetCount(DirCell, s.Dir switch { 1 => 1, -1 => 2, _ => 0 });
        board.SetCount(CarryCell, s.Carry);
        board.SetCount(TurnCell, s.Mover);
        board.SetCount(HouseCell, (s.House[0] ? 1 : 0) | (s.House[1] ? 2 : 0));
        board.SetCount(MtajiCell, s.Mtaji ? 1 : 0);
        board.SetCount(TurnsCell, s.Turns);
    }

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        var s = new State();
        for (int p = 0; p < 2; p++)
        {
            s[p, Nyumba] = 6;
            s[p, Nyumba - 1] = 2;
            s[p, Nyumba - 2] = 2;
            s.Hand[p] = 22;
        }
        Write(board, s);
    }

    public static Player ToMove(Board board) => board.GetCount(TurnCell) == 1 ? Player.O : Player.X;

    // ── Turn mechanics ──────────────────────────────────────────────

    private static int Wrap(int k) => ((k % 16) + 16) % 16;

    /// <summary>A start of a turn: a seed into inner pit K (namua), or pit K sown in direction Dir (mtaji).</summary>
    private readonly record struct Start(int K, int Dir);

    private static bool Namua(State s) => s.Hand[s.Mover] > 0;

    private static List<Start> Starts(State s)
    {
        int p = s.Mover, o = 1 - p;
        var list = new List<Start>();
        if (Namua(s))
        {
            for (int k = 0; k < 8; k++) if (s[p, k] > 0) list.Add(new Start(k, 0));
            var captures = list.Where(st => s[o, 7 - st.K] > 0).ToList();
            return captures.Count > 0 ? captures : list;
        }
        for (int k = 0; k < 16; k++)
            if (s[p, k] >= 2) { list.Add(new Start(k, 1)); list.Add(new Start(k, -1)); }
        var capturing = list.Where(st => FirstSowingCaptures(s, st)).ToList();
        if (capturing.Count > 0) return capturing;
        var inner = list.Where(st => st.K < 8).ToList();
        return inner.Count > 0 ? inner : list;
    }

    private static bool FirstSowingCaptures(State s, Start st)
    {
        int p = s.Mover, o = 1 - p, n = s[p, st.K];
        if (n > 15) return false;
        int last = Wrap(st.K + st.Dir * n);
        return last < 8 && s[p, last] > 0 && s[o, 7 - last] > 0;
    }

    private static void Begin(State s, Start st)
    {
        int p = s.Mover;
        s.Sown = 0;
        if (Namua(s))
        {
            s.Hand[p]--;
            s[p, st.K]++;
            if (s[1 - p, 7 - st.K] > 0) { s.Mtaji = true; s.Dir = 0; Capture(s, st.K); }
            else { s.Mtaji = false; s.Pit = st.K; s.Waiting = Wait.Direction; }
            return;
        }
        bool captures = FirstSowingCaptures(s, st);
        int n = s[p, st.K];
        s[p, st.K] = 0;
        if (st.K == Nyumba) s.House[p] = false;
        s.Dir = st.Dir;
        s.Mtaji = captures;
        int last = Sow(s, Wrap(st.K + st.Dir), n);
        if (captures) Capture(s, last); else Carry(s, last);
    }

    /// <summary>Sows <paramref name="n"/> seeds one per pit from <paramref name="from"/> in the turn's direction; returns the last pit.</summary>
    private static int Sow(State s, int from, int n)
    {
        int k = from;
        for (int i = 0; i < n; i++, k = Wrap(k + s.Dir)) s[s.Mover, k]++;
        s.Sown += n;
        return Wrap(k - s.Dir);
    }

    private static void Capture(State s, int k)
    {
        int p = s.Mover, o = 1 - p, opposite = 7 - k;
        s.Carry = s[o, opposite];
        s[o, opposite] = 0;
        if (opposite == Nyumba) s.House[o] = false;
        if (k <= 1) FromKichwa(s, 0, 1);
        else if (k >= 6) FromKichwa(s, 7, -1);
        else if (s.Dir != 0) FromKichwa(s, s.Dir == 1 ? 0 : 7, s.Dir);
        else s.Waiting = Wait.Kichwa;
    }

    private static void FromKichwa(State s, int kichwa, int dir)
    {
        s.Dir = dir;
        int n = s.Carry;
        s.Carry = 0;
        s.Waiting = Wait.None;
        Carry(s, Sow(s, kichwa, n));
    }

    /// <summary>After a sowing ends in pit <paramref name="k"/>: capture, relay, stop in the nyumba, or end the turn.</summary>
    private static void Carry(State s, int k)
    {
        int p = s.Mover, o = 1 - p;
        while (true)
        {
            if (s.Sown > SowCap || s[p, k] <= 1) { End(s); return; }
            if (s.Mtaji && k < 8 && s[o, 7 - k] > 0) { Capture(s, k); return; }
            if (k == Nyumba && s.House[p])
            {
                if (!s.Mtaji) { End(s); return; }
                s.Pit = k;
                s.Waiting = Wait.Safari;
                return;
            }
            int n = s[p, k];
            s[p, k] = 0;
            k = Sow(s, Wrap(k + s.Dir), n);
        }
    }

    private static void End(State s)
    {
        for (int p = 0; p < 2; p++) if (s[p, Nyumba] == 0) s.House[p] = false;
        s.Waiting = Wait.None;
        s.Carry = 0;
        s.Dir = 0;
        s.Mtaji = false;
        s.Mover = 1 - s.Mover;
        s.Turns++;
    }

    /// <summary>The namua takasa direction: lift the pit (only 2 from a working nyumba) and sow.</summary>
    private static void ChooseDirection(State s, int dir)
    {
        int p = s.Mover, k = s.Pit;
        bool tax = k == Nyumba && s.House[p];
        int n = tax ? 2 : s[p, k];
        s[p, k] -= n;
        s.Dir = dir;
        s.Waiting = Wait.None;
        Carry(s, Sow(s, Wrap(k + dir), n));
    }

    private static void Safari(State s, bool go)
    {
        int p = s.Mover;
        s.Waiting = Wait.None;
        if (!go) { End(s); return; }
        s.House[p] = false;
        int n = s[p, Nyumba];
        s[p, Nyumba] = 0;
        Carry(s, Sow(s, Wrap(Nyumba + s.Dir), n));
    }

    // ── Results ─────────────────────────────────────────────────────

    private static bool Lost(State s, int p)
    {
        bool innerEmpty = true;
        for (int k = 0; k < 8; k++) if (s[p, k] > 0) innerEmpty = false;
        if (innerEmpty) return true;
        if (s.Mover != p) return false;
        return Starts(s).Count == 0;
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        var s = Read(board);
        if (s.Waiting != Wait.None) return GameResult.InProgress;
        if (Lost(s, s.Mover)) return s.Mover == 0 ? GameResult.OWins : GameResult.XWins;
        if (Lost(s, 1 - s.Mover)) return s.Mover == 0 ? GameResult.XWins : GameResult.OWins;
        return s.Turns >= DrawAfter ? GameResult.Draw : GameResult.InProgress;
    }

    // ── Moves on the board ──────────────────────────────────────────

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || ToMove(board) != player || CheckResult(board) != GameResult.InProgress) return [];
        var s = Read(board);
        return s.Waiting switch
        {
            Wait.Direction or Wait.Kichwa => [-1],
            Wait.Safari => [],
            _ when Namua(s) => [player == Player.X ? HandX : HandO],
            _ => Starts(s).Select(st => CellOf(s.Mover, st.K)).Distinct().ToList(),
        };
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board) || ToMove(board) != player) return [];
        var s = Read(board);
        int p = s.Mover;
        if (from is SafariFrom or StopFrom) return s.Waiting == Wait.Safari ? [0] : [];
        if (s.Waiting == Wait.Direction && from == -1) return [CellOf(p, Wrap(s.Pit + 1)), CellOf(p, Wrap(s.Pit - 1))];
        if (s.Waiting == Wait.Kichwa && from == -1) return [CellOf(p, 0), CellOf(p, 7)];
        if (s.Waiting != Wait.None || CheckResult(board) != GameResult.InProgress) return [];
        var starts = Starts(s);
        if (Namua(s))
            return from == (player == Player.X ? HandX : HandO) ? starts.Select(st => CellOf(p, st.K)).ToList() : [];
        if (PitOf(from) is not { } pit || pit.Player != p) return [];
        return starts.Where(st => st.K == pit.K).Select(st => CellOf(p, Wrap(st.K + st.Dir))).ToList();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        var s = Read(board);
        int p = s.Mover;
        if (from is SafariFrom or StopFrom) Safari(s, from == SafariFrom);
        else if (s.Waiting == Wait.Direction) ChooseDirection(s, to == CellOf(p, Wrap(s.Pit + 1)) ? 1 : -1);
        else if (s.Waiting == Wait.Kichwa) FromKichwa(s, to == CellOf(p, 0) ? 0 : 7, to == CellOf(p, 0) ? 1 : -1);
        else if (Namua(s)) Begin(s, new Start(PitOf(to)!.Value.K, 0));
        else
        {
            int k = PitOf(from)!.Value.K;
            Begin(s, new Start(k, PitOf(to)!.Value.K == Wrap(k + 1) ? 1 : -1));
        }
        Write(board, s);
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!IsValidBoard(board) || ToMove(board) != player || Read(board).Waiting != Wait.Safari) return [];
        return [new GameAction("Sow on (safari)", SafariFrom, 0), new GameAction("Stop in the nyumba", StopFrom, 0)];
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => IsValidBoard(board) ? Evaluate(Read(board), IndexOf(maximizer)) : 0;
    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Prompts and notation ────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || ToMove(board) != toMove) return null;
        var s = Read(board);
        return s.Waiting switch
        {
            Wait.Direction => s.Pit == Nyumba && s.House[s.Mover]
                ? "No capture: your nyumba pays its tax. Click the pit beside it to sow 2 seeds that way."
                : "No capture: click the pit next to it on the side you want to sow towards.",
            Wait.Kichwa => $"You captured {Counted.Of(s.Carry, "seed")}: click a kichwa (an end pit of your inner row) to sow them from.",
            Wait.Safari => "Your sowing reached your nyumba: sow on from it (safari) or stop there?",
            _ when Namua(s) => $"Namua: {Counted.Of(s.Hand[s.Mover], "seed")} in hand. Put one into an occupied pit of your inner row; a pit facing seeds captures (and must, if one can).",
            _ => "Mtaji: lift a pit of 2 or more and sow it: pick the pit, then the pit next to it in the direction to go. Captures come first.",
        };
    }

    /// <summary>A pit as a–h from South's left, 1–4 from South's outer row: "e2" is South's nyumba.</summary>
    public static string PitName(int cell) => $"{(char)('a' + cell % Size)}{4 - cell / Size}";

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from == SafariFrom) return "Safari: sows on from the nyumba";
        if (from == StopFrom) return "Stops in the nyumba";
        var s = Read(before);
        if (s.Waiting == Wait.Direction) return $"Sows towards {PitName(to)}";
        if (s.Waiting == Wait.Kichwa) return $"Sows the capture from {PitName(to)}";
        if (from is HandX or HandO) return $"Seed into {PitName(to)}";
        return PitOf(from) is null ? null : $"{PitName(from)} sown towards {PitName(to)}";
    }

    // ── Computer player ─────────────────────────────────────────────

    /// <summary>
    /// Every way to finish the current turn: its first step on the board (as an encoded move) and the
    /// position after it.
    /// </summary>
    private static IEnumerable<(int Move, State After)> Continuations(State s)
    {
        int p = s.Mover;
        IEnumerable<(int Move, State Next)> Steps()
        {
            switch (s.Waiting)
            {
                case Wait.Direction:
                    foreach (int dir in new[] { 1, -1 })
                    {
                        var n = s.Clone(); ChooseDirection(n, dir);
                        yield return (Encode(-1, CellOf(p, Wrap(s.Pit + dir))), n);
                    }
                    break;
                case Wait.Kichwa:
                    foreach (var (k, dir) in new[] { (0, 1), (7, -1) })
                    {
                        var n = s.Clone(); FromKichwa(n, k, dir);
                        yield return (Encode(-1, CellOf(p, k)), n);
                    }
                    break;
                case Wait.Safari:
                    foreach (bool go in new[] { true, false })
                    {
                        var n = s.Clone(); Safari(n, go);
                        yield return (Encode(go ? SafariFrom : StopFrom, 0), n);
                    }
                    break;
                default:
                    foreach (var st in Starts(s))
                    {
                        var n = s.Clone(); Begin(n, st);
                        int from = Namua(s) ? (p == 0 ? HandX : HandO) : CellOf(p, st.K);
                        int to = Namua(s) ? CellOf(p, st.K) : CellOf(p, Wrap(st.K + st.Dir));
                        yield return (Encode(from, to), n);
                    }
                    break;
            }
        }
        foreach (var (move, next) in Steps())
        {
            if (next.Waiting == Wait.None) { yield return (move, next); continue; }
            foreach (var (_, after) in Continuations(next)) yield return (move, after);
        }
    }

    private static int Encode(int from, int to) => (from + 1) * 10000 + to;

    private const int Win = 1_000_000;

    private static int Evaluate(State s, int me)
    {
        int them = 1 - me;
        if (Lost(s, them)) return Win;
        if (Lost(s, me)) return -Win;
        int score = 0;
        foreach (var (p, sign) in new[] { (me, 1), (them, -1) })
        {
            int seeds = s.Hand[p], inner = 0, threats = 0;
            for (int k = 0; k < 16; k++) seeds += s[p, k];
            for (int k = 0; k < 8; k++)
            {
                inner += s[p, k];
                if (s[p, k] > 0 && s[1 - p, 7 - k] > 0) threats++; // markers: pits that can capture
            }
            score += sign * (seeds * 10 + inner * 2 + threats * 3 + (s.House[p] ? 15 : 0));
        }
        return score;
    }

    private static int Negamax(State s, int depth, int alpha, int beta, ref int budget)
    {
        int me = s.Mover;
        if (Lost(s, me)) return -Win - depth;
        if (Lost(s, 1 - me)) return Win + depth;
        if (s.Turns >= DrawAfter) return 0;
        if (depth == 0 || budget <= 0) return Evaluate(s, me);
        var children = Continuations(s).Select(c => c.After).ToList();
        budget -= children.Count;
        children.Sort((a, b) => Evaluate(a, me).CompareTo(Evaluate(b, me)) * -1);
        int best = int.MinValue + 1;
        foreach (var child in children)
        {
            int v = -Negamax(child, depth - 1, -beta, -alpha, ref budget);
            if (v > best) best = v;
            if (v > alpha) alpha = v;
            if (alpha >= beta) break;
        }
        return best;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board) || ToMove(board) != player || CheckResult(board) != GameResult.InProgress) return null;
        var s = Read(board);
        var options = Continuations(s).ToList();
        if (options.Count == 0) return null;
        var (depth, slack) = difficulty switch { Difficulty.Easy => (1, 60), Difficulty.Medium => (3, 10), _ => (5, 0) };
        int budget = difficulty == Difficulty.Hard ? 400_000 : 40_000;
        var scored = new List<(int Move, int Value)>();
        foreach (var o in options) scored.Add((o.Move, -Negamax(o.After, depth - 1, -Win * 2, Win * 2, ref budget)));
        int best = scored.Max(x => x.Value);
        var near = scored.Where(x => x.Value >= best - slack).Select(x => x.Move).Distinct().ToList();
        return near[_random.Next(near.Count)];
    }
}
