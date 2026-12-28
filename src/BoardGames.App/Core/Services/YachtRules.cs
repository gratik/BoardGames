using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Yacht, the dice game of the 1930s that Yahtzee was copied from, for 2 to 4 players. A turn is up
/// to three rolls of five dice, keeping any dice between rolls, and then one box of the score card
/// filled in: the score that box gives the dice, or nothing if they don't fit it. When every box is
/// filled, the highest total wins.
///
/// Two score cards (the variant): <b>Yacht</b>, the classic twelve boxes (Ones to Sixes; a full house
/// and four of a kind score their dice, either straight 30, Choice the dice and a Yacht 50), and the
/// <b>Modern score card</b> of thirteen boxes most people know from Yahtzee (three and four of a kind,
/// full house 25, small straight 30, large straight 40, Yacht 50, Chance, a 35 bonus for 63 in the top
/// half, and 100 for every Yacht after the first, which may then go in any box at full value).
///
/// The board is a <see cref="Size"/>-square grid (14 for Yacht, 17 for the modern card) of which six
/// columns are used: row 0 holds the five dice (count = face, plus <see cref="HeldFlag"/> when kept)
/// and the cup (<see cref="CupCell"/>: owner = the player to act, count = rolls used this turn); every
/// later row is a line of the score card (<see cref="Lines"/>), with its name in column 0 and each
/// player's box in their column (1–4). A filled box is a <see cref="PieceType.King"/> holding its
/// score; after a roll the player to act's open boxes show what they would score, pencilled in as
/// <see cref="PieceType.Miss"/>; bonus and total lines are <see cref="PieceType.Queen"/>.
///
/// A roll is the move <c>from = <see cref="RollFrom"/> + the five faces (base 6)</c>, decided by
/// <see cref="GetActions"/> so replays repeat it; held dice keep their faces. Clicking a die keeps or
/// frees it; the computer sets all its keeps at once with <c>from = <see cref="KeepFrom"/> + a mask</c>.
/// </summary>
public sealed class YachtRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions
{
    public GameType Type => GameType.Yacht;

    public const int ClassicSize = 14, ModernSize = 17, Columns = 6, Dice = 5, Rolls = 3, CupCell = 5, HeldFlag = 10;
    public const int RollFrom = 100_000, KeepFrom = 110_000;
    public const int UpperBonusAt = 63, UpperBonus = 35, YachtBonusPoints = 100;
    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly IReadOnlyList<string> Variants = ["Yacht (1938)", "Modern score card"];
    public static readonly int[] Sizes = [ClassicSize, ModernSize];

    /// <summary>The lines of a score card: the boxes scored, and the bonus and total lines worked out from them.</summary>
    public enum Box
    {
        Ones, Twos, Threes, Fours, Fives, Sixes,
        FullHouse, FourOfAKind, LittleStraight, BigStraight, Choice, Yacht,
        ThreeOfAKind, SmallStraight, LargeStraight, Chance,
        UpperBonus, YachtBonus, Total,
    }

    private static readonly Box[] ClassicLines =
    [
        Box.Ones, Box.Twos, Box.Threes, Box.Fours, Box.Fives, Box.Sixes,
        Box.FullHouse, Box.FourOfAKind, Box.LittleStraight, Box.BigStraight, Box.Choice, Box.Yacht, Box.Total,
    ];

    private static readonly Box[] ModernLines =
    [
        Box.Ones, Box.Twos, Box.Threes, Box.Fours, Box.Fives, Box.Sixes, Box.UpperBonus,
        Box.ThreeOfAKind, Box.FourOfAKind, Box.FullHouse, Box.SmallStraight, Box.LargeStraight, Box.Yacht, Box.Chance,
        Box.YachtBonus, Box.Total,
    ];

    private readonly Random _random;

    public YachtRules() : this(new Random()) { }
    public YachtRules(Random random) => _random = random;

    // ── The card ────────────────────────────────────────────────────

    public static bool IsModern(Board board) => board.Size == ModernSize;

    private static bool IsValidBoard(Board board) => board.Size is ClassicSize or ModernSize && board.Depth == 1;

    /// <summary>The score card's lines for a board, top to bottom (row 1 onwards).</summary>
    public static IReadOnlyList<Box> Lines(int size) => size == ModernSize ? ModernLines : ClassicLines;

    /// <summary>The boxes a player fills in, one a turn.</summary>
    public static IReadOnlyList<Box> Scorable(int size) => Lines(size).Where(IsScored).ToList();

