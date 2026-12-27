using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Hnefatafl ("Viking chess"). The board size picks the rules: 11×11 plays Copenhagen-style rules,
/// 9×9 plays Tablut (<see cref="TablutSize"/>) and 7×7 Brandubh (<see cref="BrandubhSize"/>). On 11×11:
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
/// Tablut, the Sámi game Linnaeus recorded in 1732, as commonly played today: 16 attackers against 8
/// defenders and the king on 9×9. No corner squares: the king wins on reaching <em>any</em> edge square.
/// On or beside the throne he must be surrounded on four sides (three and the throne); anywhere else
/// two attackers sandwiching him take him like any other piece.
///
/// Brandubh, the Irish game of the old poems, as it is played today on 7×7: 8 attackers in four pairs against
/// 4 defenders and the king. He escapes to a corner, as on 11×11, and is captured as in Tablut.
/// </summary>
public sealed class HnefataflRules : IGameRules, IAiMoveProvider, IPhaseDescriber
{
    public GameType Type => GameType.Hnefatafl;

    /// <summary>Hnefatafl's board (Copenhagen rules).</summary>
    public const int Size = 11;
    /// <summary>Tablut's board.</summary>
    public const int TablutSize = 9;
    /// <summary>Brandubh's board.</summary>
    public const int BrandubhSize = 7;
    /// <summary>The boards on offer, in the order of the rules choice.</summary>
    public static IReadOnlyList<int> Sizes { get; } = [Size, TablutSize, BrandubhSize];
    public const int Throne = 60;           // (5, 5) on 11×11
    public static readonly int[] Corners = [0, 10, 110, 120];
    // The quiet-move count lives on cell 0. A piece standing there doesn't disturb it: ExecuteMove
    // reads the count before moving and writes it back afterwards.
    private const int QuietCounterCell = 0;
    private const int DrawAfterQuietMoves = 150;

    private static readonly (int dr, int dc)[] Orthogonal = [(-1, 0), (1, 0), (0, -1), (0, 1)];

    private readonly Random _random;

    public HnefataflRules() : this(new Random()) { }

    public HnefataflRules(Random random) => _random = random;

    private static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;
    private static bool IsValidBoard(Board board) => Sizes.Contains(board.Size) && board.Depth == 1;
    public static bool IsTablut(Board board) => board.Size == TablutSize;
    /// <summary>The centre square of a board of <paramref name="size"/>.</summary>
    public static int ThroneOf(int size) => size / 2 * size + size / 2;
    /// <summary>Tablut's and Brandubh's king is taken by two attackers once he is clear of the throne.</summary>
    private static bool WeakKing(Board board) => board.Size != Size;
    private static bool IsCorner(int cell, int size) =>
        size != TablutSize && (cell / size == 0 || cell / size == size - 1) && (cell % size == 0 || cell % size == size - 1);
    /// <summary>Squares only the king may stop on: the throne, and the corners on 11×11 and 7×7.</summary>
    public static bool IsRestricted(int cell, int size) => cell == ThroneOf(size) || IsCorner(cell, size);
    /// <summary>Where the king escapes: a corner, or in Tablut any edge square.</summary>
    public static bool IsEscape(int cell, int size) =>
        size != TablutSize ? IsCorner(cell, size) : cell / size == 0 || cell / size == size - 1 || cell % size == 0 || cell % size == size - 1;
    private static bool Inside(int r, int c, int size) => r >= 0 && r < size && c >= 0 && c < size;

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        int size = board.Size;
        void Put(int r, int c, Player p, PieceType t) => board.MakeMove(r * size + c, p, t);

        if (IsTablut(board))
        {
            // Four T-shapes of attackers on the edges; a cross of defenders around the king.
            for (int k = 3; k <= 5; k++)
            {
                Put(0, k, Player.X, PieceType.Pawn); Put(8, k, Player.X, PieceType.Pawn);
                Put(k, 0, Player.X, PieceType.Pawn); Put(k, 8, Player.X, PieceType.Pawn);
            }
            Put(1, 4, Player.X, PieceType.Pawn); Put(7, 4, Player.X, PieceType.Pawn);
            Put(4, 1, Player.X, PieceType.Pawn); Put(4, 7, Player.X, PieceType.Pawn);
            foreach (var (r, c) in new[] { (2, 4), (3, 4), (5, 4), (6, 4), (4, 2), (4, 3), (4, 5), (4, 6) })
                Put(r, c, Player.O, PieceType.Pawn);
            Put(4, 4, Player.O, PieceType.King);
            return;
        }

