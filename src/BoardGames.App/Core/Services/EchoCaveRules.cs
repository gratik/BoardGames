using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Echo Cave, a puzzle for one in the family of Black Box (Eric Solomon, 1970s), under its own name and look.
/// Crystals hide in a dark cave of 8×8 squares. You call in from any of the 32 openings round its edge and learn only
/// where the call comes out: a crystal straight ahead swallows it, one diagonally ahead turns it a quarter away, and
/// one at each side sends it back. Mark where the crystals must be, then light the cave. Calls and wrong guesses cost
/// points, and the lowest cost is best.
/// <para>
/// The 12×12 grid holds the openings round the edge of rows and columns 0 to 9, the cave inside them, the deal's
/// number, the cost, the number of pairs and whether the cave is lit in row 10, and the crystals in row 11, which are
/// never sent to the browser and never read by the computer.
/// </para>
/// <para>
/// An opening once used holds a <see cref="PieceType.Pawn"/> whose count is <see cref="Swallowed"/>, <see cref="Echo"/>
/// or <see cref="FirstPair"/> + n for the n-th pair. A guess is a <see cref="PieceType.Mark"/>. In the lit cave a right
/// guess is a <see cref="PieceType.King"/>, a wrong one a <see cref="PieceType.Miss"/> and a crystal nobody marked O's
/// <see cref="PieceType.Hit"/>. The deal is numbered as in <see cref="MinesweeperRules"/>. O never moves.
/// </para>
/// </summary>
public sealed class EchoCaveRules(Random random) : IGameRules, IAiMoveProvider, IGameActions, IMoveNotation, IPhaseDescriber, ICellLook
{
    public EchoCaveRules() : this(new Random()) { }

    public const int Size = 12, Across = 8, Openings = 4 * Across;
    public const int DealFrom = KlondikeRules.DealFrom, MaxDeal = KlondikeRules.MaxDeal, LightFrom = 2000;
    public const int DealCell = 10 * Size, CostCell = DealCell + 1, PairCell = DealCell + 2, LitCell = DealCell + 3;
    public const int CrystalCells = 11 * Size, MostCrystals = 5;
    public const int Swallowed = 1, Echo = 2, FirstPair = 10, WrongGuessCost = 5;

    public static readonly IReadOnlyList<string> Variants = ["Four crystals", "Three crystals", "Five crystals"];

    public GameType Type => GameType.EchoCave;

    // ── The cave ────────────────────────────────────────────────────

    public static int CrystalCount(Board board) => board.Variant switch { 1 => 3, 2 => 5, _ => 4 };
    public static int DealNumber(Board board) => board.GetCount(DealCell);
    public static bool IsDealt(Board board) => DealNumber(board) > 0;
    public static bool IsLit(Board board) => board.GetCount(LitCell) == 1;
    public static int Cost(Board board) => board.GetCount(CostCell);
    public static bool IsDeal(int from) => from > DealFrom && from <= DealFrom + MaxDeal;
    public static int DailyDeal(DateOnly day) => MinesweeperRules.DailyDeal(day);
    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    public static bool InCave(int cell) => cell >= 0 && cell / Size is >= 1 and <= Across && cell % Size is >= 1 and <= Across;

    /// <summary>The cave's squares, row by row; a square's place in this list is also its bit in a mask.</summary>
    public static readonly IReadOnlyList<int> Cave = [.. Enumerable.Range(0, Across * Across).Select(i => (i / Across + 1) * Size + i % Across + 1)];

    private static ulong Bit(int cell) => 1UL << ((cell / Size - 1) * Across + cell % Size - 1);
    public static ulong MaskOf(IEnumerable<int> cells) => cells.Aggregate(0UL, (mask, c) => mask | Bit(c));
    private static IEnumerable<int> CellsOf(ulong mask) => Cave.Where((_, i) => (mask >> i & 1) != 0);

