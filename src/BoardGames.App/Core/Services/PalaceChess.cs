using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// The move generator, legality checks and search shared by Xiangqi and Janggi: both are played on
/// the points of a 9×10 board with a palace at each end, and differ only in how some pieces move.
/// <para>
/// Positions are <c>int[90]</c> arrays (row × 9 + column, row 0 at the top): 0 is empty, a positive
/// code is a piece of X (the bottom side, moving first) and a negative code one of O. The app's
/// <see cref="Board"/> is a 10×10 grid whose last column is unused (<see cref="BoardShape"/>).
/// </para>
/// </summary>
public sealed class PalaceChess
{
    public const int Rows = 10, Cols = 9, Points = Rows * Cols;
    /// <summary>The app's grid is square: 10×10, of which 9 columns are in play.</summary>
    public const int GridSize = 10;
    public const int King = 1, Advisor = 2, Elephant = 3, Horse = 4, Rook = 5, Cannon = 6, Pawn = 7;
    public const int Mate = 100_000;

    /// <summary>True for Janggi's rules, false for Xiangqi's.</summary>
    public bool Janggi { get; }

    private PalaceChess(bool janggi) => Janggi = janggi;

    public static readonly PalaceChess XiangqiRules = new(false);
    public static readonly PalaceChess JanggiRules = new(true);

    private static readonly (int dr, int dc)[] Orthogonal = [(-1, 0), (1, 0), (0, -1), (0, 1)];
    private static readonly (int dr, int dc)[] Diagonal = [(-1, -1), (-1, 1), (1, -1), (1, 1)];

    // ── Conversions ─────────────────────────────────────────────────

    public static int ToGrid(int a) => a / Cols * GridSize + a % Cols;
    public static int FromGrid(int cell) => cell % GridSize >= Cols ? -1 : cell / GridSize * Cols + cell % GridSize;

    public static int Code(PieceType piece) => piece switch
    {
        PieceType.King => King,
        PieceType.Advisor => Advisor,
        PieceType.Elephant => Elephant,
        PieceType.Knight => Horse,
        PieceType.Rook => Rook,
        PieceType.Cannon => Cannon,
        PieceType.Pawn => Pawn,
        _ => 0,
    };

    public static PieceType Piece(int code) => Math.Abs(code) switch
    {
        King => PieceType.King,
        Advisor => PieceType.Advisor,
        Elephant => PieceType.Elephant,
        Horse => PieceType.Knight,
        Rook => PieceType.Rook,
        Cannon => PieceType.Cannon,
        Pawn => PieceType.Pawn,
        _ => PieceType.None,
    };

    /// <summary>
    /// The character on a piece: Xiangqi's Red (X) and Black (O) sets differ for most pieces; Janggi's
    /// Cho (X) and Han (O) differ for the general and the soldier.
    /// </summary>
    public static string Glyph(GameType game, PieceType piece, Player owner)
    {
        bool x = owner == Player.X;
        if (game == GameType.Janggi)
            return piece switch
            {
                PieceType.King => x ? "楚" : "漢", PieceType.Advisor => "士", PieceType.Elephant => "象",
                PieceType.Knight => "馬", PieceType.Rook => "車", PieceType.Cannon => "包", PieceType.Pawn => x ? "卒" : "兵", _ => "",
            };
        return piece switch
        {
            PieceType.King => x ? "帥" : "將", PieceType.Advisor => x ? "仕" : "士", PieceType.Elephant => x ? "相" : "象",
            PieceType.Knight => x ? "傌" : "馬", PieceType.Rook => x ? "俥" : "車", PieceType.Cannon => x ? "炮" : "砲",
            PieceType.Pawn => x ? "兵" : "卒", _ => "",
        };
    }

    /// <summary>The English name of a piece, for screen readers.</summary>
    public static string PieceName(GameType game, PieceType piece) => piece switch
    {
        PieceType.King => "general",
        PieceType.Advisor => game == GameType.Janggi ? "guard" : "advisor",
        PieceType.Elephant => "elephant",
        PieceType.Knight => "horse",
        PieceType.Rook => "chariot",
        PieceType.Cannon => "cannon",
        PieceType.Pawn => "soldier",
        _ => piece.ToString().ToLowerInvariant(),
    };

