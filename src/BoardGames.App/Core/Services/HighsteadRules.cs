using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Highstead, a climb-and-build game in the family of Santorini (Gordon Hamilton, 2004), under its own name.
/// Two sides have two builders each on a 5×5 hilltop. Each turn, one builder steps to a neighbouring square,
/// at most one storey up (any way down), and then adds a storey, or a roof on a third storey, to a square
/// next to where it stands. Stepping up onto a third storey wins. A side whose builders can't step loses.
/// <para>
/// The grid is 6 × 6: the hilltop is the top-left 5 × 5, a cell's count its storeys (4 = roofed), its owner
/// the builder on it. Row 5 keeps the turn: <see cref="TurnCell"/> (owner = to act),
/// <see cref="BuilderCell"/> (the cell of the builder that has just stepped, + 1), <see cref="WinnerCell"/>
/// (owner) and <see cref="StepCell"/> (count = the <see cref="Step"/>).
/// </para>
/// </summary>
public sealed class HighsteadRules : IGameRules, IAiMoveProvider, IPhaseDescriber, IMoveNotation, ICellLook
{
    public GameType Type => GameType.Highstead;

    public const int Size = 6, Side = 5, Roof = 4, BuildersEach = 2;
    public const int TurnCell = 30, BuilderCell = 31, WinnerCell = 32, StepCell = 33;

    public enum Step { Place = 0, Move = 1, Build = 2 }

    private readonly Random _random;
    public HighsteadRules() : this(new Random()) { }
    public HighsteadRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    public static bool IsSquare(int cell) => cell >= 0 && cell / Size < Side && cell % Size < Side;
    public static int Cell(int row, int col) => row * Size + col;
    public static string SquareName(int cell) => $"{(char)('a' + cell % Size)}{Side - cell / Size}";
    private static readonly int[] Squares = [.. Enumerable.Range(0, Size * Side).Where(IsSquare)];
    private static readonly int[][] Next = [.. Enumerable.Range(0, Size * Size).Select(c => !IsSquare(c) ? [] :
        Squares.Where(s => s != c && Math.Abs(s / Size - c / Size) <= 1 && Math.Abs(s % Size - c % Size) <= 1).ToArray())];

    public static Step StepOf(Board board) => (Step)board.GetCount(StepCell);
    public static int Storeys(Board board, int cell) => board.GetCount(cell);
    private static Player Other(Player p) => p == Player.X ? Player.O : Player.X;

    public void InitializeBoard(Board board)
    {
        if (IsValidBoard(board)) board.MakeMove(TurnCell, Player.X, PieceType.None);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        if (board[WinnerCell] != Player.None) return board[WinnerCell].WinFor();
        var mover = board[TurnCell];
        return StepOf(board) == Step.Move && !Squares.Any(s => board[s] == mover && Steps(board, s).Any()) ? Other(mover).WinFor() : GameResult.InProgress;
    }

    private static IEnumerable<int> Steps(Board board, int from) =>
        Next[from].Where(t => board[t] == Player.None && board.GetCount(t) < Roof && board.GetCount(t) <= board.GetCount(from) + 1);

    private static IEnumerable<int> Builds(Board board, int from) => Next[from].Where(t => board[t] == Player.None && board.GetCount(t) < Roof);

