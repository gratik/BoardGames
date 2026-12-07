using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Hnefatafl ("Viking chess") on 11×11, Copenhagen-style:
/// <list type="bullet">
///   <item>X = 24 attackers (move first); O = 12 defenders plus the king (<see cref="PieceType.King"/>).</item>
///   <item>Every piece moves like a rook and cannot jump. Only the king may stop on the throne
///   (centre) or a corner; other pieces may pass over the empty throne.</item>
///   <item>Custodial capture: moving so an enemy piece is sandwiched between your piece and another
///   of yours (or a hostile square) removes it. Corners are hostile to everyone; the throne is
///   hostile to attackers, and to defenders when empty.</item>
///   <item>The king is taken when surrounded on all four sides by attackers (or three and the throne);
///   on the board edge he cannot be captured.</item>
///   <item>The defenders win when the king reaches a corner. A side with no legal move loses.
///   150 moves without a capture is a draw (counted in <see cref="Board.GetCount"/> of cell 0).</item>
/// </list>
/// </summary>
public sealed class HnefataflRules : IGameRules, IAiMoveProvider, IPhaseDescriber
{
    public GameType Type => GameType.Hnefatafl;

    public const int Size = 11;
    public const int Throne = 60;           // (5, 5)
    public static readonly int[] Corners = [0, 10, 110, 120];
    private const int QuietCounterCell = 0; // a corner: never holds a non-king piece
    private const int DrawAfterQuietMoves = 150;

    private static readonly (int dr, int dc)[] Orthogonal = [(-1, 0), (1, 0), (0, -1), (0, 1)];

    private readonly Random _random;

    public HnefataflRules() : this(new Random()) { }

    public HnefataflRules(Random random) => _random = random;

    private static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;
    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    public static bool IsRestricted(int cell) => cell == Throne || Corners.Contains(cell);
    private static bool Inside(int r, int c) => r >= 0 && r < Size && c >= 0 && c < Size;

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        void Put(int r, int c, Player p, PieceType t) => board.MakeMove(r * Size + c, p, t);

        for (int k = 3; k <= 7; k++)
        {
            Put(0, k, Player.X, PieceType.Pawn); Put(10, k, Player.X, PieceType.Pawn);
            Put(k, 0, Player.X, PieceType.Pawn); Put(k, 10, Player.X, PieceType.Pawn);
        }
        Put(1, 5, Player.X, PieceType.Pawn); Put(9, 5, Player.X, PieceType.Pawn);
        Put(5, 1, Player.X, PieceType.Pawn); Put(5, 9, Player.X, PieceType.Pawn);