    /// <summary>Openings are numbered clockwise from the top left: 0-7 along the top, then right, bottom and left.</summary>
    public static int OpeningCell(int opening) => (opening / Across, opening % Across) switch
    {
        (0, var k) => k + 1,
        (1, var k) => (k + 1) * Size + Across + 1,
        (2, var k) => (Across + 1) * Size + Across - k,
        (_, var k) => (Across - k) * Size,
    };

    private static readonly int[] OpeningByCell = [.. Enumerable.Range(0, Size * Size).Select(c => Enumerable.Range(0, Openings).FirstOrDefault(o => OpeningCell(o) == c, -1))];

    /// <summary>The opening in a cell, or -1.</summary>
    public static int OpeningAt(int cell) => cell >= 0 && cell < OpeningByCell.Length ? OpeningByCell[cell] : -1;

    private static readonly int[] StepIn = [Size, -1, -Size, 1]; // by side of the cave

    /// <summary>Follows a call through the cave: the opening where it comes out, or -1 if a crystal swallows it.</summary>
    public static int Trace(ulong crystals, int opening)
    {
        bool Crystal(int cell) => InCave(cell) && (crystals & Bit(cell)) != 0;
        int at = OpeningCell(opening), step = StepIn[opening / Across];
        // Still outside, it can't turn: any crystal beside its way in sends it back.
        int side = SideOf(step);
        if (Crystal(at + step)) return -1;
        if (Crystal(at + step + side) || Crystal(at + step - side)) return opening;
        at += step;
        while (InCave(at))
        {
            side = SideOf(step);
            if (Crystal(at + step)) return -1;
            bool one = Crystal(at + step + side), other = Crystal(at + step - side);
            if (one && other) step = -step;
            else if (one) step = -side;
            else if (other) step = side;
            else at += step;
        }
        return OpeningAt(at);
    }

    private static int SideOf(int step) => Math.Abs(step) == 1 ? Size : 1;

    // ── What shows ──────────────────────────────────────────────────

    public static IEnumerable<int> Guesses(Board board) => Cave.Where(c => board.GetPiece(c) is PieceType.Mark or PieceType.King or PieceType.Miss);
    private static int Marks(Board board) => Cave.Count(c => board.GetPiece(c) == PieceType.Mark);
    private static bool IsUsed(Board board, int opening) => board.GetPiece(OpeningCell(opening)) != PieceType.None;

