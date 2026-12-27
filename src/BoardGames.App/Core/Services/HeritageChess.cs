using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// The moves and search shared by chess's older relatives: Shatranj, Makruk and Ouk Chatrang,
/// Senterej, Shatar and Sittuyin. They are all played on 8×8 and differ in what the queen and the
/// bishop's ancestors do, where pawns promote and how a game is won or drawn.
/// <para>
/// A position is an <c>int[64]</c> (row × 8 + column, row 0 at the top): 0 is empty, a positive code
/// is a piece of X (the bottom side, moving first), a negative one of O.
/// </para>
/// </summary>
public sealed class HeritageChess
{
    public const int King = 1, Queen = 2, Elephant = 3, Knight = 4, Rook = 5, Pawn = 6, Bishop = 7;
    /// <summary>Ouk Chatrang's king and queen while their one-off leap is still to be used.</summary>
    public const int LeapKing = 8, LeapQueen = 9;
    /// <summary>Old Shatar: a pawn's bers, and what it becomes once it has stepped back: a queen as in today's chess.</summary>
    public const int PawnBers = 10, FullBers = 11;
    public const int Mate = 100_000;

    /// <summary>How the piece on the queen's square moves: one step diagonally, or as a rook with a one-step diagonal (Shatar's bers).</summary>
    public enum QueenMove { Ferz, Bers }
    /// <summary>How the elephant moves: a two-square diagonal leap (alfil), or one step diagonally or straight ahead (silver).</summary>
    public enum ElephantMove { Leaper, Silver }

    public required QueenMove Queens { get; init; }
    public ElephantMove Elephants { get; init; } = ElephantMove.Silver;
    /// <summary>The row (from the mover's own back row, 0–7) on which a pawn promotes; 0 for never by moving (Sittuyin).</summary>
    public int PromotionRank { get; init; } = 7;
    /// <summary>Old Shatar: a promoted pawn that goes back from the last row to the sixth gains the whole power of a queen.</summary>
    public bool StepBackPromotion { get; init; }
    /// <summary>Shatranj: stalemate and a bare king lose.</summary>
    public bool StalemateLoses { get; init; }
    public bool BareKingLoses { get; init; }
    /// <summary>
    /// Sittuyin: a pawn already standing on a marked diagonal in the enemy half (or anywhere, if it is the
    /// last one) may become the general once the general is lost, where it stands or a step diagonally on.
    /// </summary>
    public bool MarkedPromotion { get; init; }
    /// <summary>Positions the rules call drawn whoever is to move (Shatar's bare king); null for none.</summary>
    public Func<int[], bool>? Drawn { get; init; }

    public static int Kind(int code) => Math.Abs(code) switch { LeapKing => King, LeapQueen or PawnBers or FullBers => Queen, var k => k };
    public static int SideOf(Player p) => p == Player.X ? 1 : -1;
    private static bool On(int r, int c) => (uint)r < 8 && (uint)c < 8;
    private static int Forward(int side) => side > 0 ? -1 : 1;
    /// <summary>A square's row counted from <paramref name="side"/>'s own back row.</summary>
    public static int Rank(int square, int side) => side > 0 ? 7 - square / 8 : square / 8;

    private static readonly (int R, int C)[] Straight = [(-1, 0), (1, 0), (0, -1), (0, 1)];
    private static readonly (int R, int C)[] Diagonal = [(-1, -1), (-1, 1), (1, -1), (1, 1)];
    private static readonly (int R, int C)[] KnightSteps = [(-2, -1), (-2, 1), (-1, -2), (-1, 2), (1, -2), (1, 2), (2, -1), (2, 1)];

    // ── Moves ───────────────────────────────────────────────────────

