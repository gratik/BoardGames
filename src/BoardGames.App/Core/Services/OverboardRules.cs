using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Overboard: this app's marble-pushing game, in the family of Abalone (1987). Copper (X, moves first) and Steel (O)
/// each have <see cref="MarblesEach"/> marbles on a hexagonal tray of 61 holes, five to a side, starting in a wedge
/// at their own end. Push <see cref="ToWin"/> enemy marbles off the edge to win.
/// <list type="bullet">
/// <item><b>A line moves:</b> one, two or three of your marbles in a straight row move one hole together: along the
/// row (inline) or sideways (broadside, every hole they move into empty).</item>
/// <item><b>Shoving:</b> an inline row may push enemy marbles straight ahead if it outnumbers them (two push one,
/// three push one or two) and there's an empty hole or the edge behind them. A marble pushed over the edge is off.
/// You can't push your own marbles, or past one.</item>
/// <item>So that games end, after <see cref="QuietLimit"/> moves in a row with no marble pushed off, whoever has pushed off
/// more wins; level is a draw.</item>
/// </list>
/// A move is two clicks: the back marble of the row, then where its front goes (for a shove, the first enemy marble);
/// for a broadside, one end marble, then where the other end goes. Holes are a 10×10 grid: row 0 keeps count
/// (<see cref="OffX"/>, <see cref="OffO"/>, <see cref="QuietCell"/>); the tray is rows 1–9, columns 0–8, as axial
/// hex coordinates (column − 4, row − 5), with row 1 the far end (row i) and row 9 the near end (row a).
/// </summary>
public sealed class OverboardRules : IGameRules, IAiMoveProvider, IMoveNotation, IPhaseDescriber
{
    public GameType Type => GameType.Overboard;

    public const int Size = 10, Columns = 9;
    public const int OffX = 0, OffO = 1, QuietCell = 2;
    public const int MarblesEach = 12, ToWin = 5, QuietLimit = 100;

    private readonly Random _random;

    public OverboardRules() : this(new Random()) { }

    public OverboardRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    // ── The tray ────────────────────────────────────────────────────

    /// <summary>The hole at grid row <paramref name="g"/> (0 = far end) and column <paramref name="c"/>.</summary>
    public static int Cell(int g, int c) => (g + 1) * Size + c;
    private static int RowOf(int cell) => cell / Size - 1;
    private static int ColOf(int cell) => cell % Size;

    public static bool IsHole(int cell)
    {
        if (cell < Size || cell >= Size * Size) return false;
        int g = RowOf(cell), c = ColOf(cell);
        if (c >= Columns) return false;
        int q = c - 4, r = g - 4;
        return Math.Abs(q) <= 4 && Math.Abs(r) <= 4 && Math.Abs(q + r) <= 4;
    }

    public static readonly IReadOnlyList<int> AllHoles = Enumerable.Range(0, Size * Size).Where(IsHole).ToArray();

    /// <summary>The hole's name: row a (near) to i (far), and its diagonal 1–9, as "a1".</summary>
    public static string HoleName(int cell) => $"{(char)('a' + 8 - RowOf(cell))}{ColOf(cell) + 1}";

    public static int Parse(string name) => Cell(8 - (char.ToLowerInvariant(name[0]) - 'a'), int.Parse(name[1..]) - 1);

    /// <summary>The six directions, as (column, row) steps, in turn round the hexagon: adjacent ones are 60° apart.</summary>
    private static readonly (int Dc, int Dg)[] Directions = [(1, 0), (1, -1), (0, -1), (-1, 0), (-1, 1), (0, 1)];

    /// <summary>The next hole that way, or −1 off the tray.</summary>
    private static int Next(int cell, int d)
    {
        int g = RowOf(cell) + Directions[d].Dg, c = ColOf(cell) + Directions[d].Dc;
        if (g < 0 || g > 8 || c < 0 || c >= Columns) return -1;
        int n = Cell(g, c);
        return IsHole(n) ? n : -1;
    }

