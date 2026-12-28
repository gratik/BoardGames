using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Tumbleweed (Mike Zapawa, 2020): a territory game on a hexagon of hexes. A turn puts a stack on any hex that at
/// least one of your stacks can see along a row; it is as high as the number that see it, and may only take the
/// place of a lower stack. When both sides pass in a row, each has the hexes it holds and the empty ones that
/// more of its stacks see.
/// <para>
/// A board of <c>n</c> hexes a side lies on a 2n × 2n grid: row and column 0 to 2n-2 are the slanted rows, a
/// hex's count is its stack's height, and a stack with no owner is the neutral one in the middle. The last cell
/// keeps the side to act as its owner and the passes in a row as its count; the one before it is owned by O once
/// O has answered the opening.
/// </para>
/// </summary>
public sealed class TumbleweedRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, IGameActions, ICellLook
{
    public GameType Type => GameType.Tumbleweed;

    /// <summary>Encoded "from" of a pass, and of taking over the first player's opening.</summary>
    public const int PassFrom = 200_000, SwapFrom = 200_001;
    public const int Neutral = 2;
    /// <summary>The grid sizes: boards of 6, 8 and 11 hexes a side.</summary>
    public static readonly IReadOnlyList<(string Name, int Size)> Boards = [("Small board (6 a side)", 12), ("Usual board (8 a side)", 16), ("Large board (11 a side)", 22)];

    private readonly Random _random;
    public TumbleweedRules() : this(new Random()) { }
    public TumbleweedRules(Random random) => _random = random;

    // ── The board ───────────────────────────────────────────────────

    private static bool IsValidBoard(Board board) => board.Depth == 1 && Boards.Any(b => b.Size == board.Size);
    private static int TurnCell(int size) => size * size - 1;
    private static int AnsweredCell(int size) => size * size - 2;
    public static Player ToAct(Board board) => board[TurnCell(board.Size)];
    public static int Passes(Board board) => board.GetCount(TurnCell(board.Size));
    private static Player Other(Player p) => p == Player.X ? Player.O : Player.X;
    public static int Middle(int size) => (size / 2 - 1) * (size + 1);

    public static bool IsHex(int cell, int size)
    {
        int m = size / 2 - 1, q = cell % size - m, r = cell / size - m;
        return cell >= 0 && Math.Abs(q) <= m && Math.Abs(r) <= m && Math.Abs(q + r) <= m;
    }

    public static string HexName(int cell, int size) => $"{(char)('a' + cell % size)}{size - 1 - cell / size}";

    /// <summary>The hexes of a size of board, and for each the cells of its six rows outwards.</summary>
    private sealed class Map
    {
        public readonly int[] Hexes;
        public readonly int[][][] Rows;

        public Map(int size)
        {
            Hexes = [.. Enumerable.Range(0, size * size).Where(c => IsHex(c, size))];
            Rows = new int[size * size][][];
            int[] ways = [1, size, size - 1, -1, -size, 1 - size];
            foreach (int c in Hexes)
                Rows[c] = [.. ways.Select(w =>
                {
                    var row = new List<int>();
                    for (int n = c + w; n >= 0 && n < size * size && IsHex(n, size) && Math.Abs(n % size - (n - w) % size) <= 1; n += w) row.Add(n);
                    return row.ToArray();
                })];
        }
    }

