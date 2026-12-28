using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Last Marble Standing: marbles on a 7×7 board of holes over two layers of slides, for 2 to 4, in the manner of
/// Stay Alive. Each slide has nine slots, some of them holes, and three positions. Where a slide going across
/// and one going down both have a hole, there is nothing under the marble and it drops. On your turn, push one
/// slide one notch, but not the one just pushed. The last player with a marble on the board wins.
/// <para>
/// 16×16 grid. The board is rows and columns 0 to 6: a cell's count is what can be seen of the slides under it
/// (<see cref="Look"/>), a marble is a pawn and a bare hole a mark. Row 7: the players' marbles left. Rows 8 and 9:
/// the slides across and down, count = position. Rows 10 to 13: the ends to push (<see cref="PushCell"/>).
/// Row 14: each slide's holes (secret), row 15: which of its slots have been seen.
/// </para>
/// </summary>
public sealed class LastMarbleRules(Random random) : TableGame(random)
{
    public LastMarbleRules() : this(new Random()) { }

    public const int Size = 16, N = 7, Slots = 9, Slides = 2 * N, Each = 5, Rests = 3, QuietLimit = 20;
    public const int LeftCells = 7 * Size, SlideCells = 8 * Size, PushCells = 10 * Size, Holes = 14 * Size, Known = 15 * Size,
        LastCell = SlideCells + 14, QuietCell = SlideCells + 15, PlacedCell = SlideCells + Size + 14, StrikerCell = SlideCells + Size + 15;

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] Variants = ["Hidden slides", "Glass board"];

    public override GameType Type => GameType.LastMarble;
    protected override int GridSize => Size;
    protected override string DealLabel => "Mix up the slides";

    // ── Where things lie ────────────────────────────────────────────

    public static int CellAt(int row, int col) => row * Size + col;
    private static int CellOf(int square) => CellAt(square / N, square % N);
    private static bool IsSquare(int cell) => cell / Size < N && cell % Size < N;
    public static int LeftCell(Player p) => LeftCells + (int)p - 1;
    /// <summary>A slide's cell: 0 to 6 go across (top first), 7 to 13 down (left first).</summary>
    public static int SlideCell(int slide) => SlideCells + slide / N * Size + slide % N;
    /// <summary>The end to push so that the slide moves on (right or down, <paramref name="back"/> false) or back.</summary>
    public static int PushCell(int slide, bool back) => PushCells + (slide / N * 2 + (back ? 1 : 0)) * Size + slide % N;
    private static bool IsPush(int cell) => cell >= PushCells && cell < Holes && cell % Size < N;
    private static (int Slide, bool Back) PushOf(int cell) => ((cell / Size - 10) / 2 * N + cell % Size, (cell / Size - 10) % 2 == 1);
    /// <summary>The slot of a slide that lies under square <paramref name="along"/> of its row or column.</summary>
    public static int SlotUnder(int along, int position) => along + 2 - position;
    /// <summary>The slides that stay put this turn: the last few pushed, newest first.</summary>
    private static List<int> Pushed(Board board)
    {
        var list = new List<int>();
        for (int n = board.GetCount(LastCell); n > 0; n /= Slides + 1) list.Add(n % (Slides + 1) - 1);
        return list;
    }
    private bool Placing(Board board) => board.GetCount(PlacedCell) < Each * PlayersIn(board);

    // ── The position, for the rules and the computer alike ──────────

    /// <summary>The slides and marbles as bits, a bit a square.</summary>
    private sealed class Table
    {
        public int N, Turn, Resting; // Resting: a bit for each slide that stays put this turn
        public List<int> Pushed = []; // the latest pushes, newest first
        public int[] Holes = new int[Slides], At = new int[Slides];
        public ulong[] Marbles = [];

        public Table Copy() => new() { N = N, Turn = Turn, Resting = Resting, Pushed = Pushed, Holes = Holes, At = (int[])At.Clone(), Marbles = (ulong[])Marbles.Clone() };
        public ulong All { get { ulong all = 0; foreach (ulong m in Marbles) all |= m; return all; } }
        public int Alive => Marbles.Count(m => m != 0);

        private static ulong Line(int slide, int holes, int at)
        {
            int bits = holes >> (2 - at) & 127;
            if (slide < LastMarbleRules.N) return (ulong)bits << slide * LastMarbleRules.N;
            ulong m = 0;
            for (int r = 0; r < LastMarbleRules.N; r++) if ((bits >> r & 1) != 0) m |= 1UL << r * LastMarbleRules.N + slide - LastMarbleRules.N;
            return m;
        }

        public ulong Layer(int layer)
        {
            ulong m = 0;
            for (int k = 0; k < LastMarbleRules.N; k++) m |= Line(layer * LastMarbleRules.N + k, Holes[layer * LastMarbleRules.N + k], At[layer * LastMarbleRules.N + k]);
            return m;
        }

        public ulong Open => Layer(0) & Layer(1);

        /// <summary>What would drop if a slide stood elsewhere, given the holes in each layer.</summary>
        public ulong Drops(int slide, int to, ulong across, ulong down, ulong all) =>
            Line(slide, Holes[slide], to) & (slide < LastMarbleRules.N ? down : across) & all;

        public IEnumerable<(int Slide, int To)> Moves()
        {
            for (int s = 0; s < Slides; s++)
            {
                if ((Resting >> s & 1) != 0) continue;
                if (At[s] < 2) yield return (s, At[s] + 1);
                if (At[s] > 0) yield return (s, At[s] - 1);
            }
        }

        public void Move(int slide, int to, ulong drops)
        {
            At[slide] = to;
            Pushed = [slide, .. Pushed.Take(Rests - 1)];
            Resting = 0;
            foreach (int s in Pushed) Resting |= 1 << s;
            for (int p = 0; p < N; p++) Marbles[p] &= ~drops;
            Pass();
        }

        public void Pass()
        {
            if (Alive == 0) return; // the turn stays with whoever dropped the last ones, who wins
            do Turn = (Turn + 1) % N; while (Marbles[Turn] == 0);
        }
    }

    private Table Read(Board board)
    {
        var t = new Table { N = PlayersIn(board), Turn = (int)ToAct(board) - 1, Marbles = new ulong[PlayersIn(board)] };
        t.Pushed = Pushed(board);
        foreach (int s in t.Pushed) t.Resting |= 1 << s;
        for (int s = 0; s < Slides; s++) { t.At[s] = board.GetCount(SlideCell(s)); t.Holes[s] = board.GetCount(Holes + s); }
        for (int q = 0; q < N * N; q++) if (board.GetPiece(CellOf(q)) == PieceType.Pawn) t.Marbles[(int)board[CellOf(q)] - 1] |= 1UL << q;
        return t;
    }

    /// <summary>What is seen of the slides under a square: 1 + 3 × across + down, each 0 not known, 1 a hole, 2 solid.</summary>
    public static (int Across, int Down) Look(int count) => count == 0 ? (0, 0) : ((count - 1) / 3, (count - 1) % 3);

    /// <summary>Notes every slot now in the open (under a bare hole, or sticking out at the side) and shows what is known.</summary>
    private static void Show(Board board)
    {
        var known = Enumerable.Range(0, Slides).Select(s => board.GetCount(Known + s)).ToArray();
        for (int s = 0; s < Slides; s++)
        {
            int at = board.GetCount(SlideCell(s));
            for (int slot = 0; slot < Slots; slot++)
            {
                int along = slot - 2 + at;
                if (along < 0 || along >= N || board.GetPiece(s < N ? CellAt(s, along) : CellAt(along, s - N)) != PieceType.Pawn) known[s] |= 1 << slot;
            }
            board.SetCount(Known + s, known[s]);
        }
        int Seen(int s, int along)
        {
            int slot = SlotUnder(along, board.GetCount(SlideCell(s)));
            return (known[s] >> slot & 1) == 0 ? 0 : (board.GetCount(Holes + s) >> slot & 1) != 0 ? 1 : 2;
        }
        for (int q = 0; q < N * N; q++) board.SetCount(CellOf(q), 1 + 3 * Seen(q / N, q % N) + Seen(N + q % N, q / N));
    }

    // ── The deal and the moves ──────────────────────────────────────

    protected override void LayOut(Board board)
    {
        foreach (var p in Everyone(board)) Set(board, LeftCell(p), p, PieceType.King, Each);
        for (int q = 0; q < N * N; q++) Set(board, CellOf(q), Player.None, PieceType.Mark, 0);
        for (int s = 0; s < Slides; s++) Set(board, SlideCell(s), Player.None, PieceType.Rook, 1);
    }

    protected override void Deal(Board board, Random rng)
    {
        // Plenty of holes, or careful players could stay out of each other's reach for ever: six or seven in nine slots,
        // five or six when four players' marbles need the room, and never four in a row.
        int few = PlayersIn(board) == 4 ? 5 : 6, room = Each * PlayersIn(board) + 6;
        do
            for (int s = 0; s < Slides; s++)
            {
                int holes;
                do holes = Shuffled(Slots, rng).Take(few + rng.Next(2)).Sum(k => 1 << k); while ((holes & holes >> 1 & holes >> 2 & holes >> 3) != 0);
                board.SetCount(Holes + s, holes);
                board.SetCount(SlideCell(s), rng.Next(3));
                board.SetCount(Known + s, board.Variant == 1 ? (1 << Slots) - 1 : 0);
            }
        while (N * N - BitOperations.PopCount(Read(board).Open) < room);
        SetTurn(board, (Player)(rng.Next(PlayersIn(board)) + 1));
        Show(board);
    }

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        if (Placing(board))
        {
            for (int q = 0; q < N * N; q++) if (board.GetPiece(CellOf(q)) == PieceType.Mark && board.GetCount(CellOf(q)) != 1 + 3 + 1) into.Add((-1, CellOf(q)));
            return;
        }
        var resting = Pushed(board);
        for (int s = 0; s < Slides; s++)
        {
            if (resting.Contains(s)) continue;
            int at = board.GetCount(SlideCell(s));
            if (at < 2) into.Add((-1, PushCell(s, false)));
            if (at > 0) into.Add((-1, PushCell(s, true)));
        }
    }

    protected override void Play(Board board, int from, int to, Player player)
    {
        if (IsSquare(to))
        {
            Set(board, to, player, PieceType.Pawn, 0);
            board.SetCount(PlacedCell, board.GetCount(PlacedCell) + 1);
            Show(board);
            SetTurn(board, After(board, player));
            return;
        }
        var (slide, back) = PushOf(to);
        var t = Read(board);
        int at = t.At[slide] + (back ? -1 : 1);
        ulong drops = t.Drops(slide, at, t.Layer(0), t.Layer(1), t.All);
        t.Move(slide, at, drops);
        board.SetCount(SlideCell(slide), at);
        board.SetCount(LastCell, t.Pushed.AsEnumerable().Reverse().Aggregate(0, (n, s) => n * (Slides + 1) + s + 1));
        for (int q = 0; q < N * N; q++) if ((drops >> q & 1) != 0) Set(board, CellOf(q), Player.None, PieceType.Mark, 0);
        foreach (var p in Everyone(board)) board.SetCount(LeftCell(p), BitOperations.PopCount(t.Marbles[(int)p - 1]));
        if (drops != 0) board.SetCount(StrikerCell, (int)player);
        board.SetCount(QuietCell, drops != 0 ? 0 : board.GetCount(QuietCell) + 1);
        Show(board);
        if (t.Alive == 0) board.SetCount(LeftCell(player), 1); // the last marbles all went together: the one who pushed wins
        if (t.Alive <= 1 || board.GetCount(QuietCell) >= QuietLimit) Finish(board);
        else SetTurn(board, (Player)(t.Turn + 1));
    }

    public override int ScoreOf(Board board, Player player) => IsValidBoard(board) ? board.GetCount(LeftCell(player)) : 0;

    /// <summary>With equal marbles when the quiet runs out, whoever last dropped one is ahead.</summary>
    protected override int TieBreak(Board board, Player player) => board.GetCount(StrikerCell) == (int)player ? 1 : 0;

    public override string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (!IsValidBoard(board) || StageOf(board) != Stage.Over) return null;
        string left = base.DescribeResult(board, name)!;
        if (board.GetCount(QuietCell) < QuietLimit) return $"Marbles left: {left}";
        return $"{QuietLimit} turns without a marble dropping, so they are counted: {left}"
            + (Everyone(board).Count(p => ScoreOf(board, p) == Everyone(board).Max(q => ScoreOf(board, q))) > 1 ? " When level, whoever last dropped one wins." : "");
    }

    // ── The computer ────────────────────────────────────────────────

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        var guesses = Guesses(board, difficulty == Difficulty.Hard ? 5 : 2);
        return Encode(-1, Placing(board) ? Square(board, player, guesses, difficulty) : Push(guesses, player, difficulty));
    }

    /// <summary>The table with the slots nobody has seen filled in at random, in keeping with no marble having dropped. One is enough when nothing is hidden.</summary>
    private List<Table> Guesses(Board board, int many)
    {
        var real = Read(board);
        var seen = Enumerable.Range(0, Slides).Select(s => board.GetCount(Known + s)).ToArray();
        if (seen.All(k => k == (1 << Slots) - 1)) return [real];
        var list = new List<Table>();
        for (int k = 0; k < many; k++)
        {
            var t = real.Copy();
            t.Holes = new int[Slides];
            for (int s = 0; s < Slides; s++)
                for (int slot = 0; slot < Slots; slot++)
                    if ((seen[s] >> slot & 1) != 0 ? (real.Holes[s] >> slot & 1) != 0 : Random.Next(2) == 0) t.Holes[s] |= 1 << slot;
            // A marble that hasn't dropped has something under it: mend a guess that says otherwise.
            for (int q = 0; q < N * N; q++)
            {
                if ((t.Open & t.All & 1UL << q) == 0) continue;
                int across = q / N, down = N + q % N, a = SlotUnder(q % N, t.At[across]), d = SlotUnder(q / N, t.At[down]);
                if ((seen[across] >> a & 1) == 0) t.Holes[across] &= ~(1 << a); else t.Holes[down] &= ~(1 << d);
            }
            list.Add(t);
        }
        return list;
    }

    /// <summary>A square to stand on: one that few single pushes would open.</summary>
    private int Square(Board board, Player player, List<Table> guesses, Difficulty difficulty)
    {
        var free = new List<(int From, int To)>();
        AddMoves(board, player, free);
        if (difficulty == Difficulty.Easy) return free[Random.Next(free.Count)].To;
        double Danger(int cell)
        {
            int q = cell / Size * N + cell % Size;
            double sum = 0;
            foreach (var t in guesses)
            {
                ulong across = t.Layer(0), down = t.Layer(1), one = 1UL << q;
                foreach (var (s, to) in t.Moves()) if (t.Drops(s, to, across, down, one) != 0) sum++;
                if (difficulty != Difficulty.Hard) continue;
                // Two pushes away counts too, and so does standing beside your own marbles, which one slide could take together.
                foreach (int s in new[] { q / N, N + q % N }) for (int at = 0; at < 3; at++) if ((t.Holes[s] >> SlotUnder(s < N ? q % N : q / N, at) & 1) != 0) sum += 0.2;
                foreach (ulong line in new[] { 127UL << q / N * N, 0x40810204081UL << q % N }) sum += 0.3 * BitOperations.PopCount(t.Marbles[(int)player - 1] & line);
            }
            return sum / guesses.Count + Random.NextDouble() * (difficulty == Difficulty.Hard ? 0.05 : 1.2);
        }
        return free.MinBy(m => Danger(m.To)).To;
    }

    private int Push(List<Table> guesses, Player player, Difficulty difficulty)
    {
        int me = (int)player - 1, looked = 0;
        bool late = false;
        var moves = guesses[0].Moves().ToList();
        if (difficulty == Difficulty.Easy && Random.Next(3) == 0) { var m = moves[Random.Next(moves.Count)]; return Cell(m, guesses[0]); }
        var total = new double[moves.Count];
        int deepest = difficulty switch { Difficulty.Easy => 1, Difficulty.Medium => 2, _ => 8 };
        var clock = System.Diagnostics.Stopwatch.StartNew();
        // Look a move deeper each time until the time is up; a search cut short is thrown away.
        for (int depth = 1; depth <= deepest; depth++)
        {
            var now = new double[moves.Count];
            bool done = true;
            for (int k = 0; k < moves.Count && done; k++)
                foreach (var t in guesses)
                {
                    if (Late(depth)) { done = false; break; }
                    var (s, to) = moves[k];
                    var next = t.Copy();
                    next.Move(s, to, t.Drops(s, to, t.Layer(0), t.Layer(1), t.All));
                    now[k] += Search(next, me, depth - 1, double.NegativeInfinity, double.PositiveInfinity, () => Late(depth));
                }
            if (!done || Late(depth)) break;
            total = now;
        }
        int best = 0;
        double top = double.NegativeInfinity;
        for (int k = 0; k < moves.Count; k++)
        {
            double v = total[k] / guesses.Count + Random.NextDouble() * (difficulty == Difficulty.Hard ? 0.5 : 8);
            if (v > top) (best, top) = (k, v);
        }
        return Cell(moves[best], guesses[0]);

        bool Late(int depth) => depth > 2 && (late = late || (looked++ & 15) == 0 && clock.ElapsedMilliseconds > 700);
        static int Cell((int Slide, int To) m, Table t) => PushCell(m.Slide, m.To < t.At[m.Slide]);
    }

    /// <summary>Alpha-beta, taking it that everyone else plays against <paramref name="me"/>.</summary>
    private static double Search(Table t, int me, int depth, double alpha, double beta, Func<bool> late)
    {
        if (t.Alive == 0) return t.Turn == me ? 10_000 + depth : -10_000 - depth;
        if (t.Marbles[me] == 0) return -10_000 - depth;
        if (t.Alive == 1) return 10_000 + depth;
        if (depth == 0 || depth > 1 && late()) return Judge(t, me);
        ulong across = t.Layer(0), down = t.Layer(1), all = t.All;
        bool mine = t.Turn == me;
        double best = mine ? double.NegativeInfinity : double.PositiveInfinity;
        // The pushes that drop something first: they cut the most.
        foreach (var (s, to, drops) in t.Moves().Select(m => (m.Slide, m.To, Drops: t.Drops(m.Slide, m.To, across, down, all))).OrderByDescending(m => BitOperations.PopCount(m.Drops)))
        {
            var next = t.Copy();
            next.Move(s, to, drops);
            double v = Search(next, me, depth - 1, alpha, beta, late);
            if (mine) { best = Math.Max(best, v); alpha = Math.Max(alpha, v); }
            else { best = Math.Min(best, v); beta = Math.Min(beta, v); }
            if (alpha >= beta) break;
        }
        return best;
    }

    /// <summary>Marbles left, and how many of them a single push could drop.</summary>
    private static double Judge(Table t, int me)
    {
        ulong across = t.Layer(0), down = t.Layer(1), all = t.All, risk = 0;
        foreach (var (s, to) in t.Moves()) risk |= t.Drops(s, to, across, down, all);
        double v = 0;
        for (int p = 0; p < t.N; p++)
        {
            double worth = 100 * BitOperations.PopCount(t.Marbles[p]) - 12 * BitOperations.PopCount(t.Marbles[p] & risk);
            v += p == me ? worth : -worth / (t.N - 1);
        }
        return v;
    }

    // ── Words ───────────────────────────────────────────────────────

    /// <summary>A slide's name: a letter for those going down, a number for those going across.</summary>
    public static string NameOf(int slide) => slide < N ? $"row {slide + 1}" : $"column {(char)('A' + slide - N)}";
    private static string SquareName(int cell) => $"{(char)('A' + cell % Size)}{cell / Size + 1}";

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        if (Placing(board)) return $"Put a marble on any square that isn't open. {Each - board.GetCount(PlacedCell) / PlayersIn(board)} to go.";
        var resting = Pushed(board).ConvertAll(NameOf);
        return "Push the end of a slide to move it one notch. A marble drops where both slides under it have a hole."
            + resting.Count switch
            {
                0 => "",
                1 => $" The slide of {resting[0]} has just been moved, so it stays put this turn.",
                _ => $" The slides of {string.Join(", ", resting.SkipLast(1))} and {resting[^1]} were the last moved, so they stay put this turn.",
            };
    }

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsValidBoard(before)) return null;
        if (from >= DealFrom) return "Mixed up the slides";
        if (IsSquare(to)) return $"Marble on {SquareName(to)}";
        if (!IsPush(to)) return null;
        var (slide, back) = PushOf(to);
        string way = slide < N ? back ? "left" : "right" : back ? "up" : "down";
        var gone = Enumerable.Range(0, N * N).Select(CellOf).Where(c => before.GetPiece(c) == PieceType.Pawn && after.GetPiece(c) != PieceType.Pawn).ToList();
        return $"{char.ToUpperInvariant(NameOf(slide)[0])}{NameOf(slide)[1..]} {way}" + (gone.Count == 0 ? "" : $", dropping {string.Join(" and ", gone.Select(SquareName))}");
    }

    // ── How the cells look ──────────────────────────────────────────

    public override int Columns(int size) => N;
    public override int Rows(int size) => 14;
    public override bool HidesInformation => true;
    public override bool IsSecret(int cell) => cell >= Holes && cell < Known;
    public override (string Glyph, bool Tinted) TurnIcon(Player side) => ("●", true);

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (IsSquare(cell))
        {
            var (a, d) = Look(count);
            string under = (a, d) switch { (1, 1) => "open", (0, 0) => "slides not seen", _ => $"across {Word(a)}, down {Word(d)}" };
            return $"{SquareName(cell)}, {(piece == PieceType.Pawn ? $"marble of player {(int)owner}" : "no marble")}, {under}";
        }
        if (cell >= LeftCells && cell < SlideCells && owner != Player.None) return $"Player {(int)owner} has {Counted.Of(count, "marble")} left";
        if (piece == PieceType.Rook) return $"The slide of {NameOf((cell / Size - 8) * N + cell % Size)}, position {count + 1} of 3";
        if (!IsPush(cell)) return "";
        var (slide, back) = PushOf(cell);
        return $"Push the slide of {NameOf(slide)} {(slide < N ? back ? "left" : "right" : back ? "up" : "down")}";

        static string Word(int seen) => seen switch { 1 => "a hole", 2 => "solid", _ => "not seen" };
    }

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (IsSquare(cell))
        {
            var (a, d) = Look(count);
            string under = $"{(a == 1 ? "·" : a == 2 ? "━" : "?")}{(d == 1 ? "·" : d == 2 ? "┃" : "?")}";
            return piece == PieceType.Pawn ? ($"● {under}", LookOf(owner)) : (count == 0 ? "" : (a, d) == (1, 1) ? "○" : under, "look-tile");
        }
        if (cell >= LeftCells && cell < SlideCells && owner != Player.None) return ($"{count}", LookOf(owner));
        if (piece == PieceType.Rook) return ($"{(cell / Size == 8 ? "↔" : "↕")}{count + 1}", "look-tile");
        if (!IsPush(cell)) return ("", "look-off");
        var (slide, back) = PushOf(cell);
        return (slide < N ? $"{slide + 1}{(back ? "←" : "→")}" : $"{(char)('A' + slide - N)}{(back ? "↑" : "↓")}", "look-tile");
    }
}
