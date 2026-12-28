using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Minesweeper, the logic puzzle for one: a field of covered squares, some hiding mines. Uncover a square
/// and it shows how many of its eight neighbours hide a mine; uncover a mine and the game is lost.
/// Plant a flag where you're sure a mine is. Clicking a number whose flags are all placed uncovers the
/// rest of its neighbours. Win by uncovering every square without a mine. Every game starts with an
/// opening already uncovered, so the first click is never a guess.
///
/// Three fields (the variant): Beginner 9×9 with 10 mines, Intermediate 16×16 with 40, Expert 30×16 with
/// 99. The board is a square grid a little bigger than the field: the field fills the top-left corner;
/// the row below it keeps the state (<see cref="DealCell"/>: the deal number, <see cref="FlagModeCell"/>:
/// whether clicks plant flags), and the last row keeps where the mines are, 30 squares to a cell, which is
/// never sent to the browser (<see cref="IsSecret"/>).
///
/// A square's piece: none while covered, <see cref="PieceType.Pawn"/> uncovered (count = the number),
/// <see cref="PieceType.Mark"/> flagged; when the game is over, mines show as <see cref="PieceType.Hit"/>
/// (the one that went off: count 1) and wrong flags as <see cref="PieceType.Miss"/>.
///
/// The deal is <c>from = <see cref="DealFrom"/> + its number</c> (as the patience games), and the day's
/// puzzle is the deal numbered by the date. Flag mode is <see cref="FlagFrom"/>. O never moves.
/// </summary>
public sealed class MinesweeperRules : IGameRules, IAiMoveProvider, IMoveNotation, IGameActions, IPhaseDescriber
{
    public GameType Type => GameType.Minesweeper;

    public const int DealFrom = KlondikeRules.DealFrom, MaxDeal = KlondikeRules.MaxDeal, FlagFrom = 90_000;
    public static readonly IReadOnlyList<string> Variants = ["Beginner (9×9, 10 mines)", "Intermediate (16×16, 40 mines)", "Expert (30×16, 99 mines)"];
    public static readonly int[] Sizes = [11, 18, 32];
    private static readonly (int Cols, int Rows, int Mines)[] Fields = [(9, 9, 10), (16, 16, 40), (30, 16, 99)];

    private readonly Random _random;

    public MinesweeperRules() : this(new Random()) { }
    public MinesweeperRules(Random random) => _random = random;

    // ── The field ───────────────────────────────────────────────────

    public static int FieldOf(int size) => Math.Max(0, Array.IndexOf(Sizes, size));
    public static int Cols(int size) => Fields[FieldOf(size)].Cols;
    public static int Rows(int size) => Fields[FieldOf(size)].Rows;
    public static int Mines(int size) => Fields[FieldOf(size)].Mines;
    public static int DealCell(int size) => Rows(size) * size;
    public static int FlagModeCell(int size) => Rows(size) * size + 1;
    public static bool IsSecret(int index, int size) => index / size == size - 1;

    private static bool IsValidBoard(Board board) => Sizes.Contains(board.Size) && board.Depth == 1;

    public static bool InField(int cell, int size) => cell >= 0 && cell % size < Cols(size) && cell / size < Rows(size);