    private static readonly Dictionary<int, Map> Maps = Boards.ToDictionary(b => b.Size, b => new Map(b.Size));

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        board.MakeMove(Middle(board.Size), Player.None, PieceType.Rook);
        board.SetCount(Middle(board.Size), Neutral);
        board.MakeMove(TurnCell(board.Size), Player.X, PieceType.None);
    }

    /// <summary>How many of a side's stacks see a hex.</summary>
    public static int Seen(Board board, int cell, Player by)
    {
        int n = 0;
        foreach (var row in Maps[board.Size].Rows[cell])
            foreach (int c in row)
                if (board.GetCount(c) > 0) { if (board[c] == by) n++; break; }
        return n;
    }

    /// <summary>How many stacks the players have put down so far: the opening is over at two.</summary>
    private static int Opened(Board board) => Maps[board.Size].Hexes.Count(c => board[c] != Player.None);

    private static bool Opening(Board board) => ToAct(board) == Player.X && Opened(board) < 2 && board[AnsweredCell(board.Size)] == Player.None;

    private static bool CanAct(Board board, Player p) => IsValidBoard(board) && p is Player.X or Player.O && ToAct(board) == p && Passes(board) < 2;

    private static List<int> Places(Board board, Player player)
    {
        var hexes = Maps[board.Size].Hexes;
        if (Opening(board)) return [.. hexes.Where(c => board.GetCount(c) == 0)];
        return [.. hexes.Where(c => Seen(board, c, player) > board.GetCount(c))];
    }

    // ── The rules ───────────────────────────────────────────────────

    /// <summary>With no hex left to place on, passing is all there is: -1 isn't listed then, or the turn would go back to the other side.</summary>
    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        !IsValidBoard(board) || !CanAct(board, player) ? [] : Opening(board) ? [-1] : CanSwap(board, player) ? [-1, PassFrom, SwapFrom]
        : Places(board, player).Count > 0 ? [-1, PassFrom] : [PassFrom];

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!GetAvailableMoves(board, player).Contains(from)) return [];
        return from == -1 ? Places(board, player) : [0];
    }

    private static bool CanSwap(Board board, Player player) => player == Player.O && Opened(board) == 2 && board[AnsweredCell(board.Size)] == Player.None;

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("No stack can go there.");
        int turn = TurnCell(board.Size);
        if (from == -1 && Opening(board))
        {
            // The first player puts down a stack for each side; the other then chooses.
            bool first = Opened(board) == 0;
            board.MakeMove(to, first ? Player.X : Player.O, PieceType.Mark);
            board.SetCount(to, 1);
            if (first) return;
        }
        else if (from == -1)
        {
            int height = Seen(board, to, player);
            board.MakeMove(to, player, PieceType.Mark);
            board.SetCount(to, height);
        }
        else if (from == SwapFrom)
        {
            foreach (int c in Maps[board.Size].Hexes) if (board[c] != Player.None) board.MakeMove(c, Other(board[c]), PieceType.Mark);
        }
        if (player == Player.O) board.MakeMove(AnsweredCell(board.Size), Player.O, PieceType.None);
        board.SetCount(turn, from == PassFrom ? Passes(board) + 1 : 0);
        board.MakeMove(turn, Other(player), PieceType.None);
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!IsValidBoard(board) || !CanAct(board, player) || Opening(board)) return [];
        var list = new List<GameAction>();
        if (CanSwap(board, player)) list.Add(new GameAction("Swap the two stacks", SwapFrom, 0));
        list.Add(new GameAction(Passes(board) == 1 ? "Pass and end the game" : "Pass", PassFrom, 0));
        return list;
    }

    /// <summary>Whose hex it is: the holder's, or for an empty one the side with more stacks seeing it.</summary>
    public static Player HolderOf(Board board, int cell)
    {
        if (board.GetCount(cell) > 0) return board[cell];
        int x = Seen(board, cell, Player.X), o = Seen(board, cell, Player.O);
        return x > o ? Player.X : o > x ? Player.O : Player.None;
    }

    public static int Score(Board board, Player player) => Maps[board.Size].Hexes.Count(c => HolderOf(board, c) == player);

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || Passes(board) < 2) return GameResult.InProgress;
        int x = Score(board, Player.X), o = Score(board, Player.O);
        return x > o ? GameResult.XWins : o > x ? GameResult.OWins : GameResult.Draw;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── The computer ────────────────────────────────────────────────

    /// <summary>A position, compact: +n and -n are X's and O's stacks, the neutral one apart.</summary>
    private sealed class Pos(Map map, int size)
    {
        public readonly int[] Stack = new int[size * size];
        public readonly bool[] Stone = new bool[size * size];
        public readonly int[][] Sees = [new int[size * size], new int[size * size]];
        public Map Map => map;

        /// <summary>Counts, for every hex, the stacks of each side that see it.</summary>
        public void Look()
        {
            Array.Clear(Sees[0]); Array.Clear(Sees[1]);
            foreach (int c in map.Hexes)
            {
                if (!Stone[c] || Stack[c] == 0) continue;
                var sees = Sees[Stack[c] > 0 ? 0 : 1];
                foreach (var row in map.Rows[c])
                    foreach (int t in row) { sees[t]++; if (Stone[t]) break; }
            }
        }

        /// <summary>How the board stands for X, in tenths of a hex, given <see cref="Look"/> has run.</summary>
        public int Standing()
        {
            int score = 0;
            foreach (int c in map.Hexes)
            {
                int x = Sees[0][c], o = Sees[1][c], s = Stack[c];
                if (s > 0) score += o <= s ? 11 : x > o ? 5 : -6;
                else if (s < 0) score -= x <= -s ? 11 : o > x ? 5 : -6;
                else if (Stone[c]) score += x > Neutral && x > o ? 3 : o > Neutral && o > x ? -3 : 0;
                else score += x == o ? 0 : Math.Sign(x - o) * (Math.Abs(x - o) > 1 || Math.Min(x, o) == 0 ? 10 : 8);
            }
            return score;
        }
    }

    private static Pos Read(Board board)
    {
        var p = new Pos(Maps[board.Size], board.Size);
        foreach (int c in p.Map.Hexes)
        {
            p.Stone[c] = board.GetCount(c) > 0;
            p.Stack[c] = board[c] == Player.X ? board.GetCount(c) : board[c] == Player.O ? -board.GetCount(c) : 0;
        }
        p.Look();
        return p;
    }

    public int HeuristicEvaluate(Board board, Player maximizer) =>
        !IsValidBoard(board) ? 0 : (maximizer == Player.O ? -1 : 1) * Read(board).Standing();

    /// <summary>Every placement with how things stand after it, best first (for <paramref name="side"/> 0 = X, 1 = O).</summary>
    private static List<(int Cell, int Score)> Ranked(Pos p, int side)
    {
        int sign = side == 0 ? 1 : -1;
        var open = p.Map.Hexes.Where(c => p.Sees[side][c] > (p.Stone[c] ? p.Stack[c] == 0 ? Neutral : Math.Abs(p.Stack[c]) : 0)).Select(c => (Cell: c, Height: p.Sees[side][c])).ToList();
        var list = new List<(int Cell, int Score)>(open.Count);
        foreach (var (c, h) in open)
        {
            var (s, stone) = (p.Stack[c], p.Stone[c]);
            p.Stack[c] = sign * h; p.Stone[c] = true;
            p.Look();
            list.Add((c, sign * p.Standing()));
            p.Stack[c] = s; p.Stone[c] = stone;
        }
        p.Look();
        list.Sort((a, b) => b.Score.CompareTo(a.Score));
        return list;
    }

    private sealed class Search(Pos p, long budgetMs)
    {
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        public bool Stopped;

        /// <summary>The value of the position to the side to play, trying only its most promising placements.</summary>
        public int Value(int side, int depth, int width, int alpha, int beta)
        {
            if (Stopped || (Stopped = _clock.ElapsedMilliseconds > budgetMs)) return 0;
            var plays = Ranked(p, side);
            int best = (side == 0 ? 1 : -1) * p.Standing(); // passing
            if (depth <= 1 || plays.Count == 0) return plays.Count == 0 ? best : Math.Max(best, plays[0].Score);
            foreach (var (c, _) in plays.Take(width))
            {
                best = Math.Max(best, -After(side, c, depth, width, -beta, -Math.Max(alpha, best)));
                if (best >= beta || Stopped) break;
            }
            return best;
        }

        public int After(int side, int c, int depth, int width, int alpha, int beta)
        {
            var (s, stone) = (p.Stack[c], p.Stone[c]);
            p.Stack[c] = (side == 0 ? 1 : -1) * p.Sees[side][c]; p.Stone[c] = true;
            p.Look();
            int v = Value(1 - side, depth - 1, width, alpha, beta);
            p.Stack[c] = s; p.Stone[c] = stone;
            p.Look();
            return v;
        }
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board) || !CanAct(board, player)) return null;
        const int pass = (PassFrom + 1) * 10000;
        int size = board.Size, m = size / 2 - 1, side = player == Player.X ? 0 : 1;
        int Ring(int c) { int q = c % size - m, r = c / size - m; return Math.Max(Math.Abs(q), Math.Max(Math.Abs(r), Math.Abs(q + r))); }
        if (Opening(board))
        {
            // Its own stack a fair way out, then one about as good for the other side, so that swapping gains little.
            var free = Places(board, player).Where(c => Ring(c) == (Opened(board) == 0 ? m / 2 : m / 2 + 1)).ToList();
            int own = Maps[size].Hexes.FirstOrDefault(c => board[c] == Player.X, -1);
            if (own >= 0) free = [.. free.Where(c => Seen(board, c, Player.X) == 0 && Math.Abs(c / size - own / size) + Math.Abs(c % size - own % size) > m / 2)];
            return free[_random.Next(free.Count)];
        }
        var p = Read(board);
        if (CanSwap(board, player) && difficulty != Difficulty.Easy && p.Standing() > 0) return (SwapFrom + 1) * 10000;

        var plays = Ranked(p, side);
        int stands = (side == 0 ? 1 : -1) * p.Standing(), lead = Score(board, player) - Score(board, Other(player));
        // Nothing left worth doing, or the other side has stopped and this one is ahead.
        if (plays.Count == 0 || (Passes(board) == 1 && lead > 0) || plays[0].Score <= stands + 3) return pass;
        if (difficulty == Difficulty.Easy)
        {
            var some = plays.Take(Math.Max(3, plays.Count / 5)).ToList();
            return some[_random.Next(some.Count)].Cell;
        }
        if (difficulty == Difficulty.Medium) return plays.Where(x => x.Score >= plays[0].Score - 4).OrderBy(_ => _random.Next()).First().Cell;

        var search = new Search(p, 900);
        var order = plays.Take(24).ToList();
        int best = order[0].Cell;
        for (int depth = 2; depth <= 6; depth++)
        {
            int alpha = int.MinValue + 1, bestNow = best;
            var scored = new List<(int Cell, int Score)>();
            foreach (var (c, _) in order)
            {
                int luck = _random.Next(3);
                int v = luck - search.After(side, c, depth, depth == 2 ? 99 : 9, int.MinValue + 1, alpha == int.MinValue + 1 ? int.MaxValue : luck - alpha);
                if (search.Stopped) break;
                scored.Add((c, v));
                if (v > alpha) { alpha = v; bestNow = c; }
            }
            if (scored.Count > 0) best = bestNow;
            if (search.Stopped) break;
            order = [.. scored.OrderByDescending(s => s.Score)];
        }
        return best;
    }

    // ── Words ───────────────────────────────────────────────────────

    private static string Side(Player p) => p == Player.X ? "Blue" : "Red";

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || !CanAct(board, toMove)) return null;
        if (Opening(board)) return Opened(board) == 0 ? "Put a blue stack anywhere to start." : "Now put a red one anywhere. Red may then swap the two, so make it fair.";
        string score = $"Blue {Score(board, Player.X)}, Red {Score(board, Player.O)}.";
        if (CanSwap(board, toMove)) return $"Place a stack where your first one can see, or swap the two. {score}";
        return Passes(board) == 1 ? $"The other side passed. Pass too and the game is over. {score}" : $"Place a stack where yours can see: it is as high as the number that see it. {score}";
    }

    public string? DescribeResult(Board board, Func<Player, string> name) =>
        IsValidBoard(board) && Passes(board) >= 2 ? $"{name(Player.X)} has {Score(board, Player.X)} hexes and {name(Player.O)} {Score(board, Player.O)}." : null;

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from == PassFrom) return "Pass";
        if (from == SwapFrom) return "Swapped the two stacks";
        if (Opening(before)) return $"{(Opened(before) == 0 ? "Blue" : "Red")} stack on {HexName(to, before.Size)}";
        string took = before.GetCount(to) == 0 ? "" : before[to] == mover ? $", up from {before.GetCount(to)}" : $", taking a {before.GetCount(to)}";
        return $"{HexName(to, before.Size)}, {after.GetCount(to)} high{took}";
    }

    // ── How the cells look ──────────────────────────────────────────

    int ICellLook.Columns(int size) => size - 1;
    int ICellLook.Rows(int size) => size - 1;
    bool ICellLook.MarksEveryChoice => true;
    string? ICellLook.SideWord(Player side) => side is Player.X or Player.O ? Side(side) : null;
    (string, bool) ICellLook.TurnIcon(Player side) => ("⬢", true);

    string ICellLook.Label(int cell, int size, Player owner, PieceType piece, int count, bool visible) => !IsHex(cell, size) ? "Off the board"
        : count == 0 ? $"{HexName(cell, size)}, empty"
        : $"{HexName(cell, size)}, {(owner == Player.None ? "neutral" : Side(owner))} stack, {count} high";

    (string, string) ICellLook.Face(int cell, int size, Player owner, PieceType piece, int count, bool visible) => !IsHex(cell, size) ? ("", "look-off")
        : count == 0 ? ("", "") : ($"{count}", owner == Player.X ? "look-x" : owner == Player.O ? "look-o" : "look-tile");
}