    private static Player Opponent(Player p) => p == Player.X ? Player.O : Player.X;
    private static int OffCell(Player p) => p == Player.X ? OffX : OffO;
    public static int Lost(Board board, Player p) => board.GetCount(OffCell(p));

    // ── Moves ───────────────────────────────────────────────────────

    /// <summary>A move: the clicks, the marbles that move, and how many enemy marbles it pushes off.</summary>
    public readonly record struct Shove(int From, int To, int[] Marbles, int Direction, int[] Pushed, bool PushesOff);

    /// <summary>Every legal move for <paramref name="p"/>, from a hole-owner lookup (so the search can use it too).</summary>
    private static List<Shove> Moves(Func<int, Player> at, Player p)
    {
        var moves = new List<Shove>();
        var foe = Opponent(p);
        foreach (int tail in AllHoles)
        {
            if (at(tail) != p) continue;
            for (int d = 0; d < 6; d++)
            {
                // Inline: the row tail, tail+d, ... of n marbles moves along d.
                var row = new List<int> { tail };
                int ahead = Next(tail, d);
                while (true)
                {
                    if (ahead < 0) break; // a marble can't walk off the edge
                    var who = at(ahead);
                    if (who == Player.None) { moves.Add(new(tail, ahead, [.. row], d, [], false)); break; }
                    if (who == p)
                    {
                        if (row.Count == 3) break;
                        row.Add(ahead);
                        ahead = Next(ahead, d);
                        continue;
                    }
                    // Enemy marbles ahead: count them, then see what's behind.
                    var pushed = new List<int>();
                    int beyond = ahead;
                    while (beyond >= 0 && at(beyond) == foe && pushed.Count < row.Count) { pushed.Add(beyond); beyond = Next(beyond, d); }
                    if (pushed.Count >= row.Count) break; // not outnumbered
                    if (beyond >= 0 && at(beyond) != Player.None) break; // blocked (by anything)
                    moves.Add(new(tail, ahead, [.. row], d, [.. pushed], beyond < 0));
                    break;
                }

                // Broadside: a row of two or three along e, moving along d, 60° from e (any broadside can be put
                // this way, from one end or the other).
                foreach (int e in new[] { (d + 1) % 6, (d + 5) % 6 })
                {
                    var line = new List<int> { tail };
                    int next = Next(tail, e);
                    while (line.Count < 3 && next >= 0 && at(next) == p)
                    {
                        line.Add(next);
                        if (line.Count >= 2 && line.All(m => Next(m, d) is var t && t >= 0 && at(t) == Player.None))
                            moves.Add(new(tail, Next(line[^1], d), [.. line], d, [], false));
                        next = Next(next, e);
                    }
                }
            }
        }
        return moves;
    }

    private static List<Shove> Moves(Board board, Player p) => Moves(c => board[c], p);

