using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Muddle, a game of making and tidying a mess for two, in the family of Entropy (Eric Solomon, 1977), under its
/// own name. The Muddler puts the next counter from the bag on any empty square. The Tidier may then slide one
/// counter in a straight line. When the board is full the Tidier scores the length of every run in a row or column
/// whose colours read the same both ways. Then they swap, and the higher score wins.
/// <para>
/// Variant 0 is 7×7 with seven colours, variant 1 is 5×5 with five. The 13×13 grid holds the squares in its top left
/// corner (count = colour, from 1), how many of each colour are left in row 7, the counter in hand, the round, the
/// scores and what the board is worth in row 8, and the bag in order from row 9, which is never sent to the browser
/// and never read by the computer.
/// </para>
/// </summary>
public sealed class MuddleRules(Random random) : TableGame(random)
{
    public MuddleRules() : this(new Random()) { }

    public const int Size = 13, Most = 7;
    public const int LeftCells = 7 * Size, HandCell = 8 * Size, RoundCell = HandCell + 1, XScoreCell = HandCell + 2, OScoreCell = HandCell + 3,
        WorthCell = HandCell + 4, WaitCell = HandCell + 5, DrawnCell = HandCell + 6, BagCells = 9 * Size, BagSize = Most * Most;
    /// <summary>Encoded "from" of a pass, and of the second round: + a seed for its bag.</summary>
    public const int PassFrom = 2000, SecondFrom = 10_000; // stays below DealFrom, so that Encode fits an int
    private const int OutOfPlay = 100;

    public static readonly string[] Variants = ["7×7, seven colours", "5×5, five colours"];
    private static readonly string[] Colours = ["Red", "Orange", "Yellow", "Green", "Blue", "Purple", "White"];
    private static readonly string[] Symbols = ["●", "▲", "★", "◆", "■", "✚", "○"];

    public override GameType Type => GameType.Muddle;
    protected override int GridSize => Size;
    protected override int MostPlayers => 2;
    protected override string DealLabel => "Shuffle the bag";

    // ── The board ───────────────────────────────────────────────────

    /// <summary>Squares a side, which is also how many colours there are and how many counters of each.</summary>
    public static int Across(Board board) => board.Variant == 1 ? 5 : Most;
    public static int CellAt(int row, int col) => row * Size + col;
    private static bool IsSquare(int cell) => cell >= 0 && cell < Most * Size && cell % Size < Most;
    private static bool Waiting(Board board) => board.GetCount(WaitCell) == 1;
    private static Player Muddler(Board board) => board.GetCount(RoundCell) == 2 ? Player.O : Player.X;
    private static Player Tidier(Board board) => Muddler(board) == Player.X ? Player.O : Player.X;

    protected override void LayOut(Board board)
    {
        int n = Across(board);
        for (int r = 0; r < Most; r++)
            for (int c = 0; c < Most; c++)
                if (r >= n || c >= n) board.SetCount(CellAt(r, c), OutOfPlay);
        for (int k = 0; k < n; k++) Set(board, LeftCells + k, Player.None, PieceType.Mark, n);
        Set(board, HandCell, Player.None, PieceType.Mark, 0);
        Set(board, RoundCell, Player.None, PieceType.Mark, 1);
        Set(board, XScoreCell, Player.X, PieceType.Mark, 0);
        Set(board, OScoreCell, Player.O, PieceType.Mark, 0);
        Set(board, WorthCell, Player.None, PieceType.Mark, 0);
    }

    protected override void Deal(Board board, Random rng) => StartRound(board, 1, rng);