    private void Pseudo(int[] s, int from, List<int> to)
    {
        int code = s[from], side = Math.Sign(code), r = from / 8, c = from % 8, f = Forward(side);
        void Step(int dr, int dc)
        {
            if (On(r + dr, c + dc) && Math.Sign(s[(r + dr) * 8 + c + dc]) != side) to.Add((r + dr) * 8 + c + dc);
        }
        void Slide(int dr, int dc)
        {
            for (int nr = r + dr, nc = c + dc; On(nr, nc); nr += dr, nc += dc)
            {
                int t = s[nr * 8 + nc];
                if (Math.Sign(t) != side) to.Add(nr * 8 + nc);
                if (t != 0) break;
            }
        }
        switch (Kind(code))
        {
            case King:
                foreach (var (dr, dc) in Straight) Step(dr, dc);
                foreach (var (dr, dc) in Diagonal) Step(dr, dc);
                if (Math.Abs(code) == LeapKing && !InCheck(s, side))
                    foreach (int dc in new[] { -2, 2 })
                        if (On(r + f, c + dc) && s[(r + f) * 8 + c + dc] == 0) to.Add((r + f) * 8 + c + dc);
                break;
            case Queen:
                if (Queens == QueenMove.Bers) foreach (var (dr, dc) in Straight) Slide(dr, dc);
                foreach (var (dr, dc) in Diagonal) if (Math.Abs(code) == FullBers) Slide(dr, dc); else Step(dr, dc);
                if (Math.Abs(code) == LeapQueen && On(r + 2 * f, c) && s[(r + 2 * f) * 8 + c] == 0) to.Add((r + 2 * f) * 8 + c);
                break;
            case Elephant:
                if (Elephants == ElephantMove.Leaper) foreach (var (dr, dc) in Diagonal) Step(2 * dr, 2 * dc);
                else { foreach (var (dr, dc) in Diagonal) Step(dr, dc); Step(f, 0); }
                break;
            case Knight:
                foreach (var (dr, dc) in KnightSteps) Step(dr, dc);
                break;
            case Rook:
                foreach (var (dr, dc) in Straight) Slide(dr, dc);
                break;
            case Bishop:
                foreach (var (dr, dc) in Diagonal) Slide(dr, dc);
                break;
            case Pawn:
                if (On(r + f, c) && s[(r + f) * 8 + c] == 0) to.Add((r + f) * 8 + c);
                foreach (int dc in new[] { -1, 1 })
                    if (On(r + f, c + dc) && Math.Sign(s[(r + f) * 8 + c + dc]) == -side) to.Add((r + f) * 8 + c + dc);
                if (MarkedPromotion) AddMarkedPromotions(s, from, side, to);
                break;
        }
    }

    /// <summary>The squares where Sittuyin's pawns may promote: both long diagonals, in the enemy half.</summary>
    public static bool IsMarked(int square, int side) => Rank(square, side) >= 4 && (square / 8 == square % 8 || square / 8 + square % 8 == 7);

    private void AddMarkedPromotions(int[] s, int from, int side, List<int> to)
    {
        if (Array.IndexOf(s, side * Queen) >= 0) return;
        if (!IsMarked(from, side) && s.Count(p => p == side * Pawn) > 1) return;
        int r = from / 8, c = from % 8;
        Try(from);
        foreach (var (dr, dc) in Diagonal) if (On(r + dr, c + dc) && s[(r + dr) * 8 + c + dc] == 0) Try((r + dr) * 8 + c + dc);

        // The new general may not take, attack a piece or give check, even by uncovering another piece.
        void Try(int at)
        {
            foreach (var (dr, dc) in Diagonal)
                if (On(at / 8 + dr, at % 8 + dc) && Math.Sign(s[(at / 8 + dr) * 8 + at % 8 + dc]) == -side) return;
            var next = (int[])s.Clone();
            next[from] = 0;
            next[at] = side * Queen;
            if (!InCheck(next, -side)) to.Add(at);
        }
    }

    /// <summary>The kinds of <paramref name="by"/>'s pieces attacking a square.</summary>
    public IEnumerable<int> Attackers(int[] s, int square, int by)
    {
        int r = square / 8, c = square % 8, f = Forward(by);
        int At(int dr, int dc) => On(r + dr, c + dc) && Math.Sign(s[(r + dr) * 8 + c + dc]) == by ? Kind(s[(r + dr) * 8 + c + dc]) : 0;
        foreach (var (dr, dc) in Straight)
        {
            int near = At(dr, dc);
            if (near == King || near == Elephant && Elephants == ElephantMove.Silver && dc == 0 && dr == -f) yield return near;
            if (Ray(dr, dc) is var far and (Rook or Queen) && (far == Rook || Queens == QueenMove.Bers)) yield return far;
        }
        foreach (var (dr, dc) in Diagonal)
        {
            int near = At(dr, dc);
            if (near is King or Queen || near == Elephant && Elephants == ElephantMove.Silver || near == Pawn && dr == -f) yield return near;
            if (Elephants == ElephantMove.Leaper && At(2 * dr, 2 * dc) == Elephant) yield return Elephant;
            int along = Ray(dr, dc, whole: true);
            if (along == Bishop) yield return Bishop;
            if (along == FullBers && near != Queen) yield return Queen;
        }
        foreach (var (dr, dc) in KnightSteps) if (At(dr, dc) == Knight) yield return Knight;

        int Ray(int dr, int dc, bool whole = false)
        {
            for (int nr = r + dr, nc = c + dc; On(nr, nc); nr += dr, nc += dc)
                if (s[nr * 8 + nc] is var t and not 0) return Math.Sign(t) != by ? 0 : whole && Math.Abs(t) == FullBers ? FullBers : Kind(t);
            return 0;
        }
    }