        foreach (var (r, c) in new[] { (3, 5), (4, 4), (4, 5), (4, 6), (5, 3), (5, 4), (5, 6), (5, 7), (6, 4), (6, 5), (6, 6), (7, 5) })
            Put(r, c, Player.O, PieceType.Pawn);
        Put(5, 5, Player.O, PieceType.King);
    }

    public static int KingCell(Board board)
    {
        for (int i = 0; i < board.CellCount; i++)
            if (board.GetPiece(i) == PieceType.King && board[i] == Player.O) return i;
        return -1;
    }

    // ── Results ─────────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        int king = KingCell(board);
        if (king < 0) return GameResult.XWins;
        if (Corners.Contains(king)) return GameResult.OWins;
        if (playerToMove != Player.None && GetAvailableMoves(board, playerToMove).Count == 0)
            return playerToMove == Player.X ? GameResult.OWins : GameResult.XWins;
        if (board.GetCount(QuietCounterCell) >= DrawAfterQuietMoves) return GameResult.Draw;
        return GameResult.InProgress;
    }

    // ── Moves ───────────────────────────────────────────────────────

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!IsValidBoard(board) || player == Player.None) return [];
        var sources = new List<int>();
        for (int i = 0; i < board.CellCount; i++)
            if (board[i] == player && Destinations(board, i).Any()) sources.Add(i);
        return sources;
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!IsValidBoard(board) || from < 0 || from >= board.CellCount || board[from] != player) return [];
        return Destinations(board, from).ToList();
    }

    private static IEnumerable<int> Destinations(Board board, int from)
    {
        bool king = board.GetPiece(from) == PieceType.King;
        int r = from / Size, c = from % Size;
        foreach (var (dr, dc) in Orthogonal)
        {
            for (int k = 1; ; k++)
            {
                int nr = r + dr * k, nc = c + dc * k;
                if (!Inside(nr, nc)) break;
                int to = nr * Size + nc;
                if (board[to] != Player.None) break;
                if (IsRestricted(to) && !king)
                {
                    if (to == Throne) continue; // may pass over the empty throne, but not stop
                    break;                      // corners are dead ends for everyone but the king
                }
                yield return to;
            }
        }
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to))
            throw new ArgumentOutOfRangeException(nameof(to), "Not a legal Hnefatafl move.");

        int quiet = board.GetCount(QuietCounterCell);
        var piece = board.GetPiece(from);
        board.UndoMove(from);
        board.MakeMove(to, player, piece);

        int captured = Capture(board, to, player);
        board.SetCount(QuietCounterCell, captured > 0 ? 0 : quiet + 1);
    }

    /// <summary>Is <paramref name="cell"/> hostile to a piece owned by <paramref name="victim"/>?</summary>
    private static bool HostileTo(Board board, int cell, Player victim)
    {
        if (board[cell] == Opponent(victim)) return board.GetPiece(cell) != PieceType.King || victim == Player.X;
        if (Corners.Contains(cell)) return true;
        if (cell == Throne) return victim == Player.X || board[Throne] == Player.None;
        return false;
    }

    private static int Capture(Board board, int to, Player mover)
    {
        int r = to / Size, c = to % Size, taken = 0;
        var enemy = Opponent(mover);
        foreach (var (dr, dc) in Orthogonal)
        {
            int vr = r + dr, vc = c + dc, br = r + 2 * dr, bc = c + 2 * dc;
            if (!Inside(vr, vc)) continue;
            int victim = vr * Size + vc;
            if (board[victim] != enemy) continue;

            if (board.GetPiece(victim) == PieceType.King)
            {
                if (KingSurrounded(board, victim)) { board.UndoMove(victim); taken++; }
                continue;
            }
            if (!Inside(br, bc)) continue;
            if (HostileTo(board, br * Size + bc, enemy)) { board.UndoMove(victim); taken++; }
        }
        return taken;
    }

    /// <summary>All four sides are attackers or the throne; a king on the edge can't be surrounded.</summary>
    private static bool KingSurrounded(Board board, int king)
    {
        int r = king / Size, c = king % Size;
        foreach (var (dr, dc) in Orthogonal)
        {
            int nr = r + dr, nc = c + dc;
            if (!Inside(nr, nc)) return false;
            int n = nr * Size + nc;
            if (n == Throne) continue;
            if (board[n] != Player.X) return false;
        }
        return true;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Computer play ───────────────────────────────────────────────

    private readonly record struct Move(int From, int To);

    private List<Move> AllMoves(Board board, Player p)
    {
        var moves = new List<Move>();
        foreach (var from in GetAvailableMoves(board, p))
            foreach (var to in Destinations(board, from))
                moves.Add(new Move(from, to));
        return moves;
    }

    /// <summary>Fewest rook-moves for the king to reach a corner through empty squares (99 if blocked).</summary>
    public static int KingCornerDistance(Board board)
    {
        int king = KingCell(board);
        if (king < 0) return 99;
        if (Corners.Contains(king)) return 0;
        var dist = new Dictionary<int, int> { [king] = 0 };
        var queue = new Queue<int>([king]);
        while (queue.Count > 0)
        {
            int cell = queue.Dequeue();
            int r = cell / Size, c = cell % Size;
            foreach (var (dr, dc) in Orthogonal)
            {
                for (int k = 1; ; k++)
                {
                    int nr = r + dr * k, nc = c + dc * k;
                    if (!Inside(nr, nc)) break;
                    int to = nr * Size + nc;
                    if (board[to] != Player.None) break;
                    if (dist.ContainsKey(to)) continue;
                    dist[to] = dist[cell] + 1;
                    if (Corners.Contains(to)) return dist[to];
                    queue.Enqueue(to);
                }
            }
        }
        return 99;
    }

    private static int Evaluate(Board board, Player me)
    {
        var result = new HnefataflRules().CheckResult(board);
        if (result == GameResult.OWins) return me == Player.O ? 50_000 : -50_000;
        if (result == GameResult.XWins) return me == Player.X ? 50_000 : -50_000;

        int attackers = 0, defenders = 0;
        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == Player.X) attackers++;
            else if (board[i] == Player.O && board.GetPiece(i) != PieceType.King) defenders++;
        }
        int king = KingCell(board), kr = king / Size, kc = king % Size, pressure = 0;
        foreach (var (dr, dc) in Orthogonal)
            if (Inside(kr + dr, kc + dc) && board[(kr + dr) * Size + kc + dc] == Player.X) pressure++;
        int escape = KingCornerDistance(board);
        int escapeScore = escape switch { 1 => 900, 2 => 250, 3 => 60, 99 => -40, _ => 0 };

        // From the defenders' point of view; negated for the attackers.
        int score = 12 * defenders - 7 * attackers + escapeScore - 35 * pressure;
        return me == Player.O ? score : -score;
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => Evaluate(board, maximizer);

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var moves = AllMoves(board, player);
        if (moves.Count == 0) return null;
        int Encode(Move m) => (m.From + 1) * 10000 + m.To;

        // Score each move one ply deep; this also finds immediate wins.
        var scored = moves.Select(m =>
        {
            var next = board.Clone();
            ExecuteMove(next, m.From, m.To, player);
            return (Move: m, Board: next, Score: Evaluate(next, player) + _random.Next(4));
        }).OrderByDescending(s => s.Score).ToList();

        if (difficulty == Difficulty.Easy)
        {
            var good = scored.Take(Math.Max(3, scored.Count / 3)).ToList();
            return Encode(good[_random.Next(good.Count)].Move);
        }
        if (scored[0].Score >= 50_000) return Encode(scored[0].Move);

        // Medium/Hard: assume the opponent replies with their best move (Hard checks more candidates).
        int width = difficulty == Difficulty.Medium ? 8 : 24;
        var them = Opponent(player);
        Move best = scored[0].Move;
        int bestValue = int.MinValue;
        foreach (var (move, after, _) in scored.Take(width))
        {
            int worst = int.MaxValue;
            foreach (var reply in AllMoves(after, them))
            {
                var next = after.Clone();
                ExecuteMove(next, reply.From, reply.To, them);
                int v = Evaluate(next, player);
                if (v < worst) worst = v;
                if (worst <= bestValue) break; // can't beat what we already have
            }
            if (worst == int.MaxValue) worst = Evaluate(after, player); // opponent has no reply
            if (worst > bestValue) { bestValue = worst; best = move; }
        }
        return Encode(best);
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || toMove == Player.None) return null;
        int d = KingCornerDistance(board);
        if (toMove == Player.X && d == 1) return "Danger: the king has an open path to a corner. Block it!";
        if (toMove == Player.O && d == 1) return "The king can reach a corner this move!";
        return null;
    }
}
