using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Farkle, the push-your-luck dice game for 2 to 4 (also Ten Thousand, Zilch, Greed and Dix Mille).
/// Roll six dice and set aside at least one scoring die; then roll the rest to add more, or bank the
/// turn's points. Roll nothing that scores and you farkle, losing everything this turn. Set aside all
/// six and you have hot dice: roll all six again and keep going. Reach the target (10,000, or 5,000
/// for the short game) and everyone else gets one last turn to beat you.
///
/// Scoring, only from dice set aside together from one roll: a 1 is 100 and a 5 is 50; three of a kind
/// is 100 times the face (three 1s are 1,000), and each die more of the kind doubles it; a straight
/// 1–6 is 1,500 and three pairs 1,000.
///
/// The board is an 8×8 grid. Row 0: the six dice (count = face, plus <see cref="PickedFlag"/> while
/// picked this roll and <see cref="AsideFlag"/> once set aside earlier in the turn), the cup
/// (<see cref="CupCell"/>: owner = the player to act, count = 0 to roll all six, 1 after a roll) and the
/// turn's points (<see cref="TurnCell"/>). Player p's score is the count of cell p × 8. Cell
/// <see cref="FarkleCell"/> remembers the last farkle (owner and points lost) until the next roll, and
/// <see cref="TriggerCell"/> who reached the target first.
///
/// A roll is <c>from = <see cref="RollFrom"/> + the six faces (base 6)</c>, chosen in
/// <see cref="GetActions"/> so replays repeat it; set-aside dice ignore theirs. Banking is
/// <see cref="BankFrom"/>; the computer picks all its dice at once with <see cref="PickFrom"/> + a mask.
/// </summary>
public sealed class FarkleRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.Farkle;

    public const int Size = 8, Dice = 6, CupCell = 6, TurnCell = 7, FarkleCell = 40, TriggerCell = 41;
    public const int PickedFlag = 10, AsideFlag = 20;
    public const int RollFrom = 100_000, BankFrom = 200_000, PickFrom = 210_000;
    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly IReadOnlyList<string> Variants = ["Game to 10,000", "Game to 5,000"];

    private readonly Random _random;

    public FarkleRules() : this(new Random()) { }
    public FarkleRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    private static int PlayersIn(Board board) => Math.Clamp(board.Players, 2, 4);

    public static int Target(Board board) => board.Variant == 1 ? 5000 : 10000;

    // ── Scoring ─────────────────────────────────────────────────────

    /// <summary>How many of each face (index 1–6).</summary>
    public static int[] Counts(IEnumerable<int> dice)
    {
        var c = new int[7];
        foreach (var d in dice) c[d]++;
        return c;
    }

    /// <summary>What a set of dice set aside together scores, or 0 if any of them doesn't score.</summary>
    public static int Score(int[] c)
    {
        int n = c.Sum();
        if (n == 0) return 0;
        int best = 0;
        if (n == 6 && Enumerable.Range(1, 6).All(f => c[f] == 1)) best = 1500;
        if (n == 6 && Enumerable.Range(1, 6).Count(f => c[f] == 2) == 3) best = Math.Max(best, 1000);
        int sum = 0;
        bool allScore = true;
        for (int f = 1; f <= 6; f++)
        {
            int k = c[f];
            if (k >= 3) sum += (f == 1 ? 1000 : f * 100) << (k - 3);
            else if (f == 1) sum += 100 * k;
            else if (f == 5) sum += 50 * k;
            else if (k > 0) allScore = false;
        }
        return allScore ? Math.Max(best, sum) : best;
    }

    /// <summary>Whether a roll of these dice has anything that scores.</summary>
    public static bool HasScore(int[] c)
    {
        if (c[1] > 0 || c[5] > 0) return true;
        for (int f = 2; f <= 6; f++) if (c[f] >= 3) return true;
        return Score(c) > 0;
    }

    // ── State ───────────────────────────────────────────────────────

    public static Player ToAct(Board board) => board[CupCell];
    public static bool HasRolled(Board board) => board.GetCount(CupCell) == 1;
    public static int TurnPoints(Board board) => board.GetCount(TurnCell);
    public static int ScoreOf(Board board, Player p) => board.GetCount((int)p * Size);
    public static Player Trigger(Board board) => board[TriggerCell];

    public static bool Showing(Board board, int die) => board.GetPiece(die) != PieceType.None;
    public static int Face(Board board, int die) => board.GetCount(die) % PickedFlag;
    public static bool IsPicked(Board board, int die) => Showing(board, die) && board.GetCount(die) / PickedFlag == 1;
    public static bool IsAside(Board board, int die) => Showing(board, die) && board.GetCount(die) >= AsideFlag;
    public static bool IsFree(Board board, int die) => Showing(board, die) && !IsAside(board, die);

    private static IEnumerable<int> Picked(Board board) => Enumerable.Range(0, Dice).Where(d => IsPicked(board, d));
    private static int PickedMask(Board board) => Picked(board).Sum(d => 1 << d);

    /// <summary>What the dice picked now would add, or 0 when they don't all score.</summary>
    public static int PickedScore(Board board) => Score(Counts(Picked(board).Select(d => Face(board, d))));

    /// <summary>The faces of the dice free to pick (rolled, not set aside), as counts.</summary>
    private static int[] FreeCounts(Board board) => Counts(Enumerable.Range(0, Dice).Where(d => IsFree(board, d)).Select(d => Face(board, d)));

    /// <summary>Dice left to roll after setting aside what is picked: six again for hot dice.</summary>
    public static int DiceToRoll(Board board)
    {
        int left = Enumerable.Range(0, Dice).Count(d => IsFree(board, d) && !IsPicked(board, d));
        return left == 0 ? Dice : left;
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (var p in PlayerTurns.InPlay(PlayersIn(board))) Set(board, (int)p * Size, p, PieceType.King, 0);
        Set(board, CupCell, Player.X, PieceType.Pawn, 0);
    }

    private static void Set(Board board, int cell, Player p, PieceType piece, int count)
    {
        board.MakeMove(cell, p, piece);
        board.SetCount(cell, count);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || ToAct(board) != Player.None) return GameResult.InProgress;
        var players = PlayerTurns.InPlay(PlayersIn(board));
        int best = players.Max(p => ScoreOf(board, p));
        var top = players.Where(p => ScoreOf(board, p) == best).ToList();
        return top.Count == 1 ? top[0].WinFor() : GameResult.Draw;
    }

    private static bool CanAct(Board board, Player p) => IsValidBoard(board) && p != Player.None && ToAct(board) == p;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => CanAct(board, player) ? [-1] : [];

    /// <summary>A roll or bank is a click on the cup; after a roll, the free dice can be picked or put back.</summary>
    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!CanAct(board, player)) return [];
        bool rolled = HasRolled(board);
        if (IsRoll(from)) return !rolled || PickedScore(board) > 0 ? [CupCell] : [];
        if (from == BankFrom) return rolled && PickedScore(board) > 0 ? [CupCell] : [];
        if (IsPick(from)) return rolled ? [CupCell] : [];
        if (from != -1) return [];
        if (!rolled) return [CupCell]; // the cup rolls (through its action)
        var cells = Enumerable.Range(0, Dice).Where(d => IsFree(board, d)).ToList();
        if (PickedScore(board) > 0) cells.Add(CupCell);
        return cells;
    }

    public static bool IsRoll(int from) => from >= RollFrom && from < RollFrom + 46656;
    public static bool IsPick(int from) => from >= PickFrom && from < PickFrom + 64;

    public static int RollCode(IReadOnlyList<int> faces) =>
        RollFrom + Enumerable.Range(0, Dice).Sum(k => (faces[k] - 1) * (int)Math.Pow(6, k));

    public static int[] FacesOf(int rollFrom)
    {
        int code = rollFrom - RollFrom;
        var faces = new int[Dice];
        for (int k = 0; k < Dice; k++, code /= 6) faces[k] = code % 6 + 1;
        return faces;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to))
            throw new InvalidOperationException("That isn't a move open now.");
        if (IsRoll(from)) { Roll(board, player, FacesOf(from)); return; }
        if (from == BankFrom) { Bank(board, player); return; }
        if (IsPick(from))
        {
            for (int d = 0; d < Dice; d++)
                if (IsFree(board, d)) SetPicked(board, d, ((from - PickFrom) & 1 << d) != 0);
            return;
        }
        if (to == CupCell) throw new InvalidOperationException("Roll or bank with the cup's actions.");
        SetPicked(board, to, !IsPicked(board, to));
    }

    private static void SetPicked(Board board, int die, bool picked) =>
        board.SetCount(die, Face(board, die) + (picked ? PickedFlag : 0));

    private static void Roll(Board board, Player p, int[] faces)
    {
        board.UndoMove(FarkleCell);
        int points = TurnPoints(board);
        bool fresh = !HasRolled(board);
        if (fresh) points = 0;
        else
        {
            points += PickedScore(board);
            foreach (int d in Picked(board).ToList()) board.SetCount(d, Face(board, d) + AsideFlag);
            if (Enumerable.Range(0, Dice).All(d => IsAside(board, d))) fresh = true; // hot dice
        }
        for (int d = 0; d < Dice; d++)
            if (fresh || !IsAside(board, d)) Set(board, d, p, PieceType.Hit, faces[d]);
        Set(board, TurnCell, p, PieceType.Queen, points);
        board.SetCount(CupCell, 1);
        if (!HasScore(FreeCounts(board)))
        {
            // Farkle: the turn's points are lost. The dice stay showing until the next roll.
            Set(board, FarkleCell, p, PieceType.Miss, points);
            PassTurn(board, p);
        }
    }

    private static void Bank(Board board, Player p)
    {
        int total = ScoreOf(board, p) + TurnPoints(board) + PickedScore(board);
        board.SetCount((int)p * Size, total);
        if (Trigger(board) == Player.None && total >= Target(board)) Set(board, TriggerCell, p, PieceType.Mark, 0);
        for (int d = 0; d < Dice; d++) board.UndoMove(d);
        PassTurn(board, p);
    }

    private static void PassTurn(Board board, Player p)
    {
        board.UndoMove(TurnCell);
        var next = p.Next(PlayersIn(board));
        if (Trigger(board) != Player.None && next == Trigger(board))
            Set(board, CupCell, Player.None, PieceType.None, 0); // everyone has had a last turn
        else
            Set(board, CupCell, next, PieceType.Pawn, 0);
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int mine = ScoreOf(board, maximizer);
        int best = PlayerTurns.InPlay(PlayersIn(board)).Where(p => p != maximizer).Select(p => ScoreOf(board, p)).DefaultIfEmpty(0).Max();
        return mine - best;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Actions ─────────────────────────────────────────────────────

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!CanAct(board, player)) return [];
        var faces = Enumerable.Range(0, Dice).Select(_ => _random.Next(1, 7)).ToArray();
        if (!HasRolled(board)) return [new GameAction("🎲 Roll six dice", RollCode(faces), CupCell, Primary: true, Cell: CupCell)];
        int picked = PickedScore(board);
        if (picked == 0) return [];
        int turn = TurnPoints(board) + picked, left = DiceToRoll(board);
        bool hot = Enumerable.Range(0, Dice).All(d => IsAside(board, d) || IsPicked(board, d));
        return
        [
            new GameAction($"🏦 Bank {turn:N0}", BankFrom, CupCell, Primary: true), // only the button banks: a click on the cup rolls
            new GameAction(hot ? $"🔥 Hot dice! Roll all six" : $"🎲 Roll {left} {(left == 1 ? "die" : "dice")}", RollCode(faces), CupCell, Cell: CupCell),
        ];
    }

    // ── Computer play ───────────────────────────────────────────────

    public static int Encode(int from, int to) => (from + 1) * 10000 + to;

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!CanAct(board, player)) return null;
        int RollMove() => Encode(RollCode(Enumerable.Range(0, Dice).Select(_ => _random.Next(1, 7)).ToArray()), CupCell);
        if (!HasRolled(board)) return RollMove();

        var free = Enumerable.Range(0, Dice).Where(d => IsFree(board, d)).ToList();
        var (keep, bank) = Plan(board, player, difficulty);
        // Pick the dice the plan keeps.
        var want = (int[])keep.Clone();
        int mask = 0;
        foreach (int d in free)
            if (want[Face(board, d)] > 0) { want[Face(board, d)]--; mask |= 1 << d; }
        if (mask != PickedMask(board)) return Encode(PickFrom + mask, CupCell);
        return bank ? Encode(BankFrom, CupCell) : RollMove();
    }

    /// <summary>Which dice to keep from the roll showing, and whether to bank afterwards.</summary>
    private (int[] Keep, bool Bank) Plan(Board board, Player player, Difficulty difficulty)
    {
        var roll = FreeCounts(board);
        int freeCount = roll.Sum();
        int turn = TurnPoints(board), score = ScoreOf(board, player);
        var keeps = Keeps(roll);
        int Left(int[] k) { int n = freeCount - k.Sum(); return n == 0 ? Dice : n; }

        // In the last round, someone else has reached the target: keep rolling until you're ahead.
        var others = PlayerTurns.InPlay(PlayersIn(board)).Where(p => p != player).ToList();
        int leader = others.Max(p => ScoreOf(board, p));
        bool chasing = Trigger(board) != Player.None && Trigger(board) != player;

        if (difficulty == Difficulty.Easy || difficulty == Difficulty.Medium)
        {
            // Keep everything that scores; Medium keeps only a single 1 or 5 when that's all a big roll offers.
            var keep = keeps.MaxBy(k => (k.Score, k.Counts.Sum())).Counts;
            if (difficulty == Difficulty.Medium && freeCount >= 4 && keep.Sum() >= 2 && keep[1] < 3 && keep[5] < 3 && keep[2] + keep[3] + keep[4] + keep[6] == 0)
                keep = keeps.Where(k => k.Counts.Sum() == 1).MaxBy(k => k.Score).Counts; // only 1s and 5s: keep one, roll more dice
            int after = turn + Score(keep), left = Left(keep);
            if (chasing) return (keep, score + after > leader);
            if (score + after >= Target(board) && Trigger(board) == Player.None) return (keep, true);
            int[] limit = difficulty == Difficulty.Easy ? [0, 300, 300, 300, 300, 300, 100000] : [0, 300, 300, 400, 1000, 2000, 100000];
            return (keep, after >= limit[left]);
        }

        // Hard: the keep with the best expected turn, from the table of the best play for each turn total and dice left.
        int[] bestKeep = keeps[0].Counts;
        double bestValue = double.NegativeInfinity;
        bool bestBank = false;
        foreach (var (k, s) in keeps)
        {
            int after = turn + s, left = Left(k);
            double rollOn = Odds.RollValue(after, left), value;
            bool bank;
            if (chasing) { bank = score + after > leader; value = bank ? 1e6 + after : rollOn; }
            else if (score + after >= Target(board) && Trigger(board) == Player.None) { bank = true; value = 1e6 + after; }
            else { bank = after >= rollOn; value = Math.Max(after, rollOn); }
            if (value > bestValue) { bestValue = value; bestKeep = k; bestBank = bank; }
        }
        return (bestKeep, bestBank);
    }

    /// <summary>Every way to set aside scoring dice from a roll, with what each scores.</summary>
    internal static List<(int[] Counts, int Score)> Keeps(int[] roll)
    {
        var list = new List<(int[], int)>();
        void Build(int f, int[] acc)
        {
            if (f > 6)
            {
                int s = Score(acc);
                if (s > 0) list.Add(((int[])acc.Clone(), s));
                return;
            }
            for (int k = roll[f]; k >= 0; k--) { acc[f] = k; Build(f + 1, acc); }
            acc[f] = 0;
        }
        Build(1, new int[7]);
        return list;
    }

    /// <summary>
    /// The expected points of a turn played as well as possible from (points so far, dice to roll),
    /// worked out once: rolling is worth the chance of each roll times the best keep and choice after
    /// it, and a farkle is worth nothing. Points are kept in steps of 50 up to 10,000, past which the
    /// player banks.
    /// </summary>
    internal static class Odds
    {
        private const int Step = 50, Cap = 10000;
        private static readonly double[,] Value = Build(out RollTable);
        private static readonly double[,] RollTable;

        /// <summary>The expected turn total of rolling <paramref name="dice"/> dice with <paramref name="points"/> at stake.</summary>
        public static double RollValue(int points, int dice) =>
            points >= Cap ? points : RollTable[points / Step, dice];

        public static double Best(int points, int dice) => points >= Cap ? points : Value[points / Step, dice];

        private static double[,] Build(out double[,] roll)
        {
            int rows = Cap / Step + 1;
            var value = new double[rows, Dice + 1];
            roll = new double[rows, Dice + 1];
            var outcomes = Enumerable.Range(0, Dice + 1).Select(Outcomes).ToArray();
            var keepCache = new Dictionary<int, List<(int Left, int Score)>>();
            for (int t = rows - 1; t >= 0; t--)
            {
                int points = t * Step;
                for (int n = 1; n <= Dice; n++)
                {
                    double total = 0;
                    foreach (var (counts, p, key) in outcomes[n])
                    {
                        if (!keepCache.TryGetValue(key, out var ks))
                        {
                            ks = Keeps(counts).Select(k => (Left: n - k.Counts.Sum() == 0 ? Dice : n - k.Counts.Sum(), k.Score)).ToList();
                            keepCache[key] = ks;
                        }
                        if (ks.Count == 0) continue; // farkle
                        double best = 0;
                        foreach (var (left, s) in ks)
                        {
                            int after = points + s;
                            double v = after >= Cap ? after : value[after / Step, left];
                            if (v > best) best = v;
                        }
                        total += p * best;
                    }
                    roll[t, n] = total;
                    value[t, n] = Math.Max(points, total);
                }
            }
            return value;
        }

        private static List<(int[] Counts, double P, int Key)> Outcomes(int n)
        {
            var tally = new Dictionary<int, (int[] Counts, int Ways)>();
            int all = (int)Math.Pow(6, n);
            for (int code = 0; code < all; code++)
            {
                var c = new int[7];
                for (int k = 0, x = code; k < n; k++, x /= 6) c[x % 6 + 1]++;
                int key = 0;
                for (int f = 1; f <= 6; f++) key = key * 7 + c[f];
                tally[key] = tally.TryGetValue(key, out var t) ? (t.Counts, t.Ways + 1) : (c, 1);
            }
            return tally.Select(kv => (kv.Value.Counts, kv.Value.Ways / (double)all, kv.Key)).ToList();
        }
    }

    // ── Prompts and notation ────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove) => DescribePhase(board, toMove, p => p.ToString());

    public string? DescribePhase(Board board, Player toMove, Func<Player, string> name)
    {
        if (!CanAct(board, toMove)) return null;
        string standing = $"Target {Target(board):N0}" + (Trigger(board) is var t && t != Player.None ? $": {name(t)} reached it, so this is your last turn to beat {ScoreOf(board, t):N0}." : ".");
        if (!HasRolled(board))
        {
            string farkle = board[FarkleCell] is var f && f != Player.None
                ? $"{name(f)} farkled{(board.GetCount(FarkleCell) > 0 ? $", losing {board.GetCount(FarkleCell):N0}" : "")}. "
                : "";
            return $"{farkle}Roll six dice. {standing}";
        }
        int turn = TurnPoints(board), picked = PickedScore(board);
        if (!Picked(board).Any())
            return $"Click scoring dice to set them aside (1s, 5s, three of a kind…). This turn: {turn:N0}. {standing}";
        if (picked == 0)
            return $"Not all the dice you picked score. Put back the ones that don't. This turn: {turn:N0}.";
        return $"Set aside for {picked:N0}: bank {turn + picked:N0}, or roll the other dice for more. {standing}";
    }

    public string? DescribeResult(Board board, Func<Player, string> name) =>
        "Scores: " + string.Join(", ", PlayerTurns.InPlay(PlayersIn(board)).OrderByDescending(p => ScoreOf(board, p)).Select(p => $"{name(p)} {ScoreOf(board, p):N0}"));

    /// <summary>"Rolled 1 3 3 4 5 6", "Rolled 2 3 4 6: farkle, lost 450", "Picked the 5", "Banked 600".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (IsRoll(from))
        {
            var rolled = Enumerable.Range(0, Dice).Where(d => IsFree(after, d)).Select(d => Face(after, d)).Order();
            var text = "Rolled " + string.Join(" ", rolled);
            if (after[FarkleCell] == mover) text += after.GetCount(FarkleCell) > 0 ? $": farkle, lost {after.GetCount(FarkleCell):N0}" : ": farkle";
            return text;
        }
        if (from == BankFrom) return $"Banked {TurnPoints(before) + PickedScore(before):N0}, now {ScoreOf(after, mover):N0}";
        if (IsPick(from))
        {
            var kept = Picked(after).Select(d => Face(after, d)).Order().ToList();
            return $"Set aside {string.Join(" ", kept)} for {PickedScore(after):N0}";
        }
        if (from == -1 && to is >= 0 and < Dice) return $"{(IsPicked(after, to) ? "Picked" : "Put back")} the {Face(after, to)}";
        return null;
    }
}