    public static int KingOf(int[] s, int side)
    {
        for (int i = 0; i < 64; i++) if (s[i] == side * King || s[i] == side * LeapKing) return i;
        return -1;
    }

    public bool InCheck(int[] s, int side) => KingOf(s, side) is var k and >= 0 && Attacked(s, k, -side);

    /// <summary>Whether <see cref="Attackers"/> would name anyone: the search's quick way to ask.</summary>
    public bool Attacked(int[] s, int square, int by)
    {
        int r = square / 8, c = square % 8, f = Forward(by);
        foreach (var (dr, dc) in Straight)
        {
            for (int nr = r + dr, nc = c + dc, far = 1; On(nr, nc); nr += dr, nc += dc, far++)
            {
                int code = s[nr * 8 + nc];
                if (code == 0) continue;
                if (Math.Sign(code) == by && Kind(code) is var kind && (kind == Rook || kind == Queen && Queens == QueenMove.Bers
                    || far == 1 && (kind == King || kind == Elephant && Elephants == ElephantMove.Silver && dc == 0 && dr == -f))) return true;
                break;
            }
        }
        foreach (var (dr, dc) in Diagonal)
        {
            for (int nr = r + dr, nc = c + dc, far = 1; On(nr, nc); nr += dr, nc += dc, far++)
            {
                int code = s[nr * 8 + nc];
                if (code == 0) continue;
                if (Math.Sign(code) == by && Kind(code) is var kind && (kind == Bishop || Math.Abs(code) == FullBers
                    || far == 1 && (kind is King or Queen || kind == Elephant && Elephants == ElephantMove.Silver || kind == Pawn && dr == -f))) return true;
                break;
            }
            if (Elephants == ElephantMove.Leaper && On(r + 2 * dr, c + 2 * dc) && s[(r + 2 * dr) * 8 + c + 2 * dc] == by * Elephant) return true;
        }
        foreach (var (dr, dc) in KnightSteps) if (On(r + dr, c + dc) && s[(r + dr) * 8 + c + dc] == by * Knight) return true;
        return false;
    }

    /// <summary>Plays a move on the array and returns what was captured. Leaping rights end with the piece's first move.</summary>
    public int Apply(int[] s, int from, int to)
    {
        int code = s[from], side = Math.Sign(code), taken = from == to ? 0 : s[to];
        s[from] = 0;
        s[to] = side * (Math.Abs(code) is PawnBers or FullBers ? Math.Abs(code) : Kind(code));
        if (Math.Abs(code) == PawnBers && Rank(to, side) == 5) s[to] = side * FullBers;
        if (MarkedPromotion && Kind(code) == Pawn && taken == 0 && (from == to || from % 8 != to % 8)) s[to] = side * Queen;
        if (Kind(code) == Pawn && PromotionRank > 0 && Rank(to, side) == PromotionRank) s[to] = side * (StepBackPromotion ? PawnBers : Queen);
        // Ouk Chatrang: a rook coming to bear on the king's row or file ends its right to leap.
        if (Kind(code) == Rook && Array.IndexOf(s, -side * LeapKing) is var k and >= 0 && (k / 8 == to / 8 || k % 8 == to % 8)) s[k] = -side * King;
        return taken;
    }

    public List<int> Destinations(int[] s, int from)
    {
        var to = new List<int>();
        if (s[from] == 0) return to;
        Pseudo(s, from, to);
        int side = Math.Sign(s[from]);
        to.RemoveAll(t =>
        {
            var next = (int[])s.Clone();
            Apply(next, from, t);
            return InCheck(next, side);
        });
        return to;
    }

    public List<(int From, int To)> LegalMoves(int[] s, int side)
    {
        var moves = new List<(int, int)>();
        for (int i = 0; i < 64; i++) if (Math.Sign(s[i]) == side) foreach (int t in Destinations(s, i)) moves.Add((i, t));
        return moves;
    }

