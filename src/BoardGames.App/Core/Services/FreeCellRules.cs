using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// FreeCell, Paul Alfille's patience of 1978, for one player:
/// <list type="bullet">
/// <item>The whole pack is dealt face up into eight columns (seven cards in the first four, six in the
/// rest). Four free cells each hold one card; four foundations build up by suit from the ace.</item>
/// <item>A column's last card may go to a free cell, a foundation, or onto a card one higher of the other
/// colour. Any card may go into an empty column.</item>
/// <item>A run in sequence moves as a whole if there's room to move it a card at a time: up to
/// (empty free cells + 1) × 2^(empty columns), counting an empty column you're moving into as full.</item>
/// <item>A card no other card could still need goes home by itself: an ace or two, or a card both
/// foundations of the other colour are no more than one below.</item>
/// <item>Win with all 52 home. Lost when there's no move, or after 250 moves with no card going home.</item>
/// </list>
/// Deals are numbered as in the classic numbered FreeCell deals (the same generator), so deal 1 here is
/// everyone's deal 1. O never has a move, so every turn comes back to X.
/// <para>
/// Board cells: a 20×20 grid of which 8 columns show. Row 0 holds the free cells (columns 0–3) and the
/// foundations (4–7, one per suit, ♠ ♥ ♦ ♣); rows 1–19 are the columns of cards. Hidden column 9 keeps
/// the state. A card cell's count is the card (see <see cref="Card"/>) + 1. Before the deal the pack
/// lies face down on the first free cell.
/// </para>
/// </summary>
public sealed class FreeCellRules : IGameRules, IAiMoveProvider, IMoveNotation, IGameActions, IPhaseDescriber, IPatienceAssist
{
    public GameType Type => GameType.FreeCell;

    public const int Size = 20, Columns = 8, Depth = 19, FreeCells = 4;
    public const int PackCell = 0, FaceDown = KlondikeRules.FaceDown;
    public const int DealFrom = 100_000, MaxDeal = 99_999, ClassicDeals = 32_000;
    public const int QuietLimit = 250;

    private static readonly int DealCell = Cell(0, 9), QuietCell = Cell(1, 9);

    private readonly Random _random;

    public FreeCellRules() : this(new Random()) { }

    public FreeCellRules(Random random) => _random = random;

    // ── Geometry ────────────────────────────────────────────────────

    private static int Cell(int row, int col) => row * Size + col;
    public static int FreeCell(int i) => i;
    public static int Foundation(int suit) => 4 + suit;
    public static int Tableau(int col, int depth) => Cell(1 + depth, col);

    public static bool IsFreeCell(int cell) => cell is >= 0 and < FreeCells;
    public static bool IsFoundation(int cell) => cell is >= 4 and < 8;
    public static bool IsTableau(int cell) => cell >= Size && cell < Size * Size && cell % Size < Columns;
    public static int ColumnOf(int cell) => cell % Size;
    public static int DepthOf(int cell) => cell / Size - 1;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    // ── The deal ────────────────────────────────────────────────────

    public static bool IsDealt(Board board) => board.GetCount(DealCell) > 0;
    public static int DealNumber(Board board) => board.GetCount(DealCell);
    public static bool IsDeal(int from) => from > DealFrom && from <= DealFrom + MaxDeal;