    /// <summary>The move these two clicks make, if any.</summary>
    private static Shove? Find(Board board, int from, int to, Player p) =>
        Moves(board, p).FirstOrDefault(m => m.From == from && m.To == to) is { Marbles: not null } m ? m : null;

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player) =>
        !IsValidBoard(board) || CheckResult(board, player) != GameResult.InProgress
            ? [] : Moves(board, player).Select(m => m.From).Distinct().Order().ToArray();

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        !IsValidBoard(board) || !IsHole(from) || board[from] != player
            ? [] : Moves(board, player).Where(m => m.From == from).Select(m => m.To).Distinct().Order().ToArray();

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!IsValidBoard(board) || Find(board, from, to, player) is not { } move) return;
        Apply(board, move, player);
    }

    private static void Apply(Board board, Shove move, Player p)
    {
        var foe = Opponent(p);
        // Front first, so nothing is overwritten: the pushed marbles, then the row.
        for (int k = move.Pushed.Length - 1; k >= 0; k--)
        {
            int t = Next(move.Pushed[k], move.Direction);
            board.MakeMove(move.Pushed[k], Player.None, PieceType.None);
            if (t >= 0) board.MakeMove(t, foe, PieceType.Mark);
        }
        var targets = move.Marbles.Select(m => Next(m, move.Direction)).ToArray();
        foreach (int m in move.Marbles) board.MakeMove(m, Player.None, PieceType.None);
        foreach (int t in targets) board.MakeMove(t, p, PieceType.Mark);
        if (move.PushesOff)
        {
            board.SetCount(OffCell(foe), board.GetCount(OffCell(foe)) + 1);
            board.SetCount(QuietCell, 0);
        }
        else board.SetCount(QuietCell, board.GetCount(QuietCell) + 1);
    }

    // ── Setup and the end ───────────────────────────────────────────

    /// <summary>Each side's wedge at its own end: the whole end row, the middle four of the next, the middle three of the third.</summary>
    public static IEnumerable<int> StartHoles(Player side)
    {
        int[] rows = side == Player.X ? [8, 7, 6] : [0, 1, 2];
        int[] take = [5, 4, 3];
        for (int k = 0; k < 3; k++)
        {
            var holes = AllHoles.Where(h => RowOf(h) == rows[k]).OrderBy(ColOf).ToList();
            int skip = (holes.Count - take[k]) / 2;
            foreach (int h in holes.Skip(skip).Take(take[k])) yield return h;
        }
    }

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        foreach (int h in StartHoles(Player.X)) board.MakeMove(h, Player.X, PieceType.Mark);
        foreach (int h in StartHoles(Player.O)) board.MakeMove(h, Player.O, PieceType.Mark);
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        if (Lost(board, Player.O) >= ToWin) return GameResult.XWins;
        if (Lost(board, Player.X) >= ToWin) return GameResult.OWins;
        if (board.GetCount(QuietCell) >= QuietLimit)
        {
            // Nothing pushed off for a long while: whoever has pushed off more wins; level is a draw.
            int x = Lost(board, Player.O), o = Lost(board, Player.X);
            return x > o ? GameResult.XWins : o > x ? GameResult.OWins : GameResult.Draw;
        }
        return GameResult.InProgress;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    public int HeuristicEvaluate(Board board, Player maximizer) => Evaluate(c => board[c], Lost(board, Player.X), Lost(board, Player.O), maximizer);

    /// <summary>Marbles off count most; then staying central and together, which is what makes a side hard to push.</summary>
    private static int Evaluate(Func<int, Player> at, int lostX, int lostO, Player me)
    {
        int score = ((me == Player.X ? lostO : lostX) - (me == Player.X ? lostX : lostO)) * 1000;
        foreach (int h in AllHoles)
        {
            var who = at(h);
            if (who == Player.None) continue;
            int q = ColOf(h) - 4, r = RowOf(h) - 4;
            int fromCentre = Math.Max(Math.Abs(q), Math.Max(Math.Abs(r), Math.Abs(q + r)));
            int value = (4 - fromCentre) * 6;
            var foe = who == Player.X ? Player.O : Player.X;
            for (int d = 0; d < 6; d++)
            {
                int n = Next(h, d);
                if (n < 0)
                {
                    // The edge is that way: is an enemy row of two lined up behind us, ready to shove us off?
                    int b1 = Next(h, (d + 3) % 6), b2 = b1 >= 0 ? Next(b1, (d + 3) % 6) : -1;
                    if (b1 >= 0 && b2 >= 0 && at(b1) == foe && at(b2) == foe) value -= 45;
                    continue;
                }
                if (at(n) == who) value += 2;
                else if (at(n) == foe) value += 1; // contact: games are won by pressing, not waiting
            }
            if (fromCentre == 4) value -= 30; // on the rim: one push from gone
            score += who == me ? value : -value;
        }
        return score;
    }

    // ── Computer play ───────────────────────────────────────────────
    // The search runs on a plain array of owners for speed.

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board) || CheckResult(board, player) != GameResult.InProgress) return null;
        var holes = new Player[Size * Size];
        foreach (int h in AllHoles) holes[h] = board[h];
        var moves = Moves(c => holes[c], player);
        if (moves.Count == 0) return null;
        if (difficulty == Difficulty.Easy && _random.NextDouble() < 0.35) return Encode(moves[_random.Next(moves.Count)]);

        int depth = difficulty switch { Difficulty.Hard => 3, Difficulty.Medium => 2, _ => 1 };
        int lostX = Lost(board, Player.X), lostO = Lost(board, Player.O);
        Shove best = moves[0];
        int bestScore = int.MinValue, alpha = int.MinValue + 1;
        foreach (var move in Order(moves.OrderBy(_ => _random.Next())))
        {
            var (next, lx, lo) = Play(holes, move, player, lostX, lostO);
            int score = -Search(next, Opponent(player), lx, lo, depth - 1, int.MinValue + 1, -alpha);
            if (score > bestScore) { bestScore = score; best = move; }
            alpha = Math.Max(alpha, score);
        }
        return Encode(best);
    }

    private static int Encode(Shove m) => (m.From + 1) * 10000 + m.To;

    /// <summary>Shoves first, longest rows next: the moves most likely to matter, for better cut-offs.</summary>
    private static IEnumerable<Shove> Order(IEnumerable<Shove> moves) =>
        moves.OrderByDescending(m => (m.PushesOff ? 100 : 0) + m.Pushed.Length * 10 + m.Marbles.Length);

    private static (Player[] Holes, int LostX, int LostO) Play(Player[] holes, Shove m, Player p, int lostX, int lostO)
    {
        var next = (Player[])holes.Clone();
        var foe = Opponent(p);
        for (int k = m.Pushed.Length - 1; k >= 0; k--)
        {
            int t = Next(m.Pushed[k], m.Direction);
            next[m.Pushed[k]] = Player.None;
            if (t >= 0) next[t] = foe;
        }
        foreach (int c in m.Marbles) next[c] = Player.None;
        foreach (int c in m.Marbles) next[Next(c, m.Direction)] = p;
        if (m.PushesOff) { if (foe == Player.X) lostX++; else lostO++; }
        return (next, lostX, lostO);
    }

    private static int Search(Player[] holes, Player toMove, int lostX, int lostO, int depth, int alpha, int beta)
    {
        if (lostX >= ToWin) return toMove == Player.O ? 100_000 + depth : -100_000 - depth;
        if (lostO >= ToWin) return toMove == Player.X ? 100_000 + depth : -100_000 - depth;
        if (depth <= 0) return Evaluate(c => holes[c], lostX, lostO, toMove);
        var moves = Moves(c => holes[c], toMove);
        if (moves.Count == 0) return Evaluate(c => holes[c], lostX, lostO, toMove);
        int best = int.MinValue + 1;
        foreach (var move in depth > 1 ? Order(moves) : moves)
        {
            var (next, lx, lo) = Play(holes, move, toMove, lostX, lostO);
            int score = -Search(next, Opponent(toMove), lx, lo, depth - 1, -beta, -alpha);
            if (score > best) best = score;
            if (best > alpha) alpha = best;
            if (alpha >= beta) break;
        }
        return best;
    }

    // ── Notation and prompts ────────────────────────────────────────

    /// <summary>The row and where it went: "a1-c3" for a row moving along itself, "a1-b3 (sideways)" for a broadside; a shove says so.</summary>
    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before) || Find(before, from, to, mover) is not { } m) return null;
        bool inline = m.Marbles.Length == 1 || Next(m.Marbles[0], m.Direction) == m.Marbles[1];
        string text = $"{HoleName(from)}-{HoleName(to)}{(inline ? "" : " (sideways)")}";
        if (m.PushesOff) return text + ", pushes a marble off";
        if (m.Pushed.Length > 0) return text + ", shoves";
        return text;
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || CheckResult(board, toMove) != GameResult.InProgress) return null;
        int lost = Lost(board, Opponent(toMove));
        return $"Click the back marble of a row of up to three, then where its front goes. {ToWin - lost} more off to win.";
    }
}
