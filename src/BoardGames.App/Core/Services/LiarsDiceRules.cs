using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Liar's Dice, the bluffing game for 2 to 6 (Perudo, Dudo, Pirate's Dice). Everyone shakes five dice
/// under a cup and looks only at their own. In turn each player bids on what lies under all the cups,
/// "at least four 3s", and every bid must go higher: more dice, or as many of a higher face. Or call the
/// last bid a lie. The cups come up: if there are at least that many, the caller loses a die; if not,
/// the bidder does. The loser starts the next round. Lose all your dice and you're out; the last player
/// with dice wins. With ones wild (the usual rule) a 1 counts as every face, and no one bids on 1s.
///
/// The board is a 10×10 grid. Row 0: the turn (<see cref="TurnCell"/>: owner = to act, count = the
/// <see cref="Phase"/>), the bid standing (<see cref="BidCell"/>: owner = bidder, count = quantity × 10 +
/// face), and after a call the caller (<see cref="CallCell"/>, count = how many there were) and the loser
/// (<see cref="LoserCell"/>). Row p (players 1–6): five dice (count = face; piece
/// <see cref="PieceType.Revealed"/> once the cups are lifted), the cup (<see cref="CupCol"/>, count =
/// dice left) and the player's last bid this round (<see cref="LastBidCol"/>). Rows 7–9 are the bid pad:
/// a column a face, and each cell's count is the quantity a click there bids (0 when it can't be bid).
///
/// Shaking is <c>from = <see cref="ShakeFrom"/> + a seed</c>, chosen in <see cref="GetActions"/> so replays
/// repeat it; calling is <see cref="LiarFrom"/>. A bid is a click on the pad (from −1).
/// </summary>
public sealed class LiarsDiceRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.LiarsDice;

    public const int Size = 10, DicePerPlayer = 5, CupCol = 5, LastBidCol = 6, PadRow = 7, PadRows = 3;
    public const int TurnCell = 0, BidCell = 1, CallCell = 2, LoserCell = 3;
    public const int ShakeFrom = 100_000, Seeds = 100_000, LiarFrom = 200_000;
    public static readonly int[] PlayerCounts = [2, 3, 4, 5, 6];
    public static readonly IReadOnlyList<string> Variants = ["Ones are wild", "No wild ones"];

    /// <summary>Where a round stands.</summary>
    public enum Phase { Shake = 0, Bidding = 1, Revealed = 2 }

    private readonly Random _random;

    public LiarsDiceRules() : this(new Random()) { }
    public LiarsDiceRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    private static int PlayersIn(Board board) => Math.Clamp(board.Players, 2, 6);
    public static bool OnesWild(Board board) => board.Variant != 1;

    // ── Cells ───────────────────────────────────────────────────────

    public static int DieCell(Player p, int k) => (int)p * Size + k;
    public static int CupCell(Player p) => (int)p * Size + CupCol;
    public static int LastBidCell(Player p) => (int)p * Size + LastBidCol;
    public static int PadCell(int row, int face) => (PadRow + row) * Size + face - 1;

    public static bool IsDieCell(int index) => index / Size is >= 1 and <= 6 && index % Size < DicePerPlayer;
    public static bool IsPadCell(int index) => index / Size >= PadRow && index / Size < PadRow + PadRows && index % Size < 6;
    public static int PadFace(int index) => index % Size + 1;

    // ── State ───────────────────────────────────────────────────────

    public static Player ToAct(Board board) => board[TurnCell];
    public static Phase PhaseOf(Board board) => (Phase)board.GetCount(TurnCell);
    public static int DiceLeft(Board board, Player p) => board.GetCount(CupCell(p));
    public static Player Bidder(Board board) => board[BidCell];
    public static (int Quantity, int Face) Bid(Board board) => Split(board.GetCount(BidCell));
    public static (int Quantity, int Face) LastBid(Board board, Player p) => Split(board.GetCount(LastBidCell(p)));
    public static int TotalDice(Board board) => Active(board).Sum(p => DiceLeft(board, p));

    private static (int, int) Split(int code) => (code / 10, code % 10);

    /// <summary>The players still in, in seat order.</summary>
    public static List<Player> Active(Board board) =>
        PlayerTurns.InPlay(PlayersIn(board)).Where(p => DiceLeft(board, p) > 0).ToList();

    /// <summary>The faces under player <paramref name="p"/>'s cup.</summary>
    public static List<int> DiceOf(Board board, Player p) =>
        Enumerable.Range(0, DicePerPlayer).Where(k => board.GetPiece(DieCell(p, k)) != PieceType.None)
            .Select(k => board.GetCount(DieCell(p, k))).ToList();

    /// <summary>Whether a die showing <paramref name="die"/> counts towards a bid on <paramref name="face"/>.</summary>
    public static bool Matches(int die, int face, bool onesWild) => die == face || onesWild && die == 1 && face != 1;

    /// <summary>The next player after <paramref name="p"/> who still has dice.</summary>
    private static Player NextActive(Board board, Player p)
    {
        int n = PlayersIn(board);
        var q = p;
        for (int i = 0; i < n; i++)
        {
            q = q.Next(n);
            if (DiceLeft(board, q) > 0) return q;
        }
        return Player.None;
    }

    /// <summary>The smallest quantity of <paramref name="face"/> that beats the bid standing (1 when there is none).</summary>
    public static int MinQuantity(Board board, int face)
    {
        if (Bidder(board) == Player.None) return 1;
        var (q, f) = Bid(board);
        return face > f ? q : q + 1;
    }

    public static bool CanBidFace(Board board, int face) => face is >= 1 and <= 6 && !(OnesWild(board) && face == 1);

    /// <summary>The quantity a click on a pad cell bids, or 0.</summary>
    public static int PadQuantity(Board board, int cell)
    {
        if (!IsPadCell(cell) || PhaseOf(board) != Phase.Bidding || ToAct(board) == Player.None) return 0;
        int face = PadFace(cell);
        if (!CanBidFace(board, face)) return 0;
        int q = MinQuantity(board, face) + cell / Size - PadRow;
        return q <= TotalDice(board) ? q : 0;
    }

    private static void RefreshPad(Board board)
    {
        for (int r = 0; r < PadRows; r++)
            for (int f = 1; f <= 6; f++)
            {
                int cell = PadCell(r, f), q = PadQuantity(board, cell);
                if (q > 0) Set(board, cell, Player.None, PieceType.Pawn, q);
                else board.UndoMove(cell);
            }
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (var p in PlayerTurns.InPlay(PlayersIn(board))) Set(board, CupCell(p), p, PieceType.King, DicePerPlayer);
        Set(board, TurnCell, Player.X, PieceType.Pawn, (int)Phase.Shake);
    }

    private static void Set(Board board, int cell, Player p, PieceType piece, int count)
    {
        board.MakeMove(cell, p, piece);
        board.SetCount(cell, count);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || ToAct(board) != Player.None) return GameResult.InProgress;
        var left = Active(board);
        return left.Count == 1 ? left[0].WinFor() : GameResult.InProgress;
    }

    private static bool CanAct(Board board, Player p) => IsValidBoard(board) && p != Player.None && ToAct(board) == p;

    /// <summary>When no bid can be higher, calling is all that is left. It must be listed, or the turn would go back to the bidder.</summary>
    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        !CanAct(board, player) ? [] : GetValidDestinations(board, -1, player).Count > 0 ? [-1] : [LiarFrom];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!CanAct(board, player)) return [];
        var phase = PhaseOf(board);
        if (IsShake(from)) return phase != Phase.Bidding ? [CupCell(player)] : [];
        if (from == LiarFrom) return phase == Phase.Bidding && Bidder(board) is var b && b != Player.None && b != player ? [BidCell] : [];
        if (from != -1) return [];
        if (phase != Phase.Bidding) return [CupCell(player)]; // the cup shakes (through its action)
        var pad = new List<int>();
        for (int r = 0; r < PadRows; r++)
            for (int f = 1; f <= 6; f++)
                if (PadQuantity(board, PadCell(r, f)) > 0) pad.Add(PadCell(r, f));
        return pad;
    }

    public static bool IsShake(int from) => from >= ShakeFrom && from < ShakeFrom + Seeds;

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to))
            throw new InvalidOperationException("That isn't a move open now.");
        if (IsShake(from)) { Shake(board, player, from - ShakeFrom); return; }
        if (from == LiarFrom) { Call(board, player); return; }
        if (!IsPadCell(to)) throw new InvalidOperationException("Shake with the cup's action.");
        int q = PadQuantity(board, to), face = PadFace(to);
        Set(board, BidCell, player, PieceType.Mark, q * 10 + face);
        Set(board, LastBidCell(player), player, PieceType.Mark, q * 10 + face);
        board.MakeMove(TurnCell, NextActive(board, player), PieceType.Pawn);
        RefreshPad(board);
    }

    /// <summary>Lifts the old round away and rolls every cup still in play from <paramref name="seed"/>.</summary>
    private static void Shake(Board board, Player starter, int seed)
    {
        foreach (int c in new[] { BidCell, CallCell, LoserCell }) board.UndoMove(c);
        var rng = new Random(seed);
        foreach (var p in PlayerTurns.InPlay(PlayersIn(board)))
        {
            board.UndoMove(LastBidCell(p));
            int left = DiceLeft(board, p);
            for (int k = 0; k < DicePerPlayer; k++)
                if (k < left) Set(board, DieCell(p, k), p, PieceType.Hit, rng.Next(1, 7));
                else board.UndoMove(DieCell(p, k));
        }
        Set(board, TurnCell, starter, PieceType.Pawn, (int)Phase.Bidding);
        RefreshPad(board);
    }

    /// <summary>How many dice under all the cups count towards a bid on <paramref name="face"/>.</summary>
    public static int CountAll(Board board, int face) =>
        Active(board).Sum(p => DiceOf(board, p).Count(d => Matches(d, face, OnesWild(board))));

    private static void Call(Board board, Player caller)
    {
        var (q, f) = Bid(board);
        var bidder = Bidder(board);
        int actual = CountAll(board, f);
        var loser = actual >= q ? caller : bidder;
        foreach (var p in Active(board))
            for (int k = 0; k < DicePerPlayer; k++)
                if (board.GetPiece(DieCell(p, k)) != PieceType.None) board.MakeMove(DieCell(p, k), p, PieceType.Revealed);
        Set(board, CallCell, caller, PieceType.Mark, actual);
        Set(board, LoserCell, loser, PieceType.Miss, 0);
        board.SetCount(CupCell(loser), DiceLeft(board, loser) - 1);
        if (DiceLeft(board, loser) == 0) board.MakeMove(CupCell(loser), loser, PieceType.None);
        var next = Active(board).Count <= 1 ? Player.None : DiceLeft(board, loser) > 0 ? loser : NextActive(board, loser);
        Set(board, TurnCell, next, next == Player.None ? PieceType.None : PieceType.Pawn, (int)Phase.Revealed);
        RefreshPad(board);
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int mine = DiceLeft(board, maximizer);
        int best = PlayerTurns.InPlay(PlayersIn(board)).Where(p => p != maximizer).Select(p => DiceLeft(board, p)).DefaultIfEmpty(0).Max();
        return mine - best;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Actions ─────────────────────────────────────────────────────

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!CanAct(board, player)) return [];
        if (PhaseOf(board) != Phase.Bidding)
            return [new GameAction(PhaseOf(board) == Phase.Shake ? "🎲 Shake the cups" : "🎲 Next round: shake", ShakeFrom + _random.Next(Seeds), CupCell(player), Primary: true, Cell: CupCell(player))];
        if (Bidder(board) == Player.None || Bidder(board) == player) return [];
        var (q, f) = Bid(board);
        return [new GameAction($"🤥 Liar! (not {Words(q, f)})", LiarFrom, BidCell, Primary: true)];
    }

    // ── Computer play ───────────────────────────────────────────────

    public static int Encode(int from, int to) => (from + 1) * 10000 + to;

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!CanAct(board, player)) return null;
        if (PhaseOf(board) != Phase.Bidding) return Encode(ShakeFrom + _random.Next(Seeds), CupCell(player));

        bool hasBid = Bidder(board) != Player.None;
        var options = new List<(int Cell, int Q, int F, double P)>();
        foreach (int cell in GetValidDestinations(board, -1, player))
        {
            int q = PadQuantity(board, cell), f = PadFace(cell);
            options.Add((cell, q, f, Chance(board, player, q, f, difficulty)));
        }

        double truth = hasBid ? Chance(board, player, Bid(board).Quantity, Bid(board).Face, difficulty) : 1;
        if (options.Count == 0) return Encode(LiarFrom, BidCell);

        if (difficulty == Difficulty.Easy)
        {
            if (hasBid && truth < 0.25 + 0.2 * _random.NextDouble()) return Encode(LiarFrom, BidCell);
            var fair = options.Where(o => o.P >= 0.35).ToList();
            var pick = fair.Count > 0 ? fair[_random.Next(fair.Count)] : options.MaxBy(o => o.P);
            return Encode(-1, pick.Cell);
        }

        var best = options.MaxBy(o => (Math.Round(o.P, 2), -o.Q, Own(board, player, o.F)));
        // Calling wins when the bid is false; raising is safe only as far as the raise is true.
        if (hasBid && 1 - truth > best.P) return Encode(LiarFrom, BidCell);

        if (difficulty == Difficulty.Hard)
        {
            // Bid what you hold, and not always the safest step: a little pressure, a little bluff.
            var strong = options.Where(o => o.P >= Math.Max(0.55, best.P - 0.15)).ToList();
            if (strong.Count > 1 && _random.NextDouble() < 0.35) best = strong[_random.Next(strong.Count)];
        }
        return Encode(-1, best.Cell);
    }

    private static int Own(Board board, Player p, int face) => DiceOf(board, p).Count(d => Matches(d, face, OnesWild(board)));

    /// <summary>
    /// How likely <paramref name="player"/> thinks it is that there are at least <paramref name="q"/> dice
    /// for <paramref name="face"/>, from their own dice and the odds for each hidden one. Hard also reads
    /// the other bids this round: someone who bid a face probably holds some of it.
    /// </summary>
    internal static double Chance(Board board, Player player, int q, int face, Difficulty difficulty)
    {
        bool wild = OnesWild(board);
        int need = q - Own(board, player, face);
        if (need <= 0) return 1;
        double basic = wild && face != 1 ? 1.0 / 3 : 1.0 / 6;
        var odds = new List<double>();
        foreach (var o in Active(board).Where(o => o != player))
        {
            int n = DiceLeft(board, o);
            int hint = 0;
            if (difficulty == Difficulty.Hard && LastBid(board, o) is var (lq, lf) && lq > 0 && lf == face) hint = 1;
            for (int k = 0; k < n; k++) odds.Add(k < hint ? basic + (1 - basic) * 0.6 : basic);
        }
        if (need > odds.Count) return 0;
        // The chance of each number of matches among the hidden dice.
        var dist = new double[odds.Count + 1];
        dist[0] = 1;
        for (int i = 0; i < odds.Count; i++)
            for (int k = i + 1; k >= 0; k--)
                dist[k] = dist[k] * (1 - odds[i]) + (k > 0 ? dist[k - 1] * odds[i] : 0);
        double p = 0;
        for (int k = need; k <= odds.Count; k++) p += dist[k];
        return p;
    }

    // ── Prompts and notation ────────────────────────────────────────

    private static readonly string[] Numbers = ["no", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve"];

    /// <summary>"three 4s", "one 6".</summary>
    public static string Words(int q, int f) => $"{(q < Numbers.Length ? Numbers[q] : q.ToString())} {f}{(q == 1 ? "" : "s")}";

    public string? DescribePhase(Board board, Player toMove) => DescribePhase(board, toMove, p => p.ToString());

    public string? DescribePhase(Board board, Player toMove, Func<Player, string> name)
    {
        if (!CanAct(board, toMove)) return null;
        string wild = OnesWild(board) ? " 1s are wild." : "";
        switch (PhaseOf(board))
        {
            case Phase.Shake:
                return $"Shake the cups to start. Everyone has {DicePerPlayer} dice.";
            case Phase.Revealed:
            {
                var (q, f) = Bid(board);
                var loser = board[LoserCell];
                return $"{name(board[CallCell])} called {name(Bidder(board))}'s {Words(q, f)}: there were {board.GetCount(CallCell)}. {name(loser)} {(DiceLeft(board, loser) == 0 ? "is out" : "loses a die")}. Shake for the next round.";
            }
        }
        int total = TotalDice(board);
        if (Bidder(board) == Player.None)
            return $"Open the bidding: click a bid on the pad, such as \"two 3s\". {total} dice are in play.{wild}";
        var (bq, bf) = Bid(board);
        return $"{name(Bidder(board))} bid {Words(bq, bf)}. Bid higher on the pad, or call Liar! {total} dice are in play.{wild}";
    }

    public string? DescribeResult(Board board, Func<Player, string> name) =>
        Active(board) is { Count: 1 } left ? $"{name(left[0])} is the last with dice ({DiceLeft(board, left[0])} left)." : null;

    /// <summary>"Shook the cups", "Bid three 4s", "Called liar: there were 2, X loses a die".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (IsShake(from)) return "Shook the cups";
        if (from == LiarFrom)
        {
            var loser = after[LoserCell];
            return $"Called liar on {Words(Bid(before).Quantity, Bid(before).Face)}: there were {after.GetCount(CallCell)}, {(loser == mover ? "lost a die" : $"{loser} loses a die")}";
        }
        if (from == -1 && IsPadCell(to)) { var (q, f) = Bid(after); return $"Bid {Words(q, f)}"; }
        return null;
    }
}