    public static bool IsPalaceGame(GameType game) => game is GameType.Xiangqi or GameType.Janggi;

    public static int SideOf(Player p) => p == Player.X ? 1 : -1;
    public static Player PlayerOf(int side) => side > 0 ? Player.X : Player.O;

    public static int[] Snapshot(Board board)
    {
        var s = new int[Points];
        for (int a = 0; a < Points; a++)
        {
            int cell = ToGrid(a);
            var owner = board[cell];
            if (owner == Player.None) continue;
            s[a] = Code(board.GetPiece(cell)) * SideOf(owner);
        }
        return s;
    }

    // ── Geometry ────────────────────────────────────────────────────

    private static bool On(int r, int c) => r >= 0 && r < Rows && c >= 0 && c < Cols;
    /// <summary>The top row of <paramref name="side"/>'s palace.</summary>
    private static int PalaceTop(int side) => side > 0 ? 7 : 0;
    public static bool InPalace(int r, int c, int side) => c >= 3 && c <= 5 && r >= PalaceTop(side) && r <= PalaceTop(side) + 2;
    private static int PalaceOwner(int r, int c) => InPalace(r, c, 1) ? 1 : InPalace(r, c, -1) ? -1 : 0;
    /// <summary>The direction <paramref name="side"/>'s soldiers advance (up the rows for X).</summary>
    public static int Forward(int side) => side > 0 ? -1 : 1;
    /// <summary>Xiangqi: on the far side of the river from <paramref name="side"/>'s home.</summary>
    private static bool AcrossRiver(int r, int side) => side > 0 ? r <= 4 : r >= 5;

    /// <summary>
    /// Janggi's palace diagonals: from a palace corner, the rays through the centre to the opposite
    /// corner; from the centre, one-point rays to each corner. Empty elsewhere.
    /// </summary>
    private static readonly int[][][] PalaceRays = BuildPalaceRays();

    private static int[][][] BuildPalaceRays()
    {
        var rays = new int[Points][][];
        for (int a = 0; a < Points; a++) rays[a] = [];
        foreach (int top in new[] { 0, 7 })
        {
            int centre = (top + 1) * Cols + 4;
            var corners = new[] { top * Cols + 3, top * Cols + 5, (top + 2) * Cols + 3, (top + 2) * Cols + 5 };
            rays[centre] = corners.Select(c => new[] { c }).ToArray();
            foreach (var corner in corners)
            {
                int opposite = 2 * centre - corner;
                rays[corner] = [[centre, opposite]];
            }
        }
        return rays;
    }

    // ── Move generation ─────────────────────────────────────────────