    private static ulong Crystals(Board board) =>
        MaskOf(Enumerable.Range(CrystalCells, MostCrystals).Select(c => board.GetCount(c) - 1).Where(InCave));

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board) { }

    private static void Deal(Board board, int number)
    {
        var rng = new Random(number * 7919 + board.Variant);
        var cells = Cave.OrderBy(_ => rng.Next()).Take(CrystalCount(board)).ToArray();
        for (int k = 0; k < cells.Length; k++) board.SetCount(CrystalCells + k, cells[k] + 1);
        board.MakeMove(DealCell, Player.X, PieceType.Mark);
        board.SetCount(DealCell, number);
        board.MakeMove(CostCell, Player.X, PieceType.Mark);
        board.SetCount(CostCell, 0);
    }

    private static bool CanPlay(Board board, Player player) => player == Player.X && IsValidBoard(board) && IsDealt(board) && !IsLit(board);

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        player == Player.X && IsValidBoard(board) && !IsLit(board) ? [-1] : [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (player != Player.X || !IsValidBoard(board)) return [];
        if (!IsDealt(board)) return from == -1 || IsDeal(from) ? [DealCell] : [];
        if (!CanPlay(board, player)) return [];
        bool allPlaced = Marks(board) == CrystalCount(board);
        if (from == LightFrom) return allPlaced ? [LitCell] : [];
        if (from != -1) return [];
        return
        [
            .. Enumerable.Range(0, Openings).Where(o => !IsUsed(board, o)).Select(OpeningCell),
            .. Cave.Where(c => !allPlaced || board.GetPiece(c) == PieceType.Mark),
        ];
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!IsValidBoard(board)) throw new ArgumentException("Not an Echo Cave board.", nameof(board));
        if (IsDeal(from))
        {
            if (IsDealt(board)) throw new InvalidOperationException("The crystals are already hidden.");
            Deal(board, from - DealFrom);
            return;
        }
        if (!IsDealt(board) || !GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("You can't do that now.");
        if (from == LightFrom) Light(board);
        else if (OpeningAt(to) is >= 0 and var opening) Call(board, opening);
        else if (board.GetPiece(to) == PieceType.Mark) board.UndoMove(to);
        else board.MakeMove(to, Player.X, PieceType.Mark);
    }

    private static void Call(Board board, int opening)
    {
        int exit = Trace(Crystals(board), opening);
        bool through = exit >= 0 && exit != opening;
        int answer = exit < 0 ? Swallowed : Echo;
        if (through)
        {
            int pair = board.GetCount(PairCell) + 1;
            board.SetCount(PairCell, pair);
            answer = FirstPair + pair;
            Answer(exit);
        }
        Answer(opening);
        board.SetCount(CostCell, Cost(board) + (through ? 2 : 1));

        void Answer(int at)
        {
            board.MakeMove(OpeningCell(at), Player.X, PieceType.Pawn);
            board.SetCount(OpeningCell(at), answer);
        }
    }

    private static void Light(Board board)
    {
        ulong crystals = Crystals(board);
        int wrong = 0;
        foreach (int cell in Cave)
        {
            bool crystal = (crystals & Bit(cell)) != 0, guess = board.GetPiece(cell) == PieceType.Mark;
            if (guess && !crystal) wrong++;
            if (guess) board.MakeMove(cell, Player.X, crystal ? PieceType.King : PieceType.Miss);
            else if (crystal) board.MakeMove(cell, Player.O, PieceType.Hit);
        }
        board.SetCount(LitCell, 1);
        // Crystals that would answer every call alike can't be told apart, so they count as right.
        if (!AnswerAlike(MaskOf(Guesses(board)), crystals)) board.SetCount(CostCell, Cost(board) + wrong * WrongGuessCost);
    }

    private static bool AnswerAlike(ulong a, ulong b) => a == b || Enumerable.Range(0, Openings).All(o => Trace(a, o) == Trace(b, o));

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) =>
        !IsValidBoard(board) || !IsLit(board) ? GameResult.InProgress
        : AnswerAlike(MaskOf(Guesses(board)), Crystals(board)) ? GameResult.XWins : GameResult.OWins;

    /// <summary>Lower cost is better for X.</summary>
    public int HeuristicEvaluate(Board board, Player maximizer) =>
        !IsValidBoard(board) ? 0 : maximizer == Player.X ? -Cost(board) : Cost(board);

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (player != Player.X || !IsValidBoard(board)) return [];
        if (!IsDealt(board))
        {
            int today = DailyDeal(DateOnly.FromDateTime(DateTime.UtcNow));
            return
            [
                new GameAction($"📅 Today's cave (No. {today})", DealFrom + today, DealCell, Primary: true),
                new GameAction("🎲 A new cave", DealFrom + random.Next(1, MaxDeal + 1), DealCell, Cell: DealCell),
            ];
        }
        return CanPlay(board, player) && Marks(board) == CrystalCount(board) ? [new GameAction("🔦 Light the cave", LightFrom, LitCell, Primary: true)] : [];
    }

    // ── The computer ────────────────────────────────────────────────

    public static int Encode(int from, int to) => (from + 1) * 10000 + to;

    /// <summary>What a call told us: the opening, and where it came out (-1 swallowed, itself for an echo).</summary>
    private readonly record struct Heard(int Opening, int Exit);

    private static List<Heard> Answers(Board board)
    {
        var heard = new List<Heard>();
        var pairs = new Dictionary<int, int>();
        for (int o = 0; o < Openings; o++)
        {
            if (!IsUsed(board, o)) continue;
            int answer = board.GetCount(OpeningCell(o));
            if (answer == Swallowed) heard.Add(new(o, -1));
            else if (answer == Echo) heard.Add(new(o, o));
            else if (!pairs.Remove(answer, out int other)) pairs[answer] = o;
            else heard.Add(new(other, o));
        }
        return heard;
    }

    /// <summary>
    /// Every way the crystals can lie that fits what was heard, in groups: squares that must hold one, squares that
    /// may hold the rest, and how many are left to place there. No two groups share a way.
    /// </summary>
    private readonly record struct Group(ulong Crystals, ulong Free, int Left)
    {
        public long Ways
        {
            get
            {
                long ways = 1;
                int free = BitOperations.PopCount(Free);
                for (int k = 0; k < Left; k++) ways = ways * (free - k) / (k + 1);
                return ways;
            }
        }

        public ulong Pick(Random rng)
        {
            var (crystals, free) = (Crystals, Free);
            for (int k = 0; k < Left; k++)
            {
                ulong rest = free;
                for (int skip = rng.Next(BitOperations.PopCount(free)); skip > 0; skip--) rest &= rest - 1;
                ulong bit = rest & (~rest + 1);
                crystals |= bit;
                free ^= bit;
            }
            return crystals;
        }
    }

    /// <summary>So many groups are plenty to choose from; more would only cost time.</summary>
    private const int MostGroups = 40_000;

    private static List<Group> Fitting(IEnumerable<Heard> heard, int count)
    {
        // Those that pin down the most squares first: through, then echoes, then swallowed.
        var calls = heard.OrderBy(h => h.Exit < 0 ? 2 : h.Exit == h.Opening ? 1 : 0).ToArray();
        var groups = new List<Group>();
        Search(0, 0, 0);
        return groups;

        // Follows each call in turn; where it meets a square nothing is known of, tries both a crystal and none.
        void Search(int call, ulong crystals, ulong empty)
        {
            if (groups.Count >= MostGroups) return;
            for (; call < calls.Length; call++)
            {
                int exit = Follow(crystals, empty, calls[call].Opening, out ulong unknown);
                if (unknown != 0)
                {
                    Search(call, crystals, empty | unknown);
                    if (BitOperations.PopCount(crystals) < count) Search(call, crystals | unknown, empty);
                    return;
                }
                if (exit != calls[call].Exit) return;
            }
            ulong free = ~(crystals | empty);
            int left = count - BitOperations.PopCount(crystals);
            if (BitOperations.PopCount(free) >= left) groups.Add(new(crystals, free, left));
        }
    }

    /// <summary>As <see cref="Trace"/>, stopping at the first square not known to hold a crystal or to be empty.</summary>
    private static int Follow(ulong crystals, ulong empty, int opening, out ulong unknown)
    {
        ulong stop = 0;
        bool Crystal(int cell)
        {
            if (stop != 0 || !InCave(cell)) return false;
            ulong bit = Bit(cell);
            if (((crystals | empty) & bit) == 0) stop = bit;
            return (crystals & bit) != 0;
        }
        unknown = 0;
        int at = OpeningCell(opening), step = StepIn[opening / Across];
        for (bool outside = true; outside || InCave(at); outside = false)
        {
            int side = SideOf(step);
            bool ahead = Crystal(at + step), one = !ahead && Crystal(at + step + side), other = !ahead && Crystal(at + step - side);
            if (stop != 0) { unknown = stop; return -1; }
            if (ahead) return -1;
            if (outside && (one || other)) return opening;
            if (one && other) step = -step;
            else if (one) step = -side;
            else if (other) step = side;
            else at += step;
        }
        return OpeningAt(at);
    }

    /// <summary>
    /// Plays from what it has heard, never from where the crystals are. Easy makes a few calls anywhere and guesses.
    /// Medium calls anywhere until little is left in doubt. Hard always makes the call that should leave the least
    /// doubt, until only one answer is left. Whether to call depends on the calls alone, so that it doesn't go back
    /// to calling once it starts to mark crystals.
    /// </summary>
    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (player != Player.X || !IsValidBoard(board) || IsLit(board)) return null;
        if (!IsDealt(board)) return Encode(DealFrom + random.Next(1, MaxDeal + 1), DealCell);

        var heard = Answers(board);
        var groups = Fitting(heard, CrystalCount(board));
        var unused = Enumerable.Range(0, Openings).Where(o => !IsUsed(board, o)).ToArray();
        // The same calls give the same sample, so a plan holds from one mark to the next.
        var sample = Sample(groups, new Random(DealNumber(board) * 31 + unused.Length));
        int call = NextCall(difficulty, heard.Count, unused, groups, sample);
        if (call >= 0) return Encode(-1, OpeningCell(call));

        ulong marks = MaskOf(Guesses(board));
        ulong plan = sample.Count > 0 ? sample.MaxBy(s => BitOperations.PopCount(s & marks)) : marks;
        if ((marks & ~plan) != 0) return Encode(-1, CellsOf(marks & ~plan).First());
        if ((plan & ~marks) != 0) return Encode(-1, CellsOf(plan & ~marks).First());
        return Encode(LightFrom, LitCell);
    }

    private const int SampleSize = 400, EasyCalls = 5, MediumCalls = 13, MediumDoubt = 4;

    private int NextCall(Difficulty difficulty, int made, int[] unused, List<Group> groups, List<ulong> sample)
    {
        if (unused.Length == 0 || sample.Count == 0) return -1;
        if (difficulty == Difficulty.Easy) return made < EasyCalls ? unused[random.Next(unused.Length)] : -1;
        if (difficulty == Difficulty.Medium)
            return made < MediumCalls && groups.Sum(g => g.Ways) > MediumDoubt ? unused[random.Next(unused.Length)] : -1;
        // How many of the sample would still fit after each call, on average.
        var best = unused.Select(o => (Opening: o, Doubt: sample.GroupBy(s => Trace(s, o)).Sum(g => (double)g.Count() * g.Count()) / sample.Count)).MinBy(x => x.Doubt);
        return best.Doubt < sample.Count ? best.Opening : -1;
    }

    /// <summary>Different ways to lie that fit, each as likely as the next: all of them when there are few.</summary>
    private static List<ulong> Sample(List<Group> groups, Random rng)
    {
        long ways = groups.Sum(g => g.Ways);
        if (ways == 0) return [];
        var sample = new HashSet<ulong>();
        if (ways <= SampleSize)
        {
            foreach (var g in groups) AddAll(g.Crystals, g.Free, g.Left);
            return [.. sample];
        }
        for (int k = 0; k < SampleSize; k++)
        {
            long at = rng.NextInt64(ways);
            int i = 0;
            while (at >= groups[i].Ways) at -= groups[i++].Ways;
            sample.Add(groups[i].Pick(rng));
        }
        return [.. sample];

        void AddAll(ulong crystals, ulong free, int left)
        {
            if (left == 0) { sample.Add(crystals); return; }
            while (BitOperations.PopCount(free) >= left)
            {
                ulong bit = free & (~free + 1);
                free ^= bit;
                AddAll(crystals | bit, free, left - 1);
            }
        }
    }

    // ── Words ───────────────────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || IsLit(board)) return null;
        if (!IsDealt(board)) return "Choose today's cave or a new one.";
        int left = CrystalCount(board) - Marks(board);
        return left == 0 ? "Light the cave to see if you're right, or lift a mark to think again."
            : $"Call into an opening, or mark a square where a crystal must be ({left} left to mark).";
    }

    public string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (CheckResult(board) is var result && result == GameResult.InProgress) return null;
        int right = Cave.Count(c => board.GetPiece(c) == PieceType.King), count = CrystalCount(board);
        return result == GameResult.OWins ? $"{right} of {count} crystals found, at a cost of {Cost(board)}."
            : right == count ? $"Every crystal found, at a cost of {Cost(board)}."
            : $"Your crystals would answer every call just as the real ones do, so you win, at a cost of {Cost(board)}.";
    }

    private static string Square(int cell) => $"{(char)('a' + cell % Size - 1)}{Across + 1 - cell / Size}";

    /// <summary>An opening in words, by the letter of its column or the number of its row: "top c", "left 8".</summary>
    private static string Place(int opening)
    {
        string square = Square(OpeningCell(opening));
        return $"{(opening / Across) switch { 0 => "top", 1 => "right", 2 => "bottom", _ => "left" }} {(opening / Across % 2 == 0 ? square[0] : square[1])}";
    }

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (IsDeal(from)) return $"Cave No. {from - DealFrom}";
        if (from == LightFrom) return "Lit the cave";
        int opening = OpeningAt(to);
        if (opening < 0) return $"{(after.GetPiece(to) == PieceType.Mark ? "Marked" : "Unmarked")} {Square(to)}";
        int answer = after.GetCount(to);
        string heard = answer switch
        {
            Swallowed => "swallowed",
            Echo => "echo",
            _ => $"out at {Place(Enumerable.Range(0, Openings).First(o => o != opening && after.GetCount(OpeningCell(o)) == answer))}",
        };
        return $"Call {Place(opening)}: {heard}";
    }

    // ── Looks ───────────────────────────────────────────────────────

    int ICellLook.Columns(int size) => Across + 2;
    int ICellLook.Rows(int size) => Across + 3;
    bool ICellLook.IsSecret(int cell) => cell >= CrystalCells;
    string? ICellLook.SideWord(Player side) => side == Player.X ? "You" : "The cave";
    (string Glyph, bool Tinted) ICellLook.TurnIcon(Player side) => ("💎", false);

    string ICellLook.Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (OpeningAt(cell) is >= 0 and var opening)
        {
            string place = $"Opening {Place(opening)}";
            return piece == PieceType.None ? $"{place}, not used" : count switch
            {
                Swallowed => $"{place}: the call was swallowed",
                Echo => $"{place}: an echo, it came back out here",
                _ => $"{place}: joined to the other opening numbered {count - FirstPair}",
            };
        }
        if (InCave(cell)) return $"{Square(cell)}, " + piece switch
        {
            PieceType.Mark => "marked as a crystal",
            PieceType.King => "a crystal you found",
            PieceType.Miss => "marked, but no crystal here",
            PieceType.Hit => "a crystal you missed",
            _ => "dark",
        };
        return cell switch
        {
            DealCell when count > 0 => $"Cave number {count}",
            CostCell when piece == PieceType.Mark => $"Cost so far: {count}",
            _ => "",
        };
    }

    (string Text, string Class) ICellLook.Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (OpeningAt(cell) >= 0) return piece == PieceType.None ? ("○", "echo-opening") : count switch
        {
            Swallowed => ("✕", "echo-swallowed"),
            Echo => ("↩", "echo-back"),
            _ => ($"{count - FirstPair}", "echo-pair"),
        };
        if (InCave(cell)) return piece switch
        {
            PieceType.Mark => ("◆", "echo-guess"),
            PieceType.King => ("◆", "echo-right"),
            PieceType.Miss => ("✕", "echo-wrong"),
            PieceType.Hit => ("◆", "echo-missed"),
            _ => ("", "echo-dark"),
        };
        return cell switch
        {
            DealCell when count > 0 => ($"№{count}", "look-note"),
            CostCell when piece == PieceType.Mark => ($"{count}", "look-tile"),
            _ => ("", ""),
        };
    }
}