    /// <summary>
    /// The classic numbered deal: a linear congruential generator seeded with the deal number picks the
    /// cards, dealt left to right across the eight columns. Returns them in dealing order.
    /// </summary>
    public static int[] Shuffle(int number)
    {
        uint seed = (uint)number;
        int Next() { seed = (seed * 214013 + 2531011) & 0x7fffffff; return (int)(seed >> 16); }
        // The generator's cards run ace to king, each in clubs, diamonds, hearts, spades: card = rank × 4 + suit.
        var t = new int[52];
        for (int i = 0; i < 52; i++) t[i] = 51 - i;
        for (int i = 0; i < 51; i++)
        {
            int j = 51 - Next() % (52 - i);
            (t[i], t[j]) = (t[j], t[i]);
        }
        int[] suitOf = [3, 2, 1, 0]; // C D H S → ♣ ♦ ♥ ♠ in Card's order (♠ ♥ ♦ ♣)
        return t.Select(c => Card.Of(suitOf[c % 4], c / 4 + 1)).ToArray();
    }

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        Plans.Clear();
        board.MakeMove(PackCell, Player.X, PieceType.Pawn);
        board.SetCount(PackCell, FaceDown + Card.Count);
    }

    private static void Deal(Board board, int number)
    {
        Clear(board, PackCell);
        var pack = Shuffle(number);
        for (int i = 0; i < pack.Length; i++) Put(board, Tableau(i % Columns, i / Columns), pack[i]);
        board.SetCount(DealCell, number);
    }

    // ── Reading and writing ─────────────────────────────────────────

    public static int CardAt(Board board, int cell)
    {
        if (board[cell] == Player.None) return -1;
        int n = board.GetCount(cell);
        return n is >= 1 and <= Card.Count ? n - 1 : -1;
    }

    private static void Put(Board board, int cell, int card)
    {
        board.MakeMove(cell, Player.X, PieceType.Pawn);
        board.SetCount(cell, card + 1);
    }

    private static void Clear(Board board, int cell)
    {
        board.UndoMove(cell);
        board.SetCount(cell, 0);
    }

    public int? HomeFor(Board board, int from) =>
        IsValidBoard(board) && CheckResult(board) == GameResult.InProgress && !IsFoundation(from)
            ? GetValidDestinations(board, from, Player.X).Where(IsFoundation).Cast<int?>().FirstOrDefault()
            : null;

    /// <summary>Once every column runs high to low from the bottom up, the lowest card of each suit is always on top somewhere: the deal is won.</summary>
    public bool CanFinish(Board board)
    {
        if (!IsValidBoard(board) || CheckResult(board) != GameResult.InProgress) return false;
        for (int col = 0; col < Columns; col++)
            for (int d = 1; d < Height(board, col); d++)
                if (Card.Rank(CardAt(board, Tableau(col, d))) > Card.Rank(CardAt(board, Tableau(col, d - 1)))) return false;
        return true;
    }

    public static int Height(Board board, int col)
    {
        int h = 0;
        while (h < Depth && board[Tableau(col, h)] != Player.None) h++;
        return h;
    }

    public static int FoundationRank(Board board, int suit) => CardAt(board, Foundation(suit)) is var c and >= 0 ? Card.Rank(c) : 0;

    private static int Home(Board board) => Enumerable.Range(0, 4).Sum(s => FoundationRank(board, s));

    // ── Moves ───────────────────────────────────────────────────────

    private static bool Builds(int card, int onto) => Card.Rank(card) == Card.Rank(onto) - 1 && Card.IsRed(card) != Card.IsRed(onto);

    /// <summary>How many cards may move at once: (empty free cells + 1) × 2^(empty columns), not counting the one moved into.</summary>
    public static int MaxRun(Board board, bool intoEmptyColumn)
    {
        int free = Enumerable.Range(0, FreeCells).Count(i => board[FreeCell(i)] == Player.None);
        int empty = Enumerable.Range(0, Columns).Count(c => board[Tableau(c, 0)] == Player.None) - (intoEmptyColumn ? 1 : 0);
        return (free + 1) << Math.Max(0, empty);
    }

    /// <summary>Whether the cards from <paramref name="cell"/> to its column's end are a run in sequence.</summary>
    private static bool IsRun(Board board, int cell)
    {
        int col = ColumnOf(cell), h = Height(board, col);
        for (int d = DepthOf(cell) + 1; d < h; d++)
            if (!Builds(CardAt(board, Tableau(col, d)), CardAt(board, Tableau(col, d - 1)))) return false;
        return true;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (player != Player.X || !IsValidBoard(board) || Won(board)) return [];
        if (!IsDealt(board)) return [-1];
        return Enumerable.Range(0, Size * Size).Where(c => GetValidDestinations(board, c, player).Count > 0).ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (player != Player.X || !IsValidBoard(board)) return [];
        if (!IsDealt(board)) return from == -1 || IsDeal(from) ? [PackCell] : [];
        if (from < 0 || from >= Size * Size || board[from] == Player.None) return [];
        int run;
        if (IsFreeCell(from)) run = 1;
        else if (IsTableau(from) && IsRun(board, from)) run = Height(board, ColumnOf(from)) - DepthOf(from);
        else return [];

        int card = CardAt(board, from);
        var targets = new List<int>();
        if (run == 1 && FoundationRank(board, Card.Suit(card)) == Card.Rank(card) - 1) targets.Add(Foundation(Card.Suit(card)));
        for (int col = 0; col < Columns; col++)
        {
            if (IsTableau(from) && col == ColumnOf(from)) continue;
            int h = Height(board, col);
            if (h == 0)
            {
                if (run <= MaxRun(board, intoEmptyColumn: true)) targets.Add(Tableau(col, 0));
            }
            else if (h + run <= Depth && Builds(card, CardAt(board, Tableau(col, h - 1))) && run <= MaxRun(board, false))
                targets.Add(Tableau(col, h - 1));
        }
        if (run == 1 && IsTableau(from))
            for (int i = 0; i < FreeCells; i++)
                if (board[FreeCell(i)] == Player.None) targets.Add(FreeCell(i));
        return targets;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!IsValidBoard(board)) throw new ArgumentException("Not a FreeCell board.", nameof(board));
        if (IsDeal(from))
        {
            if (IsDealt(board)) throw new InvalidOperationException("The cards are already dealt.");
            Deal(board, from - DealFrom);
            return;
        }
        if (!IsDealt(board)) throw new InvalidOperationException("Deal with an encoded deal move first.");
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That card can't go there.");

        int homeBefore = Home(board);
        var lifted = new List<int>();
        if (IsFreeCell(from)) { lifted.Add(CardAt(board, from)); Clear(board, from); }
        else
        {
            int col = ColumnOf(from), h = Height(board, col);
            for (int d = DepthOf(from); d < h; d++) { lifted.Add(CardAt(board, Tableau(col, d))); Clear(board, Tableau(col, d)); }
        }
        if (IsFoundation(to) || IsFreeCell(to)) Put(board, to, lifted[0]);
        else
        {
            int col = ColumnOf(to), landing = board[to] == Player.None ? 0 : DepthOf(to) + 1;
            for (int k = 0; k < lifted.Count; k++) Put(board, Tableau(col, landing + k), lifted[k]);
        }
        SendSafeCardsHome(board);
        board.SetCount(QuietCell, Home(board) > homeBefore ? 0 : board.GetCount(QuietCell) + 1);
    }

    /// <summary>A card no card still in play could need: an ace or two, or one whose other-colour foundations are at most one below it.</summary>
    private static bool Safe(int card, Func<int, int> foundation)
    {
        int rank = Card.Rank(card);
        if (foundation(Card.Suit(card)) != rank - 1) return false;
        if (rank <= 2) return true;
        int[] others = Card.IsRed(card) ? [0, 3] : [1, 2];
        return others.All(s => foundation(s) >= rank - 1);
    }

    private static void SendSafeCardsHome(Board board)
    {
        for (bool moved = true; moved;)
        {
            moved = false;
            foreach (int cell in Enumerable.Range(0, FreeCells).Select(FreeCell).Concat(Enumerable.Range(0, Columns).Select(c => Height(board, c) is var h and > 0 ? Tableau(c, h - 1) : -1)))
            {
                if (cell < 0 || board[cell] == Player.None) continue;
                int card = CardAt(board, cell);
                if (!Safe(card, s => FoundationRank(board, s))) continue;
                Clear(board, cell);
                Put(board, Foundation(Card.Suit(card)), card);
                moved = true;
                break;
            }
        }
    }

    // ── Result ──────────────────────────────────────────────────────

    private static bool Won(Board board) => Home(board) == Card.Count;

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || !IsDealt(board)) return GameResult.InProgress;
        if (Won(board)) return GameResult.XWins;
        if (board.GetCount(QuietCell) >= QuietLimit || GetAvailableMoves(board, Player.X).Count == 0) return GameResult.OWins;
        return GameResult.InProgress;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        int score = -Solver.FromBoard(board).Estimate();
        return maximizer == Player.X ? score : -score;
    }

    // ── The computer ────────────────────────────────────────────────

    /// <summary>Solutions found so far: a position (as <see cref="Solver.State.Key"/>) to the move that leads on from it.</summary>
    private readonly ConcurrentDictionary<string, (int From, int To)> Plans = new();

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board) || player != Player.X) return null;
        if (!IsDealt(board)) return Encode(DealFrom + _random.Next(1, ClassicDeals + 1), PackCell);
        if (CheckResult(board) != GameResult.InProgress) return null;

        var state = Solver.FromBoard(board);
        if (difficulty != Difficulty.Easy && Plans.TryGetValue(state.Key, out var planned) && GetValidDestinations(board, planned.From, player).Contains(planned.To))
            return Encode(planned.From, planned.To);

        if (difficulty == Difficulty.Easy)
        {
            // A beginner: a card home if one can go, otherwise the move that looks best at a glance, with some chance.
            var moves = state.Moves().Select(m => (Move: m, Score: -state.After(m).Estimate() + _random.Next(12))).ToList();
            if (moves.Count == 0) return null;
            var pick = moves.MaxBy(m => m.Score).Move;
            var (f, t) = state.ToCells(pick);
            return Encode(f, t);
        }

        var (path, solved) = Solver.Search(state, difficulty == Difficulty.Hard ? 80_000 : 20_000);
        if (path.Count == 0)
        {
            // Nothing looked better: any move at all, so the game goes on to its end.
            if (state.Moves().FirstOrDefault() is var any && any == default) return null;
            var (af, at) = state.ToCells(any);
            return Encode(af, at);
        }
        if (solved)
        {
            if (Plans.Count > 20_000) Plans.Clear();
            var s = state;
            foreach (var m in path) { Plans[s.Key] = s.ToCells(m); s = s.After(m); }
        }
        var (from, to) = state.ToCells(path[0]);
        return Encode(from, to);
    }

    private static int Encode(int from, int to) => (from + 1) * 10000 + to;

    /// <summary>
    /// A compact FreeCell position for searching: the columns, the free cells and the foundations, with
    /// the same moves and the same cards going home by themselves as the rules.
    /// </summary>
    internal static class Solver
    {
        internal readonly record struct Move(int From, int Count, int To); // From/To: 0–3 free cells, 4–7 foundations, 8–15 columns

        internal sealed class State
        {
            public readonly int[][] Cols;
            public readonly int[] Free;
            public readonly int[] Found;
            private string? _key;

            public State(int[][] cols, int[] free, int[] found) { Cols = cols; Free = free; Found = found; }

            public string Key => _key ??= BuildKey(sorted: false);
            /// <summary>The same position whichever free cell or column each card is in.</summary>
            public string Shape => BuildKey(sorted: true);

            private string BuildKey(bool sorted)
            {
                var sb = new StringBuilder(80);
                IEnumerable<int> free = sorted ? Free.OrderBy(c => c) : Free;
                foreach (int c in free) sb.Append((char)(c + 66));
                sb.Append('|');
                foreach (int f in Found) sb.Append((char)(f + 65));
                IEnumerable<string> cols = Cols.Select(col => new string(col.Select(c => (char)(c + 66)).ToArray()));
                if (sorted) cols = cols.OrderBy(x => x, StringComparer.Ordinal);
                foreach (var col in cols) { sb.Append('|'); sb.Append(col); }
                return sb.ToString();
            }

            private int EmptyFree => Free.Count(c => c < 0);
            private int EmptyCols => Cols.Count(c => c.Length == 0);
            private int MaxRun(bool intoEmpty) => (EmptyFree + 1) << Math.Max(0, EmptyCols - (intoEmpty ? 1 : 0));

            public IEnumerable<Move> Moves()
            {
                // From the free cells.
                for (int i = 0; i < FreeCells; i++)
                {
                    int card = Free[i];
                    if (card < 0) continue;
                    if (Found[Card.Suit(card)] == Card.Rank(card) - 1) yield return new(i, 1, 4 + Card.Suit(card));
                    bool emptyDone = false;
                    for (int c = 0; c < Columns; c++)
                    {
                        var col = Cols[c];
                        if (col.Length == 0) { if (!emptyDone) { emptyDone = true; yield return new(i, 1, 8 + c); } }
                        else if (Builds(card, col[^1])) yield return new(i, 1, 8 + c);
                    }
                }
                // From the columns: a card home, runs onto other columns, the last card to a free cell.
                int firstEmptyFree = Array.IndexOf(Free, -1);
                for (int c = 0; c < Columns; c++)
                {
                    var col = Cols[c];
                    if (col.Length == 0) continue;
                    int top = col[^1];
                    if (Found[Card.Suit(top)] == Card.Rank(top) - 1) yield return new(8 + c, 1, 4 + Card.Suit(top));
                    int runLen = 1;
                    while (runLen < col.Length && Builds(col[^runLen], col[^(runLen + 1)])) runLen++;
                    bool emptyDone = false;
                    for (int t = 0; t < Columns; t++)
                    {
                        if (t == c) continue;
                        var target = Cols[t];
                        if (target.Length == 0)
                        {
                            if (emptyDone) continue;
                            emptyDone = true;
                            int max = Math.Min(runLen, MaxRun(true));
                            // Moving a whole column into an empty one gains nothing.
                            for (int n = max; n >= 1; n--) if (n < col.Length) yield return new(8 + c, n, 8 + t);
                        }
                        else
                        {
                            int need = Card.Rank(target[^1]) - 1;
                            for (int n = 1; n <= runLen; n++)
                                if (Card.Rank(col[^n]) == need && Builds(col[^n], target[^1]) && n <= MaxRun(false) && target.Length + n <= Depth)
                                    yield return new(8 + c, n, 8 + t);
                        }
                    }
                    if (firstEmptyFree >= 0) yield return new(8 + c, 1, firstEmptyFree);
                }
            }

            public State After(Move m)
            {
                var cols = (int[][])Cols.Clone();
                var free = (int[])Free.Clone();
                var found = (int[])Found.Clone();
                int[] lifted;
                if (m.From < 4) { lifted = [free[m.From]]; free[m.From] = -1; }
                else
                {
                    var col = cols[m.From - 8];
                    lifted = col[^m.Count..];
                    cols[m.From - 8] = col[..^m.Count];
                }
                if (m.To < 4) free[m.To] = lifted[0];
                else if (m.To < 8) found[m.To - 4] = Card.Rank(lifted[0]);
                else cols[m.To - 8] = [.. cols[m.To - 8], .. lifted];
                // Safe cards home, in the rules' order: free cells, then columns, from the left.
                for (bool moved = true; moved;)
                {
                    moved = false;
                    for (int i = 0; i < FreeCells && !moved; i++)
                        if (free[i] >= 0 && Safe(free[i], s => found[s])) { found[Card.Suit(free[i])]++; free[i] = -1; moved = true; }
                    for (int c = 0; c < Columns && !moved; c++)
                        if (cols[c].Length > 0 && Safe(cols[c][^1], s => found[s])) { found[Card.Suit(cols[c][^1])]++; cols[c] = cols[c][..^1]; moved = true; }
                }
                return new State(cols, free, found);
            }

            /// <summary>The move as the board's (from, to) cells.</summary>
            public (int From, int To) ToCells(Move m)
            {
                int from = m.From < 4 ? FreeCell(m.From) : Tableau(m.From - 8, Cols[m.From - 8].Length - m.Count);
                int to = m.To < 4 ? FreeCell(m.To) : m.To < 8 ? Foundation(m.To - 4)
                    : Cols[m.To - 8].Length == 0 ? Tableau(m.To - 8, 0) : Tableau(m.To - 8, Cols[m.To - 8].Length - 1);
                return (from, to);
            }

            public bool Solved => Found.Sum() == Card.Count;

            /// <summary>How far from solved it looks (lower is better).</summary>
            public int Estimate()
            {
                int home = Found.Sum();
                int score = (Card.Count - home) * 4;
                foreach (var col in Cols)
                {
                    // Cards stacked out of order, and cards sitting on top of the next card a foundation wants.
                    for (int i = 1; i < col.Length; i++) if (!Builds(col[i], col[i - 1])) score += 2;
                    for (int i = 0; i < col.Length; i++)
                        if (Found[Card.Suit(col[i])] == Card.Rank(col[i]) - 1) score += (col.Length - 1 - i) * 3;
                }
                score += Free.Count(c => c >= 0) * 2;
                score -= EmptyCols * 3;
                return score;
            }
        }

        public static State FromBoard(Board board)
        {
            var cols = Enumerable.Range(0, Columns).Select(c => Enumerable.Range(0, Height(board, c)).Select(d => CardAt(board, Tableau(c, d))).ToArray()).ToArray();
            var free = Enumerable.Range(0, FreeCells).Select(i => CardAt(board, FreeCell(i))).ToArray();
            var found = Enumerable.Range(0, 4).Select(s => FoundationRank(board, s)).ToArray();
            return new State(cols, free, found);
        }

        /// <summary>
        /// Best-first search for a solution within <paramref name="budget"/> positions. Returns the moves to
        /// it, or, if none was found, to the most promising position reached; and whether it's solved.
        /// </summary>
        public static (List<Move> Path, bool Solved) Search(State start, int budget)
        {
            var parents = new Dictionary<string, (string? Parent, Move Move)>();
            var queue = new PriorityQueue<(State State, int Depth), int>();
            var seen = new HashSet<string> { start.Shape };
            parents[start.Key] = (null, default);
            queue.Enqueue((start, 0), start.Estimate());
            State best = start;
            int bestScore = start.Estimate();
            for (int n = 0; n < budget && queue.TryDequeue(out var item, out _); n++)
            {
                var (state, depth) = item;
                if (state.Solved) return (PathTo(parents, state.Key), true);
                foreach (var m in state.Moves())
                {
                    var next = state.After(m);
                    if (!seen.Add(next.Shape)) continue;
                    parents[next.Key] = (state.Key, m);
                    int estimate = next.Estimate();
                    if (estimate < bestScore || next.Solved) { best = next; bestScore = next.Solved ? int.MinValue : estimate; }
                    if (next.Solved) return (PathTo(parents, next.Key), true);
                    queue.Enqueue((next, depth + 1), estimate + depth / 4);
                }
            }
            return (PathTo(parents, best.Key), false);
        }

        private static List<Move> PathTo(Dictionary<string, (string? Parent, Move Move)> parents, string key)
        {
            var path = new List<Move>();
            while (parents.TryGetValue(key, out var p) && p.Parent is { } parent) { path.Add(p.Move); key = parent; }
            path.Reverse();
            return path;
        }
    }

    // ── Words ───────────────────────────────────────────────────────

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (IsDeal(from)) return $"Deal #{from - DealFrom}";
        if (!IsValidBoard(before) || from < 0) return null;
        int card = CardAt(before, from);
        if (card < 0) return null;
        int run = IsTableau(from) ? Height(before, ColumnOf(from)) - DepthOf(from) : 1;
        string what = run > 1 ? $"{Card.Name(card)} and {run - 1} more" : Card.Name(card);
        string text = IsFoundation(to) ? $"{what} home"
            : IsFreeCell(to) ? $"{what} to a free cell"
            : before[to] == Player.None ? $"{what} to column {ColumnOf(to) + 1}"
            : $"{what} on {Card.Name(CardAt(before, to))}";
        int auto = Home(after) - Home(before) - (IsFoundation(to) ? 1 : 0);
        return auto > 0 ? $"{text} ({auto} more home)" : text;
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!IsValidBoard(board) || player != Player.X || IsDealt(board)) return [];
        return [new GameAction("🃏 Deal", DealFrom + _random.Next(1, ClassicDeals + 1), PackCell, Primary: true, Cell: PackCell)];
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board)) return null;
        if (!IsDealt(board)) return "Shuffle and deal the cards to begin.";
        if (CheckResult(board) != GameResult.InProgress) return null;
        return $"Deal #{DealNumber(board)} · {Home(board)} of 52 cards home · move up to {Counted.Of(MaxRun(board, false), "card")} at once";
    }
}
