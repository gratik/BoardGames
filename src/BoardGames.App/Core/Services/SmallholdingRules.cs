using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Smallholding: a domino game of land for 2 to 4, in the manner of Kingdomino. Each turn a player lays the
/// domino they chose last time beside their home, matching land to land, then chooses one from the new line:
/// the better the domino, the later the next turn. An area scores its squares times its barns.
/// <para>
/// 30×30 grid. Four 13×13 holdings start at rows and columns 0 and 14, each with its home in the middle; a
/// square's count is 1 + 4 × land + barns. Row 27: the line being laid (0–3), the line being chosen (4–7), then
/// the phase, how the domino is turned, how many are drawn, how many have chosen, the first order, dominoes
/// thrown away and the points. Rows 28 and 29 hold the shuffled dominoes (secret).
/// </para>
/// </summary>
public sealed class SmallholdingRules(Random random) : TableGame(random)
{
    public SmallholdingRules() : this(new Random()) { }

    public const int Size = 30, Span = 13, Middle = Span / 2, Dominoes = 48, Home = 100;
    public const int LineRow = 27, OldLine = LineRow * Size, NewLine = OldLine + 4, PhaseCell = OldLine + 8, TurnedCell = OldLine + 9,
        DrawnCell = OldLine + 10, StepCell = OldLine + 11, OrderCells = OldLine + 12, ThrownCells = OldLine + 16, PointsCells = OldLine + 20, DeckCells = 28 * Size;
    public const int TurnFrom = 200_000, ThrowFrom = 200_001, LayFrom = 200_010;

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] Variants = ["5×5 holdings", "5×5 with bonuses", "7×7 for two"];
    public static readonly string[] Lands = ["barley", "orchard", "pond", "pasture", "heath", "quarry"];

    /// <summary>The dominoes in order of worth: two squares each, a land and its barns.</summary>
    public static readonly (int A, int B)[] Pack = [.. (
        "BB BB OO OO OO PP PP GG HH BO BP BG BH OP OG PG GH PH " +
        "B1O B1P B1G B1H B1Q O1B O1B O1B O1P O1G O1H P1B P1B P1B P1O P1O P1H G1B G1O G1P H1B Q1B " +
        "G2B G2P H2B H2O H2G Q2B Q2O Q3B").Split(' ').Select(Parse)];

    private static (int, int) Parse(string s)
    {
        int Land(char c) => "BOPGHQ".IndexOf(c);
        return s.Length == 2 ? (1 + Land(s[0]) * 4, 1 + Land(s[1]) * 4) : (1 + Land(s[0]) * 4 + s[1] - '0', 1 + Land(s[2]) * 4);
    }

    public static int LandOf(int square) => (square - 1) / 4;
    public static int BarnsOf(int square) => (square - 1) % 4;

    private enum Phase { FirstChoice = 0, Lay = 1, Choose = 2 }

    public override GameType Type => GameType.Smallholding;
    protected override int GridSize => Size;
    protected override string DealLabel => "Draw the first dominoes";

    // ── Reading the table ───────────────────────────────────────────

    public static int Corner(Player p) => ((int)p - 1) / 2 * 14 * Size + ((int)p - 1) % 2 * 14;
    public static int LandCell(Player p, int row, int col) => Corner(p) + row * Size + col;
    /// <summary>Whose holding a cell is in, and where; None for the rest of the grid.</summary>
    public static (Player Holder, int Row, int Col) HoldingOf(int cell)
    {
        int r = cell / Size, c = cell % Size;
        return r >= 27 || r == 13 || c == 13 || c >= 27 ? (Player.None, 0, 0) : ((Player)(r / 14 * 2 + c / 14 + 1), r % 14, c % 14);
    }

    private static int LineLength(Board board) => board.Players == 3 ? 3 : 4;
    private int InPlay(Board board) => PlayersIn(board) switch { 2 => IsWide(board) ? 48 : 24, 3 => 36, _ => 48 };
    private bool IsWide(Board board) => board.Variant == 2 && PlayersIn(board) == 2;
    /// <summary>How many squares a holding may be from side to side.</summary>
    public int Widest(Board board) => IsWide(board) ? 7 : 5;
    private static Phase PhaseOf(Board board) => (Phase)board.GetCount(PhaseCell);
    /// <summary>The place in the line of the domino to lay next, or -1.</summary>
    private static int NextUp(Board board) => Enumerable.Range(OldLine, 4).FirstOrDefault(c => board.GetCount(c) > 0, -1);
    public static int DominoToLay(Board board) => PhaseOf(board) == Phase.Lay && NextUp(board) is var c and >= 0 ? board.GetCount(c) : 0;
    public static int Turned(Board board) => board.GetCount(TurnedCell);

    // ── A holding on its own, for scoring and for the computer ──────

    private sealed class Holding(int widest)
    {
        public readonly int Widest = widest;
        public readonly int[] At = new int[Span * Span];
        public int Top = Middle, Bottom = Middle, Left = Middle, Right = Middle;

        public Holding Copy()
        {
            var h = new Holding(Widest) { Top = Top, Bottom = Bottom, Left = Left, Right = Right };
            At.CopyTo(h.At, 0);
            return h;
        }

        public void Put(int cell, int square)
        {
            At[cell] = square;
            int r = cell / Span, c = cell % Span;
            if (r < Top) Top = r; if (r > Bottom) Bottom = r; if (c < Left) Left = c; if (c > Right) Right = c;
        }

        public static int Step(int cell, int way) => way switch
        {
            0 => cell % Span == Span - 1 ? -1 : cell + 1,
            1 => cell / Span == Span - 1 ? -1 : cell + Span,
            2 => cell % Span == 0 ? -1 : cell - 1,
            _ => cell / Span == 0 ? -1 : cell - Span
        };

        private bool Matches(int cell, int square, int except)
        {
            for (int w = 0; w < 4; w++)
            {
                int n = Step(cell, w);
                if (n >= 0 && n != except && At[n] is var s and > 0 && (s == Home || LandOf(s) == LandOf(square))) return true;
            }
            return false;
        }

        public bool Fits((int A, int B) d, int cell, int way)
        {
            if (cell < 0 || At[cell] > 0) return false;
            int other = Step(cell, way);
            if (other < 0 || At[other] > 0) return false;
            int r1 = cell / Span, r2 = other / Span, c1 = cell % Span, c2 = other % Span;
            if (Math.Max(Bottom, Math.Max(r1, r2)) - Math.Min(Top, Math.Min(r1, r2)) >= Widest) return false;
            if (Math.Max(Right, Math.Max(c1, c2)) - Math.Min(Left, Math.Min(c1, c2)) >= Widest) return false;
            return Matches(cell, d.A, other) || Matches(other, d.B, cell);
        }

        public List<(int Cell, int Way)> Places((int A, int B) d)
        {
            var list = new List<(int, int)>();
            int r0 = Math.Max(0, Bottom - Widest + 1), r1 = Math.Min(Span - 1, Top + Widest - 1), c0 = Math.Max(0, Right - Widest + 1), c1 = Math.Min(Span - 1, Left + Widest - 1);
            int ways = d.A == d.B ? 2 : 4;
            for (int r = r0; r <= r1; r++)
                for (int c = c0; c <= c1; c++)
                    if (At[r * Span + c] == 0)
                        for (int w = 0; w < ways; w++) if (Fits(d, r * Span + c, w)) list.Add((r * Span + c, w));
            return list;
        }

        public Holding With((int A, int B) d, int cell, int way)
        {
            var h = Copy();
            h.Put(cell, d.A);
            h.Put(Step(cell, way), d.B);
            return h;
        }

        /// <summary>Each area's squares × barns; and, for the computer, what they may still come to.</summary>
        public (int Score, double Hope) Count()
        {
            int score = 0;
            double hope = 0;
            Span<bool> seen = stackalloc bool[Span * Span];
            Span<int> queue = stackalloc int[Span * Span];
            for (int start = 0; start < At.Length; start++)
            {
                if (seen[start] || At[start] is 0 or Home) continue;
                int land = LandOf(At[start]), size = 0, barns = 0, open = 0, head = 0, tail = 0;
                queue[tail++] = start;
                seen[start] = true;
                while (head < tail)
                {
                    int c = queue[head++];
                    size++;
                    barns += BarnsOf(At[c]);
                    for (int w = 0; w < 4; w++)
                    {
                        int n = Step(c, w);
                        if (n < 0) continue;
                        if (At[n] == 0) { if (CanReach(n)) open++; }
                        else if (!seen[n] && At[n] != Home && LandOf(At[n]) == land) { seen[n] = true; queue[tail++] = n; }
                    }
                }
                score += size * barns;
                if (open > 0) hope += 0.9 * barns + 0.35 * size * (land < 3 ? 1 : 0.8);
            }
            // A single empty square walled in can never be filled.
            for (int r = Top; r <= Bottom; r++)
                for (int c = Left; c <= Right; c++)
                {
                    int cell = r * Span + c;
                    if (At[cell] > 0) continue;
                    bool room = false;
                    for (int w = 0; w < 4 && !room; w++) room = Step(cell, w) is var n and >= 0 && At[n] == 0 && CanReach(n);
                    if (!room) hope -= 2.5;
                }
            return (score, hope);
        }

        private bool CanReach(int cell)
        {
            int r = cell / Span, c = cell % Span;
            return Math.Max(Bottom, r) - Math.Min(Top, r) < Widest && Math.Max(Right, c) - Math.Min(Left, c) < Widest;
        }

        public double Worth() { var (s, h) = Count(); return s + h; }
        public bool Centred => Bottom - Middle <= Widest / 2 && Middle - Top <= Widest / 2 && Right - Middle <= Widest / 2 && Middle - Left <= Widest / 2;
    }

    private Holding HoldingOf(Board board, Player p)
    {
        var h = new Holding(Widest(board));
        for (int r = 0; r < Span; r++)
            for (int c = 0; c < Span; c++)
                if (board.GetCount(LandCell(p, r, c)) is var s and > 0) h.Put(r * Span + c, s);
        return h;
    }

    public override int ScoreOf(Board board, Player player)
    {
        if (!IsValidBoard(board)) return 0;
        var h = HoldingOf(board, player);
        int score = h.Count().Score;
        if (board.Variant == 1 && StageOf(board) == Stage.Over)
            score += (h.Centred ? 10 : 0) + (board.GetCount(ThrownCells + (int)player - 1) == 0 ? 5 : 0);
        return score;
    }

    /// <summary>Equal points: the largest single area, then the most barns.</summary>
    protected override int TieBreak(Board board, Player player)
    {
        int largest = 0, barns = 0;
        var seen = new HashSet<int>();
        var h = HoldingOf(board, player);
        for (int i = 0; i < h.At.Length; i++)
        {
            if (h.At[i] is 0 or Home) continue;
            barns += BarnsOf(h.At[i]);
            if (!seen.Add(i)) continue;
            var queue = new Queue<int>([i]);
            int size = 0;
            while (queue.TryDequeue(out int c))
            {
                size++;
                for (int w = 0; w < 4; w++)
                    if (Holding.Step(c, w) is var n and >= 0 && h.At[n] is not (0 or Home) && LandOf(h.At[n]) == LandOf(h.At[i]) && seen.Add(n)) queue.Enqueue(n);
            }
            largest = Math.Max(largest, size);
        }
        return largest * 1000 + barns;
    }

    // ── The deal and the moves ──────────────────────────────────────

    protected override void LayOut(Board board)
    {
        foreach (var p in Everyone(board))
        {
            Set(board, LandCell(p, Middle, Middle), p, PieceType.King, Home);
            Set(board, PointsCells + (int)p - 1, p, PieceType.Mark, 0);
        }
    }

    protected override void Deal(Board board, Random rng)
    {
        int[] order = Shuffled(Dominoes, rng);
        for (int k = 0; k < InPlay(board); k++) board.SetCount(DeckCells + k, order[k] + 1);
        int[] first = Shuffled(PlayersIn(board), rng);
        if (first.Length == 2) first = [first[0], first[1], first[1], first[0]];
        for (int k = 0; k < first.Length; k++) board.SetCount(OrderCells + k, first[k] + 1);
        DrawLine(board);
        board.SetCount(PhaseCell, (int)Phase.FirstChoice);
        SetTurn(board, (Player)(first[0] + 1));
    }

    private void DrawLine(Board board)
    {
        int drawn = board.GetCount(DrawnCell), n = Math.Min(LineLength(board), InPlay(board) - drawn);
        var line = Enumerable.Range(drawn, n).Select(k => board.GetCount(DeckCells + k)).Order().ToList();
        for (int k = 0; k < 4; k++)
            if (k < n) Set(board, NewLine + k, Player.None, PieceType.Mark, line[k]);
            else board.UndoMove(NewLine + k);
        board.SetCount(DrawnCell, drawn + n);
    }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        if (PhaseOf(board) != Phase.Lay)
        {
            for (int c = NewLine; c < NewLine + 4; c++) if (board.GetCount(c) > 0 && board[c] == Player.None) into.Add((-1, c));
            return;
        }
        var h = HoldingOf(board, player);
        var d = Pack[DominoToLay(board) - 1];
        int way = Turned(board);
        for (int c = 0; c < Span * Span; c++) if (h.Fits(d, c, way)) into.Add((-1, LandCell(player, c / Span, c % Span)));
    }

    protected override IEnumerable<GameAction> Buttons(Board board, Player player)
    {
        if (PhaseOf(board) != Phase.Lay) yield break;
        int up = NextUp(board);
        if (HoldingOf(board, player).Places(Pack[DominoToLay(board) - 1]).Count == 0)
            yield return new GameAction("It fits nowhere: throw it away", ThrowFrom, up, Primary: true);
        else yield return new GameAction("↻ Turn", TurnFrom, up, Cell: up);
    }

    /// <summary>The computer lays a domino turned as it wants in one move: from is <see cref="LayFrom"/> + the turn.</summary>
    protected override bool AllowsHidden(Board board, Player player, int from, int to)
    {
        if (from < LayFrom || from >= LayFrom + 4 || PhaseOf(board) != Phase.Lay) return false;
        var at = HoldingOf(to);
        if (at.Holder != player) return false;
        return HoldingOf(board, player).Fits(Pack[DominoToLay(board) - 1], at.Row * Span + at.Col, from - LayFrom);
    }

    protected override void Play(Board board, int from, int to, Player player)
    {
        if (from == TurnFrom) { board.SetCount(TurnedCell, (Turned(board) + 1) % 4); return; }
        var phase = PhaseOf(board);
        if (phase == Phase.Lay)
        {
            if (from == ThrowFrom) board.SetCount(ThrownCells + (int)player - 1, board.GetCount(ThrownCells + (int)player - 1) + 1);
            else
            {
                var d = Pack[DominoToLay(board) - 1];
                var (_, r, c) = HoldingOf(to);
                int other = Holding.Step(r * Span + c, from >= LayFrom ? from - LayFrom : Turned(board));
                Set(board, to, player, PieceType.Mark, d.A);
                Set(board, LandCell(player, other / Span, other % Span), player, PieceType.Mark, d.B);
                board.SetCount(PointsCells + (int)player - 1, ScoreOf(board, player));
            }
            board.UndoMove(NextUp(board));
            if (board.GetCount(NewLine) > 0) board.SetCount(PhaseCell, (int)Phase.Choose);
            else NextToLay(board);
            return;
        }
        Set(board, to, player, PieceType.Mark, board.GetCount(to));
        if (phase == Phase.Choose) { NextToLay(board); return; }
        int step = board.GetCount(StepCell) + 1;
        board.SetCount(StepCell, step);
        if (step < LineLength(board)) SetTurn(board, (Player)board.GetCount(OrderCells + step));
        else NextToLay(board);
    }

    /// <summary>The next in the line lays; when the line is done, the one just chosen from takes its place.</summary>
    private void NextToLay(Board board)
    {
        if (NextUp(board) < 0)
        {
            for (int k = 0; k < 4; k++)
                if (board.GetCount(NewLine + k) is var n and > 0) Set(board, OldLine + k, board[NewLine + k], PieceType.Mark, n);
            DrawLine(board);
        }
        int up = NextUp(board);
        if (up < 0)
        {
            Finish(board);
            foreach (var p in Everyone(board)) board.SetCount(PointsCells + (int)p - 1, ScoreOf(board, p));
            return;
        }
        SetTurn(board, board[up]);
        board.SetCount(PhaseCell, (int)Phase.Lay);
        // Offered the first way round that fits.
        var places = HoldingOf(board, board[up]).Places(Pack[board.GetCount(up) - 1]);
        board.SetCount(TurnedCell, places.Count > 0 ? places.Min(x => x.Way) : 0);
    }

    // ── The computer ────────────────────────────────────────────────

    protected override int Choose(Board board, Player player, Difficulty difficulty) =>
        PhaseOf(board) == Phase.Lay ? ChoosePlace(board, player, difficulty) : ChooseDomino(board, player, difficulty);

    /// <summary>Dominoes this player has chosen and not laid yet, first to be laid first.</summary>
    private static List<(int A, int B)> Waiting(Board board, Player player, int skip = 0) =>
        [.. Enumerable.Range(OldLine, 8).Where(c => board.GetCount(c) > 0 && board[c] == player).Skip(skip).Select(c => Pack[board.GetCount(c) - 1])];

    /// <summary>The dominoes nobody has seen yet.</summary>
    private static List<(int A, int B)> Unseen(Board board)
    {
        // Only how many are left is read from the deck; which ones they are is worked out from what lies open.
        var left = Pack.ToList();
        foreach (int c in Enumerable.Range(OldLine, 8)) if (board.GetCount(c) is var n and > 0) left.Remove(Pack[n - 1]);
        return left;
    }

    /// <summary>The best a holding can do by laying these in order, each as well as can be.</summary>
    private static Holding LayAll(Holding h, IEnumerable<(int A, int B)> dominoes)
    {
        foreach (var d in dominoes)
        {
            Holding? best = null;
            double top = double.MinValue;
            foreach (var (cell, way) in h.Places(d))
            {
                var after = h.With(d, cell, way);
                double worth = after.Worth();
                if (worth > top) (best, top) = (after, worth);
            }
            h = best ?? h;
        }
        return h;
    }

    private int RoundsLeft(Board board) => (InPlay(board) - board.GetCount(DrawnCell)) / LineLength(board);

    /// <summary>Plays the rest of a game for one holding a number of times with random dominoes, two to choose from each time.</summary>
    private double PlayOn(Holding start, List<(int A, int B)> waiting, List<(int A, int B)> unseen, int turns, int seed)
    {
        var rng = new Random(seed);
        var h = LayAll(start, waiting);
        for (int t = 0; t < turns; t++)
        {
            var one = LayAll(h, [unseen[rng.Next(unseen.Count)]]);
            var two = LayAll(h, [unseen[rng.Next(unseen.Count)]]);
            h = one.Worth() >= two.Worth() ? one : two;
        }
        return h.Count().Score + (h.Centred ? 0.5 : 0);
    }

    private int ChoosePlace(Board board, Player player, Difficulty difficulty)
    {
        var h = HoldingOf(board, player);
        var d = Pack[DominoToLay(board) - 1];
        var places = h.Places(d).Select(p => (p.Cell, p.Way, After: h.With(d, p.Cell, p.Way)))
            .Select(p => (p.Cell, p.Way, p.After, Worth: p.After.Worth() + Random.NextDouble() * 0.01)).OrderByDescending(p => p.Worth).ToList();
        if (places.Count == 0) return Encode(ThrowFrom, NextUp(board));
        var pick = places[0];
        if (difficulty == Difficulty.Easy) pick = places[Random.Next(Math.Min(places.Count, 1 + places.Count / 3))];
        else if (difficulty != Difficulty.Medium)
        {
            var waiting = Waiting(board, player, skip: 1);
            int best = BestOf(places.Take(12).Select(p => (p.After, waiting)).ToList(), Unseen(board), Turns(board, player));
            pick = places[best];
        }
        return Encode(LayFrom + pick.Way, LandCell(player, pick.Cell / Span, pick.Cell % Span));
    }

    private int Turns(Board board, Player player) => RoundsLeft(board) * (PlayersIn(board) == 2 ? 2 : 1)
        + (PhaseOf(board) == Phase.Lay && board.GetCount(NewLine) > 0 ? 1 : 0);

    /// <summary>Which of these beginnings comes out best on average, tried in turn with the same luck until time is up.</summary>
    private int BestOf(List<(Holding Start, List<(int A, int B)> Waiting)> options, List<(int A, int B)> unseen, int turns, double[]? extra = null)
    {
        if (options.Count == 1) return 0;
        var sums = new double[options.Count];
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int rounds = 0, luck = Random.Next();
        for (; rounds < (turns == 0 ? 1 : 60) && (rounds == 0 || clock.ElapsedMilliseconds < 450); rounds++)
            for (int i = 0; i < options.Count; i++) sums[i] += PlayOn(options[i].Start, options[i].Waiting, unseen, turns, luck + rounds);
        for (int i = 0; i < sums.Length; i++) sums[i] = sums[i] / rounds + (extra?[i] ?? 0);
        return Array.IndexOf(sums, sums.Max());
    }

    private int ChooseDomino(Board board, Player player, Difficulty difficulty)
    {
        var free = Enumerable.Range(NewLine, 4).Where(c => board.GetCount(c) > 0 && board[c] == Player.None).ToList();
        if (free.Count == 1) return Encode(-1, free[0]);
        if (difficulty == Difficulty.Easy && Random.Next(2) == 0) return Encode(-1, free[Random.Next(free.Count)]);
        var h = HoldingOf(board, player);
        var waiting = Waiting(board, player);
        var mine = LayAll(h, waiting);
        double now = mine.Worth();
        double Gain(int c) => LayAll(mine, [Pack[board.GetCount(c) - 1]]).Worth() - now;
        if (difficulty is Difficulty.Easy or Difficulty.Medium) return Encode(-1, free.MaxBy(Gain));

        // Hard also counts what a domino is worth to whoever chooses next, and going early in the next round.
        var next = NextToChoose(board, player);
        var extra = free.Select(c => (NewLine - c) * 0.3).ToArray();
        if (next != Player.None)
        {
            var theirs = LayAll(HoldingOf(board, next), Waiting(board, next));
            double was = theirs.Worth();
            var gains = free.Select(c => LayAll(theirs, [Pack[board.GetCount(c) - 1]]).Worth() - was).ToArray();
            double share = PlayersIn(board) == 2 ? 0.8 : 0.3;
            for (int i = 0; i < free.Count; i++) extra[i] -= share * gains.Where((_, k) => k != i).Max();
        }
        var options = free.Select(c => (h, waiting.Append(Pack[board.GetCount(c) - 1]).ToList())).ToList();
        return Encode(-1, free[BestOf(options, Unseen(board), RoundsLeft(board) * (PlayersIn(board) == 2 ? 2 : 1), extra)]);
    }

    private Player NextToChoose(Board board, Player player)
    {
        if (PhaseOf(board) == Phase.FirstChoice)
            return board.GetCount(StepCell) + 1 < LineLength(board) && (Player)board.GetCount(OrderCells + board.GetCount(StepCell) + 1) is var p && p != player ? p : Player.None;
        int up = NextUp(board);
        return up >= 0 && board[up] != player ? board[up] : Player.None;
    }

    // ── Words ───────────────────────────────────────────────────────

    public static string NameOf(int square) => BarnsOf(square) switch { 0 => Lands[LandOf(square)], 1 => $"{Lands[LandOf(square)]} with a barn", var n => $"{Lands[LandOf(square)]} with {n} barns" };
    private static string DominoName(int n) => $"{NameOf(Pack[n - 1].A)} and {Lands[LandOf(Pack[n - 1].B)]}";

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        int rounds = RoundsLeft(board);
        string left = rounds == 0 ? "This is the last line." : rounds == 1 ? "One more line after this." : $"{rounds} more lines after this.";
        if (PhaseOf(board) != Phase.Lay) return $"Choose a domino from the new line. The top ones are plainer but let you go sooner next time. {left}";
        return HoldingOf(board, player).Places(Pack[DominoToLay(board) - 1]).Count == 0 ? "This domino fits nowhere on your land."
            : "Lay your domino so that one end touches the same land, or your home. Click it or press Turn to turn it.";
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom && from < DealFrom + Seeds) return "Dominoes drawn";
        if (from == TurnFrom) return "Turned it";
        if (from == ThrowFrom) return "Threw a domino away";
        if (PhaseOf(before) != Phase.Lay) return $"Chose {DominoName(before.GetCount(to))}";
        int gain = ScoreOf(after, mover) - ScoreOf(before, mover);
        return $"Laid {DominoName(DominoToLay(before))}{(gain > 0 ? $": +{gain}" : "")}";
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => 27;
    public override int Rows(int size) => LineRow + 1;
    public override bool IsSecret(int cell) => cell >= DeckCells && cell < DeckCells + Dominoes;
    public override bool HidesInformation => true;
    public override bool ShowsGhost => true;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("⌂", true);

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (HoldingOf(cell) is { Holder: not Player.None } at)
            return count == Home ? "Home" : count > 0 ? char.ToUpperInvariant(NameOf(count)[0]) + NameOf(count)[1..] : $"Row {at.Row + 1}, column {at.Col + 1}, empty";
        if (cell >= OldLine && cell < OldLine + 8 && count > 0)
            return $"{(cell < NewLine ? "To be laid" : owner == Player.None ? "To choose" : "Chosen")}: {DominoName(count)}";
        return cell >= PointsCells && cell < PointsCells + 4 && owner != Player.None ? Counted.Of(count, "point") : "";
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        static string Short(int s) => $"{"BOPGHQ"[LandOf(s)]}{(BarnsOf(s) > 0 ? BarnsOf(s) : "")}";
        if (HoldingOf(cell).Holder != Player.None) return count == Home ? ("⌂", LookOf(owner)) : count > 0 ? (Short(count), "look-tile") : ("", "");
        if (cell >= OldLine && cell < OldLine + 8 && count > 0) return ($"{Short(Pack[count - 1].A)}·{Short(Pack[count - 1].B)}", LookOf(owner));
        return cell >= PointsCells && cell < PointsCells + 4 && owner != Player.None ? ($"{count}", LookOf(owner)) : ("", "look-off");
    }
}
