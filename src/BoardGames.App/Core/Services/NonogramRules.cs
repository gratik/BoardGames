using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Nonograms (also Griddlers, Picross, paint by numbers), the logic picture puzzle for one. The numbers
/// beside each row and above each column are the runs of filled squares in that line, in order, with at
/// least one gap between runs: "3 1" is three filled, a gap, then one. Fill the squares so every line
/// matches its numbers and a picture appears. Crosses mark squares you know are empty.
///
/// Three sizes (the variant): 5×5, 10×10 and 15×15. Every puzzle can be solved a line at a time, without
/// guessing, and has only one answer: it is made from the deal number, and remade until a line-by-line
/// solver finishes it.
///
/// The board is a square grid: the column clues fill the top <see cref="ClueSpace"/> rows, the row clues
/// the left columns, and the picture the rest. Clue cells are marks with count = the number, plus
/// <see cref="Done"/> once their line matches. A square is empty, filled (<see cref="PieceType.Pawn"/>)
/// or crossed (<see cref="PieceType.Miss"/>). The last row keeps the deal number and whether clicks cross
/// (<see cref="CrossModeCell"/>). The deal is <c>from = <see cref="DealFrom"/> + its number</c>, the
/// day's puzzle numbered by the date. O never moves.
/// </summary>
public sealed class NonogramRules : IGameRules, IAiMoveProvider, IMoveNotation, IGameActions, IPhaseDescriber
{
    public GameType Type => GameType.Nonogram;

    public const int DealFrom = KlondikeRules.DealFrom, MaxDeal = KlondikeRules.MaxDeal, CrossFrom = 90_000, Done = 100;
    public static readonly IReadOnlyList<string> Variants = ["5×5", "10×10", "15×15"];
    private static readonly int[] Sides = [5, 10, 15];
    public static readonly int[] Sizes = Sides.Select(n => n + ClueSpaceFor(n) + 1).ToArray();

    private readonly Random _random;

    public NonogramRules() : this(new Random()) { }
    public NonogramRules(Random random) => _random = random;

    // ── The grid ────────────────────────────────────────────────────

    private static int ClueSpaceFor(int n) => (n + 1) / 2;
    public static int Side(int size) => Sides[Math.Max(0, Array.IndexOf(Sizes, size))];
    public static int ClueSpace(int size) => ClueSpaceFor(Side(size));
    /// <summary>How many rows and columns show: the clues and the picture.</summary>
    public static int Shown(int size) => Side(size) + ClueSpace(size);
    public static int DealCell(int size) => (size - 1) * size;
    public static int CrossModeCell(int size) => (size - 1) * size + 1;

    private static bool IsValidBoard(Board board) => Sizes.Contains(board.Size) && board.Depth == 1;

    /// <summary>The square at picture row <paramref name="r"/>, column <paramref name="c"/>.</summary>
    public static int Square(int size, int r, int c) => (ClueSpace(size) + r) * size + ClueSpace(size) + c;

    public static bool IsSquare(int cell, int size)
    {
        int k = ClueSpace(size), n = Side(size), r = cell / size, c = cell % size;
        return r >= k && r < k + n && c >= k && c < k + n;
    }