    public static bool Bare(int[] s, int side) => !s.Any(p => Math.Sign(p) == side && Kind(p) != King);

    // ── The computer ────────────────────────────────────────────────

    private int Value(int kind) => kind switch
    {
        Pawn => 100, Rook => 600, Knight => 360, Bishop => 340,
        Queen => Queens == QueenMove.Bers ? 800 : 180,
        Elephant => Elephants == ElephantMove.Leaper ? 140 : 270,
        _ => 0,
    };

    /// <summary>
    /// Moves a side would have left to mate the other if a count began in this position, or null when none would
    /// (the Thai and Burmese counts, which begin once no pawns are left).
    /// </summary>
    public Func<int[], int, int?>? MovesToMate { get; init; }

    /// <summary>
    /// What the side that is winning would lose by the other being down to this position's pieces, because the
    /// rules then leave it little time to mate (Senterej's last piece); null for nothing.
    /// </summary>
    public Func<int[], int, int>? Overpressed { get; init; }

    /// <summary>The side that is winning so clearly that it should go for mate (1 or −1), or 0.</summary>
    public int Finishing(int[] s)
    {
        int x = 0, o = 0;
        foreach (int code in s) if (code > 0) x += Value(Kind(code)); else if (code < 0) o += Value(Kind(code));
        return Finishing(x, o);
    }

    private static int Finishing(int x, int o) => Ahead(x, o) ? 1 : Ahead(o, x) ? -1 : 0;
    private static bool Ahead(int strong, int weak) => strong > weak + 300 && (weak < 400 || strong >= weak * 2);

    /// <summary>Material, advanced pawns and central pieces; when one side is clearly winning, how near it is to mating.</summary>
    public int Evaluate(int[] s, int side)
    {
        int score = 0, xOther = 0, oOther = 0;
        for (int i = 0; i < 64; i++)
        {
            if (s[i] == 0) continue;
            int owner = Math.Sign(s[i]), kind = Kind(s[i]), v = Value(kind) + (Math.Abs(s[i]) == FullBers ? 120 : 0);
            if (kind == King) continue;
            if (owner > 0) xOther += v; else oOther += v;
            int central = 6 - (Math.Abs(2 * (i / 8) - 7) + Math.Abs(2 * (i % 8) - 7)) / 2;
            if (kind == Pawn) v += Rank(i, owner) * 6;
            else if (kind != Rook) v += central * (kind == Knight ? 5 : 3);
            score += owner * v;
        }
        int strong = Finishing(xOther, oOther);
        if (strong != 0) score += strong * MatingChances(s, strong);
        return score * side;
    }

    /// <summary>
    /// Mopping up: the losing king driven to the edge and short of squares, the winner's king and pieces near it,
    /// and enough moves left before a count or a last piece makes it a draw.
    /// </summary>
    private int MatingChances(int[] s, int strong)
    {
        int k = KingOf(s, strong), w = KingOf(s, -strong);
        if (k < 0 || w < 0) return 0;
        static int Apart(int a, int b) => Math.Max(Math.Abs(a / 8 - b / 8), Math.Abs(a % 8 - b % 8));
        int score = 200 + (Math.Abs(2 * (w / 8) - 7) + Math.Abs(2 * (w % 8) - 7)) / 2 * 16 - Apart(k, w) * 14;
        for (int i = 0; i < 64; i++)
            if (Math.Sign(s[i]) == strong && Kind(s[i]) is not (King or Pawn or Rook)) score -= Apart(i, w) * 5;
        for (int dr = -1; dr <= 1; dr++)
            for (int dc = -1; dc <= 1; dc++)
                if ((dr != 0 || dc != 0) && On(w / 8 + dr, w % 8 + dc) && (w / 8 + dr) * 8 + w % 8 + dc is var to && Math.Sign(s[to]) != -strong && !Attacked(s, to, strong))
                    score -= 10;
        if (MovesToMate?.Invoke(s, strong) is { } left && left < 20) score -= (20 - left) * 30;
        if (Overpressed is { } pressed) score -= pressed(s, -strong);
        return score;
    }

    private int Key(int[] s, (int From, int To) m) => s[m.To] == 0 ? 0 : Value(Kind(s[m.To])) * 16 - Value(Kind(s[m.From])) / 16 + 1;

    /// <summary>What a checkmated side scores: a loss, unless the rules spoil that mate (Shatar's knight, Senterej's bare king).</summary>
    private int DeadEnd(int[] s, int side, int ply) => SpoiltMate is { } spoilt && spoilt(s, side) ? 0 : -Mate + ply;

