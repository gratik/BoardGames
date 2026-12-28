using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Nine Men's Morris on the classic 24-point board, laid out on a 7×7 grid:
/// <code>
///   0 · · 3 · · 6        outer square:  0, 3, 6, 27, 48, 45, 42, 21
///   · 8 · 10 · 12 ·      middle square: 8, 10, 12, 26, 40, 38, 36, 22
///   · · 16 17 18 · ·     inner square:  16, 17, 18, 25, 32, 31, 30, 23
///   21 22 23 · 25 26 27
///   · · 30 31 32 · ·
///   · 36 · 38 · 40 ·
///   42 · · 45 · · 48
/// </code>
/// Phases: each player places 9 men; then men slide to adjacent points; a player down to
/// 3 men may "fly" to any empty point. Forming a mill (three in a row along a line) lets the
/// player remove an opponent's man, preferring men not in a mill. A player loses when reduced
/// to 2 men or when they cannot move.
///
/// Game state lives on spare (non-point) cells via <see cref="Board.GetCount"/>:
/// cell 1 = X men placed, cell 2 = O men placed, cell 4 = "must remove" marker (owner),
/// cell 5 = moves since the last capture (100 → draw).
/// </summary>
public class NineMensMorrisRules : IGameRules, IAiMoveProvider, IPhaseDescriber
{
    public GameType Type => _type;

    public const int BoardDimension = 7;
    public const int MenPerPlayer = 9;
    public const int XPlacedCell = 1, OPlacedCell = 2, RemoveMarkerCell = 4, QuietMovesCell = 5;
    private const int DrawAfterQuietMoves = 100;

    public static readonly int[] Points = [0, 3, 6, 8, 10, 12, 16, 17, 18, 21, 22, 23, 25, 26, 27, 30, 31, 32, 36, 38, 40, 42, 45, 48];

    /// <summary>The 16 mills: every straight line of three points.</summary>
    public static readonly int[][] Mills =
    [
        [0, 3, 6], [8, 10, 12], [16, 17, 18], [21, 22, 23], [25, 26, 27], [30, 31, 32], [36, 38, 40], [42, 45, 48],
        [0, 21, 42], [8, 22, 36], [16, 23, 30], [3, 10, 17], [31, 38, 45], [18, 25, 32], [12, 26, 40], [6, 27, 48],
    ];

    private static readonly Dictionary<int, int[]> MorrisNeighbours = BuildNeighbours(Mills);
    private static readonly HashSet<int> PointSet = [.. Points];

    protected static Dictionary<int, int[]> BuildNeighbours(int[][] mills)
    {
        var map = Points.ToDictionary(p => p, _ => new List<int>());
        foreach (var mill in mills)
        {
            map[mill[0]].Add(mill[1]); map[mill[1]].Add(mill[0]);
            map[mill[1]].Add(mill[2]); map[mill[2]].Add(mill[1]);
        }
        return map.ToDictionary(kv => kv.Key, kv => kv.Value.Distinct().ToArray());
    }

    private readonly Random _random;
    private readonly GameType _type;
    private readonly int _men;
    private readonly int[][] _mills;
    private readonly Dictionary<int, int[]> _neighbours;

    public NineMensMorrisRules() : this(new Random()) { }

    public NineMensMorrisRules(Random random) : this(random, GameType.NineMensMorris, MenPerPlayer, Mills, MorrisNeighbours) { }

    /// <summary>For the other games on the morris board: their own men each and lines (mills, and the lines men slide along).</summary>
    protected NineMensMorrisRules(Random random, GameType type, int men, int[][] mills, Dictionary<int, int[]> neighbours)
    {
        _random = random; _type = type; _men = men; _mills = mills; _neighbours = neighbours;
    }

    /// <summary>Men each side places in all.</summary>
    public int Men => _men;

    public static bool IsPoint(int cell) => PointSet.Contains(cell);
    private static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;
    private static bool IsValidBoard(Board board) => board.Size == BoardDimension && board.Depth == 1;

    // ── State helpers ───────────────────────────────────────────────

    public static int Placed(Board board, Player p) => board.GetCount(p == Player.X ? XPlacedCell : OPlacedCell);
    public static int InHand(Board board, Player p) => MenPerPlayer - Placed(board, p);
    private int Hand(Board board, Player p) => _men - Placed(board, p);
    public static int OnBoard(Board board, Player p) => Points.Count(i => board[i] == p);
    private static Player MustRemove(Board board) => board[RemoveMarkerCell];
    protected bool IsPlacing(Board board, Player p) => Placed(board, p) < _men;
    private bool CanFly(Board board, Player p) => MayFly && !IsPlacing(board, p) && OnBoard(board, p) == 3;

    /// <summary>Whether a side down to three men may move to any empty point (Shax has no flying).</summary>
    protected virtual bool MayFly => true;

    /// <summary>Whether a side that can't move loses. If not (Shax), it passes and the other side must open a way.</summary>
    protected virtual bool BlockedLoses => true;