        if (size == BrandubhSize)
        {
            // A cross: pairs of attackers on each arm, a defender on each side of the king.
            foreach (var (dr, dc) in Orthogonal)
            {
                Put(3 + 3 * dr, 3 + 3 * dc, Player.X, PieceType.Pawn);
                Put(3 + 2 * dr, 3 + 2 * dc, Player.X, PieceType.Pawn);
                Put(3 + dr, 3 + dc, Player.O, PieceType.Pawn);
            }
            Put(3, 3, Player.O, PieceType.King);
            return;
        }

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
        if (IsEscape(king, board.Size)) return GameResult.OWins;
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
        int size = board.Size, throne = ThroneOf(size);
        int r = from / size, c = from % size;
        foreach (var (dr, dc) in Orthogonal)
        {
            for (int k = 1; ; k++)
            {
                int nr = r + dr * k, nc = c + dc * k;
                if (!Inside(nr, nc, size)) break;
                int to = nr * size + nc;
                if (board[to] != Player.None) break;
                if (IsRestricted(to, size) && !king)
                {
                    if (to == throne) continue; // may pass over the empty throne, but not stop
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
        if (IsCorner(cell, board.Size)) return true;
        int throne = ThroneOf(board.Size);
        if (cell == throne) return victim == Player.X || board[throne] == Player.None;
        return false;
    }

    private static int Capture(Board board, int to, Player mover)
    {
        int size = board.Size, r = to / size, c = to % size, taken = 0;
        var enemy = Opponent(mover);
        foreach (var (dr, dc) in Orthogonal)
        {
            int vr = r + dr, vc = c + dc, br = r + 2 * dr, bc = c + 2 * dc;
            if (!Inside(vr, vc, size)) continue;
            int victim = vr * size + vc;
            if (board[victim] != enemy) continue;

            // Tablut's and Brandubh's king away from the throne is taken by two attackers, like any other piece.
            if (board.GetPiece(victim) == PieceType.King && !(WeakKing(board) && !NearThrone(victim, size)))
            {
                if (KingSurrounded(board, victim)) { board.UndoMove(victim); taken++; }
                continue;
            }
            if (!Inside(br, bc, size)) continue;
            if (HostileTo(board, br * size + bc, enemy)) { board.UndoMove(victim); taken++; }
        }
        return taken;
    }

    /// <summary>On the throne or right beside it.</summary>
    private static bool NearThrone(int cell, int size)
    {
        int throne = ThroneOf(size);
        return cell == throne || Math.Abs(cell / size - throne / size) + Math.Abs(cell % size - throne % size) == 1;
    }

    /// <summary>All four sides are attackers or the throne; a king on the edge can't be surrounded.</summary>
    private static bool KingSurrounded(Board board, int king)
    {
        int size = board.Size, throne = ThroneOf(size);
        int r = king / size, c = king % size;
        foreach (var (dr, dc) in Orthogonal)
        {
            int nr = r + dr, nc = c + dc;
            if (!Inside(nr, nc, size)) return false;
            int n = nr * size + nc;
            if (n == throne) continue;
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

    /// <summary>
    /// Fewest rook-moves for the king to escape through empty squares (99 if blocked): to a corner, or
    /// in Tablut to any edge square in Tablut.
    /// </summary>
    public static int KingEscapeDistance(Board board)
    {
        int size = board.Size;
        int king = KingCell(board);
        if (king < 0) return 99;
        if (IsEscape(king, size)) return 0;
        var dist = new Dictionary<int, int> { [king] = 0 };
        var queue = new Queue<int>([king]);
        while (queue.Count > 0)
        {
            int cell = queue.Dequeue();
            int r = cell / size, c = cell % size;
            foreach (var (dr, dc) in Orthogonal)
            {
                for (int k = 1; ; k++)
                {
                    int nr = r + dr * k, nc = c + dc * k;
                    if (!Inside(nr, nc, size)) break;
                    int to = nr * size + nc;
                    if (board[to] != Player.None) break;
                    if (dist.ContainsKey(to)) continue;
                    dist[to] = dist[cell] + 1;
                    if (IsEscape(to, size)) return dist[to];
                    queue.Enqueue(to);
                }
            }
        }
        return 99;
    }

    // Away from the throne a Tablut king can be caught between just two men.
    // Check whether a second attacker can slide into the gap opposite the first.
    private static bool CanPinKing(Board board, int king)
    {
        int size = board.Size;
        if (NearThrone(king, size)) return false;
        foreach (var (dr, dc) in Orthogonal)
        {
            int r = king / size + dr, c = king % size + dc;
            if (board[king - dr * size - dc] != Player.X || board[r * size + c] != Player.None) continue;
            foreach (var (vr, vc) in Orthogonal)
                for (int i = r + vr, j = c + vc; Inside(i, j, size); i += vr, j += vc)
                {
                    var side = board[i * size + j];
                    if (side == Player.X) return true;
                    if (side != Player.None) break;
                }
        }
        return false;
    }

    private int Evaluate(Board board, Player me, bool contain = false, bool reply = false)
    {
        var result = CheckResult(board);
        if (result == GameResult.Draw) return 0;
        if (result == GameResult.OWins) return me == Player.O ? 50_000 : -50_000;
        if (result == GameResult.XWins) return me == Player.X ? 50_000 : -50_000;

        int attackers = 0, defenders = 0, distance = 0, links = 0;
        int target = KingCell(board);
        for (int i = 0; i < board.CellCount; i++)
        {
            if (board[i] == Player.X)
            {
                attackers++;
                // Diagonal neighbours close a gap without standing in each other's
                // way. Count each link once, from the lower of the two attackers.
                if (contain && i >= board.Size)
                {
                    if (i % board.Size > 0 && board[i - board.Size - 1] == Player.X) links++;
                    if (i % board.Size < board.Size - 1 && board[i - board.Size + 1] == Player.X) links++;
                }
                if (me == Player.X) distance += Math.Abs(i / board.Size - target / board.Size) + Math.Abs(i % board.Size - target % board.Size);
            }
            else if (board[i] == Player.O && board.GetPiece(i) != PieceType.King) defenders++;
        }
        int size = board.Size;
        int king = target, kr = king / size, kc = king % size, pressure = 0;
        foreach (var (dr, dc) in Orthogonal)
            if (Inside(kr + dr, kc + dc, size) && board[(kr + dr) * size + kc + dc] == Player.X) pressure++;
        int escape = KingEscapeDistance(board);
        int escapeScore = escape switch { 1 => 900, 2 => 250, 3 => 60, 99 => -40, _ => 0 };

        // A guard on each approach to a corner prevents a king reaching the edge with two exits.
        // Count each approach only once. Stacking guards on a single ray leaves the opposite flank open.
        int guarded = 0;
        if (me == Player.X && !IsTablut(board))
        {
            foreach (int corner in new[] { 0, size - 1, size * (size - 1), size * size - 1 })
            {
                int across = corner % size == 0 ? 1 : -1;
                int down = corner < size ? size : -size;
                if (board[corner + across] == Player.X || board[corner + 2 * across] == Player.X) guarded++;
                if (board[corner + down] == Player.X || board[corner + 2 * down] == Player.X) guarded++;
            }
        }

        // Defenders race for the exit. Attackers must contain the king before he reaches an edge.
        int score = 12 * defenders - 7 * attackers + escapeScore - 35 * pressure;
        if (me == Player.X)
        {
            int freedom = Destinations(board, king).Count();
            // Tablut ends on any edge. Away from the throne a pair of attackers suffices.
            if (IsTablut(board))
            {
                if (contain && reply && CanPinKing(board, king)) return 40_000;
                return 32 * links + 75 * attackers - 105 * defenders - escapeScore - 9 * freedom + 35 * pressure - 3 * distance;
            }
            int edge = Math.Min(Math.Min(kr, kc), size - 1 - Math.Max(kr, kc));
            int safety = edge switch { 0 => -500, 1 => -100, 2 => -30, _ => 0 };
            return 32 * links + 80 * attackers - 150 * defenders - escapeScore - 15 * freedom + 55 * pressure + 5 * guarded - 2 * distance + safety;
        }
        return score;
    }

    public int HeuristicEvaluate(Board board, Player maximizer) => Evaluate(board, maximizer);

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        var moves = AllMoves(board, player);
        if (moves.Count == 0) return null;
        int Encode(Move m) => (m.From + 1) * 10000 + m.To;

        if (board.Size == BrandubhSize && difficulty == Difficulty.Hard && BrandubhSearch.Choose(board, player, _random) is { } deep)
            return Encode(new Move(deep.From, deep.To));

        bool contain = player == Player.X && difficulty == Difficulty.Hard && board.Size != BrandubhSize;
        // Score each move one ply deep; this also finds immediate wins.
        var scored = moves.Select(m =>
        {
            var next = board.Clone();
            ExecuteMove(next, m.From, m.To, player);
            return (Move: m, Board: next, Score: Evaluate(next, player, contain) + _random.Next(4));
        // Keep escape blocks ahead of material gains before narrowing the search.
        }).OrderByDescending(s => player != Player.X || difficulty == Difficulty.Easy ||
            s.Score >= 50_000 || KingEscapeDistance(s.Board) != 1).ThenByDescending(s => s.Score).ToList();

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
                int v = Evaluate(next, player, contain, reply: true);
                if (v < worst) worst = v;
                if (worst <= bestValue) break; // can't beat what we already have
            }
            if (worst == int.MaxValue) worst = Evaluate(after, player, contain); // opponent has no reply
            if (worst > bestValue) { bestValue = worst; best = move; }
        }
        return Encode(best);
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || toMove == Player.None) return null;
        int d = KingEscapeDistance(board);
        string goal = IsTablut(board) ? "the edge" : "a corner";
        if (toMove == Player.X && d == 1) return $"Danger: the king has an open path to {goal}. Block it!";
        if (toMove == Player.O && d == 1) return $"The king can reach {goal} this move!";
        return null;
    }
}
