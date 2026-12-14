using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Mū Tōrere, a Māori game from Aotearoa New Zealand: an eight-pointed star whose points (kewai) ring a
/// centre (the pūtahi). Each player has four pieces on four neighbouring points; one place is always empty.
/// <list type="bullet">
/// <item>A move takes one of your pieces into the empty place: from a point to the next point round the
/// star, from the centre to any point, or from a point into the centre, but only when at least one of
/// that point's two neighbours holds an opponent's piece.</item>
/// <item>You must move. A player who can't move loses.</item>
/// <item>The third time the same position comes round with the same side to play, or after
/// <see cref="MoveLimit"/> moves, the game is drawn.</item>
/// </list>
///
/// Board cells: a 3×3 grid whose eight outer cells are the points, in their compass directions, and whose
/// middle cell is the pūtahi, so the DOM grid reads as the star. X (moving first) starts on the south and
/// west points (SE, S, SW, W), O on the north and east (NW, N, NE, E).
/// </summary>
public sealed class MuTorereRules : IGameRules, IAiMoveProvider, IMoveNotation, IPositionHistoryRules, IPhaseDescriber
{
    public GameType Type => GameType.MuTorere;

    public const int Size = 3, Centre = 4, MoveLimit = 100;

    /// <summary>The points in order round the star, clockwise from the north-west.</summary>
    public static readonly int[] Ring = [0, 1, 2, 5, 8, 7, 6, 3];

    private static readonly string[] Names = ["NW", "N", "NE", "W", "pūtahi", "E", "SW", "S", "SE"];
    private static readonly string[] SpokenNames = ["north-west point", "north point", "north-east point", "west point", "the pūtahi (centre)", "east point", "south-west point", "south point", "south-east point"];

    private readonly Random _random;

    public MuTorereRules() : this(new Random()) { }

    public MuTorereRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    private static Player Other(Player p) => p == Player.X ? Player.O : Player.X;

    /// <summary>"N", "SE", or "pūtahi" for the centre.</summary>
    public static string Name(int cell) => Names[cell];

    /// <summary>"north point", "the pūtahi (centre)": for screen readers.</summary>
    public static string SpokenName(int cell) => SpokenNames[cell];