    private static void StartRound(Board board, int round, Random rng)
    {
        int n = Across(board);
        for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++) Set(board, CellAt(r, c), Player.None, PieceType.None, 0);
        var order = Shuffled(n * n, rng);
        for (int k = 0; k < order.Length; k++) board.SetCount(BagCells + k, order[k] % n + 1);
        for (int k = 0; k < n; k++) board.SetCount(LeftCells + k, n);
        board.SetCount(RoundCell, round);
        board.SetCount(WaitCell, 0);
        board.SetCount(WorthCell, 0);
        board.SetCount(DrawnCell, 0);
        NextCounter(board);
    }

    /// <summary>The Muddler's turn: the next counter comes out of the bag, for both to see.</summary>
    private static void NextCounter(Board board)
    {
        int drawn = board.GetCount(DrawnCell), colour = board.GetCount(BagCells + drawn);
        board.SetCount(DrawnCell, drawn + 1);
        board.SetCount(HandCell, colour);
        board.SetCount(LeftCells + colour - 1, board.GetCount(LeftCells + colour - 1) - 1);
        SetTurn(board, Muddler(board));
    }

    // ── Moves ───────────────────────────────────────────────────────

    protected override void AddMoves(Board board, Player player, List<(int From, int To)> into)
    {
        if (Waiting(board)) return;
        var squares = Squares.Of(board);
        if (player == Muddler(board)) into.AddRange(squares.Empty().Select(s => (-1, squares.Cell(s))));
        else into.AddRange(squares.Slides().Select(m => (squares.Cell(m.From), squares.Cell(m.To))));
    }

    protected override IEnumerable<GameAction> Buttons(Board board, Player player) =>
        Waiting(board) ? [new GameAction("Start round two", SecondFrom + Random.Next(Seeds), TurnCellOf(board), Primary: true)]
        : player == Tidier(board) ? [new GameAction("Pass", PassFrom, TurnCellOf(board))]
        : [];

    protected override bool AllowsHidden(Board board, Player player, int from, int to) =>
        Waiting(board) && from >= SecondFrom && from < SecondFrom + Seeds && to == TurnCellOf(board);

    protected override void Play(Board board, int from, int to, Player player)
    {
        if (Waiting(board)) { StartRound(board, 2, new Random(from - SecondFrom)); return; }
        if (from == PassFrom) { NextCounter(board); return; }
        if (from >= 0)
        {
            var (owner, colour) = (board[from], board.GetCount(from));
            Set(board, from, Player.None, PieceType.None, 0);
            Set(board, to, owner, PieceType.Pawn, colour);
            board.SetCount(WorthCell, WorthOf(board));
            NextCounter(board);
            return;
        }
        Set(board, to, player, PieceType.Pawn, board.GetCount(HandCell));
        board.SetCount(HandCell, 0);
        board.SetCount(WorthCell, WorthOf(board));
        SetTurn(board, Tidier(board));
        int n = Across(board);
        if (board.GetCount(DrawnCell) == n * n) EndRound(board);
    }

    private static void EndRound(Board board)
    {
        board.SetCount(Tidier(board) == Player.X ? XScoreCell : OScoreCell, board.GetCount(WorthCell));
        if (board.GetCount(RoundCell) == 2) { Finish(board); return; }
        // The Tidier of round one is the next Muddler: both can look at the full board until they go on.
        board.SetCount(WaitCell, 1);
    }

    // ── Scoring ─────────────────────────────────────────────────────

    public override int ScoreOf(Board board, Player player) => board.GetCount(player == Player.X ? XScoreCell : OScoreCell);

    /// <summary>What the board scores for the Tidier as it stands.</summary>
    public static int WorthOf(Board board) => Squares.Of(board).Worth();

    /// <summary>What one line scores: the length of each run of two or more that reads the same both ways. 0 is an empty square.</summary>
    public static int ScoreLine(ReadOnlySpan<int> line)
    {
        int score = 0;
        // Each run grows from its middle: a counter, or the gap between two.
        for (int middle = 0; middle < 2 * line.Length - 1; middle++)
            for (int a = middle / 2, b = (middle + 1) / 2; a >= 0 && b < line.Length && line[a] != 0 && line[a] == line[b]; a--, b++)
                if (b > a) score += b - a + 1;
        return score;
    }

    // ── The computer ────────────────────────────────────────────────

    /// <summary>The squares alone, as colours in an array: what the computer thinks with.</summary>
    private readonly struct Squares(int n, int[] at)
    {
        private static readonly short[] Known = new short[1 << (3 * Most)]; // a line's score + 1, by its colours, once worked out

        public int[] At { get; } = at;

        public static Squares Of(Board board)
        {
            int n = Across(board);
            var at = new int[n * n];
            for (int i = 0; i < at.Length; i++) at[i] = board.GetCount(CellAt(i / n, i % n));
            return new(n, at);
        }

        public int Cell(int square) => CellAt(square / n, square % n);

        private int Line(int start, int step)
        {
            int key = 0;
            for (int k = 0; k < n; k++) key = key << 3 | At[start + k * step];
            int known = Known[key];
            if (known > 0) return known - 1;
            Span<int> line = stackalloc int[n];
            for (int k = 0; k < n; k++) line[k] = At[start + k * step];
            int score = ScoreLine(line);
            Known[key] = (short)(score + 1);
            return score;
        }

        private int Row(int r) => Line(r * n, 1);
        private int Column(int c) => Line(c, n);

        public int Worth()
        {
            int sum = 0;
            for (int k = 0; k < n; k++) sum += Row(k) + Column(k);
            return sum;
        }

        public List<int> Empty()
        {
            var list = new List<int>();
            for (int i = 0; i < At.Length; i++) if (At[i] == 0) list.Add(i);
            return list;
        }

        public List<(int From, int To)> Slides()
        {
            var list = new List<(int From, int To)>();
            for (int from = 0; from < At.Length; from++)
            {
                if (At[from] == 0) continue;
                int r = from / n, c = from % n;
                for (int k = c - 1; k >= 0 && At[r * n + k] == 0; k--) list.Add((from, r * n + k));
                for (int k = c + 1; k < n && At[r * n + k] == 0; k++) list.Add((from, r * n + k));
                for (int k = r - 1; k >= 0 && At[k * n + c] == 0; k--) list.Add((from, k * n + c));
                for (int k = r + 1; k < n && At[k * n + c] == 0; k++) list.Add((from, k * n + c));
            }
            return list;
        }

        /// <summary>How much a slide adds to what the board is worth.</summary>
        public int Gain(int from, int to)
        {
            int before = Touched(from, to);
            Move(from, to);
            int after = Touched(from, to);
            Move(to, from);
            return after - before;
        }

        public void Move(int from, int to) => (At[from], At[to]) = (0, At[from]);

        private int Touched(int a, int b) => a / n == b / n
            ? Row(a / n) + Column(a % n) + Column(b % n)
            : Column(a % n) + Row(a / n) + Row(b / n);

        /// <summary>What the board is worth after the Tidier's best answer, a pass included.</summary>
        public int AfterBestSlide()
        {
            int best = 0;
            foreach (var (from, to) in Slides()) best = Math.Max(best, Gain(from, to));
            return Worth() + best;
        }

        /// <summary>The least the Muddler can leave the Tidier with by placing a counter of this colour.</summary>
        public int AfterBestPlace(int colour)
        {
            var empty = Empty();
            int least = int.MaxValue;
            foreach (int s in empty)
            {
                At[s] = colour;
                least = Math.Min(least, empty.Count == 1 ? Worth() : AfterBestSlide());
                At[s] = 0;
            }
            return least;
        }

        /// <summary>The same, averaged over the colours that may come next.</summary>
        public double Expected(int[] left)
        {
            int total = left.Sum();
            if (total == 0) return Worth();
            double sum = 0;
            for (int k = 0; k < left.Length; k++) if (left[k] > 0) sum += left[k] * (double)AfterBestPlace(k + 1);
            return sum / total;
        }
    }

    protected override int Choose(Board board, Player player, Difficulty difficulty)
    {
        if (Waiting(board)) return Encode(SecondFrom + Random.Next(Seeds), TurnCellOf(board));
        var squares = Squares.Of(board);
        // Only what both players can see: the squares, the counter in hand and the colours left. Never the bag.
        var left = Enumerable.Range(0, Across(board)).Select(k => board.GetCount(LeftCells + k)).ToArray();
        return player == Muddler(board) ? ChoosePlace(squares, board.GetCount(HandCell), left, difficulty) : ChooseSlide(squares, left, difficulty, TurnCellOf(board));
    }

    /// <summary>How many of the best-looking moves Hard thinks further about.</summary>
    private const int Shortlist = 6;

    private int ChoosePlace(Squares squares, int colour, int[] left, Difficulty difficulty)
    {
        var empty = squares.Empty();
        if (difficulty == Difficulty.Easy) return Encode(-1, squares.Cell(empty[Random.Next(empty.Count)]));
        var ranked = empty.Select(s =>
        {
            squares.At[s] = colour;
            int value = empty.Count == 1 ? squares.Worth() : squares.AfterBestSlide();
            squares.At[s] = 0;
            return (Square: s, Value: value, Tie: Random.Next());
        }).OrderBy(x => x.Value).ThenBy(x => x.Tie).ToList();
        int chosen = ranked[0].Square;
        if (difficulty == Difficulty.Hard && empty.Count > 1)
            chosen = ranked.Take(Shortlist).MinBy(x =>
            {
                squares.At[x.Square] = colour;
                var (from, to) = BestSlide(squares);
                if (from >= 0) squares.Move(from, to);
                double value = squares.Expected(left);
                if (from >= 0) squares.Move(to, from);
                squares.At[x.Square] = 0;
                return value;
            }).Square;
        return Encode(-1, squares.Cell(chosen));
    }

    private static (int From, int To) BestSlide(Squares squares)
    {
        var best = (From: -1, To: -1);
        int most = 0;
        foreach (var (from, to) in squares.Slides())
            if (squares.Gain(from, to) is var gain && gain > most) (most, best) = (gain, (from, to));
        return best;
    }

    private int ChooseSlide(Squares squares, int[] left, Difficulty difficulty, int turnCell)
    {
        int Code(int from, int to) => from < 0 ? Encode(PassFrom, turnCell) : Encode(squares.Cell(from), squares.Cell(to));
        var moves = squares.Slides();
        moves.Add((-1, -1));
        if (difficulty == Difficulty.Easy && Random.Next(3) != 0)
        {
            var (from, to) = moves[Random.Next(moves.Count)];
            return Code(from, to);
        }
        var ranked = moves.Select(m => (m.From, m.To, Gain: m.From < 0 ? 0 : squares.Gain(m.From, m.To), Tie: Random.Next()))
            .OrderByDescending(x => x.Gain).ThenBy(x => x.Tie).ToList();
        var best = ranked[0];
        if (difficulty == Difficulty.Hard)
            best = ranked.Take(Shortlist).MaxBy(x =>
            {
                if (x.From >= 0) squares.Move(x.From, x.To);
                double value = squares.Expected(left);
                if (x.From >= 0) squares.Move(x.To, x.From);
                return value;
            });
        return Code(best.From, best.To);
    }

    // ── Words ───────────────────────────────────────────────────────

    protected override string? Hint(Board board, Player player, Func<Player, string> name)
    {
        if (Waiting(board)) return $"The board is full: {board.GetCount(WorthCell)} for {name(Tidier(board))}. Now swap jobs and start round two.";
        return player == Muddler(board)
            ? $"Muddler: put the {Colours[board.GetCount(HandCell) - 1].ToLowerInvariant()} counter on any empty square."
            : "Tidier: slide one counter in a straight line, or pass.";
    }

    private static string Square(Board board, int cell) => $"{(char)('a' + cell % Size)}{Across(board) - cell / Size}";

    public override string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (!IsSquare(to)) return from == PassFrom ? "Pass" : from >= SecondFrom ? "Round two" : "Shuffled the bag";
        int colour = after.GetCount(to);
        string word = colour is >= 1 and <= Most ? Colours[colour - 1] : "Counter";
        return from < 0 ? $"{word} {Square(after, to)}" : $"{word} {Square(after, from)}–{Square(after, to)}";
    }

    // ── Looks ───────────────────────────────────────────────────────

    public override int Columns(int size) => Most;
    public override int Rows(int size) => 9;
    public override bool IsSecret(int cell) => cell >= BagCells && cell < BagCells + BagSize;

    public override string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible) => cell switch
    {
        _ when IsSquare(cell) => count == OutOfPlay ? "Not in play" : piece == PieceType.Pawn && count is >= 1 and <= Most ? $"{Colours[count - 1]} counter" : "Empty square",
        >= LeftCells and < LeftCells + Most when piece == PieceType.Mark => $"{Colours[cell - LeftCells]}: {count} left in the bag",
        HandCell => count is >= 1 and <= Most ? $"Next counter: {Colours[count - 1].ToLowerInvariant()}" : "No counter waiting",
        RoundCell => $"Round {count} of 2",
        XScoreCell or OScoreCell => $"{(cell == XScoreCell ? "First" : "Second")} player's score as Tidier: {count}",
        WorthCell => $"The board is worth {count} now",
        _ => "",
    };

    public override (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible) => cell switch
    {
        _ when IsSquare(cell) => count == OutOfPlay ? ("·", "look-off") : piece == PieceType.Pawn && count is >= 1 and <= Most ? (Symbols[count - 1], $"muddle-{count}") : ("", ""),
        >= LeftCells and < LeftCells + Most when piece == PieceType.Mark => ($"{Symbols[cell - LeftCells]}{count}", "look-note"),
        HandCell => count is >= 1 and <= Most ? (Symbols[count - 1], $"muddle-{count}") : ("", ""),
        RoundCell => ($"{count}/2", "look-note"),
        XScoreCell or OScoreCell => ($"{count}", LookOf(owner)),
        WorthCell => ($"{count}", "look-tile"),
        _ => ("", ""),
    };
}
