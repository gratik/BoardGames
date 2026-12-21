using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Hedgerow, a wall race in the family of Blockade (1975) and Quoridor (1997), under its own name as
/// both of those are trademarks. Two pawns start in the middle of opposite edges of a 9×9 garden;
/// the first to reach any square of the far edge wins. On your turn either:
/// <list type="bullet">
/// <item>step your pawn one square up, down, left or right, not through a hedge; or, when the other
/// pawn is next to yours, jump straight over it, or (with a hedge or the edge behind it) to either
/// side of it; or</item>
/// <item>plant a hedge, two squares long, in the gaps between squares (each side has ten). Hedges may
/// not overlap or cross, and may never cut a pawn off from its goal completely.</item>
/// </list>
/// The board is a 17×17 grid: squares at even rows and columns, the gaps between them at odd ones,
/// where hedges grow (a hedge takes two gap cells and the crossing between them). Every move is a
/// click with no piece picked first (from = -1): a square moves the pawn there; a gap plants a hedge
/// starting there and running right or down (from the last gap of a row or column, left or up).
/// Hedge cells keep who planted them; the crossing's count is 1 across, 2 down. Each pawn's count is
/// its hedges left, and X's also counts the turns (16 a turn) for the draw after <see cref="DrawAfter"/>.
/// </summary>
public sealed class HedgerowRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.Hedgerow;

    public const int Size = 17, Squares = 9, HedgesEach = 10, DrawAfter = 300, Across = 1, Down = 2;

    private readonly Random _random;

    public HedgerowRules() : this(new Random()) { }
    public HedgerowRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    public static int Cell(int row, int col) => row * Size + col;
    public static bool IsSquare(int cell) => cell / Size % 2 == 0 && cell % Size % 2 == 0;
    public static bool IsGap(int cell) => (cell / Size + cell % Size) % 2 == 1;

    private static Player Other(Player p) => p == Player.X ? Player.O : Player.X;

    /// <summary>X starts at the bottom and races up to row 0; O the other way.</summary>
    public static int GoalRow(Player p) => p == Player.X ? 0 : Size - 1;

    // ── The position, compact ───────────────────────────────────────

    private sealed class Pos
    {
        /// <summary>Hedge cells: true where a hedge grows (gaps and crossings).</summary>
        public readonly bool[] Hedge = new bool[Size * Size];
        public int PawnX, PawnO, LeftX, LeftO, Turns;

        public Pos Copy()
        {
            var p = new Pos { PawnX = PawnX, PawnO = PawnO, LeftX = LeftX, LeftO = LeftO, Turns = Turns };
            Array.Copy(Hedge, p.Hedge, Hedge.Length);
            return p;
        }

        public int Pawn(Player pl) => pl == Player.X ? PawnX : PawnO;
        public int Left(Player pl) => pl == Player.X ? LeftX : LeftO;
    }

    private static Pos Read(Board board)
    {
        var p = new Pos();
        for (int i = 0; i < Size * Size; i++)
        {
            if (board[i] == Player.None) continue;
            if (IsSquare(i))
            {
                if (board[i] == Player.X) { p.PawnX = i; p.LeftX = board.GetCount(i) % 16; p.Turns = board.GetCount(i) / 16; }
                else { p.PawnO = i; p.LeftO = board.GetCount(i); }
            }
            else p.Hedge[i] = true;
        }
        return p;
    }

    public static int HedgesLeft(Board board, Player pl)
    {
        for (int i = 0; i < Size * Size; i += 2)
            if (IsSquare(i) && board[i] == pl) return pl == Player.X ? board.GetCount(i) % 16 : board.GetCount(i);
        return 0;
    }

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        board.MakeMove(Cell(Size - 1, 8), Player.X, PieceType.Pawn);
        board.SetCount(Cell(Size - 1, 8), HedgesEach);
        board.MakeMove(Cell(0, 8), Player.O, PieceType.Pawn);
        board.SetCount(Cell(0, 8), HedgesEach);
    }

    // ── Steps and paths ─────────────────────────────────────────────

    private static readonly (int dr, int dc)[] Dirs = [(-1, 0), (1, 0), (0, -1), (0, 1)];

    /// <summary>Whether a pawn may step from square <paramref name="from"/> one square in (dr, dc): on the board and no hedge between.</summary>
    private static bool Open(Pos p, int from, int dr, int dc)
    {
        int r = from / Size + 2 * dr, c = from % Size + 2 * dc;
        if (r < 0 || r >= Size || c < 0 || c >= Size) return false;
        return !p.Hedge[from + dr * Size + dc];
    }

    private static List<int> PawnMoves(Pos p, Player pl)
    {
        int me = p.Pawn(pl), them = p.Pawn(Other(pl));
        var list = new List<int>();
        foreach (var (dr, dc) in Dirs)
        {
            if (!Open(p, me, dr, dc)) continue;
            int next = me + 2 * (dr * Size + dc);
            if (next != them) { list.Add(next); continue; }
            if (Open(p, them, dr, dc)) { list.Add(them + 2 * (dr * Size + dc)); continue; }
            // Blocked behind: step to either side of the other pawn.
            foreach (var (sr, sc) in Dirs)
            {
                if (sr == dr && sc == dc || sr == -dr && sc == -dc) continue;
                if (Open(p, them, sr, sc)) list.Add(them + 2 * (sr * Size + sc));
            }
        }
        return list;
    }

    /// <summary>Squares to the goal by the shortest route, ignoring the other pawn; -1 when cut off.</summary>
    private static int Distance(Pos p, Player pl) => Distance(p, p.Pawn(pl), GoalRow(pl));

    private static int Distance(Pos p, int start, int goalRow)
    {
        Span<int> dist = stackalloc int[Size * Size];
        dist.Fill(-1);
        Span<int> queue = stackalloc int[Squares * Squares];
        int head = 0, tail = 0;
        queue[tail++] = start; dist[start] = 0;
        while (head < tail)
        {
            int s = queue[head++];
            if (s / Size == goalRow) return dist[s];
            foreach (var (dr, dc) in Dirs)
            {
                if (!Open(p, s, dr, dc)) continue;
                int n = s + 2 * (dr * Size + dc);
                if (dist[n] >= 0) continue;
                dist[n] = dist[s] + 1;
                queue[tail++] = n;
            }
        }
        return -1;
    }

    /// <summary>The three cells a hedge from gap <paramref name="gap"/> takes, or null if it would run off the board.</summary>
    public static (int A, int Mid, int B, int Way)? HedgeAt(int gap)
    {
        if (!IsGap(gap)) return null;
        int r = gap / Size, c = gap % Size;
        if (r % 2 == 1)
        {
            // A gap between two rows: the hedge runs across, rightwards (leftwards from the last column).
            int c0 = c == Size - 1 ? c - 2 : c;
            return (Cell(r, c0), Cell(r, c0 + 1), Cell(r, c0 + 2), Across);
        }
        int r0 = r == Size - 1 ? r - 2 : r;
        return (Cell(r0, c), Cell(r0 + 1, c), Cell(r0 + 2, c), Down);
    }

    private static bool CanPlant(Pos p, Player pl, (int A, int Mid, int B, int Way) h)
    {
        if (p.Left(pl) <= 0 || p.Hedge[h.A] || p.Hedge[h.Mid] || p.Hedge[h.B]) return false;
        p.Hedge[h.A] = p.Hedge[h.Mid] = p.Hedge[h.B] = true;
        bool ok = Distance(p, Player.X) >= 0 && Distance(p, Player.O) >= 0;
        p.Hedge[h.A] = p.Hedge[h.Mid] = p.Hedge[h.B] = false;
        return ok;
    }

    /// <summary>Every hedge as its canonical gap (the left or top one).</summary>
    private static IEnumerable<int> CanonicalGaps()
    {
        for (int r = 0; r < Size; r++)
            for (int c = 0; c < Size; c++)
            {
                if (r % 2 == 1 && c % 2 == 0 && c < Size - 1) yield return Cell(r, c);
                if (r % 2 == 0 && c % 2 == 1 && r < Size - 1) yield return Cell(r, c);
            }
    }

    private static Pos Apply(Pos before, int to, Player pl)
    {
        var p = before.Copy();
        if (pl == Player.X) p.Turns++;
        if (IsSquare(to))
        {
            if (pl == Player.X) p.PawnX = to; else p.PawnO = to;
            return p;
        }
        var h = HedgeAt(to)!.Value;
        p.Hedge[h.A] = p.Hedge[h.Mid] = p.Hedge[h.B] = true;
        if (pl == Player.X) p.LeftX--; else p.LeftO--;
        return p;
    }

    private static Player Winner(Pos p) =>
        p.PawnX / Size == GoalRow(Player.X) ? Player.X : p.PawnO / Size == GoalRow(Player.O) ? Player.O : Player.None;

    // ── IGameRules ──────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        var p = Read(board);
        var w = Winner(p);
        if (w != Player.None) return w.WinFor();
        return p.Turns >= DrawAfter ? GameResult.Draw : GameResult.InProgress;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        IsValidBoard(board) && player is Player.X or Player.O && CheckResult(board) == GameResult.InProgress ? [-1] : [];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (from != -1 || GetAvailableMoves(board, player).Count == 0) return [];
        var p = Read(board);
        var list = PawnMoves(p, player);
        if (p.Left(player) > 0)
            for (int i = 0; i < Size * Size; i++)
                if (IsGap(i) && !p.Hedge[i] && HedgeAt(i) is { } h && CanPlant(p, player, h)) list.Add(i);
        return list;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("Step your pawn, or plant a hedge that leaves both pawns a way through.");
        var p = Read(board);
        int turns = p.Turns + (player == Player.X ? 1 : 0);
        if (IsSquare(to))
        {
            int at = p.Pawn(player), count = board.GetCount(at);
            board.UndoMove(at);
            board.MakeMove(to, player, PieceType.Pawn);
            board.SetCount(to, count);
        }
        else
        {
            var h = HedgeAt(to)!.Value;
            foreach (int c in new[] { h.A, h.Mid, h.B }) board.MakeMove(c, player, PieceType.Arrow);
            board.SetCount(h.Mid, h.Way);
            int at = p.Pawn(player);
            board.SetCount(at, board.GetCount(at) - 1);
        }
        int xAt = Read(board).PawnX;
        board.SetCount(xAt, board.GetCount(xAt) % 16 + 16 * turns);
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── The computer ────────────────────────────────────────────────

    public int HeuristicEvaluate(Board board, Player maximizer) => IsValidBoard(board) ? Evaluate(Read(board), maximizer) : 0;

    /// <summary>The race: how many squares ahead of the other pawn, then a little for hedges in hand.</summary>
    private static int Evaluate(Pos p, Player me)
    {
        var w = Winner(p);
        if (w != Player.None) return w == me ? 100_000 : -100_000;
        int mine = Distance(p, me), theirs = Distance(p, Other(me));
        return 100 * (theirs - mine) + 8 * (p.Left(me) - p.Left(Other(me)));
    }

    /// <summary>One shortest route for <paramref name="pl"/>, as the squares along it.</summary>
    private static List<int> Route(Pos p, Player pl)
    {
        int start = p.Pawn(pl), goal = GoalRow(pl);
        var prev = new int[Size * Size];
        Array.Fill(prev, -2);
        var queue = new Queue<int>();
        queue.Enqueue(start); prev[start] = -1;
        int end = -1;
        while (queue.Count > 0)
        {
            int s = queue.Dequeue();
            if (s / Size == goal) { end = s; break; }
            foreach (var (dr, dc) in Dirs)
            {
                if (!Open(p, s, dr, dc)) continue;
                int n = s + 2 * (dr * Size + dc);
                if (prev[n] != -2) continue;
                prev[n] = s; queue.Enqueue(n);
            }
        }
        var route = new List<int>();
        for (int s = end; s >= 0; s = prev[s]) route.Add(s);
        route.Reverse();
        return route;
    }

    /// <summary>
    /// Hedges worth trying against <paramref name="victim"/>: the ones that cut a step of its shortest
    /// route (two placements block each step), as canonical gaps, legal for <paramref name="planter"/>.
    /// </summary>
    private static List<int> Blocks(Pos p, Player planter, Player victim)
    {
        var gaps = new HashSet<int>();
        if (p.Left(planter) <= 0) return [];
        var route = Route(p, victim);
        for (int k = 0; k + 1 < route.Count && k < 6; k++)
        {
            int a = route[k], b = route[k + 1], between = (a + b) / 2;
            int r = between / Size, c = between % Size;
            if (r % 2 == 1)
            {
                // A step up or down: hedges across this gap, starting here or one square to the left.
                if (c + 2 < Size) gaps.Add(Cell(r, c));
                if (c - 2 >= 0) gaps.Add(Cell(r, c - 2));
            }
            else
            {
                if (r + 2 < Size) gaps.Add(Cell(r, c));
                if (r - 2 >= 0) gaps.Add(Cell(r - 2, c));
            }
        }
        return gaps.Where(g => HedgeAt(g) is { } h && CanPlant(p, planter, h)).ToList();
    }

    private static List<int> Candidates(Pos p, Player pl) => [.. PawnMoves(p, pl), .. Blocks(p, pl, Other(pl))];

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (GetAvailableMoves(board, player).Count == 0) return null;
        var root = Read(board);
        var pawn = PawnMoves(root, player);
        // Step to the goal row if it's there.
        foreach (int s in pawn) if (s / Size == GoalRow(player)) return s;

        if (difficulty == Difficulty.Easy)
        {
            // Mostly walk the shortest route; now and then plant a random hedge on the other's route.
            var blocks = Blocks(root, player, Other(player));
            if (blocks.Count > 0 && _random.NextDouble() < 0.2) return blocks[_random.Next(blocks.Count)];
            var best = pawn.OrderBy(s => Distance(Apply(root, s, player), player)).ThenBy(_ => _random.Next()).First();
            return _random.NextDouble() < 0.25 ? pawn[_random.Next(pawn.Count)] : best;
        }

        int depth = difficulty == Difficulty.Hard ? 3 : 2;
        int alpha = -1_000_000, choice = pawn.Count > 0 ? pawn[0] : -1;
        foreach (int m in Candidates(root, player).OrderBy(_ => _random.Next()))
        {
            var after = Apply(root, m, player);
            int score = -Search(after, Other(player), depth - 1, -1_000_000, -alpha);
            // Prefer moving to planting when they score the same: hedges are scarce.
            if (IsSquare(m)) score += 1;
            if (score > alpha) { alpha = score; choice = m; }
        }
        return choice;
    }

    private static int Search(Pos p, Player toMove, int depth, int alpha, int beta)
    {
        var w = Winner(p);
        if (w != Player.None) return w == toMove ? 100_000 + depth : -100_000 - depth;
        if (depth <= 0) return Evaluate(p, toMove);
        int best = -1_000_000;
        foreach (int m in Candidates(p, toMove))
        {
            int score = -Search(Apply(p, m, toMove), Other(toMove), depth - 1, -beta, -alpha);
            if (score > best) best = score;
            if (best > alpha) alpha = best;
            if (alpha >= beta) break;
        }
        return best;
    }

    // ── Prompts and notation ────────────────────────────────────────

    /// <summary>Squares as a–i across and 1–9 up from X's side: "e1".</summary>
    public static string SquareName(int cell) => $"{(char)('a' + cell % Size / 2)}{Squares - cell / Size / 2}";

    public string? DescribePhase(Board board, Player toMove)
    {
        if (GetAvailableMoves(board, toMove).Count == 0) return null;
        int left = HedgesLeft(board, toMove);
        string hedges = left == 0 ? "You have no hedges left." : $"Or click a gap between squares to plant a hedge two squares long ({left} left).";
        return $"Race to the far side: click a square to step your pawn. {hedges}";
    }

    /// <summary>"e1 to e2", or "Hedge above e4 and f4", or "Hedge right of e4 and e3".</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (IsSquare(to)) return $"{SquareName(Read(before).Pawn(mover))} to {SquareName(to)}";
        var h = HedgeAt(to)!.Value;
        int r = h.A / Size, c = h.A % Size;
        return h.Way == Across
            ? $"Hedge above {SquareName(Cell(r + 1, c))} and {SquareName(Cell(r + 1, c + 2))}"
            : $"Hedge right of {SquareName(Cell(r, c - 1))} and {SquareName(Cell(r + 2, c - 1))}";
    }
}