    /// <summary>Men on the board of <paramref name="p"/>'s that could slide.</summary>
    protected bool HasSlide(Board board, Player p) =>
        Points.Any(i => board[i] == p && (CanFly(board, p) ? EmptyPoints(board).Any() : _neighbours[i].Any(n => board[n] == Player.None)));

    private static void SetPlaced(Board board, Player p, int n) => board.SetCount(p == Player.X ? XPlacedCell : OPlacedCell, n);

    public static bool InMill(Board board, int point) => InMill(board, point, Mills);

    protected static bool InMill(Board board, int point, int[][] mills)
    {
        var owner = board[point];
        if (owner == Player.None) return false;
        return mills.Any(m => m.Contains(point) && m.All(i => board[i] == owner));
    }

    private static IEnumerable<int> EmptyPoints(Board board) => Points.Where(i => board[i] == Player.None);

    /// <summary>Empty points a man may be placed on (Chamgonu forbids the points of men taken while placing).</summary>
    protected virtual bool Placeable(Board board, int point) => board[point] == Player.None;
    private IEnumerable<int> PlacePoints(Board board) => Points.Where(i => Placeable(board, i));

    /// <summary>Called after <paramref name="remover"/> takes the man on <paramref name="point"/>.</summary>
    protected virtual void AfterRemoval(Board board, int point, Player remover) { }

    /// <summary>Opponent men that may be removed: those outside mills, or any if all are in mills.</summary>
    private List<int> Removable(Board board, Player remover)
    {
        var theirs = Points.Where(i => board[i] == Opponent(remover)).ToList();
        var free = theirs.Where(i => !InMill(board, i, _mills)).ToList();
        return free.Count > 0 ? free : theirs;
    }

    // ── IGameRules ──────────────────────────────────────────────────

    public void InitializeBoard(Board board) { }

    public virtual GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        foreach (var p in new[] { Player.X, Player.O })
            if (!IsPlacing(board, p) && OnBoard(board, p) < 3)
                return p == Player.X ? GameResult.OWins : GameResult.XWins;

        if (MustRemove(board) != Player.None) return GameResult.InProgress;

        // Twelve each can fill all 24 points while placing (Morabaraba): nobody can move, a draw.
        if (_men * 2 == Points.Length && !EmptyPoints(board).Any()) return GameResult.Draw;
        if (playerToMove != Player.None && IsPlacing(board, playerToMove) && !PlacePoints(board).Any()) return GameResult.Draw;

        // A player who cannot move on their turn loses.
        if (BlockedLoses && playerToMove != Player.None && !IsPlacing(board, playerToMove) && GetAvailableMoves(board, playerToMove).Count == 0)
            return playerToMove == Player.X ? GameResult.OWins : GameResult.XWins;