    /// <summary>Whether a checkmate of this side doesn't count as a win; null when every mate does.</summary>
    public Func<int[], int, bool>? SpoiltMate { get; init; }

    private void PseudoMoves(int[] s, int side, bool capturesOnly, List<(int From, int To, int Key)> moves)
    {
        var to = new List<int>(16);
        for (int i = 0; i < 64; i++)
        {
            if (Math.Sign(s[i]) != side) continue;
            to.Clear();
            Pseudo(s, i, to);
            foreach (int t in to) if (!capturesOnly || s[t] != 0 && t != i) moves.Add((i, t, Key(s, (i, t))));
        }
    }

    /// <summary>Random numbers for each piece on each square, to tell positions apart by their sum.</summary>
    private static readonly long[] Marks = CreateMarks();

    private static long[] CreateMarks()
    {
        var random = new Random(8128);
        return Enumerable.Range(0, 64 * (2 * FullBers + 1)).Select(_ => random.NextInt64(long.MinValue, long.MaxValue)).ToArray();
    }

    /// <summary>A number that stands for a position with <paramref name="side"/> to move.</summary>
    public static long MarkOf(int[] s, int side)
    {
        long mark = side;
        for (int i = 0; i < 64; i++) if (s[i] != 0) mark ^= Marks[(s[i] + FullBers) * 64 + i];
        return mark;
    }

    /// <summary>What the game so far means for the search: how soon it will be drawn, and by what.</summary>
    /// <param name="DrawnAt">The plies left of a count that makes the game a draw; null when nobody counts.</param>
    /// <param name="LoneSide">A side with a single piece that may move only so many times more (Senterej), or 0.</param>
    /// <param name="LoneMoves">The moves that piece has left.</param>
    /// <param name="Seen">The <see cref="MarkOf"/> of positions the game has already been in, which would be repeats.</param>
    public sealed record Story(int? DrawnAt = null, int LoneSide = 0, int LoneMoves = 0, IReadOnlySet<long>? Seen = null);

    /// <summary>
    /// One look ahead. It has its own counters and memory, as the games' computers share a <see cref="HeritageChess"/>
    /// between everyone playing at once.
    /// </summary>
    private sealed class Lookout(HeritageChess game, int nodeLimit, Story story)
    {
        private const int MemoryBits = 16, Exact = 0, AtLeast = 1, AtMost = 2;
        private readonly (long Mark, int Score, short Depth, byte Bound, short Move)[] _memory = new (long, int, short, byte, short)[1 << MemoryBits];
        /// <summary>The positions on the way to this one, to see a line that goes round in a circle.</summary>
        private readonly long[] _path = new long[128];
        /// <summary>How often a quiet move turned out too good to allow: those are tried first.</summary>
        private readonly int[] _good = new int[64 * 64];
        private int _nodes, _loneMoves;

        public bool Aborted => _nodes > nodeLimit;

        public void Start(int[] s, int side) => _path[0] = MarkOf(s, side);

        /// <summary>The value, for the side that makes it, of the move from <paramref name="from"/> that turned <paramref name="s"/> into <paramref name="next"/>.</summary>
        public int After(int[] s, int from, int[] next, int side, int depth, int alpha, int beta, int ply, int quiesce)
        {
            bool lone = side == story.LoneSide && Kind(s[from]) is not (King or Pawn);
            if (lone) _loneMoves++;
            int score = -Negamax(next, -side, depth, -beta, -alpha, ply, quiesce);
            if (lone) _loneMoves--;
            return score;
        }