    public static bool IsScored(Box box) => box is not (Box.UpperBonus or Box.YachtBonus or Box.Total);

    public static bool IsUpper(Box box) => box <= Box.Sixes;

    public static string Name(Box box) => box switch
    {
        Box.FullHouse => "Full House",
        Box.FourOfAKind => "Four of a Kind",
        Box.ThreeOfAKind => "Three of a Kind",
        Box.LittleStraight => "Little Straight",
        Box.BigStraight => "Big Straight",
        Box.SmallStraight => "Small Straight",
        Box.LargeStraight => "Large Straight",
        Box.UpperBonus => "Bonus",
        Box.YachtBonus => "Yacht Bonus",
        _ => box.ToString(),
    };

    /// <summary>A player's column: X is 1, O 2, players 3 and 4 the next.</summary>
    public static int Column(Player p) => (int)p;

    public static int CellOf(int size, Box box, Player p) => (Lines(size).ToList().IndexOf(box) + 1) * size + Column(p);

    /// <summary>The line of the score card a cell is on, or null for the dice row and unused cells.</summary>
    public static Box? LineAt(int size, int cell)
    {
        int row = cell / size, col = cell % size;
        var lines = Lines(size);
        return row >= 1 && row <= lines.Count && col < Columns ? lines[row - 1] : null;
    }

    /// <summary>The player whose box a cell is, or None (the dice row, the names column, unused cells).</summary>
    public static Player OwnerOfColumn(int size, int cell)
    {
        int col = cell % size;
        return LineAt(size, cell) is not null && col is >= 1 and <= 4 ? (Player)col : Player.None;
    }

    public static bool IsDie(int cell) => cell is >= 0 and < Dice;

    // ── State ───────────────────────────────────────────────────────

    public static Player ToAct(Board board) => board[CupCell];
    public static int RollsUsed(Board board) => board.GetCount(CupCell);

    /// <summary>The faces showing (1–6), or empty before the first roll of a turn.</summary>
    public static int[] Faces(Board board) =>
        board.GetPiece(0) == PieceType.None ? [] : Enumerable.Range(0, Dice).Select(i => board.GetCount(i) % HeldFlag).ToArray();

    public static bool IsHeld(Board board, int die) => board.GetPiece(die) != PieceType.None && board.GetCount(die) >= HeldFlag;

    public static int HeldMask(Board board) => Enumerable.Range(0, Dice).Where(d => IsHeld(board, d)).Sum(d => 1 << d);

    public static bool IsFilled(Board board, Box box, Player p) => board.GetPiece(CellOf(board.Size, box, p)) == PieceType.King;

    public static int? ScoreIn(Board board, Box box, Player p) =>
        IsFilled(board, box, p) ? board.GetCount(CellOf(board.Size, box, p)) : null;

    public static IEnumerable<Box> OpenBoxes(Board board, Player p) => Scorable(board.Size).Where(b => !IsFilled(board, b, p));

    public static int UpperSum(Board board, Player p) =>
        Enumerable.Range(0, 6).Sum(k => ScoreIn(board, (Box)k, p) ?? 0);

    public static int Total(Board board, Player p) =>
        board.GetPiece(CellOf(board.Size, Box.Total, p)) == PieceType.Queen ? board.GetCount(CellOf(board.Size, Box.Total, p)) : 0;

    private static int CountOf(Board board, Box line, Player p) => board.GetCount(CellOf(board.Size, line, p));

    // ── Scoring ─────────────────────────────────────────────────────

    /// <summary>How many of each face (index 1–6).</summary>
    public static int[] Counts(IReadOnlyList<int> dice)
    {
        var c = new int[7];
        foreach (var d in dice) c[d]++;
        return c;
    }

    private static bool Run(int[] c, int from, int length) => Enumerable.Range(from, length).All(f => c[f] > 0);

