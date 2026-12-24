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

    public bool InCheck(int[] s, int side) => KingOf(s, side) is var k and >= 0 && Attackers(s, k, -side).Any();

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

    /// <summary>Material, advanced pawns and central pieces; when one side is nearly bare, how far its king is driven to the edge.</summary>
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
        // Mopping up: push the weaker king to the edge and bring your own king near.
        int strong = xOther > oOther + 300 && oOther < 400 ? 1 : oOther > xOther + 300 && xOther < 400 ? -1 : 0;
        if (strong != 0)
        {
            int k = KingOf(s, strong), w = KingOf(s, -strong);
            if (k >= 0 && w >= 0)
            {
                int edge = (Math.Abs(2 * (w / 8) - 7) + Math.Abs(2 * (w % 8) - 7)) / 2;
                int apart = Math.Max(Math.Abs(k / 8 - w / 8), Math.Abs(k % 8 - w % 8));
                score += strong * (edge * 12 - apart * 10);
            }
        }
        return score * side;
    }

    private int _nodes, _limit;
    private bool Aborted => _nodes > _limit;

    private int Key(int[] s, (int From, int To) m) => s[m.To] == 0 ? 0 : Value(Kind(s[m.To])) * 16 - Value(Kind(s[m.From])) / 16 + 1;

    private int Negamax(int[] s, int side, int depth, int alpha, int beta, int ply, int quiesce)
    {
        if (++_nodes > _limit) return 0;
        // Only here can a side be bare after the move that bared it: it has one reply to bare the other.
        if (BareKingLoses && Bare(s, -side)) return Bare(s, side) ? 0 : Mate - ply;
        if (Drawn is { } drawn && drawn(s)) return 0;
        bool check = InCheck(s, side);
        if (depth <= 0 && !check || quiesce > 6)
        {
            int stand = Evaluate(s, side);
            if (stand >= beta || quiesce > 6) return stand;
            alpha = Math.Max(alpha, stand);
        }
        var moves = PseudoMoves(s, side, depth <= 0 && !check);
        moves.Sort((m, n) => Key(s, n).CompareTo(Key(s, m)));
        bool any = false;
        int best = depth <= 0 && !check ? alpha : -Mate * 2;
        var next = new int[64];
        foreach (var (from, to) in moves)
        {
            Array.Copy(s, next, 64);
            Apply(next, from, to);
            if (InCheck(next, side)) continue;
            any = true;
            int score = -Negamax(next, -side, depth - 1, -beta, -Math.Max(alpha, best), ply + 1, depth <= 0 ? quiesce + 1 : 0);
            if (Aborted) return 0;
            if (score > best) best = score;
            if (best >= beta) return best;
        }
        if (any || depth <= 0 && !check) return best;
        return check ? DeadEnd(s, side, ply) : StalemateLoses ? -Mate + ply : 0;
    }

    /// <summary>What a checkmated side scores: a loss, unless the rules spoil that mate (Shatar's knight, Senterej's bare king).</summary>
    private int DeadEnd(int[] s, int side, int ply) => SpoiltMate is { } spoilt && spoilt(s, side) ? 0 : -Mate + ply;

    /// <summary>Whether a checkmate of this side doesn't count as a win; null when every mate does.</summary>
    public Func<int[], int, bool>? SpoiltMate { get; init; }

    private List<(int From, int To)> PseudoMoves(int[] s, int side, bool capturesOnly)
    {
        var moves = new List<(int, int)>(48);
        var to = new List<int>(16);
        for (int i = 0; i < 64; i++)
        {
            if (Math.Sign(s[i]) != side) continue;
            to.Clear();
            Pseudo(s, i, to);
            foreach (int t in to) if (!capturesOnly || s[t] != 0 && t != i) moves.Add((i, t));
        }
        return moves;
    }

    /// <summary>
    /// Every legal move with its score for <paramref name="side"/>, best first: iterative deepening to
    /// <paramref name="maxDepth"/> plies within <paramref name="nodeLimit"/> positions. Scores within
    /// <paramref name="slack"/> of the best are exact, so a random pick among them is fair.
    /// </summary>
    public List<(int From, int To, int Score)> Rate(int[] position, int side, int maxDepth, int nodeLimit, int slack)
    {
        var root = LegalMoves(position, side).Select(m => (m.From, m.To, Score: Key(position, m))).OrderByDescending(m => m.Score).ToList();
        var done = root;
        _nodes = 0;
        _limit = nodeLimit;
        for (int depth = 1; depth <= maxDepth; depth++)
        {
            int alpha = -Mate * 2;
            var scored = new List<(int From, int To, int Score)>();
            foreach (var m in done)
            {
                var next = (int[])position.Clone();
                Apply(next, m.From, m.To);
                int score = -Negamax(next, -side, depth - 1, -Mate * 2, -(alpha - slack - 1), 1, 0);
                if (Aborted) break;
                scored.Add((m.From, m.To, score));
                alpha = Math.Max(alpha, score);
            }
            if (Aborted) break;
            done = scored.OrderByDescending(m => m.Score).ToList();
            if (done.Count == 0 || Math.Abs(done[0].Score) > Mate - 100) break;
        }
        return done;
    }
}