    /// <summary>Adds the pseudo-legal moves of the piece on <paramref name="a"/> (own king's safety unchecked).</summary>
    public void PieceMoves(int[] s, int a, List<(int From, int To)> moves, bool capturesOnly = false)
    {
        int code = s[a];
        if (code == 0) return;
        int side = Math.Sign(code), kind = Math.Abs(code), r = a / Cols, c = a % Cols;

        void Add(int to)
        {
            int there = s[to];
            if (there == 0) { if (!capturesOnly) moves.Add((a, to)); }
            else if (Math.Sign(there) != side) moves.Add((a, to));
        }

        switch (kind)
        {
            case King:
            case Advisor:
                bool orth = Janggi || kind == King, diag = Janggi || kind == Advisor;
                if (orth)
                    foreach (var (dr, dc) in Orthogonal)
                        if (InPalace(r + dr, c + dc, side)) Add((r + dr) * Cols + c + dc);
                if (diag && !Janggi)
                    foreach (var (dr, dc) in Diagonal)
                        if (InPalace(r + dr, c + dc, side)) Add((r + dr) * Cols + c + dc);
                if (diag && Janggi)
                    foreach (var ray in PalaceRays[a])
                        if (PalaceOwner(ray[0] / Cols, ray[0] % Cols) == side) Add(ray[0]);
                break;

            case Elephant:
                if (!Janggi)
                {
                    foreach (var (dr, dc) in Diagonal)
                    {
                        int er = r + dr, ec = c + dc, tr = r + 2 * dr, tc = c + 2 * dc;
                        if (!On(tr, tc) || AcrossRiver(tr, side) || s[er * Cols + ec] != 0) continue;
                        Add(tr * Cols + tc);
                    }
                }
                else
                {
                    // One step straight, then two diagonally outwards; every point on the way must be empty.
                    foreach (var (dr, dc) in Orthogonal)
                        foreach (int p in new[] { -1, 1 })
                        {
                            int pr = dr == 0 ? p : 0, pc = dc == 0 ? p : 0;
                            int r1 = r + dr, c1 = c + dc, r2 = r1 + dr + pr, c2 = c1 + dc + pc, r3 = r2 + dr + pr, c3 = c2 + dc + pc;
                            if (!On(r3, c3) || s[r1 * Cols + c1] != 0 || s[r2 * Cols + c2] != 0) continue;
                            Add(r3 * Cols + c3);
                        }
                }
                break;

            case Horse:
                foreach (var (dr, dc) in Orthogonal)
                {
                    int lr = r + dr, lc = c + dc;
                    if (!On(lr, lc) || s[lr * Cols + lc] != 0) continue; // hobbled
                    foreach (int p in new[] { -1, 1 })
                    {
                        int tr = lr + dr + (dr == 0 ? p : 0), tc = lc + dc + (dc == 0 ? p : 0);
                        if (On(tr, tc)) Add(tr * Cols + tc);
                    }
                }
                break;

            case Rook:
                foreach (var (dr, dc) in Orthogonal)
                    for (int tr = r + dr, tc = c + dc; On(tr, tc); tr += dr, tc += dc)
                    {
                        Add(tr * Cols + tc);
                        if (s[tr * Cols + tc] != 0) break;
                    }
                if (Janggi)
                    foreach (var ray in PalaceRays[a])
                        foreach (int to in ray)
                        {
                            Add(to);
                            if (s[to] != 0) break;
                        }
                break;

            case Cannon:
                foreach (var (dr, dc) in Orthogonal)
                {
                    var line = new List<int>(9);
                    for (int tr = r + dr, tc = c + dc; On(tr, tc); tr += dr, tc += dc) line.Add(tr * Cols + tc);
                    CannonLine(s, a, side, line, moves, capturesOnly);
                }
                if (Janggi)
                    foreach (var ray in PalaceRays[a])
                        CannonLine(s, a, side, ray, moves, capturesOnly);
                break;

            case Pawn:
                int f = Forward(side);
                if (On(r + f, c)) Add((r + f) * Cols + c);
                if (Janggi || AcrossRiver(r, side))
                {
                    if (On(r, c - 1)) Add(r * Cols + c - 1);
                    if (On(r, c + 1)) Add(r * Cols + c + 1);
                }
                if (Janggi && PalaceOwner(r, c) == -side)
                    foreach (var ray in PalaceRays[a])
                        if (ray[0] / Cols - r == f) Add(ray[0]);
                break;
        }
    }

    /// <summary>
    /// A cannon's moves along one line of points. Xiangqi: slide like a chariot, capture by jumping
    /// exactly one piece. Janggi: every move jumps exactly one piece, which may not be a cannon, and
    /// a cannon can't take a cannon.
    /// </summary>
    private void CannonLine(int[] s, int from, int side, IReadOnlyList<int> line, List<(int From, int To)> moves, bool capturesOnly)
    {
        int k = 0;
        for (; k < line.Count && s[line[k]] == 0; k++)
            if (!Janggi && !capturesOnly) moves.Add((from, line[k]));
        if (k >= line.Count) return;
        if (Janggi && Math.Abs(s[line[k]]) == Cannon) return; // no jumping a cannon
        for (k++; k < line.Count; k++)
        {
            int there = s[line[k]];
            if (there == 0)
            {
                if (Janggi && !capturesOnly) moves.Add((from, line[k]));
                continue;
            }
            if (Math.Sign(there) != side && !(Janggi && Math.Abs(there) == Cannon)) moves.Add((from, line[k]));
            return;
        }
    }

    public void PseudoMoves(int[] s, int side, List<(int From, int To)> moves, bool capturesOnly = false)
    {
        for (int a = 0; a < Points; a++)
            if (s[a] != 0 && Math.Sign(s[a]) == side) PieceMoves(s, a, moves, capturesOnly);
    }