    /// <summary>
    /// What <paramref name="dice"/> score in <paramref name="box"/> on the card of <paramref name="size"/>.
    /// <paramref name="joker"/> is a Yacht rolled once the Yacht box holds 50 on the modern card: a full
    /// house and the straights then score in full.
    /// </summary>
    public static int ScoreOn(int size, Box box, IReadOnlyList<int> dice, bool joker = false)
    {
        var c = Counts(dice);
        int sum = dice.Sum(), most = c.Max();
        bool modern = size == ModernSize;
        return box switch
        {
            <= Box.Sixes => c[(int)box + 1] * ((int)box + 1),
            Box.FullHouse when modern => joker || (c.Contains(3) && c.Contains(2)) ? 25 : 0,
            Box.FullHouse => c.Contains(3) && c.Contains(2) ? sum : 0,
            Box.FourOfAKind when most < 4 => 0,
            Box.FourOfAKind => modern ? sum : Array.FindIndex(c, n => n >= 4) * 4,
            Box.ThreeOfAKind => most >= 3 ? sum : 0,
            Box.LittleStraight => Run(c, 1, 5) ? 30 : 0,
            Box.BigStraight => Run(c, 2, 5) ? 30 : 0,
            Box.SmallStraight => joker || Run(c, 1, 4) || Run(c, 2, 4) || Run(c, 3, 4) ? 30 : 0,
            Box.LargeStraight => joker || Run(c, 1, 5) || Run(c, 2, 5) ? 40 : 0,
            Box.Choice or Box.Chance => sum,
            Box.Yacht => most == Dice ? 50 : 0,
            _ => 0,
        };
    }

    /// <summary>Whether the dice are a Yacht that earns the modern card's bonus (and its joker) for <paramref name="p"/>.</summary>
    public static bool IsBonusYacht(Board board, Player p, IReadOnlyList<int> dice) =>
        IsModern(board) && dice.Count == Dice && dice.Distinct().Count() == 1 && ScoreIn(board, Box.Yacht, p) == 50;

    /// <summary>What the dice showing would score in <paramref name="box"/> for <paramref name="p"/>, on this board.</summary>
    public static int ScoreFor(Board board, Player p, Box box, IReadOnlyList<int> dice) =>
        ScoreOn(board.Size, box, dice, IsBonusYacht(board, p, dice));

    // ── IGameRules ──────────────────────────────────────────────────