    public static IEnumerable<int> Field(int size)
    {
        int cols = Cols(size), rows = Rows(size);
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++) yield return r * size + c;
    }

    public static IEnumerable<int> Neighbours(int cell, int size)
    {
        int r = cell / size, c = cell % size, cols = Cols(size), rows = Rows(size);
        for (int dr = -1; dr <= 1; dr++)
            for (int dc = -1; dc <= 1; dc++)
                if ((dr != 0 || dc != 0) && r + dr >= 0 && r + dr < rows && c + dc >= 0 && c + dc < cols)
                    yield return (r + dr) * size + c + dc;
    }

    /// <summary>The square's place in the field, 0 upwards, row by row.</summary>
    private static int Ordinal(int cell, int size) => cell / size * Cols(size) + cell % size;

    public static bool IsMine(Board board, int cell)
    {
        int k = Ordinal(cell, board.Size);
        return (board.GetCount((board.Size - 1) * board.Size + k / 30) >> (k % 30) & 1) == 1;
    }

    private static void SetMine(Board board, int cell)
    {
        int k = Ordinal(cell, board.Size), at = (board.Size - 1) * board.Size + k / 30;
        board.SetCount(at, board.GetCount(at) | 1 << (k % 30));
    }

    public static int Adjacent(Board board, int cell) => Neighbours(cell, board.Size).Count(n => IsMine(board, n));

    public static bool IsDealt(Board board) => board.GetCount(DealCell(board.Size)) > 0;
    public static int DealNumber(Board board) => board.GetCount(DealCell(board.Size));
    public static bool FlagMode(Board board) => board.GetCount(FlagModeCell(board.Size)) == 1;
    public static bool IsCovered(Board board, int cell) => board.GetPiece(cell) is PieceType.None or PieceType.Mark;
    public static bool IsFlagged(Board board, int cell) => board.GetPiece(cell) == PieceType.Mark;
    public static bool IsOpen(Board board, int cell) => board.GetPiece(cell) == PieceType.Pawn;
    public static int Flags(Board board) => Field(board.Size).Count(c => IsFlagged(board, c));

    public static bool IsDeal(int from) => from > DealFrom && from <= DealFrom + MaxDeal;

    /// <summary>Today's puzzle: the deal numbered by the days since 2025 began (the same everywhere, by UTC).</summary>
    public static int DailyDeal(DateOnly day) => Math.Clamp(day.DayNumber - new DateOnly(2025, 1, 1).DayNumber + 1, 1, MaxDeal);

    /// <summary>
    /// Lays the mines for deal <paramref name="number"/> and uncovers the biggest opening, so no game starts
    /// with a guess. The same number always gives the same field.
    /// </summary>
    private static void Deal(Board board, int number)
    {
        int size = board.Size, mines = Mines(size);
        var field = Field(size).ToArray();
        var rng = new Random(number * 7919 + FieldOf(size));
        foreach (int cell in field.OrderBy(_ => rng.Next()).Take(mines)) SetMine(board, cell);
        board.SetCount(DealCell(size), number);
        // The start: the zero square whose opening is biggest (the first in the field on a tie).
        int best = -1, bestSize = 0;
        var seen = new HashSet<int>();
        foreach (int cell in field)
        {
            if (IsMine(board, cell) || Adjacent(board, cell) != 0 || seen.Contains(cell)) continue;
            var region = Flood(board, cell);
            seen.UnionWith(region);
            if (region.Count > bestSize) { bestSize = region.Count; best = cell; }
        }
        if (best < 0) best = field.Where(c => !IsMine(board, c)).MinBy(c => Adjacent(board, c));
        Uncover(board, best);
    }

    /// <summary>The squares uncovered by opening <paramref name="start"/>: zeros spread to their neighbours.</summary>
    private static HashSet<int> Flood(Board board, int start)
    {
        var region = new HashSet<int> { start };
        var queue = new Queue<int>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            int cell = queue.Dequeue();
            if (Adjacent(board, cell) != 0) continue;
            foreach (int n in Neighbours(cell, board.Size))
                if (!IsMine(board, n) && region.Add(n)) queue.Enqueue(n);
        }
        return region;
    }

    private static void Uncover(Board board, int cell)
    {
        foreach (int c in Flood(board, cell))
        {
            if (IsOpen(board, c) || IsFlagged(board, c) && c != cell) continue;
            board.MakeMove(c, Player.X, PieceType.Pawn);
            board.SetCount(c, Adjacent(board, c));
        }
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board) { }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || !IsDealt(board)) return GameResult.InProgress;
        if (Field(board.Size).Any(c => board.GetPiece(c) == PieceType.Hit && board.GetCount(c) == 1)) return GameResult.OWins;
        return Field(board.Size).All(c => IsMine(board, c) || IsOpen(board, c)) ? GameResult.XWins : GameResult.InProgress;
    }

    private static bool CanPlay(Board board, Player player) =>
        player == Player.X && IsValidBoard(board) && IsDealt(board) && !Field(board.Size).Any(c => board.GetPiece(c) == PieceType.Hit);

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (player != Player.X || !IsValidBoard(board)) return [];
        if (!IsDealt(board)) return [-1];
        return CanPlay(board, player) && CheckResult(board) == GameResult.InProgress ? [-1] : [];
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (player != Player.X || !IsValidBoard(board)) return [];
        if (!IsDealt(board)) return from == -1 || IsDeal(from) ? [DealCell(board.Size)] : [];
        if (!CanPlay(board, player) || CheckResult(board) != GameResult.InProgress) return [];
        if (from == FlagFrom) return [FlagModeCell(board.Size)];
        if (from == -1) return Field(board.Size).Where(c => CanClick(board, c)).ToList();
        if (from >= FlagFrom + 1 && from <= FlagFrom + 2) return Field(board.Size).Where(c => IsCovered(board, c)).ToList(); // the computer's flag or uncover
        return [];
    }

    /// <summary>A covered square, or a number with as many flags round it as it says and covered squares left.</summary>
    private static bool CanClick(Board board, int cell)
    {
        if (IsCovered(board, cell)) return !(IsFlagged(board, cell) && !FlagMode(board));
        if (!IsOpen(board, cell) || FlagMode(board)) return false;
        var around = Neighbours(cell, board.Size).ToList();
        return board.GetCount(cell) > 0 && around.Count(n => IsFlagged(board, n)) == board.GetCount(cell) && around.Any(n => board.GetPiece(n) == PieceType.None);
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!IsValidBoard(board)) throw new ArgumentException("Not a Minesweeper board.", nameof(board));
        if (IsDeal(from))
        {
            if (IsDealt(board)) throw new InvalidOperationException("The field is already laid.");
            Deal(board, from - DealFrom);
            return;
        }
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That square can't be clicked now.");
        if (from == FlagFrom) { board.SetCount(to, FlagMode(board) ? 0 : 1); return; }
        bool flag = from == FlagFrom + 1 || from == -1 && FlagMode(board);
        if (flag)
        {
            if (IsFlagged(board, to)) board.UndoMove(to);
            else board.MakeMove(to, Player.X, PieceType.Mark);
            return;
        }
        if (IsOpen(board, to))
        {
            // A chord: every unflagged neighbour.
            foreach (int n in Neighbours(to, board.Size).Where(n => board.GetPiece(n) == PieceType.None).ToList())
                if (!Open(board, n)) break;
            return;
        }
        if (IsFlagged(board, to)) board.UndoMove(to);
        Open(board, to);
    }

    /// <summary>Uncovers a square; a mine ends the game and shows every mine and wrong flag.</summary>
    private static bool Open(Board board, int cell)
    {
        if (!IsMine(board, cell)) { Uncover(board, cell); return true; }
        foreach (int c in Field(board.Size))
        {
            if (IsMine(board, c) && !IsFlagged(board, c)) { board.MakeMove(c, Player.O, PieceType.Hit); board.SetCount(c, c == cell ? 1 : 0); }
            else if (!IsMine(board, c) && IsFlagged(board, c)) board.MakeMove(c, Player.X, PieceType.Miss);
        }
        return false;
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        int open = Field(board.Size).Count(c => IsOpen(board, c));
        return maximizer == Player.X ? open : -open;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Actions ─────────────────────────────────────────────────────

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (player != Player.X || !IsValidBoard(board)) return [];
        if (!IsDealt(board))
        {
            int today = DailyDeal(DateOnly.FromDateTime(DateTime.UtcNow));
            return
            [
                new GameAction($"📅 Today's field (No. {today})", DealFrom + today, DealCell(board.Size), Primary: true),
                new GameAction("🎲 A new field", DealFrom + _random.Next(1, MaxDeal + 1), DealCell(board.Size), Cell: DealCell(board.Size)),
            ];
        }
        if (!CanPlay(board, player) || CheckResult(board) != GameResult.InProgress) return [];
        return [new GameAction(FlagMode(board) ? "🚩 Flagging: on (click to uncover instead)" : "🚩 Plant flags", FlagFrom, FlagModeCell(board.Size), Primary: FlagMode(board))];
    }

    // ── The computer ────────────────────────────────────────────────

    public static int Encode(int from, int to) => (from + 1) * 10000 + to;

    /// <summary>
    /// Plays from what shows, never the mines: first anything certain (a number whose mines are all
    /// flagged frees the rest; one with as many covered squares as mines left has them all), then, for
    /// Medium and Hard, what two neighbouring numbers prove together; then the safest-looking guess.
    /// </summary>
    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (player != Player.X || !IsValidBoard(board)) return null;
        if (!IsDealt(board)) return Encode(DealFrom + _random.Next(1, MaxDeal + 1), DealCell(board.Size));
        if (!CanPlay(board, player) || CheckResult(board) != GameResult.InProgress) return null;
        if (FlagMode(board)) return Encode(FlagFrom, FlagModeCell(board.Size));
        var (mines, safe) = Deduce(board, difficulty != Difficulty.Easy);
        if (safe.Count > 0) return Encode(FlagFrom + 2, safe.Min());
        if (mines.Count > 0) return Encode(FlagFrom + 1, mines.Min());
        return Encode(FlagFrom + 2, Guess(board, difficulty));
    }

    /// <summary>Covered squares known to be mines (and not yet flagged) and known to be safe.</summary>
    public static (HashSet<int> Mines, HashSet<int> Safe) Deduce(Board board, bool pairs)
    {
        int size = board.Size;
        var mines = new HashSet<int>(Field(size).Where(c => IsFlagged(board, c)));
        var safe = new HashSet<int>();
        // Each number's covered neighbours (not known) and how many mines among them are still unplaced.
        List<(HashSet<int> Cells, int Mines)> Constraints() =>
            Field(size).Where(c => IsOpen(board, c) && board.GetCount(c) > 0)
                .Select(c =>
                {
                    var around = Neighbours(c, size).Where(n => IsCovered(board, n)).ToList();
                    var cells = around.Where(n => !mines.Contains(n) && !safe.Contains(n)).ToHashSet();
                    return (cells, board.GetCount(c) - around.Count(mines.Contains));
                })
                .Where(x => x.cells.Count > 0).ToList();
        bool changed = true;
        for (int pass = 0; changed && pass < 50; pass++)
        {
            changed = false;
            var cons = Constraints();
            foreach (var (cells, left) in cons)
            {
                if (left == 0) changed |= Add(safe, cells);
                else if (left == cells.Count) changed |= Add(mines, cells);
            }
            if (changed || !pairs) continue;
            // Two numbers whose squares nest: the difference holds the difference in mines.
            for (int i = 0; i < cons.Count && !changed; i++)
                for (int j = 0; j < cons.Count && !changed; j++)
                {
                    if (i == j || !cons[i].Cells.IsSubsetOf(cons[j].Cells)) continue;
                    var rest = cons[j].Cells.Except(cons[i].Cells).ToHashSet();
                    if (rest.Count == 0) continue;
                    int diff = cons[j].Mines - cons[i].Mines;
                    if (diff == 0) changed |= Add(safe, rest);
                    else if (diff == rest.Count) changed |= Add(mines, rest);
                }
        }
        mines.RemoveWhere(c => IsFlagged(board, c));
        return (mines, safe);

        static bool Add(HashSet<int> set, IEnumerable<int> cells)
        {
            bool any = false;
            foreach (int c in cells) any |= set.Add(c);
            return any;
        }
    }

    /// <summary>The covered square least likely to be a mine, as far as the numbers round it say.</summary>
    private int Guess(Board board, Difficulty difficulty)
    {
        int size = board.Size;
        var covered = Field(size).Where(c => board.GetPiece(c) == PieceType.None).ToList();
        if (difficulty == Difficulty.Easy) return covered[_random.Next(covered.Count)];
        int unknown = covered.Count, left = Mines(size) - Flags(board);
        double background = unknown > 0 ? (double)left / unknown : 1;
        double Risk(int cell)
        {
            double worst = -1;
            foreach (int n in Neighbours(cell, size).Where(n => IsOpen(board, n)))
            {
                var around = Neighbours(n, size).Where(m => IsCovered(board, m)).ToList();
                int need = board.GetCount(n) - around.Count(m => IsFlagged(board, m));
                int free = around.Count(m => !IsFlagged(board, m));
                if (free > 0) worst = Math.Max(worst, (double)need / free);
            }
            double risk = worst >= 0 ? worst : background;
            // Hard prefers corners and edges when nothing better shows: they open up more.
            if (difficulty == Difficulty.Hard && worst < 0) risk -= Neighbours(cell, size).Count() < 8 ? 0.01 : 0;
            return risk;
        }
        return covered.MinBy(c => (Risk(c), c));
    }

    // ── Prompts and notation ────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || toMove != Player.X) return null;
        if (!IsDealt(board)) return "Play today's field, the same for everyone, or a new one. An opening is uncovered to start you off.";
        if (CheckResult(board) != GameResult.InProgress) return null;
        int left = Mines(board.Size) - Flags(board);
        string flags = left < 0 ? $"You have {Counted.Of(-left, "flag")} too many" : $"{Counted.Of(left, "mine")} not flagged";
        return FlagMode(board)
            ? $"Flagging: click covered squares to plant or lift a flag. {flags}."
            : $"Click a square to uncover it. A number says how many mines touch it. {flags}. Click a number whose flags are all down to uncover the rest round it.";
    }

    public string? DescribeResult(Board board, Func<Player, string> name) =>
        CheckResult(board) == GameResult.XWins ? $"Field {DealNumber(board)} cleared!" : $"A mine went off. Field {DealNumber(board)}: try it again by its number.";

    private static string Square(int cell, int size) => $"{(char)('A' + cell % size % 26)}{(cell % size >= 26 ? "'" : "")}{cell / size + 1}";

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (IsDeal(from)) return $"Field {from - DealFrom}";
        if (from == FlagFrom) return FlagMode(after) ? "Flag mode on" : "Flag mode off";
        if (IsFlagged(after, to) && !IsFlagged(before, to)) return $"Flagged {Square(to, before.Size)}";
        if (IsFlagged(before, to) && !IsFlagged(after, to) && !IsOpen(after, to)) return $"Lifted the flag on {Square(to, before.Size)}";
        if (after.GetPiece(to) == PieceType.Hit || Field(after.Size).Any(c => after.GetPiece(c) == PieceType.Hit && after.GetCount(c) == 1)) return $"{Square(to, before.Size)}: a mine!";
        int opened = Field(after.Size).Count(c => IsOpen(after, c)) - Field(before.Size).Count(c => IsOpen(before, c));
        return IsOpen(before, to) ? $"Cleared round {Square(to, before.Size)} ({opened})" : opened > 1 ? $"Uncovered {Square(to, before.Size)} (+{opened})" : $"Uncovered {Square(to, before.Size)}";
    }
}