    /// <summary>The two points next to <paramref name="cell"/> round the star (none for the centre).</summary>
    public static IEnumerable<int> Neighbours(int cell)
    {
        int i = Array.IndexOf(Ring, cell);
        if (i < 0) yield break;
        yield return Ring[(i + 1) % 8];
        yield return Ring[(i + 7) % 8];
    }

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        for (int k = 0; k < 4; k++)
        {
            board.MakeMove(Ring[k], Player.O, PieceType.Pawn);
            board.MakeMove(Ring[k + 4], Player.X, PieceType.Pawn);
        }
    }

    private static int Empty(Board board)
    {
        for (int i = 0; i < 9; i++) if (board[i] == Player.None) return i;
        return -1;
    }

    private static bool CanGo(Board board, int from, int empty, Player player)
    {
        if (board[from] != player || empty < 0) return false;
        if (from == Centre) return true;                                       // the centre to any point
        if (empty == Centre) return Neighbours(from).Any(n => board[n] == Other(player)); // into the centre beside an enemy
        return Neighbours(from).Contains(empty);                               // round the star
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || player is not (Player.X or Player.O)) return [];
        int empty = Empty(board);
        return Enumerable.Range(0, 9).Where(c => CanGo(board, c, empty, player)).ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board) || from is < 0 or >= 9) return [];
        int empty = Empty(board);
        return CanGo(board, from, empty, player) ? [empty] : [];
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        board.UndoMove(from);
        board.MakeMove(to, player, PieceType.Pawn);
    }

    /// <summary>The player to move loses when they can't move; nothing else ends the game on the board alone.</summary>
    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || playerToMove is not (Player.X or Player.O)) return GameResult.InProgress;
        return GetAvailableMoves(board, playerToMove).Count == 0 ? Other(playerToMove).WinFor() : GameResult.InProgress;
    }

    public (GameResult Result, string Reason)? CheckHistory(IReadOnlyList<Board> positions, Player toMove)
    {
        if (positions.Count == 0 || !IsValidBoard(positions[^1])) return null;
        if (CheckResult(positions[^1], toMove) != GameResult.InProgress) return null;
        if (positions.Count > MoveLimit) return (GameResult.Draw, $"{MoveLimit} moves without a result");
        var last = positions[^1];
        int seen = 1;
        for (int i = positions.Count - 3; i >= 0; i -= 2)
            if (Same(positions[i], last) && ++seen == 3) return (GameResult.Draw, "Threefold repetition");
        return null;
    }

    private static bool Same(Board a, Board b)
    {
        for (int i = 0; i < 9; i++) if (a[i] != b[i]) return false;
        return true;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    public string? Describe(Board before, Board after, int from, int to, Player mover) =>
        from is >= 0 and < 9 && to is >= 0 and < 9 ? $"{Name(from)}–{Name(to)}" : null;

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || GetAvailableMoves(board, toMove).Count == 0) return null;
        return "Move a piece into the empty place: round the star, out of the centre, or into the centre from a point next to an enemy piece.";
    }

    // ── Computer player ─────────────────────────────────────────────
    //
    // The game has 1,260 positions (where the gap is, how the eight pieces sit, who is to move), so it is
    // solved once by working back from the positions where the player to move is stuck. Hard plays the
    // solution: it wins as fast as it can, otherwise holds the draw, otherwise loses as slowly as it can.

    private enum Outcome : byte { Draw, Win, Loss }

    private static readonly Lazy<Dictionary<int, (Outcome Outcome, int Plies)>> Solution = new(Solve);

    private static int Key(Board board, Player toMove)
    {
        int key = 0;
        for (int i = 0; i < 9; i++) key = key * 3 + (int)board[i] % 3;
        return key * 2 + (toMove == Player.O ? 1 : 0);
    }

    /// <summary>Every position reachable from the start (with either side to move), and its value for the side to move.</summary>
    private static Dictionary<int, (Outcome, int)> Solve()
    {
        var rules = new MuTorereRules(new Random(0));
        var start = new Board(new BoardConfiguration(Size, Size));
        rules.InitializeBoard(start);
        var nodes = new Dictionary<int, (Board Board, Player ToMove, List<int> Next)>();
        var queue = new Queue<(Board, Player)>();
        foreach (var side in new[] { Player.X, Player.O }) queue.Enqueue((start.Clone(), side));
        while (queue.Count > 0)
        {
            var (b, p) = queue.Dequeue();
            int k = Key(b, p);
            if (nodes.ContainsKey(k)) continue;
            var next = new List<int>();
            foreach (var from in rules.GetAvailableMoves(b, p))
            {
                var c = b.Clone();
                c.UndoMove(from);
                c.MakeMove(Empty(b), p, PieceType.Pawn);
                next.Add(Key(c, Other(p)));
                queue.Enqueue((c, Other(p)));
            }
            nodes[k] = (b, p, next);
        }

        var value = nodes.ToDictionary(n => n.Key, n => n.Value.Next.Count == 0 ? (Outcome.Loss, 0) : (Outcome.Draw, 0));
        for (bool changed = true; changed;)
        {
            changed = false;
            foreach (var (k, node) in nodes)
            {
                if (value[k].Item1 != Outcome.Draw) continue;
                var after = node.Next.Select(n => value[n]).ToList();
                if (after.Any(a => a.Item1 == Outcome.Loss))
                {
                    value[k] = (Outcome.Win, after.Where(a => a.Item1 == Outcome.Loss).Min(a => a.Item2) + 1);
                    changed = true;
                }
                else if (after.All(a => a.Item1 == Outcome.Win))
                {
                    value[k] = (Outcome.Loss, after.Max(a => a.Item2) + 1);
                    changed = true;
                }
            }
        }
        return value;
    }

    /// <summary>The value of the position for <paramref name="me"/>, about to hand the turn to the opponent.</summary>
    private static int ScoreFor(Board after, Player me)
    {
        if (!Solution.Value.TryGetValue(Key(after, Other(me)), out var v)) return 0;
        return v.Outcome switch
        {
            Outcome.Loss => 1000 - v.Plies, // the opponent is lost: sooner is better
            Outcome.Win => -1000 + v.Plies, // the opponent wins: later is better
            _ => 0,
        };
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var sources = GetAvailableMoves(board, player);
        if (sources.Count == 0) return null;
        int empty = Empty(board);
        int Encode(int from) => (from + 1) * 10000 + empty;

        // Easy plays at random but takes a win in one; Medium looks two moves ahead; Hard plays perfectly.
        var scored = sources.Select(from =>
        {
            var after = board.Clone();
            after.UndoMove(from);
            after.MakeMove(empty, player, PieceType.Pawn);
            int score = difficulty switch
            {
                Difficulty.Hard => ScoreFor(after, player),
                Difficulty.Medium => Lookahead(after, Other(player), player, 3),
                _ => GetAvailableMoves(after, Other(player)).Count == 0 ? 1000 : 0,
            };
            return (From: from, Score: score);
        }).ToList();
        int best = scored.Max(s => s.Score);
        var pool = difficulty == Difficulty.Easy && best < 1000 ? scored : scored.Where(s => s.Score == best).ToList();
        return Encode(pool[_random.Next(pool.Count)].From);
    }

    /// <summary>A short search: +1000 if <paramref name="me"/> traps the opponent within the horizon, −1000 if trapped.</summary>
    private int Lookahead(Board board, Player toMove, Player me, int depth)
    {
        var sources = GetAvailableMoves(board, toMove);
        if (sources.Count == 0) return toMove == me ? -1000 - depth : 1000 + depth;
        if (depth == 0) return 0;
        int empty = Empty(board);
        var values = sources.Select(from =>
        {
            var after = board.Clone();
            after.UndoMove(from);
            after.MakeMove(empty, toMove, PieceType.Pawn);
            return Lookahead(after, Other(toMove), me, depth - 1);
        });
        return toMove == me ? values.Max() : values.Min();
    }

    /// <summary>For the generic strategies: how many moves each side has.</summary>
    public int HeuristicEvaluate(Board board, Player maximizer) =>
        GetAvailableMoves(board, maximizer).Count - GetAvailableMoves(board, Other(maximizer)).Count;

    /// <summary>The solved value of the position for the side to move (tests and the tutorial).</summary>
    public static string SolvedValue(Board board, Player toMove) =>
        Solution.Value.TryGetValue(Key(board, toMove), out var v) ? $"{v.Outcome} in {v.Plies}" : "unknown";
}