    public static int KingOf(int[] s, int side)
    {
        for (int a = 0; a < Points; a++) if (s[a] == King * side) return a;
        return -1;
    }

    /// <summary>Xiangqi's flying general: the two generals may never face each other on an open file.</summary>
    private static bool GeneralsFace(int[] s)
    {
        int x = KingOf(s, 1), o = KingOf(s, -1);
        if (x < 0 || o < 0 || x % Cols != o % Cols) return false;
        for (int a = o + Cols; a < x; a += Cols) if (s[a] != 0) return false;
        return true;
    }

    /// <summary>Can a piece of <paramref name="by"/> capture on <paramref name="a"/>?</summary>
    public bool IsAttacked(int[] s, int a, int by)
    {
        int r = a / Cols, c = a % Cols;

        // Chariots and cannons along the lines (and Janggi's palace diagonals).
        foreach (var (dr, dc) in Orthogonal)
        {
            int screen = 0;
            for (int tr = r + dr, tc = c + dc; On(tr, tc); tr += dr, tc += dc)
            {
                int there = s[tr * Cols + tc];
                if (there == 0) continue;
                if (screen == 0)
                {
                    if (there == Rook * by) return true;
                    screen = there;
                    continue;
                }
                if (there == Cannon * by && !(Janggi && (Math.Abs(screen) == Cannon || Math.Abs(s[a]) == Cannon))) return true;
                break;
            }
        }
        if (Janggi)
        {
            foreach (var ray in PalaceRays[a])
            {
                int screen = 0;
                foreach (int p in ray)
                {
                    int there = s[p];
                    if (there == 0) continue;
                    if (screen == 0)
                    {
                        if (there == Rook * by) return true;
                        screen = there;
                        continue;
                    }
                    if (there == Cannon * by && Math.Abs(screen) != Cannon && Math.Abs(s[a]) != Cannon) return true;
                    break;
                }
            }
        }

        // Horses: a horse at h reaches h + 2d + p, unless the point h + d is occupied.
        foreach (var (dr, dc) in Orthogonal)
            foreach (int p in new[] { -1, 1 })
            {
                int pr = dr == 0 ? p : 0, pc = dc == 0 ? p : 0;
                int hr = r - 2 * dr - pr, hc = c - 2 * dc - pc;
                if (!On(hr, hc) || s[hr * Cols + hc] != Horse * by) continue;
                if (s[(hr + dr) * Cols + hc + dc] == 0) return true;
            }

        // Janggi elephants roam the board: e reaches e + 3d + 2p through e + d and e + 2d + p.
        if (Janggi)
            foreach (var (dr, dc) in Orthogonal)
                foreach (int p in new[] { -1, 1 })
                {
                    int pr = dr == 0 ? p : 0, pc = dc == 0 ? p : 0;
                    int er = r - 3 * dr - 2 * pr, ec = c - 3 * dc - 2 * pc;
                    if (!On(er, ec) || s[er * Cols + ec] != Elephant * by) continue;
                    if (s[(er + dr) * Cols + ec + dc] == 0 && s[(er + 2 * dr + pr) * Cols + ec + 2 * dc + pc] == 0) return true;
                }

        // Soldiers: from behind (relative to their advance), and from the side once allowed.
        int f = Forward(by);
        if (On(r - f, c) && s[(r - f) * Cols + c] == Pawn * by) return true;
        foreach (int dc in new[] { -1, 1 })
        {
            if (!On(r, c + dc) || s[r * Cols + c + dc] != Pawn * by) continue;
            if (Janggi || AcrossRiver(r, by)) return true;
        }
        if (Janggi && PalaceOwner(r, c) == -by)
            foreach (var ray in PalaceRays[a])
            {
                int q = ray[0];
                if (s[q] == Pawn * by && r - q / Cols == f) return true;
            }

        // Janggi generals and guards only ever reach their own palace, where no enemy general stands.
        return false;
    }

    public bool InCheck(int[] s, int side)
    {
        int k = KingOf(s, side);
        return k >= 0 && IsAttacked(s, k, -side);
    }