    private static bool CanAct(Board board, Player p) => IsValidBoard(board) && p != Player.None && board[TurnCell] == p && board[WinnerCell] == Player.None;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!CanAct(board, player)) return [];
        return StepOf(board) switch
        {
            Step.Place => [-1],
            Step.Build => [board.GetCount(BuilderCell) - 1],
            _ => Squares.Where(s => board[s] == player && Steps(board, s).Any()).ToList(),
        };
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!CanAct(board, player)) return [];
        switch (StepOf(board))
        {
            case Step.Place: return from == -1 ? Squares.Where(s => board[s] == Player.None).ToList() : [];
            case Step.Build: return from == board.GetCount(BuilderCell) - 1 ? Builds(board, from).ToList() : [];
            default: return IsSquare(from) && board[from] == player ? Steps(board, from).ToList() : [];
        }
    }

    /// <summary>A square's piece: a builder, a building with nobody on it, or nothing.</summary>
    private static void Put(Board board, int cell, Player builder)
    {
        int storeys = board.GetCount(cell);
        board.MakeMove(cell, builder, builder != Player.None ? PieceType.Pawn : storeys > 0 ? PieceType.Rook : PieceType.None);
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("A builder can't do that there.");
        switch (StepOf(board))
        {
            case Step.Place:
                Put(board, to, player);
                if (Squares.Count(s => board[s] == player) < BuildersEach) return;
                board.MakeMove(TurnCell, Other(player), PieceType.None);
                if (player == Player.O) board.SetCount(StepCell, (int)Step.Move);
                return;
            case Step.Move:
                bool wins = board.GetCount(to) == 3 && board.GetCount(from) < 3;
                Put(board, from, Player.None);
                Put(board, to, player);
                if (wins) { board.MakeMove(WinnerCell, player, PieceType.None); return; }
                board.SetCount(BuilderCell, to + 1);
                board.SetCount(StepCell, (int)Step.Build);
                return;
            default:
                board.SetCount(to, board.GetCount(to) + 1);
                Put(board, to, Player.None);
                board.SetCount(BuilderCell, 0);
                board.SetCount(StepCell, (int)Step.Move);
                board.MakeMove(TurnCell, Other(player), PieceType.None);
                return;
        }
    }

    public int[]? GetWinningLine(Board board) =>
        IsValidBoard(board) && board[WinnerCell] is var w && w != Player.None ? Squares.Where(s => board[s] == w && board.GetCount(s) == 3).Take(1).ToArray() : null;

    public int GetPointers(int index) => 0;

    // ── The computer ────────────────────────────────────────────────

    /// <summary>The position, compact: storeys a square, and the builders (0 and 1 are X's).</summary>
    private sealed class Pos
    {
        public readonly int[] H = new int[Size * Size];
        public readonly int[] Who = [-1, -1, -1, -1];
        public bool Taken(int s) => Who[0] == s || Who[1] == s || Who[2] == s || Who[3] == s;
    }

    private static Pos Read(Board board)
    {
        var p = new Pos();
        int x = 0, o = 2;
        foreach (int s in Squares)
        {
            p.H[s] = board.GetCount(s);
            if (board[s] == Player.X && x < 2) p.Who[x++] = s;
            else if (board[s] == Player.O && o < 4) p.Who[o++] = s;
        }
        return p;
    }

    private const int Win = 100_000;
    private static readonly int[] HeightWorth = [0, 40, 100, 160];

    /// <summary>How well a side stands: high builders, steps open to them (more for going up), and the middle.</summary>
    private static int Standing(Pos p, int side)
    {
        int score = 0;
        for (int b = side * 2; b < side * 2 + 2; b++)
        {
            int at = p.Who[b];
            if (at < 0) continue;
            int h = p.H[at];
            score += HeightWorth[h] + 6 - 3 * Math.Max(Math.Abs(at / Size - 2), Math.Abs(at % Size - 2));
            foreach (int t in Next[at])
            {
                if (p.H[t] > h + 1 || p.H[t] >= Roof || p.Taken(t)) continue;
                score += p.H[t] == 3 && h == 2 ? 220 : 4 + 9 * p.H[t];
            }
        }
        return score;
    }

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        var p = Read(board);
        int me = maximizer == Player.O ? 1 : 0;
        return Standing(p, me) - Standing(p, 1 - me);
    }

    private readonly record struct Turn(int Builder, int To, int Build);

    private static List<Turn> Turns(Pos p, int side)
    {
        var list = new List<Turn>(80);
        for (int b = side * 2; b < side * 2 + 2; b++)
        {
            int from = p.Who[b];
            foreach (int t in Next[from])
            {
                if (p.H[t] > p.H[from] + 1 || p.H[t] >= Roof || p.Taken(t)) continue;
                if (p.H[t] == 3 && p.H[from] < 3) { list.Insert(0, new Turn(b, t, -1)); continue; }
                foreach (int s in Next[t])
                    if (p.H[s] < Roof && (s == from || !p.Taken(s))) list.Add(new Turn(b, t, s));
            }
        }
        return list;
    }

    private sealed class Search(Pos p, long budgetMs)
    {
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        public bool Stopped;

        public int Value(int side, int depth, int alpha, int beta)
        {
            if (depth == 0) return Standing(p, side) - Standing(p, 1 - side);
            if (Stopped || (Stopped = _clock.ElapsedMilliseconds > budgetMs)) return 0;
            var turns = Turns(p, side);
            if (turns.Count == 0) return -Win - depth;
            if (turns[0].Build < 0) return Win + depth;
            // Climbing first, then raising what this side stands by: good order makes the pruning bite.
            if (depth > 1) turns.Sort((a, b) => Promise(b).CompareTo(Promise(a)));
            int best = int.MinValue + 1;
            foreach (var t in turns)
            {
                best = Math.Max(best, -After(t, side, depth, -beta, -Math.Max(alpha, best)));
                if (best >= beta) break;
            }
            return best;
        }

        private int Promise(Turn t) => 4 * p.H[t.To] + p.H[t.Build] + (p.H[t.Build] == 3 ? 3 : 0);

        /// <summary>The value to the other side of the position after a turn.</summary>
        public int After(Turn t, int side, int depth, int alpha, int beta)
        {
            int from = p.Who[t.Builder];
            p.Who[t.Builder] = t.To;
            if (t.Build >= 0) p.H[t.Build]++;
            int v = Value(1 - side, depth - 1, alpha, beta);
            if (t.Build >= 0) p.H[t.Build]--;
            p.Who[t.Builder] = from;
            return v;
        }
    }

    /// <summary>The best of <paramref name="turns"/>, looking further ahead until the time is up.</summary>
    private Turn Best(Pos p, int side, List<Turn> turns, int maxDepth, int budgetMs)
    {
        if (turns[0].Build < 0) return turns[0];
        var order = turns.OrderBy(_ => _random.Next()).ToList();
        var best = order[0];
        var search = new Search(p, budgetMs);
        for (int depth = 1; depth <= maxDepth; depth++)
        {
            int alpha = int.MinValue + 1;
            var (bestNow, scored) = (order[0], new List<(Turn Turn, int Score)>());
            foreach (var t in order)
            {
                int v = -search.After(t, side, depth, int.MinValue + 1, alpha == int.MinValue + 1 ? int.MaxValue : -alpha);
                if (search.Stopped) break;
                scored.Add((t, v));
                if (v > alpha) { alpha = v; bestNow = t; }
            }
            if (search.Stopped) break;
            best = bestNow;
            if (Math.Abs(alpha) >= Win) break;
            order = [best, .. scored.OrderByDescending(s => s.Score).Select(s => s.Turn).Where(t => t != best)];
        }
        return best;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!CanAct(board, player)) return null;
        if (StepOf(board) == Step.Place)
        {
            // Near the middle, and next to a square already taken by the other side when there is one.
            var free = GetValidDestinations(board, -1, player);
            if (difficulty == Difficulty.Easy) return free[_random.Next(free.Count)];
            return free.OrderBy(s => Math.Max(Math.Abs(s / Size - 2), Math.Abs(s % Size - 2))).ThenBy(_ => _random.Next()).First();
        }
        var p = Read(board);
        int side = player == Player.O ? 1 : 0;
        var (depth, ms) = difficulty == Difficulty.Hard ? (6, 700) : (2, 400);
        Turn turn;
        if (StepOf(board) == Step.Build)
        {
            int at = board.GetCount(BuilderCell) - 1, b = Array.IndexOf(p.Who, at);
            var builds = Builds(board, at).Select(s => new Turn(b, at, s)).ToList();
            if (difficulty == Difficulty.Easy && _random.NextDouble() < 0.4) turn = builds[_random.Next(builds.Count)];
            else turn = Best(p, side, builds, depth, ms);
            return (at + 1) * 10000 + turn.Build;
        }
        var turns = Turns(p, side);
        if (turns.Count == 0) return null;
        turn = difficulty == Difficulty.Easy && turns[0].Build >= 0
            ? _random.NextDouble() < 0.4 ? turns[_random.Next(turns.Count)] : Best(p, side, turns, 1, ms)
            : Best(p, side, turns, depth, ms);
        return (p.Who[turn.Builder] + 1) * 10000 + turn.To;
    }

    // ── Words ───────────────────────────────────────────────────────

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!CanAct(board, toMove)) return null;
        return StepOf(board) switch
        {
            Step.Place => Squares.Any(s => board[s] == toMove) ? "Place your second builder on any free square." : "Place your first builder on any free square.",
            Step.Move => "Step one of your builders to a neighbouring square, up at most one storey. Stepping onto a third storey wins.",
            _ => "Now build next to that builder: add a storey, or a roof on a third storey.",
        };
    }

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        return StepOf(before) switch
        {
            Step.Place => $"Builder on {SquareName(to)}",
            Step.Move => $"{SquareName(from)}–{SquareName(to)}{(after[WinnerCell] != Player.None ? ", up to the third storey" : before.GetCount(to) > before.GetCount(from) ? " (up)" : before.GetCount(to) < before.GetCount(from) ? " (down)" : "")}",
            _ => after.GetCount(to) == Roof ? $"roofs {SquareName(to)}" : $"builds {SquareName(to)} to {after.GetCount(to)}",
        };
    }

    // ── How the cells look ──────────────────────────────────────────

    int ICellLook.Columns(int size) => Side;
    int ICellLook.Rows(int size) => Side;
    bool ICellLook.MarksEveryChoice => true;
    string? ICellLook.SideWord(Player side) => side switch { Player.X => "Blue", Player.O => "Red", _ => null };
    (string, bool) ICellLook.TurnIcon(Player side) => ("⛑", true);

    string ICellLook.Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (!IsSquare(cell)) return "Off the hilltop";
        string building = count switch { 0 => "open ground", 1 => "one storey", Roof => "roofed", _ => $"{(count == 2 ? "two" : "three")} storeys" };
        return $"{SquareName(cell)}, {building}{(owner == Player.None ? "" : $", {(owner == Player.X ? "Blue" : "Red")} builder")}";
    }

    (string, string) ICellLook.Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        string building = count switch { 0 => "", Roof => "⌂", _ => $"{count}" };
        return owner == Player.None ? (building, count == Roof ? "look-off" : "look-tile") : ($"⛑{building}", owner == Player.X ? "look-x" : "look-o");
    }
}
