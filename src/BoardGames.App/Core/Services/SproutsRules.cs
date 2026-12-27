using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Sprouts, John Conway and Michael Paterson's pencil-and-paper game of 1967. A few spots on a sheet;
/// on your turn draw a line from a spot to another spot (or back to itself) and put a new spot on it.
/// Lines may not cross a line or pass through a spot, and no spot may have more than three lines
/// at it. Whoever can't move loses (in the "last move loses" game, wins).
///
/// The sheet is a fine grid, <see cref="Size"/> square: row 0 keeps the game's state, the rest is
/// paper. Lines are 4-connected runs of cells, which can't cross one another. A spot is a cell
/// (owner X, Pawn) whose count is its lines + 4 × its number; a line cell is owned by whoever drew it
/// (Arrow), its count the bits of the neighbours it joins (1 up, 2 right, 4 down, 8 left); a line
/// still being drawn is marked Hit.
///
/// Drawing is by clicks: pick a spot, then click another spot (or the same one) and the shortest
/// line through free paper is drawn; or click a free cell to draw only that far, and carry on from
/// there, to steer the line round other spots. The new spot goes near the middle of the line, where
/// it runs straight if it can. State cells: <see cref="StartCell"/> (the spot a line in progress
/// started from, + 1), <see cref="HeadCell"/> (its end, + 1) and <see cref="LastCell"/> (whoever
/// finished the last line).
/// </summary>
public sealed class SproutsRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.Sprouts;

    public const int Size = 25, StartCell = 0, HeadCell = 1, LastCell = 2, MaxLines = 3;
    public const int Up = 1, Right = 2, Down = 4, Left = 8;
    public static readonly IReadOnlyList<string> Variants = ["3 spots", "2 spots", "4 spots", "3 spots, last move loses"];

    private static readonly (int R, int C)[][] Starts =
    [
        [(8, 12), (16, 7), (16, 17)],
        [(12, 7), (12, 17)],
        [(8, 8), (8, 16), (16, 8), (16, 16)],
        [(8, 12), (16, 7), (16, 17)],
    ];

    private readonly Random _random;

    public SproutsRules() : this(new Random()) { }
    public SproutsRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    public static bool IsPaper(int cell) => cell >= Size && cell < Size * Size;
    public static bool Misere(Board board) => board.Variant == 3;

    public static bool IsSpot(Board board, int cell) => IsPaper(cell) && board[cell] != Player.None && board.GetPiece(cell) == PieceType.Pawn;
    public static int Lines(Board board, int spot) => board.GetCount(spot) % 4;
    public static int SpotNumber(Board board, int spot) => board.GetCount(spot) / 4;
    public static int Lives(Board board, int spot) => MaxLines - Lines(board, spot);
    private static bool IsFree(Board board, int cell) => IsPaper(cell) && board[cell] == Player.None;

    public static int Drawing(Board board) => board.GetCount(StartCell) - 1;
    public static int Head(Board board) => board.GetCount(HeadCell) - 1;

    private static IEnumerable<int> Spots(Board board)
    {
        for (int i = Size; i < Size * Size; i++) if (IsSpot(board, i)) yield return i;
    }

    private static readonly (int Dr, int Dc, int Bit)[] Dirs = [(-1, 0, Up), (0, 1, Right), (1, 0, Down), (0, -1, Left)];

    private static IEnumerable<int> Neighbours(int cell)
    {
        int r = cell / Size, c = cell % Size;
        foreach (var (dr, dc, _) in Dirs)
        {
            int rr = r + dr, cc = c + dc;
            if (rr >= 1 && rr < Size && cc >= 0 && cc < Size) yield return rr * Size + cc;
        }
    }

    private static int BitToward(int from, int to) =>
        to == from - Size ? Up : to == from + 1 ? Right : to == from + Size ? Down : to == from - 1 ? Left : 0;

    // ── Setting up ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        var starts = Starts[Math.Clamp(board.Variant, 0, Starts.Length - 1)];
        for (int k = 0; k < starts.Length; k++)
        {
            int cell = starts[k].R * Size + starts[k].C;
            board.MakeMove(cell, Player.X, PieceType.Pawn);
            board.SetCount(cell, 4 * (k + 1));
        }
    }

    // ── Routes ──────────────────────────────────────────────────────

    /// <summary>
    /// The shortest run of free cells from a neighbour of <paramref name="from"/> (a spot, or the end of
    /// a line in progress) to <paramref name="target"/>: a free cell (the run ends on it) or a spot (the
    /// run ends next to it). A loop from a spot back to itself leaves by one neighbour and comes back by
    /// another. Null when there's no way through.
    /// </summary>
    private static List<int>? Route(Board board, int from, int target)
    {
        bool toSpot = IsSpot(board, target);
        if (toSpot && target == from)
        {
            List<int>? best = null;
            foreach (int first in Neighbours(from).Where(n => IsFree(board, n)))
            {
                var path = Search(board, [first], c => c != first && Neighbours(c).Contains(from));
                if (path != null && (best == null || path.Count < best.Count)) best = path;
            }
            return best;
        }
        var seeds = Neighbours(from).Where(n => IsFree(board, n)).ToList();
        return toSpot ? Search(board, seeds, c => Neighbours(c).Contains(target)) : Search(board, seeds, c => c == target);
    }

    private static List<int>? Search(Board board, List<int> seeds, Func<int, bool> arrived)
    {
        var prev = new Dictionary<int, int>();
        var queue = new Queue<int>();
        foreach (int n in seeds) if (prev.TryAdd(n, -1)) queue.Enqueue(n);
        while (queue.Count > 0)
        {
            int cell = queue.Dequeue();
            if (arrived(cell))
            {
                var path = new List<int>();
                for (int c = cell; c >= 0; c = prev[c]) path.Add(c);
                path.Reverse();
                return path;
            }
            foreach (int n in Neighbours(cell))
                if (IsFree(board, n) && prev.TryAdd(n, cell)) queue.Enqueue(n);
        }
        return null;
    }

    /// <summary>Free cells reachable from <paramref name="from"/>'s free neighbours.</summary>
    private static HashSet<int> Reach(Board board, int from)
    {
        var seen = new HashSet<int>();
        var queue = new Queue<int>();
        foreach (int n in Neighbours(from)) if (IsFree(board, n) && seen.Add(n)) queue.Enqueue(n);
        while (queue.Count > 0)
        {
            int cell = queue.Dequeue();
            foreach (int n in Neighbours(cell)) if (IsFree(board, n) && seen.Add(n)) queue.Enqueue(n);
        }
        return seen;
    }

    /// <summary>The cells of the line in progress, from the start spot's side to the head.</summary>
    private static List<int> PendingPath(Board board)
    {
        var path = new List<int>();
        int start = Drawing(board);
        if (start < 0) return path;
        int prevCell = start, cell = Neighbours(start).FirstOrDefault(n => board.GetPiece(n) == PieceType.Hit && (board.GetCount(n) & BitToward(n, start)) != 0, -1);
        while (cell >= 0)
        {
            path.Add(cell);
            int next = -1;
            foreach (int n in Neighbours(cell))
                if (n != prevCell && board.GetPiece(n) == PieceType.Hit && (board.GetCount(cell) & BitToward(cell, n)) != 0) { next = n; break; }
            prevCell = cell; cell = next;
        }
        return path;
    }

    // ── Moves ───────────────────────────────────────────────────────

    /// <summary>Spots a line from <paramref name="from"/> can finish at: a spot with a life beside the free paper it reaches; the start spot itself needs two lives and a second way in.</summary>
    private static List<int> SpotTargets(Board board, int from, int startSpot, HashSet<int>? reach = null)
    {
        reach ??= Reach(board, from);
        var spots = new HashSet<int>();
        foreach (int cell in reach)
            foreach (int n in Neighbours(cell))
                if (IsSpot(board, n) && Lives(board, n) > 0) spots.Add(n);
        bool underWay = from != startSpot;
        // A line under way can finish at a spot right beside its end (but not go back the way it left).
        if (underWay)
            foreach (int n in Neighbours(from))
                if (IsSpot(board, n) && Lives(board, n) > 0 && !(n == startSpot && (board.GetCount(from) & BitToward(from, n)) != 0)) spots.Add(n);
        if (spots.Contains(startSpot))
        {
            int ways = Neighbours(startSpot).Count(n => reach.Contains(n)) + (underWay && Neighbours(from).Contains(startSpot) && (board.GetCount(from) & BitToward(from, startSpot)) == 0 ? 1 : 0);
            if (Lives(board, startSpot) < 2 || ways < (underWay ? 1 : 2) || !underWay && Route(board, startSpot, startSpot) == null) spots.Remove(startSpot);
        }
        return [.. spots];
    }

    /// <summary>Where a click can take the line from <paramref name="from"/>: spots it can finish at, and free cells from which it still could.</summary>
    private static List<int> Targets(Board board, int from, int startSpot)
    {
        var reach = Reach(board, from);
        var targets = SpotTargets(board, from, startSpot, reach);
        if (targets.Count == 0) return targets;
        var prev = Routes(board, from);
        var seen = new int[board.CellCount]; // which cell's search last came by, so that nothing needs clearing
        var queue = new Queue<int>();
        foreach (int cell in reach)
            if (Finishes(cell)) targets.Add(cell);
        return targets;

        // Whether a line steered to this cell could still finish at a spot. Nearly always the first few cells
        // looked at say yes, so stop there; working it all out for every free cell took the server seconds.
        bool Finishes(int cell)
        {
            int mark = cell + 1;
            for (int c = cell; c >= 0; c = prev[c]) seen[c] = mark; // the line itself is in the way
            bool backToStart = false;
            queue.Clear();
            queue.Enqueue(cell);
            while (queue.Count > 0)
                foreach (int n in Neighbours(queue.Dequeue()))
                {
                    if (IsSpot(board, n) && Lives(board, n) > 0)
                    {
                        if (n != startSpot) return true;
                        backToStart = true;
                    }
                    else if (IsFree(board, n) && seen[n] != mark) { seen[n] = mark; queue.Enqueue(n); }
                }
            if (!backToStart) return false;

            // Only its own start is left, and a loop has rules of its own.
            var trial = board.Clone();
            for (int c = cell; c >= 0; c = prev[c]) trial.MakeMove(c, Player.X, PieceType.Hit);
            return SpotTargets(trial, cell, startSpot).Count > 0;
        }
    }

    /// <summary>For each free cell a line from <paramref name="from"/> can reach, the cell before it on the shortest way there (−1 for the first).</summary>
    private static Dictionary<int, int> Routes(Board board, int from)
    {
        var prev = new Dictionary<int, int>();
        var queue = new Queue<int>();
        foreach (int n in Neighbours(from)) if (IsFree(board, n) && prev.TryAdd(n, -1)) queue.Enqueue(n);
        while (queue.Count > 0)
        {
            int cell = queue.Dequeue();
            foreach (int n in Neighbours(cell)) if (IsFree(board, n) && prev.TryAdd(n, cell)) queue.Enqueue(n);
        }
        return prev;
    }

    /// <summary>Whether a line can be drawn anywhere: a spot with a life reaches another (or itself, with two) through free paper.</summary>
    public static bool AnyMove(Board board) => Spots(board).Any(s => Lives(board, s) > 0 && SpotTargets(board, s, s).Count > 0);

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || player is not (Player.X or Player.O) || CheckResult(board) != GameResult.InProgress) return [];
        if (Drawing(board) >= 0) return board[HeadCell] == player ? [Head(board)] : [];
        return Spots(board).Where(s => Lives(board, s) > 0 && SpotTargets(board, s, s).Count > 0).ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!GetAvailableMoves(board, player).Contains(from)) return [];
        int start = Drawing(board) >= 0 ? Drawing(board) : from;
        return Targets(board, from, start);
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("Draw a line through free paper to a spot with fewer than three lines.");
        Apply(board, from, to, player);
    }

    /// <summary>Draws from <paramref name="from"/> to <paramref name="to"/> without checking it (the computer's own lines, already checked).</summary>
    private static void Apply(Board board, int from, int to, Player player)
    {
        int start = Drawing(board) >= 0 ? Drawing(board) : from;
        bool besideEnd = !IsSpot(board, from) && IsSpot(board, to) && Neighbours(from).Contains(to);
        var run = besideEnd ? [] : Route(board, from, to) ?? throw new InvalidOperationException("No way through.");
        // Lay the run as a line in progress, joined to where it came from.
        int prevCell = from;
        foreach (int cell in run)
        {
            board.MakeMove(cell, player, PieceType.Hit);
            board.SetCount(cell, BitToward(cell, prevCell));
            if (!IsSpot(board, prevCell)) board.SetCount(prevCell, board.GetCount(prevCell) | BitToward(prevCell, cell));
            prevCell = cell;
        }
        if (!IsSpot(board, to))
        {
            board.SetCount(StartCell, start + 1);
            board.MakeMove(HeadCell, player, PieceType.Mark);
            board.SetCount(HeadCell, to + 1);
            return;
        }
        // Finished: join the end to the spot, make it a line, and sprout the new spot.
        board.SetCount(prevCell, board.GetCount(prevCell) | BitToward(prevCell, to));
        Finish(board, start, to, player);
    }

    private static void Finish(Board board, int start, int end, Player player)
    {
        var path = new List<int>();
        // Rebuild the whole line from the start spot.
        board.SetCount(StartCell, start + 1);
        path = PendingPath(board);
        int number = Spots(board).Max(s => SpotNumber(board, s)) + 1;
        foreach (int cell in path) board.MakeMove(cell, player, PieceType.Arrow);
        int sprout = SproutCell(board, path);
        int bits = board.GetCount(sprout);
        board.MakeMove(sprout, Player.X, PieceType.Pawn);
        board.SetCount(sprout, 2 + 4 * number);
        _ = bits;
        board.SetCount(start, board.GetCount(start) + 1);
        board.SetCount(end, board.GetCount(end) + 1);
        board.SetCount(StartCell, 0);
        board.UndoMove(HeadCell);
        board.MakeMove(LastCell, player, PieceType.Mark);
    }

    /// <summary>The new spot: the cell nearest the middle of the line where it runs straight (so both sides can reach it), else the middle.</summary>
    private static int SproutCell(Board board, List<int> path)
    {
        int mid = path.Count / 2;
        for (int d = 0; d <= mid; d++)
            foreach (int k in new[] { mid - d, mid + d })
            {
                if (k < 0 || k >= path.Count) continue;
                int bits = board.GetCount(path[k]);
                if (bits == (Up | Down) || bits == (Left | Right)) return path[k];
            }
        return path[mid];
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || Drawing(board) >= 0 || AnyMove(board)) return GameResult.InProgress;
        var last = board[LastCell];
        if (last == Player.None) return GameResult.Draw; // no line could ever be drawn
        return (Misere(board) ? (last == Player.X ? Player.O : Player.X) : last).WinFor();
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;
    public int HeuristicEvaluate(Board board, Player maximizer) => 0;

    // ── The computer ────────────────────────────────────────────────

    private long _nodes;
    private System.Diagnostics.Stopwatch _clock = new();
    private long _limitMs;

    /// <summary>Lines the computer considers: the shortest line between each pair of spots that can be joined, and each loop.</summary>
    private static List<(int From, int To)> Candidates(Board board)
    {
        var list = new List<(int, int)>();
        foreach (int s in Spots(board))
        {
            if (Lives(board, s) == 0) continue;
            foreach (int t in SpotTargets(board, s, s))
                if (t >= s) list.Add((s, t));
        }
        return list;
    }

    private static Board After(Board board, int from, int to, Player player)
    {
        var next = board.Clone();
        Apply(next, from, to, player);
        return next;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var moves = GetAvailableMoves(board, player);
        if (moves.Count == 0) return null;
        if (Drawing(board) >= 0)
        {
            // Only the computer's own finished lines are drawn in one go, so this is a person's line: finish it.
            int head = Head(board);
            var spot = SpotTargets(board, head, Drawing(board)).FirstOrDefault(-1);
            return spot < 0 ? null : (head + 1) * 10000 + spot;
        }
        var candidates = Candidates(board).OrderBy(_ => _random.Next()).ToList();
        if (candidates.Count == 0) return null;
        if (difficulty == Difficulty.Easy) { var (f, t) = candidates[0]; return (f + 1) * 10000 + t; }
        int depth = difficulty == Difficulty.Hard ? 8 : 2;
        _limitMs = difficulty == Difficulty.Hard ? 2000 : 600;
        _clock = System.Diagnostics.Stopwatch.StartNew();
        _nodes = 0;
        int best = int.MinValue; (int From, int To) choice = candidates[0];
        foreach (var (f, t) in candidates)
        {
            var next = After(board, f, t, player);
            int score = -Search(next, player == Player.X ? Player.O : Player.X, depth - 1);
            if (score > best) { best = score; choice = (f, t); }
            if (_clock.ElapsedMilliseconds > _limitMs) break;
        }
        return (choice.From + 1) * 10000 + choice.To;
    }

    /// <summary>
    /// The mover's prospects: a win or loss when the game is over; else, at the depth limit, a guess from
    /// the parity of the lines that seem left (each line uses up one life in all, and a lone spot's
    /// lives are wasted).
    /// </summary>
    private int Search(Board board, Player toMove, int depth)
    {
        _nodes++;
        var candidates = Candidates(board);
        if (candidates.Count == 0)
        {
            // Nobody can move: the one who just moved made the last line.
            return Misere(board) ? 100 + depth : -100 - depth;
        }
        if (depth <= 0 || _clock.ElapsedMilliseconds > _limitMs)
        {
            int live = Spots(board).Where(s => Lives(board, s) > 0 && SpotTargets(board, s, s).Count > 0).Sum(s => Lives(board, s));
            int left = Math.Max(1, live - 1);
            bool moverMakesLast = left % 2 == 1;
            return (moverMakesLast ^ Misere(board)) ? 5 : -5;
        }
        int best = int.MinValue;
        foreach (var (f, t) in candidates)
        {
            int score = -Search(After(board, f, t, toMove), toMove == Player.X ? Player.O : Player.X, depth - 1);
            if (score > best) best = score;
            if (best >= 100) break;
        }
        return best;
    }

    // ── Prompts and notation ────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (GetAvailableMoves(board, toMove).Count == 0) return null;
        if (Drawing(board) >= 0)
            return "Keep drawing: click a spot to finish the line there, or a free spot on the paper to steer it.";
        return "Pick a spot with fewer than three lines, then click another spot (or the same one) to draw a line; click the paper in between to steer it. "
            + (Misere(board) ? "Whoever draws the last line loses." : "Whoever draws the last line wins.");
    }

    /// <summary>"Joined spots 1 and 3", "Looped spot 2", or "Drawing from spot 1".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (!IsSpot(before, to)) return Drawing(before) >= 0 ? "Steering the line" : $"Drawing from spot {SpotNumber(before, from)}";
        int start = Drawing(before) >= 0 ? Drawing(before) : from;
        int a = SpotNumber(before, start), b = SpotNumber(before, to);
        int sprout = Spots(after).Max(s => SpotNumber(after, s));
        return (a == b ? $"Looped spot {a}" : $"Joined spots {a} and {b}") + $", sprouting spot {sprout}";
    }
}