    /// <summary>Plays the move if it doesn't leave the mover's general in check; returns the captured code, or null.</summary>
    private int? TryMake(int[] s, int from, int to)
    {
        int moving = s[from], captured = s[to], side = Math.Sign(moving);
        s[to] = moving;
        s[from] = 0;
        if (InCheck(s, side) || (!Janggi && GeneralsFace(s)))
        {
            s[from] = moving;
            s[to] = captured;
            return null;
        }
        return captured;
    }

    public List<(int From, int To)> LegalMoves(int[] s, int side, bool capturesOnly = false)
    {
        var pseudo = new List<(int From, int To)>(48);
        PseudoMoves(s, side, pseudo, capturesOnly);
        var legal = new List<(int From, int To)>(pseudo.Count);
        foreach (var (from, to) in pseudo)
        {
            int moving = s[from];
            if (TryMake(s, from, to) is int captured)
            {
                legal.Add((from, to));
                s[from] = moving;
                s[to] = captured;
            }
        }
        return legal;
    }

    public List<int> Destinations(int[] s, int from)
    {
        var list = new List<int>();
        if (s[from] == 0) return list;
        var pseudo = new List<(int From, int To)>();
        PieceMoves(s, from, pseudo);
        int moving = s[from];
        foreach (var (_, to) in pseudo)
            if (TryMake(s, from, to) is int captured)
            {
                list.Add(to);
                s[from] = moving;
                s[to] = captured;
            }
        return list;
    }

    // ── Material and evaluation ─────────────────────────────────────

    /// <summary>Janggi's official piece points, used to decide a game that ends without a checkmate.</summary>
    public static int JanggiPoints(int kind) => kind switch
    {
        Rook => 13, Cannon => 7, Horse => 5, Elephant => 3, Advisor => 3, Pawn => 2, _ => 0,
    };

    /// <summary>Han (O) moves second and is given 1.5 points (deom) to make up for it.</summary>
    public const double JanggiBonus = 1.5;

    public static (int X, int O) JanggiScore(int[] s)
    {
        int x = 0, o = 0;
        foreach (int code in s)
        {
            if (code > 0) x += JanggiPoints(code);
            else if (code < 0) o += JanggiPoints(-code);
        }
        return (x, o);
    }

    private int Value(int kind) => Janggi
        ? kind switch { Rook => 1300, Cannon => 700, Horse => 500, Elephant => 320, Advisor => 300, Pawn => 200, _ => 0 }
        : kind switch { Rook => 900, Cannon => 450, Horse => 400, Elephant => 200, Advisor => 200, Pawn => 100, _ => 0 };

    /// <summary>Material plus a little for soldiers that have advanced and pieces that have come out.</summary>
    public int Evaluate(int[] s, int side)
    {
        int score = 0;
        for (int a = 0; a < Points; a++)
        {
            int code = s[a];
            if (code == 0) continue;
            int owner = Math.Sign(code), kind = Math.Abs(code), r = a / Cols, c = a % Cols;
            int advanced = owner > 0 ? 9 - r : r; // rows from its own back rank
            int v = Value(kind);
            switch (kind)
            {
                case Pawn:
                    if (!Janggi && AcrossRiver(r, owner)) v += 80 + (c >= 2 && c <= 6 ? 30 : 0) - (advanced == 9 ? 60 : 0);
                    if (Janggi) v += advanced * 12;
                    break;
                case Horse:
                    v += advanced >= 2 && advanced <= 7 ? 30 : 0;
                    v -= c == 0 || c == 8 ? 25 : 0;
                    break;
                case Rook:
                    v += advanced > 0 ? 30 : 0;
                    break;
                case Cannon:
                    v += c >= 3 && c <= 5 ? 15 : 0;
                    break;
            }
            score += owner * v;
        }
        return score * side;
    }

    // ── Search ──────────────────────────────────────────────────────

    private sealed class Search(PalaceChess game, int nodeLimit)
    {
        public int Nodes;
        public bool Aborted;