    public static IEnumerable<int> Squares(int size)
    {
        int n = Side(size);
        for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++) yield return Square(size, r, c);
    }

    public static bool IsClue(int cell, int size)
    {
        int k = ClueSpace(size), n = Side(size), r = cell / size, c = cell % size;
        return r < k && c >= k && c < k + n || c < k && r >= k && r < k + n;
    }

    /// <summary>The squares of row <paramref name="i"/> (or column, when <paramref name="column"/>), in order.</summary>
    public static int[] Line(int size, bool column, int i) =>
        Enumerable.Range(0, Side(size)).Select(j => column ? Square(size, j, i) : Square(size, i, j)).ToArray();

    /// <summary>The clue cells of a line, in order (top to bottom, left to right), ending next to the picture.</summary>
    private static int[] ClueCells(int size, bool column, int i, int count)
    {
        int k = ClueSpace(size);
        return Enumerable.Range(k - count, count).Select(j => column ? j * size + k + i : (k + i) * size + j).ToArray();
    }

    public static int[] Clue(Board board, bool column, int i)
    {
        int size = board.Size, k = ClueSpace(size);
        return Enumerable.Range(0, k).Select(j => column ? j * size + k + i : (k + i) * size + j)
            .Where(c => board.GetPiece(c) != PieceType.None).Select(c => board.GetCount(c) % Done).Where(v => v > 0).ToArray();
    }

    public static bool IsDealt(Board board) => board.GetCount(DealCell(board.Size)) > 0;
    public static int DealNumber(Board board) => board.GetCount(DealCell(board.Size));
    public static bool CrossMode(Board board) => board.GetCount(CrossModeCell(board.Size)) == 1;
    public static bool IsFilled(Board board, int cell) => board.GetPiece(cell) == PieceType.Pawn;
    public static bool IsCrossed(Board board, int cell) => board.GetPiece(cell) == PieceType.Miss;
    public static bool IsDeal(int from) => from > DealFrom && from <= DealFrom + MaxDeal;
    public static int DailyDeal(DateOnly day) => MinesweeperRules.DailyDeal(day);

    /// <summary>The runs of filled squares in a line.</summary>
    public static int[] Runs(IEnumerable<bool> line)
    {
        var runs = new List<int>();
        int run = 0;
        foreach (bool f in line)
        {
            if (f) run++;
            else if (run > 0) { runs.Add(run); run = 0; }
        }
        if (run > 0) runs.Add(run);
        return [.. runs];
    }

    private static bool Matches(Board board, bool column, int i) =>
        Runs(Line(board.Size, column, i).Select(c => IsFilled(board, c))).SequenceEqual(Clue(board, column, i));

    // ── Making a puzzle ─────────────────────────────────────────────

    /// <summary>The picture for deal <paramref name="number"/> on a side of <paramref name="n"/>: one that solves line by line.</summary>
    public static bool[,] Picture(int number, int n)
    {
        var rng = new Random(number * 104729 + n);
        for (int attempt = 0; ; attempt++)
        {
            var pic = new bool[n, n];
            double density = 0.44 + rng.NextDouble() * 0.1;
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++) pic[r, c] = rng.NextDouble() < density;
            // Smooth it a little, so the runs are longer and the picture less like noise.
            var smooth = (bool[,])pic.Clone();
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    int near = 0;
                    for (int dr = -1; dr <= 1; dr++)
                        for (int dc = -1; dc <= 1; dc++)
                            if ((dr != 0 || dc != 0) && r + dr >= 0 && r + dr < n && c + dc >= 0 && c + dc < n && pic[r + dr, c + dc]) near++;
                    if (near >= 5) smooth[r, c] = true;
                    else if (near <= 2) smooth[r, c] = false;
                }
            pic = smooth;
            bool emptyLine = Enumerable.Range(0, n).Any(i => Enumerable.Range(0, n).All(j => !pic[i, j]) || Enumerable.Range(0, n).All(j => !pic[j, i]));
            if (emptyLine && attempt < 500) continue;
            var rows = Enumerable.Range(0, n).Select(r => Runs(Enumerable.Range(0, n).Select(c => pic[r, c]))).ToArray();
            var cols = Enumerable.Range(0, n).Select(c => Runs(Enumerable.Range(0, n).Select(r => pic[r, c]))).ToArray();
            if (Solve(rows, cols, n) is not null || attempt >= 2000) return pic;
        }
    }

    /// <summary>
    /// Solves by lines alone: for each line, every way to place its runs that fits what is known; a square
    /// the same in all of them is settled. Repeats until nothing changes. Returns the picture, or null if it
    /// gets stuck (which would need a guess).
    /// </summary>
    public static bool[,]? Solve(int[][] rows, int[][] cols, int n)
    {
        var grid = new int[n, n]; // 0 unknown, 1 filled, 2 empty
        bool changed = true;
        while (changed)
        {
            changed = false;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < n; i++)
                {
                    bool column = pass == 1;
                    var known = Enumerable.Range(0, n).Select(j => column ? grid[j, i] : grid[i, j]).ToArray();
                    var settled = SettleLine(column ? cols[i] : rows[i], known);
                    if (settled is null) return null;
                    for (int j = 0; j < n; j++)
                        if (known[j] == 0 && settled[j] != 0)
                        {
                            if (column) grid[j, i] = settled[j]; else grid[i, j] = settled[j];
                            changed = true;
                        }
                }
        }
        var pic = new bool[n, n];
        for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
            {
                if (grid[r, c] == 0) return null;
                pic[r, c] = grid[r, c] == 1;
            }
        return pic;
    }

    /// <summary>What every placement of <paramref name="runs"/> that fits <paramref name="known"/> agrees on (0 where they differ), or null if none fits.</summary>
    public static int[]? SettleLine(int[] runs, int[] known)
    {
        int n = known.Length;
        int[]? agreed = null;
        var place = new int[n];
        void Place(int run, int start)
        {
            if (run == runs.Length)
            {
                for (int j = start; j < n; j++) if (known[j] == 1) return;
                var line = new int[n];
                for (int j = 0; j < n; j++) line[j] = 2;
                for (int r = 0; r < runs.Length; r++)
                    for (int j = 0; j < runs[r]; j++) line[place[r] + j] = 1;
                if (agreed is null) agreed = line;
                else for (int j = 0; j < n; j++) if (agreed[j] != line[j]) agreed[j] = 0;
                return;
            }
            int rest = runs.Skip(run + 1).Sum() + runs.Length - run - 1;
            for (int s = start; s + runs[run] + rest <= n; s++)
            {
                if (s > start && known[s - 1] == 1) break; // a filled square can't be left behind
                bool fits = true;
                for (int j = s; j < s + runs[run]; j++) if (known[j] == 2) { fits = false; break; }
                if (!fits || s + runs[run] < n && known[s + runs[run]] == 1) continue;
                place[run] = s;
                Place(run + 1, s + runs[run] + 1);
            }
        }
        Place(0, 0);
        return agreed;
    }

    private static void Deal(Board board, int number)
    {
        int size = board.Size, n = Side(size);
        var pic = Picture(number, n);
        for (int i = 0; i < n; i++)
        {
            var rowRuns = Runs(Enumerable.Range(0, n).Select(c => pic[i, c]));
            var colRuns = Runs(Enumerable.Range(0, n).Select(r => pic[r, i]));
            foreach (var (runs, column) in new[] { (rowRuns, false), (colRuns, true) })
            {
                var shown = runs.Length == 0 ? [0] : runs;
                var cells = ClueCells(size, column, i, shown.Length);
                for (int j = 0; j < shown.Length; j++) { board.MakeMove(cells[j], Player.None, PieceType.Mark); board.SetCount(cells[j], shown[j]); }
            }
        }
        board.SetCount(DealCell(size), number);
        RefreshClues(board);
    }

    /// <summary>Greys the clues of every line that matches.</summary>
    private static void RefreshClues(Board board)
    {
        int size = board.Size, n = Side(size), k = ClueSpace(size);
        for (int i = 0; i < n; i++)
            foreach (bool column in new[] { false, true })
            {
                bool ok = Matches(board, column, i);
                for (int j = 0; j < k; j++)
                {
                    int c = column ? j * size + k + i : (k + i) * size + j;
                    if (board.GetPiece(c) == PieceType.None) continue;
                    board.SetCount(c, board.GetCount(c) % Done + (ok ? Done : 0));
                }
            }
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board) { }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || !IsDealt(board)) return GameResult.InProgress;
        int n = Side(board.Size);
        for (int i = 0; i < n; i++)
            if (!Matches(board, false, i) || !Matches(board, true, i)) return GameResult.InProgress;
        return GameResult.XWins;
    }

    private static bool CanPlay(Board board, Player player) => player == Player.X && IsValidBoard(board) && IsDealt(board);

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (player != Player.X || !IsValidBoard(board)) return [];
        return !IsDealt(board) || CheckResult(board) == GameResult.InProgress ? [-1] : [];
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (player != Player.X || !IsValidBoard(board)) return [];
        if (!IsDealt(board)) return from == -1 || IsDeal(from) ? [DealCell(board.Size)] : [];
        if (CheckResult(board) != GameResult.InProgress) return [];
        if (from == CrossFrom) return [CrossModeCell(board.Size)];
        if (from is -1 or CrossFrom + 1 or CrossFrom + 2) return Squares(board.Size).ToList();
        return [];
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!IsValidBoard(board)) throw new ArgumentException("Not a nonogram board.", nameof(board));
        if (IsDeal(from))
        {
            if (IsDealt(board)) throw new InvalidOperationException("The puzzle is already set.");
            Deal(board, from - DealFrom);
            return;
        }
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That square can't be marked now.");
        if (from == CrossFrom) { board.SetCount(to, CrossMode(board) ? 0 : 1); return; }
        bool cross = from == CrossFrom + 2 || from == -1 && CrossMode(board);
        var now = board.GetPiece(to);
        var want = cross ? PieceType.Miss : PieceType.Pawn;
        if (from == -1 && now == want) board.UndoMove(to); // a second click clears it
        else board.MakeMove(to, Player.X, want);
        RefreshClues(board);
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        int n = Side(board.Size), good = Enumerable.Range(0, n).Count(i => Matches(board, false, i)) + Enumerable.Range(0, n).Count(i => Matches(board, true, i));
        return maximizer == Player.X ? good : -good;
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
                new GameAction($"📅 Today's puzzle (No. {today})", DealFrom + today, DealCell(board.Size), Primary: true),
                new GameAction("🎲 A new puzzle", DealFrom + _random.Next(1, MaxDeal + 1), DealCell(board.Size), Cell: DealCell(board.Size)),
            ];
        }
        if (CheckResult(board) != GameResult.InProgress) return [];
        return [new GameAction(CrossMode(board) ? "✖ Crossing: on (click to fill instead)" : "✖ Cross out squares", CrossFrom, CrossModeCell(board.Size), Primary: CrossMode(board))];
    }

    // ── The computer ────────────────────────────────────────────────

    public static int Encode(int from, int to) => (from + 1) * 10000 + to;

    /// <summary>
    /// Works a line at a time from the clues and what is marked: fixes a square marked wrongly first, then
    /// fills or crosses the first square a line settles. Never peeks at the answer.
    /// </summary>
    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (player != Player.X || !IsValidBoard(board)) return null;
        if (!IsDealt(board)) return Encode(DealFrom + _random.Next(1, MaxDeal + 1), DealCell(board.Size));
        if (CheckResult(board) != GameResult.InProgress) return null;
        if (CrossMode(board)) return Encode(CrossFrom, CrossModeCell(board.Size));
        int size = board.Size, n = Side(size);
        // What the clues alone settle, from scratch: the marks so far may be wrong.
        var rows = Enumerable.Range(0, n).Select(i => Clue(board, false, i)).ToArray();
        var cols = Enumerable.Range(0, n).Select(i => Clue(board, true, i)).ToArray();
        var answer = SolvedFromClues(board, rows, cols, n);
        if (answer is not null)
        {
            // Put right a wrong mark, then fill (Easy crosses too: it marks everything it knows).
            foreach (int cell in Squares(size))
            {
                int r = cell / size - ClueSpace(size), c = cell % size - ClueSpace(size);
                if (IsFilled(board, cell) && !answer[r, c]) return Encode(CrossFrom + 2, cell);
            }
            foreach (int cell in Squares(size))
            {
                int r = cell / size - ClueSpace(size), c = cell % size - ClueSpace(size);
                if (answer[r, c] && !IsFilled(board, cell)) return Encode(CrossFrom + 1, cell);
            }
        }
        // Clues that don't solve alone shouldn't happen; fill something so play goes on.
        var empty = Squares(size).FirstOrDefault(c => board.GetPiece(c) == PieceType.None, Squares(size).First());
        return Encode(CrossFrom + 1, empty);
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(int, int), bool[,]?> Solved = new();

    private static bool[,]? SolvedFromClues(Board board, int[][] rows, int[][] cols, int n) =>
        Solved.GetOrAdd((DealNumber(board), n), _ => Solve(rows, cols, n));

    // ── Prompts and notation ────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || toMove != Player.X) return null;
        if (!IsDealt(board)) return "Play today's puzzle, the same for everyone, or a new one.";
        if (CheckResult(board) != GameResult.InProgress) return null;
        return CrossMode(board)
            ? "Crossing: click squares you know are empty. Click again to clear a cross."
            : "Click squares to fill them. The numbers give each line's runs of filled squares, in order. A line's numbers grey out when it matches.";
    }

    public string? DescribeResult(Board board, Func<Player, string> name) => $"Puzzle {DealNumber(board)} solved!";

    private static string Place(int cell, int size) =>
        $"row {cell / size - ClueSpace(size) + 1}, column {cell % size - ClueSpace(size) + 1}";

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (IsDeal(from)) return $"Puzzle {from - DealFrom}";
        if (from == CrossFrom) return CrossMode(after) ? "Cross mode on" : "Cross mode off";
        if (!IsSquare(to, before.Size)) return null;
        return after.GetPiece(to) switch
        {
            PieceType.Pawn => $"Filled {Place(to, before.Size)}",
            PieceType.Miss => $"Crossed {Place(to, before.Size)}",
            _ => $"Cleared {Place(to, before.Size)}",
        };
    }
}