    private static int PlayersIn(Board board) => Math.Clamp(board.Players, 2, 4);

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (var p in PlayerTurns.InPlay(PlayersIn(board)))
            foreach (var line in Lines(board.Size).Where(l => !IsScored(l)))
                Set(board, CellOf(board.Size, line, p), p, PieceType.Queen, 0);
        Set(board, CupCell, Player.X, PieceType.Pawn, 0);
    }

    private static void Set(Board board, int cell, Player p, PieceType piece, int count)
    {
        board.MakeMove(cell, p, piece);
        board.SetCount(cell, count);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        var players = PlayerTurns.InPlay(PlayersIn(board));
        if (players.Any(p => OpenBoxes(board, p).Any())) return GameResult.InProgress;
        int best = players.Max(p => Total(board, p));
        var top = players.Where(p => Total(board, p) == best).ToList();
        return top.Count == 1 ? top[0].WinFor() : GameResult.Draw;
    }

    private bool CanAct(Board board, Player p) =>
        IsValidBoard(board) && p != Player.None && ToAct(board) == p && OpenBoxes(board, p).Any();

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) => CanAct(board, player) ? [-1] : [];

    /// <summary>
    /// The cells a click acts on: the cup (to roll), then once rolled the dice (to keep or free them)
    /// and your open boxes (to score).
    /// </summary>
    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!CanAct(board, player)) return [];
        int used = RollsUsed(board);
        if (IsRoll(from)) return used < Rolls ? [CupCell] : [];
        if (IsKeep(from)) return used is > 0 and < Rolls ? [CupCell] : [];
        if (from != -1) return [];
        if (used == 0) return [CupCell];
        var cells = new List<int>();
        if (used < Rolls) cells.AddRange([0, 1, 2, 3, 4]);
        if (used < Rolls && HeldMask(board) != 31) cells.Add(CupCell); // every die kept: nothing to roll
        cells.AddRange(OpenBoxes(board, player).Select(b => CellOf(board.Size, b, player)));
        return cells;
    }

    public static bool IsRoll(int from) => from >= RollFrom && from < RollFrom + 7776;
    public static bool IsKeep(int from) => from >= KeepFrom && from < KeepFrom + 32;

    /// <summary>The roll move for five faces (1–6); held dice ignore theirs.</summary>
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
        if (IsKeep(from))
        {
            for (int d = 0; d < Dice; d++) SetHeld(board, d, (from - KeepFrom & 1 << d) != 0);
            return;
        }
        if (IsDie(to)) { SetHeld(board, to, !IsHeld(board, to)); return; }
        if (LineAt(board.Size, to) is { } box && IsScored(box)) { Fill(board, player, box); return; }
        throw new InvalidOperationException("Roll with an encoded roll move.");
    }

    private static void SetHeld(Board board, int die, bool held) =>
        board.SetCount(die, board.GetCount(die) % HeldFlag + (held ? HeldFlag : 0));

    private static void Roll(Board board, Player p, int[] faces)
    {
        bool first = RollsUsed(board) == 0;
        for (int d = 0; d < Dice; d++)
        {
            if (!first && IsHeld(board, d)) continue;
            Set(board, d, p, PieceType.Hit, faces[d]);
        }
        board.SetCount(CupCell, RollsUsed(board) + 1);
        // Pencil in what each open box would score.
        var showing = Faces(board);
        foreach (var box in OpenBoxes(board, p))
            Set(board, CellOf(board.Size, box, p), p, PieceType.Miss, ScoreFor(board, p, box, showing));
    }

    private static void Fill(Board board, Player p, Box box)
    {
        var dice = Faces(board);
        bool bonusYacht = IsBonusYacht(board, p, dice);
        int score = ScoreFor(board, p, box, dice);
        foreach (var open in OpenBoxes(board, p)) board.UndoMove(CellOf(board.Size, open, p)); // rub out the pencil
        Set(board, CellOf(board.Size, box, p), p, PieceType.King, score);
        int size = board.Size;
        if (IsModern(board))
        {
            if (bonusYacht) board.SetCount(CellOf(size, Box.YachtBonus, p), CountOf(board, Box.YachtBonus, p) + YachtBonusPoints);
            board.SetCount(CellOf(size, Box.UpperBonus, p), UpperSum(board, p) >= UpperBonusAt ? UpperBonus : 0);
        }
        int total = Scorable(size).Sum(b => ScoreIn(board, b, p) ?? 0)
            + (IsModern(board) ? CountOf(board, Box.UpperBonus, p) + CountOf(board, Box.YachtBonus, p) : 0);
        board.SetCount(CellOf(size, Box.Total, p), total);

        for (int d = 0; d < Dice; d++) board.UndoMove(d);
        var next = p.Next(PlayersIn(board));
        bool over = PlayerTurns.InPlay(PlayersIn(board)).All(q => !OpenBoxes(board, q).Any());
        Set(board, CupCell, over ? Player.None : next, over ? PieceType.None : PieceType.Pawn, 0);
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        int mine = Total(board, maximizer);
        int best = PlayerTurns.InPlay(PlayersIn(board)).Where(p => p != maximizer).Select(p => Total(board, p)).DefaultIfEmpty(0).Max();
        return mine - best;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Actions ─────────────────────────────────────────────────────

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!CanAct(board, player) || RollsUsed(board) >= Rolls) return [];
        int used = RollsUsed(board);
        if (used > 0 && HeldMask(board) == 31) return []; // every die kept: nothing to roll
        var faces = Enumerable.Range(0, Dice).Select(_ => _random.Next(1, 7)).ToArray();
        string label = used == 0 ? "🎲 Roll" : $"🎲 Roll again ({Rolls - used} left)";
        return [new GameAction(label, RollCode(faces), CupCell, Primary: used == 0, Cell: CupCell)];
    }

    // ── Computer play ───────────────────────────────────────────────

    public static int Encode(int from, int to) => (from + 1) * 10000 + to;

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!CanAct(board, player)) return null;
        int used = RollsUsed(board);
        int RollMove() => Encode(RollCode(Enumerable.Range(0, Dice).Select(_ => _random.Next(1, 7)).ToArray()), CupCell);
        if (used == 0) return RollMove();

        var dice = Faces(board);
        var planner = new Planner(board, player, difficulty);
        int[] keep = used < Rolls ? planner.BestKeep(dice, Rolls - used) : Counts(dice);
        if (keep.SequenceEqual(Counts(dice)))
            return Encode(-1, CellOf(board.Size, planner.BestBox(dice), player));

        // Keep the dice the plan keeps, then roll the rest.
        var want = (int[])keep.Clone();
        int mask = 0;
        for (int d = 0; d < Dice; d++)
            if (want[dice[d]] > 0) { want[dice[d]]--; mask |= 1 << d; }
        if (mask == 0 && HeldMask(board) == 0 || mask == HeldMask(board)) return RollMove();
        return Encode(KeepFrom + mask, CupCell);
    }

    /// <summary>
    /// The computer's dice sense. Every hand of five is valued by the best box it could go in (its score
    /// less what that box usually scores, so a Yacht box isn't wasted on a pair); a keep is valued by the
    /// average over every way the other dice can fall, looking ahead to the last roll. Hard looks ahead
    /// over both rolls left; Medium only to the next one; Easy keeps its commonest face and takes the
    /// biggest score.
    /// </summary>
    private sealed class Planner
    {
        private readonly Board _board;
        private readonly Player _player;
        private readonly Difficulty _difficulty;
        private readonly Box[] _open;
        private readonly Dictionary<int, double> _final = new();
        private readonly Dictionary<int, double> _second = new();

        public Planner(Board board, Player player, Difficulty difficulty)
        {
            _board = board;
            _player = player;
            _difficulty = difficulty;
            _open = OpenBoxes(board, player).ToArray();
        }

        private static readonly double[] ClassicPar = [2.1, 5.3, 8.6, 12.2, 15.7, 19.2, 13, 9, 15, 15, 22, 15];
        private static readonly Dictionary<Box, double> ModernPar = new()
        {
            [Box.Ones] = 2.1, [Box.Twos] = 5.3, [Box.Threes] = 8.6, [Box.Fours] = 12.2, [Box.Fives] = 15.7, [Box.Sixes] = 19.2,
            [Box.ThreeOfAKind] = 21.7, [Box.FourOfAKind] = 13.1, [Box.FullHouse] = 22.6, [Box.SmallStraight] = 29.5,
            [Box.LargeStraight] = 32.7, [Box.Yacht] = 16.9, [Box.Chance] = 22,
        };

        private double Par(Box box) => IsModern(_board) ? ModernPar[box] : ClassicPar[(int)box];

        /// <summary>How much filling <paramref name="box"/> with <paramref name="dice"/> is worth to the plan.</summary>
        private double Value(Box box, int[] dice)
        {
            int score = ScoreFor(_board, _player, box, dice);
            if (_difficulty == Difficulty.Easy) return score;
            double value = score - Par(box) + (IsBonusYacht(_board, _player, dice) ? YachtBonusPoints : 0);
            if (IsModern(_board) && IsUpper(box) && _difficulty == Difficulty.Hard)
            {
                // Chase the top-half bonus: three of a face keeps it on track, fewer sets it back.
                int sum = UpperSum(_board, _player);
                if (sum < UpperBonusAt) value += (score - 3 * ((int)box + 1)) * 0.6;
            }
            return value;
        }

        public Box BestBox(int[] dice) => _open.MaxBy(b => Value(b, dice));

        private static int Key(int[] counts)
        {
            int key = 0;
            for (int f = 1; f <= 6; f++) key = key * 6 + counts[f];
            return key;
        }

        private static int[] Hand(int[] counts)
        {
            var dice = new List<int>();
            for (int f = 1; f <= 6; f++) for (int k = 0; k < counts[f]; k++) dice.Add(f);
            return [.. dice];
        }

        /// <summary>The value of a hand of five scored now.</summary>
        private double Final(int[] counts)
        {
            int key = Key(counts);
            if (_final.TryGetValue(key, out var v)) return v;
            var dice = Hand(counts);
            return _final[key] = _open.Max(b => Value(b, dice));
        }

        /// <summary>The value of a hand of five with one roll still to come.</summary>
        private double OneLeft(int[] counts)
        {
            int key = Key(counts);
            if (_second.TryGetValue(key, out var v)) return v;
            return _second[key] = SubHands(counts).Max(k => Expect(k, 1));
        }

        /// <summary>The average value of keeping <paramref name="keep"/> and rolling the rest, with <paramref name="rollsLeft"/> rolls left (this one included).</summary>
        private double Expect(int[] keep, int rollsLeft)
        {
            int n = Dice - keep.Sum();
            double total = 0;
            foreach (var (outcome, p) in Outcomes[n])
            {
                var hand = new int[7];
                for (int f = 1; f <= 6; f++) hand[f] = keep[f] + outcome[f];
                total += p * (rollsLeft <= 1 ? Final(hand) : OneLeft(hand));
            }
            return total;
        }

        /// <summary>The counts to keep from <paramref name="dice"/> with <paramref name="rollsLeft"/> rolls left; keeping them all means score now.</summary>
        public int[] BestKeep(int[] dice, int rollsLeft)
        {
            var counts = Counts(dice);
            if (_difficulty == Difficulty.Easy)
            {
                // Keep the commonest face (the higher on a tie); score at once with a Yacht.
                int face = Enumerable.Range(1, 6).OrderByDescending(f => counts[f]).ThenByDescending(f => f).First();
                var keep = new int[7];
                keep[face] = counts[face];
                return counts[face] == Dice ? counts : keep;
            }
            int depth = _difficulty == Difficulty.Hard ? rollsLeft : 1;
            int[]? best = null;
            double bestValue = double.NegativeInfinity;
            foreach (var keep in SubHands(counts))
            {
                double value = Expect(keep, depth);
                if (value > bestValue + 1e-9) { bestValue = value; best = keep; }
            }
            return best!;
        }

        /// <summary>Every multiset of faces inside <paramref name="counts"/>, the whole hand first.</summary>
        private static IEnumerable<int[]> SubHands(int[] counts)
        {
            var result = new List<int[]>();
            void Build(int f, int[] acc)
            {
                if (f > 6) { result.Add((int[])acc.Clone()); return; }
                for (int k = counts[f]; k >= 0; k--) { acc[f] = k; Build(f + 1, acc); }
                acc[f] = 0;
            }
            Build(1, new int[7]);
            return result;
        }

        /// <summary>For n dice rolled, each distinct outcome (as counts) and its chance.</summary>
        private static readonly List<(int[] Counts, double P)>[] Outcomes = Enumerable.Range(0, Dice + 1).Select(BuildOutcomes).ToArray();

        private static List<(int[], double)> BuildOutcomes(int n)
        {
            var tally = new Dictionary<int, (int[] Counts, int Ways)>();
            int all = (int)Math.Pow(6, n);
            for (int code = 0; code < all; code++)
            {
                var c = new int[7];
                for (int k = 0, x = code; k < n; k++, x /= 6) c[x % 6 + 1]++;
                int key = Key(c);
                tally[key] = tally.TryGetValue(key, out var t) ? (t.Counts, t.Ways + 1) : (c, 1);
            }
            return tally.Values.Select(t => (t.Counts, t.Ways / (double)all)).ToList();
        }
    }

    // ── Prompts and notation ────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!CanAct(board, toMove)) return null;
        int used = RollsUsed(board);
        int turn = Scorable(board.Size).Count - OpenBoxes(board, toMove).Count() + 1;
        string where = $"Turn {turn} of {Scorable(board.Size).Count}, {Counted.Of(Total(board, toMove), "point")} so far.";
        return used switch
        {
            0 => $"Roll the dice. {where}",
            Rolls => $"Last roll used: pick a box on your score card to fill. {where}",
            _ => $"Click dice to keep them and roll again ({Rolls - used} left), or pick a box on your score card to score. {where}",
        };
    }

    public string? DescribeResult(Board board, Func<Player, string> name) =>
        "Scores: " + string.Join(", ", PlayerTurns.InPlay(PlayersIn(board)).OrderByDescending(p => Total(board, p)).Select(p => $"{name(p)} {Total(board, p)}"));

    /// <summary>"Rolled 3 3 5 6 1", "Kept the 3", "Kept 3 3", "Scored 9 in Threes", "Scored 0 in Yacht".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (IsRoll(from)) return "Rolled " + string.Join(" ", Faces(after));
        if (IsKeep(from))
        {
            var kept = Enumerable.Range(0, Dice).Where(d => (from - KeepFrom & 1 << d) != 0).Select(d => Faces(before)[d]).Order().ToList();
            return kept.Count == 0 ? "Kept none" : "Kept " + string.Join(" ", kept);
        }
        if (from != -1) return null;
        if (IsDie(to)) return $"{(IsHeld(after, to) ? "Kept" : "Freed")} the {Faces(before)[to]}";
        if (LineAt(before.Size, to) is { } box)
        {
            string text = $"Scored {ScoreIn(after, box, mover)} in {Name(box)}";
            if (IsModern(after) && CountOf(after, Box.YachtBonus, mover) > CountOf(before, Box.YachtBonus, mover)) text += ", Yacht bonus 100";
            if (IsModern(after) && CountOf(after, Box.UpperBonus, mover) > CountOf(before, Box.UpperBonus, mover)) text += ", top-half bonus 35";
            return text;
        }
        return null;
    }
}