        public int Negamax(int[] s, int side, int depth, int alpha, int beta, int ply)
        {
            if (++Nodes > nodeLimit) { Aborted = true; return 0; }
            if (depth <= 0) return Quiesce(s, side, alpha, beta, ply, 0);

            var moves = game.Ordered(s, game.LegalMoves(s, side));
            if (moves.Count == 0)
            {
                // Xiangqi: no move loses, checkmated or not. Janggi: only checkmate loses; otherwise pass.
                if (!game.Janggi || game.InCheck(s, side)) return -Mate + ply;
                return -Negamax(s, -side, depth - 1, -beta, -alpha, ply + 1);
            }
            foreach (var (from, to) in moves)
            {
                int moving = s[from], captured = s[to];
                s[to] = moving; s[from] = 0;
                int score = Math.Abs(captured) == King ? Mate - ply : -Negamax(s, -side, depth - 1, -beta, -alpha, ply + 1);
                s[from] = moving; s[to] = captured;
                if (Aborted) return 0;
                if (score >= beta) return score;
                if (score > alpha) alpha = score;
            }
            return alpha;
        }

        private int Quiesce(int[] s, int side, int alpha, int beta, int ply, int qdepth)
        {
            int stand = game.Evaluate(s, side);
            if (stand >= beta || qdepth >= 6) return stand;
            if (stand > alpha) alpha = stand;
            foreach (var (from, to) in game.Ordered(s, game.LegalMoves(s, side, capturesOnly: true)))
            {
                if (++Nodes > nodeLimit) { Aborted = true; return 0; }
                int moving = s[from], captured = s[to];
                s[to] = moving; s[from] = 0;
                int score = -Quiesce(s, -side, -beta, -alpha, ply + 1, qdepth + 1);
                s[from] = moving; s[to] = captured;
                if (Aborted) return 0;
                if (score >= beta) return score;
                if (score > alpha) alpha = score;
            }
            return alpha;
        }
    }

    /// <summary>Captures first, most valuable victim by the least valuable attacker; quiet moves after.</summary>
    private List<(int From, int To)> Ordered(int[] s, List<(int From, int To)> moves)
    {
        moves.Sort((m, n) => Rank(n).CompareTo(Rank(m)));
        return moves;

        int Rank((int From, int To) m)
        {
            int victim = Math.Abs(s[m.To]);
            if (victim == 0) return 0;
            if (victim == King) return 1_000_000;
            return Value(victim) * 16 - Value(Math.Abs(s[m.From])) / 16 + 1;
        }
    }

    /// <summary>
    /// The computer's move for <paramref name="side"/>: iterative deepening alpha-beta to
    /// <paramref name="maxDepth"/> plies (stopping early past <paramref name="nodeLimit"/> nodes),
    /// then a random pick among moves within <paramref name="slack"/> of the best. Null if there's no legal move.
    /// </summary>
    public (int From, int To)? BestMove(int[] position, int side, int maxDepth, int nodeLimit, int slack, Random random)
    {
        var s = (int[])position.Clone();
        var root = Ordered(s, LegalMoves(s, side));
        if (root.Count == 0) return null;

        var scores = new int[root.Count];
        var best = root;
        int[] bestScores = new int[root.Count];
        for (int depth = 1; depth <= maxDepth; depth++)
        {
            var search = new Search(this, nodeLimit);
            int alpha = -Mate - 1;
            for (int i = 0; i < root.Count; i++)
            {
                var (from, to) = root[i];
                int moving = s[from], captured = s[to];
                s[to] = moving; s[from] = 0;
                // A slack window keeps near-best moves scored exactly, so the random pick is fair.
                scores[i] = Math.Abs(captured) == King ? Mate
                    : -search.Negamax(s, -side, depth - 1, -Mate - 1, -(alpha - slack - 1), 1);
                s[from] = moving; s[to] = captured;
                if (search.Aborted) break;
                alpha = Math.Max(alpha, scores[i]);
            }
            if (search.Aborted && depth > 1) break;
            // Order the next iteration by this one's scores.
            var order = Enumerable.Range(0, root.Count).OrderByDescending(i => scores[i]).ToList();
            best = order.Select(i => root[i]).ToList();
            bestScores = order.Select(i => scores[i]).ToArray();
            root = best;
            if (search.Aborted || bestScores[0] >= Mate - 100) break;
        }

        int top = bestScores[0];
        var near = Enumerable.Range(0, best.Count).Where(i => bestScores[i] >= top - slack).ToList();
        return best[near[random.Next(near.Count)]];
    }
}