        private int Negamax(int[] s, int side, int depth, int alpha, int beta, int ply, int quiesce)
        {
            if (++_nodes > nodeLimit) return 0;
            // Only here can a side be bare after the move that bared it: it has one reply to bare the other.
            if (game.BareKingLoses && Bare(s, -side)) return Bare(s, side) ? 0 : Mate - ply;
            if (game.Drawn is { } drawn && drawn(s)) return 0;
            bool check = game.InCheck(s, side);
            // Too late, unless this is mate.
            if ((ply >= story.DrawnAt || story.LoneSide != 0 && _loneMoves >= story.LoneMoves) && (!check || game.LegalMoves(s, side).Count > 0)) return 0;

            long mark = 0;
            int first = -1;
            if (ply == 1 && story.Seen?.Contains(MarkOf(s, side)) == true) return 0;
            if (depth > 0)
            {
                mark = MarkOf(s, side);
                if (story.Seen?.Contains(mark) == true) return 0;
                for (int i = ply - 2; i >= 0; i -= 2) if (_path[i] == mark) return 0;
                _path[ply] = mark;
                // The same position later on has fewer moves left.
                if (story.DrawnAt is not null) mark += ply * 0x5851F42D4C957F2DL;
                mark += _loneMoves * 0x14057B7EF767814FL;
                ref var known = ref _memory[(int)((ulong)mark >> (64 - MemoryBits))];
                if (known.Mark == mark)
                {
                    int was = Math.Abs(known.Score) > Mate - 1000 ? known.Score - Math.Sign(known.Score) * ply : known.Score;
                    if (known.Depth >= depth && (known.Bound == Exact || known.Bound == AtLeast && was >= beta || known.Bound == AtMost && was <= alpha)) return was;
                    first = known.Move;
                }
            }
            else
            {
                _path[ply] = 0;
                if (!check || quiesce > 6)
                {
                    int stand = game.Evaluate(s, side);
                    if (stand >= beta || quiesce > 6) return stand;
                    alpha = Math.Max(alpha, stand);
                }
            }

            bool quietToo = depth > 0 || check;
            var moves = new List<(int From, int To, int Key)>(48);
            game.PseudoMoves(s, side, !quietToo, moves);
            for (int i = 0; i < moves.Count; i++)
                if (moves[i].From * 64 + moves[i].To is var m && (m == first || moves[i].Key == 0))
                    moves[i] = (moves[i].From, moves[i].To, m == first ? int.MaxValue : Math.Min(_good[m], 1000));
            moves.Sort((m, n) => n.Key.CompareTo(m.Key));
            bool any = false;
            int best = quietToo ? -Mate * 2 : alpha, bestMove = -1;
            var next = new int[64];
            foreach (var (from, to, _) in moves)
            {
                Array.Copy(s, next, 64);
                game.Apply(next, from, to);
                if (game.InCheck(next, side)) continue;
                any = true;
                int score = After(s, from, next, side, depth - 1, Math.Max(alpha, best), beta, ply + 1, depth <= 0 ? quiesce + 1 : 0);
                if (Aborted) return 0;
                if (score > best) (best, bestMove) = (score, from * 64 + to);
                if (best < beta) continue;
                if (depth > 0 && s[to] == 0) _good[from * 64 + to] += depth * depth;
                break;
            }
            if (!any && quietToo) return check ? game.DeadEnd(s, side, ply) : game.StalemateLoses ? -Mate + ply : 0;
            if (depth > 0)
                _memory[(int)((ulong)mark >> (64 - MemoryBits))] = (mark, Math.Abs(best) > Mate - 1000 ? best + Math.Sign(best) * ply : best,
                    (short)depth, (byte)(best >= beta ? AtLeast : best > alpha ? Exact : AtMost), (short)bestMove);
            return best;
        }
    }

    /// <summary>
    /// Every legal move with its score for <paramref name="side"/>, best first: iterative deepening to
    /// <paramref name="maxDepth"/> plies within <paramref name="nodeLimit"/> positions. Scores within
    /// <paramref name="slack"/> of the best are exact, so a random pick among them is fair.
    /// </summary>
    public List<(int From, int To, int Score)> Rate(int[] position, int side, int maxDepth, int nodeLimit, int slack, Story? story = null)
    {
        var done = LegalMoves(position, side).Select(m => (m.From, m.To, Score: Key(position, m))).OrderByDescending(m => m.Score).ToList();
        var search = new Lookout(this, nodeLimit, story ?? new Story());
        search.Start(position, side);
        for (int depth = 1; depth <= maxDepth; depth++)
        {
            int alpha = -Mate * 2;
            var scored = new List<(int From, int To, int Score)>();
            foreach (var m in done)
            {
                var next = (int[])position.Clone();
                Apply(next, m.From, m.To);
                int score = search.After(position, m.From, next, side, depth - 1, alpha - slack - 1, Mate * 2, 1, 0);
                if (search.Aborted) break;
                scored.Add((m.From, m.To, score));
                alpha = Math.Max(alpha, score);
            }
            if (search.Aborted) break;
            done = scored.OrderByDescending(m => m.Score).ToList();
            if (done.Count == 0 || Math.Abs(done[0].Score) > Mate - 100) break;
        }
        return done;
    }
}