        if (board.GetCount(QuietMovesCell) >= DrawAfterQuietMoves) return GameResult.Draw;
        return GameResult.InProgress;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || player == Player.None) return [];
        var remover = MustRemove(board);
        if (remover != Player.None) return remover == player ? [-1] : [];
        if (IsPlacing(board, player)) return PlacePoints(board).Any() ? [-1] : [];
        return Points.Where(i => board[i] == player && Destinations(board, i, player).Any()).ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board) || player == Player.None) return [];
        var remover = MustRemove(board);
        if (remover != Player.None)
            return remover == player && from == -1 ? Removable(board, player) : [];

        if (from == -1) return IsPlacing(board, player) ? PlacePoints(board).ToList() : [];
        if (IsPlacing(board, player) || !IsPoint(from) || board[from] != player) return [];
        return Destinations(board, from, player).ToList();
    }

    private IEnumerable<int> Destinations(Board board, int from, Player player) =>
        SlideAllowed(board, player, from) ? Slides(board, from, player) : [];

    protected IEnumerable<int> Slides(Board board, int from, Player player) =>
        CanFly(board, player) ? EmptyPoints(board) : _neighbours[from].Where(n => board[n] == Player.None);

    /// <summary>Whether the man on <paramref name="from"/> may slide now (in Shax only some may while the other side is blocked).</summary>
    protected virtual bool SlideAllowed(Board board, Player player, int from) => true;

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to))
            throw new ArgumentOutOfRangeException(nameof(to), "Not a legal Nine Men's Morris move.");

        if (MustRemove(board) == player)
        {
            board.UndoMove(to);
            board.UndoMove(RemoveMarkerCell);
            AfterRemoval(board, to, player);
            board.SetCount(QuietMovesCell, 0);
            return;
        }

        if (from == -1)
        {
            board.MakeMove(to, player, PieceType.Pawn);
            SetPlaced(board, player, Placed(board, player) + 1);
        }
        else
        {
            board.UndoMove(from);
            board.MakeMove(to, player, PieceType.Pawn);
        }
        board.SetCount(QuietMovesCell, board.GetCount(QuietMovesCell) + 1);
        bool counts = MillCounts(board, from, to, player);

        if (counts && InMill(board, to, _mills) && Removable(board, player).Count > 0)
            board.MakeMove(RemoveMarkerCell, player, PieceType.Hit);
    }

    /// <summary>Whether a mill made by this move may take a man (Morabaraba refuses one remade by stepping straight back). Called after the move.</summary>
    protected virtual bool MillCounts(Board board, int from, int to, Player player) => true;

    /// <summary>Lines through the last-moved man that are now complete, for highlighting.</summary>
    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer play ───────────────────────────────────────────────

    private readonly record struct Action(int From, int To);

    private IEnumerable<Action> Actions(Board board, Player p)
    {
        foreach (var from in GetAvailableMoves(board, p))
            foreach (var to in GetValidDestinations(board, from, p))
                yield return new Action(from, to);
    }

    /// <summary>Who acts next after <paramref name="mover"/>: themselves if they owe a removal.</summary>
    private Player NextToAct(Board board, Player mover)
    {
        var them = Opponent(mover);
        if (MustRemove(board) is var remover && remover != Player.None) return remover;
        return BlockedLoses || IsPlacing(board, them) || HasSlide(board, them) ? them : mover;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var actions = Actions(board, player).ToList();
        if (actions.Count == 0) return null;

        Action pick;
        if (difficulty == Difficulty.Easy)
        {
            pick = actions[_random.Next(actions.Count)];
        }
        else
        {
            bool placing = IsPlacing(board, player) || IsPlacing(board, Opponent(player));
            int depth = difficulty == Difficulty.Medium ? 2 : placing ? 3 : 4;
            int best = int.MinValue;
            pick = actions[0];
            foreach (var a in actions.OrderBy(_ => _random.Next()))
            {
                var next = board.Clone();
                ExecuteMove(next, a.From, a.To, player);
                int v = Search(next, NextToAct(next, player), player, depth - 1, int.MinValue + 1, int.MaxValue - 1);
                if (v > best) { best = v; pick = a; }
            }
        }
        return (pick.From + 1) * 10000 + pick.To;
    }

    private int Search(Board board, Player toAct, Player me, int depth, int alpha, int beta)
    {
        var result = CheckResult(board, toAct);
        if (result != GameResult.InProgress)
        {
            if (result == GameResult.Draw) return 0;
            bool won = result == (me == Player.X ? GameResult.XWins : GameResult.OWins);
            return won ? 100_000 + depth : -100_000 - depth;
        }
        if (depth <= 0) return Evaluate(board, me);

        bool maximising = toAct == me;
        int best = maximising ? int.MinValue + 1 : int.MaxValue - 1;
        foreach (var a in Actions(board, toAct))
        {
            var next = board.Clone();
            ExecuteMove(next, a.From, a.To, toAct);
            int v = Search(next, NextToAct(next, toAct), me, depth - 1, alpha, beta);
            if (maximising) { best = Math.Max(best, v); alpha = Math.Max(alpha, v); }
            else { best = Math.Min(best, v); beta = Math.Min(beta, v); }
            if (beta <= alpha) break;
        }
        return best;
    }

    /// <summary>Men (on board + in hand) matter most, then mills, half-built mills and mobility.</summary>
    private int Evaluate(Board board, Player me)
    {
        var them = Opponent(me);
        int Material(Player p) => OnBoard(board, p) + Hand(board, p);
        int Mills(Player p) => _mills.Count(m => m.All(i => board[i] == p));
        int Threats(Player p) => _mills.Count(m => m.Count(i => board[i] == p) == 2 && m.Count(i => board[i] == Player.None) == 1);
        int Mobility(Player p) => Points.Where(i => board[i] == p).Sum(i => _neighbours[i].Count(n => board[n] == Player.None));

        int score = 100 * (Material(me) - Material(them))
                  + 25 * (Mills(me) - Mills(them))
                  + 12 * (Threats(me) - Threats(them))
                  + 2 * (Mobility(me) - Mobility(them));
        var remover = MustRemove(board);
        if (remover == me) score += 90; else if (remover == them) score -= 90;
        return score;
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => Evaluate(board, maximizer);

    // ── Phase prompt ────────────────────────────────────────────────

    /// <summary>"a man", "a cow".</summary>
    protected virtual string ManWord => "a man";
    protected virtual string RemovePrompt => "Remove one of your opponent's men (men in a mill are safe unless every one is).";
    protected virtual string PluralWord => "men";
    protected virtual string MillWord => "Mill!";

    public virtual string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || toMove == Player.None) return null;
        if (MustRemove(board) == toMove)
            return $"{MillWord} {RemovePrompt}";
        if (IsPlacing(board, toMove))
            return $"Place {ManWord} on any empty point{(Points.Any(p => board[p] == Player.None && !Placeable(board, p)) ? " that isn't marked" : "")} ({Hand(board, toMove)} left in hand).";
        if (CanFly(board, toMove))
            return $"You're down to three {PluralWord}: they can fly to any empty point.";
        return null;
    }
}
