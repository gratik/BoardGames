using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Spider, the two-pack patience, for one player:
/// <list type="bullet">
/// <item>104 cards: two packs, or, for the easier levels, eight runs of one suit (spades) or of two (spades
/// and hearts). 54 are dealt into ten columns (six in the first four, five in the rest), only the last
/// card of each face up; the other 50 wait in the stock.</item>
/// <item>A card goes on one rank higher, of any suit, or into an empty column. A run in one suit moves
/// as a whole, however long. A face-down card left at a column's end turns over.</item>
/// <item>Clicking the stock deals one card face up onto every column, but only when no column is empty.</item>
/// <item>A run from king down to ace in one suit leaves the table by itself. Win with all eight gone.
/// Lost when there's no move left, or after 200 moves without progress (a card turned over, a run
/// cleared, or a deal from the stock).</item>
/// </list>
/// O never has a move, so every turn comes back to X.
/// <para>
/// Board cells: a 30×30 grid of which 10 columns show. Row 0 holds the stock (column 0) and the eight
/// cleared runs (columns 2–9, each shown as its king); rows 1–29 are the columns of cards. The stock's
/// cards wait in hidden columns 20–21 and the state in column 25. A card cell's count is the card
/// (see <see cref="Card"/>) + 1, plus <see cref="FaceDown"/> when face down.
/// </para>
/// </summary>
public sealed class SpiderRules : IGameRules, IAiMoveProvider, IMoveNotation, IGameActions, IPhaseDescriber
{
    public GameType Type => GameType.Spider;

    public const int Size = 30, Columns = 10, Depth = 29, Cards = 104, Runs = 8;
    public const int StockCell = 0, FaceDown = KlondikeRules.FaceDown;
    public const int DealFrom = 100_000, MaxDeal = 99_999;
    public const int QuietLimit = 200;

    public static readonly string[] Variants = ["One suit", "Two suits", "Four suits"];

    /// <summary>Where a deal from the stock goes: the stock's neighbour on the top row, an empty place.</summary>
    public const int DealRowCell = 1;

    private const int StateCol = 25, StockSlots = 25;
    private static readonly int DealCell = Cell(0, StateCol), QuietCell = Cell(1, StateCol);

    private readonly Random _random;

    public SpiderRules() : this(new Random()) { }

    public SpiderRules(Random random) => _random = random;

    // ── Geometry ────────────────────────────────────────────────────

    private static int Cell(int row, int col) => row * Size + col;
    public static int Cleared(int k) => 2 + k;
    public static int Tableau(int col, int depth) => Cell(1 + depth, col);
    private static int StockSlot(int k) => Cell(1 + k % StockSlots, 20 + k / StockSlots);

    public static bool IsCleared(int cell) => cell is >= 2 and < 2 + Runs;
    public static bool IsTableau(int cell) => cell >= Size && cell < Size * Size && cell % Size < Columns;
    public static int ColumnOf(int cell) => cell % Size;
    public static int DepthOf(int cell) => cell / Size - 1;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    /// <summary>The suits in play: 1, 2 or 4 (the variant).</summary>
    public static int SuitCount(Board board) => board.Variant switch { 1 => 2, 2 => 4, _ => 1 };

    // ── The deal ────────────────────────────────────────────────────

    public static bool IsDealt(Board board) => board.GetCount(DealCell) > 0;
    public static int DealNumber(Board board) => board.GetCount(DealCell);
    public static bool IsDeal(int from) => from > DealFrom && from <= DealFrom + MaxDeal;

    /// <summary>The 104 cards of deal <paramref name="number"/> with <paramref name="suits"/> suits, in dealing order.</summary>
    public static int[] Shuffle(int number, int suits)
    {
        int[] suitList = suits switch { 1 => [0], 2 => [0, 1], _ => [0, 1, 2, 3] };
        var pack = Enumerable.Range(0, Cards).Select(k => Card.Of(suitList[k / 13 % suitList.Length], k % 13 + 1)).ToArray();
        uint seed = (uint)number * 2654435761u ^ (uint)suits;
        int Next() { seed = seed * 1664525 + 1013904223; return (int)(seed >> 8); }
        for (int i = pack.Length - 1; i > 0; i--)
        {
            int j = Next() % (i + 1);
            (pack[i], pack[j]) = (pack[j], pack[i]);
        }
        return pack;
    }

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        Seen.Clear();
        Plans.Clear();
        board.MakeMove(StockCell, Player.X, PieceType.Pawn);
        board.SetCount(StockCell, FaceDown + Cards);
    }

    private static void Deal(Board board, int number)
    {
        var pack = Shuffle(number, SuitCount(board));
        int k = 0;
        for (int round = 0; round < 6; round++)
            for (int col = 0; col < Columns; col++)
            {
                if (round == 5 && col >= 4) continue;
                bool last = round == 5 || (round == 4 && col >= 4);
                Put(board, Tableau(col, round), pack[k++], faceDown: !last);
            }
        int stock = Cards - k;
        for (int s = 0; s < stock; s++) Put(board, StockSlot(s), pack[k + s], faceDown: true);
        board.SetCount(StockCell, FaceDown + stock);
        board.SetCount(DealCell, number);
    }

    // ── Reading and writing ─────────────────────────────────────────

    /// <summary>The card in a cell (face up or down), or -1.</summary>
    public static int CardAt(Board board, int cell)
    {
        if (board[cell] == Player.None) return -1;
        int n = board.GetCount(cell) % FaceDown;
        return n is >= 1 and <= Card.Count ? n - 1 : -1;
    }

    public static bool IsFaceDown(Board board, int cell) => board[cell] != Player.None && board.GetCount(cell) >= FaceDown;

    private static void Put(Board board, int cell, int card, bool faceDown = false)
    {
        board.MakeMove(cell, Player.X, PieceType.Pawn);
        board.SetCount(cell, card + 1 + (faceDown ? FaceDown : 0));
    }

    private static void Clear(Board board, int cell)
    {
        board.UndoMove(cell);
        board.SetCount(cell, 0);
    }

    public static int Height(Board board, int col)
    {
        int h = 0;
        while (h < Depth && board[Tableau(col, h)] != Player.None) h++;
        return h;
    }

    public static int StockCount(Board board) => IsDealt(board) ? Math.Max(0, board.GetCount(StockCell) - FaceDown) : 0;
    public static int ClearedCount(Board board) => Enumerable.Range(0, Runs).Count(k => board[Cleared(k)] != Player.None);

    // ── Moves ───────────────────────────────────────────────────────

    /// <summary>Whether the cards from <paramref name="cell"/> to its column's end are face up and a run in one suit.</summary>
    private static bool IsRun(Board board, int cell)
    {
        if (IsFaceDown(board, cell)) return false;
        int col = ColumnOf(cell), h = Height(board, col);
        for (int d = DepthOf(cell) + 1; d < h; d++)
        {
            int card = CardAt(board, Tableau(col, d)), above = CardAt(board, Tableau(col, d - 1));
            if (Card.Suit(card) != Card.Suit(above) || Card.Rank(card) != Card.Rank(above) - 1) return false;
        }
        return true;
    }

    private static bool CanDealRow(Board board) =>
        StockCount(board) > 0 && Enumerable.Range(0, Columns).All(c => Height(board, c) > 0) && Enumerable.Range(0, Columns).All(c => Height(board, c) < Depth);

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (player != Player.X || !IsValidBoard(board) || ClearedCount(board) == Runs) return [];
        if (!IsDealt(board)) return [-1];
        return Enumerable.Range(0, Size * Size).Where(c => GetValidDestinations(board, c, player).Count > 0).ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (player != Player.X || !IsValidBoard(board)) return [];
        if (!IsDealt(board)) return from == -1 || IsDeal(from) ? [StockCell] : [];
        if (from == StockCell) return CanDealRow(board) ? [DealRowCell] : [];
        if (!IsTableau(from) || board[from] == Player.None || !IsRun(board, from)) return [];
        int card = CardAt(board, from), run = Height(board, ColumnOf(from)) - DepthOf(from);
        var targets = new List<int>();
        for (int col = 0; col < Columns; col++)
        {
            if (col == ColumnOf(from)) continue;
            int h = Height(board, col);
            if (h == 0) targets.Add(Tableau(col, 0));
            else if (h + run <= Depth && !IsFaceDown(board, Tableau(col, h - 1)) && Card.Rank(CardAt(board, Tableau(col, h - 1))) == Card.Rank(card) + 1)
                targets.Add(Tableau(col, h - 1));
        }
        return targets;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!IsValidBoard(board)) throw new ArgumentException("Not a Spider board.", nameof(board));
        if (IsDeal(from))
        {
            if (IsDealt(board)) throw new InvalidOperationException("The cards are already dealt.");
            Deal(board, from - DealFrom);
            return;
        }
        if (!IsDealt(board)) throw new InvalidOperationException("Deal with an encoded deal move first.");
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That card can't go there.");

        bool progress = false;
        if (from == StockCell)
        {
            int stock = StockCount(board);
            for (int col = 0; col < Columns; col++)
            {
                int slot = StockSlot(stock - 1 - col);
                int card = CardAt(board, slot);
                Clear(board, slot);
                Put(board, Tableau(col, Height(board, col)), card);
            }
            board.SetCount(StockCell, FaceDown + stock - Columns);
            progress = true;
            for (int col = 0; col < Columns; col++) progress |= ClearRun(board, col);
        }
        else
        {
            int fromCol = ColumnOf(from), h = Height(board, fromCol);
            var lifted = new List<int>();
            for (int d = DepthOf(from); d < h; d++) { lifted.Add(CardAt(board, Tableau(fromCol, d))); Clear(board, Tableau(fromCol, d)); }
            int toCol = ColumnOf(to), landing = board[to] == Player.None ? 0 : DepthOf(to) + 1;
            for (int k = 0; k < lifted.Count; k++) Put(board, Tableau(toCol, landing + k), lifted[k]);
            progress |= ClearRun(board, toCol);
            progress |= TurnOver(board, fromCol);
        }
        board.SetCount(QuietCell, progress ? 0 : board.GetCount(QuietCell) + 1);
    }

    /// <summary>Turns a face-down card left at the end of a column face up.</summary>
    private static bool TurnOver(Board board, int col)
    {
        int h = Height(board, col);
        if (h == 0 || !IsFaceDown(board, Tableau(col, h - 1))) return false;
        board.SetCount(Tableau(col, h - 1), board.GetCount(Tableau(col, h - 1)) - FaceDown);
        return true;
    }

    /// <summary>Takes a king-to-ace run of one suit off the end of a column, if there is one.</summary>
    private static bool ClearRun(Board board, int col)
    {
        int h = Height(board, col);
        if (h < 13) return false;
        int start = Tableau(col, h - 13);
        if (CardAt(board, start) is var king && (king < 0 || Card.Rank(king) != 13) || !IsRun(board, start)) return false;
        for (int d = h - 13; d < h; d++) Clear(board, Tableau(col, d));
        int slot = Enumerable.Range(0, Runs).First(k => board[Cleared(k)] == Player.None);
        Put(board, Cleared(slot), king);
        TurnOver(board, col);
        return true;
    }

    // ── Result ──────────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || !IsDealt(board)) return GameResult.InProgress;
        if (ClearedCount(board) == Runs) return GameResult.XWins;
        if (board.GetCount(QuietCell) >= QuietLimit || GetAvailableMoves(board, Player.X).Count == 0) return GameResult.OWins;
        return GameResult.InProgress;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        int score = Table.FromBoard(board).Score();
        return maximizer == Player.X ? score : -score;
    }

    // ── The computer ────────────────────────────────────────────────

    /// <summary>Positions the computer has already played through, so it doesn't go round in circles.</summary>
    private readonly ConcurrentDictionary<ulong, byte> Seen = new();

    /// <summary>Plans under way: a position to the next move of the plan made from it, so a plan is seen through.</summary>
    private readonly ConcurrentDictionary<ulong, Table.Move> Plans = new();

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board) || player != Player.X) return null;
        if (!IsDealt(board)) return Encode(DealFrom + _random.Next(1, MaxDeal + 1), StockCell);
        if (CheckResult(board) != GameResult.InProgress) return null;

        if (Seen.Count > 200_000) { Seen.Clear(); Plans.Clear(); }
        var table = Table.FromBoard(board);
        Seen.TryAdd(table.Shape, 0);

        // A plan already under way: see it through.
        if (Plans.TryRemove(table.Key, out var planned) && table.Moves().Contains(planned))
        {
            var (pf, pt) = table.ToCells(planned);
            return Encode(pf, pt);
        }
        // Look ahead for the best position reachable, up to and including the next deal from the stock:
        // cards turned over, runs built in suit, a row dealt. The levels differ in how far they look.
        // After a long sequence without a reveal, deal or clear, avoid repeatedly paying
        // for a full search of the same endgame. Progress restores the full budget.
        int budget = difficulty switch
        {
            Difficulty.Hard when board.GetCount(QuietCell) < 30 => 2500,
            Difficulty.Hard or Difficulty.Medium => 600,
            _ => 40
        };
        // Stop recreating empty columns when it is time to fill them for a deal.
        if (SuitCount(board) > 1)
        {
            budget = Math.Min(budget, 900);
            if (board.GetCount(QuietCell) >= 30) budget = StockCount(board) > 0 ? 0 : 30;
        }
        var (path, _) = table.Search(budget, Seen.ContainsKey);
        if (path.Count > 0)
        {
            var step = table;
            for (int k = 0; k < path.Count - 1; k++) { step = step.After(path[k]); Plans[step.Key] = path[k + 1]; }
            var (f, t) = table.ToCells(path[0]);
            return Encode(f, t);
        }
        if (CanDealRow(board)) return Encode(StockCell, DealRowCell);
        // Rows are left to deal but a column is empty: fill it, as well as can be, so the next row can come.
        if (StockCount(board) > 0 && table.HasEmptyColumn)
        {
            var fill = table.Moves().Where(m => m != Table.DealRow).Select(m => (Move: m, After: table.After(m)))
                .Where(x => table.ToCells(x.Move).To is var to && board[to] == Player.None)
                .OrderBy(x => x.After.HasEmptyColumn && Seen.ContainsKey(x.After.Shape) ? 1 : 0).ThenByDescending(x => x.After.Score())
                .Select(x => x.Move).Cast<Table.Move?>().FirstOrDefault();
            if (fill is { } f2) { var (ff, ft) = table.ToCells(f2); return Encode(ff, ft); }
        }
        // With the stock gone, a temporary setback can free a buried card.
        // Prefer a new position over undoing the previous move until the quiet limit.
        var alternative = table.Moves().Where(m => m != Table.DealRow)
            .Select(m => (Move: m, After: table.After(m)))
            .Where(x => !Seen.ContainsKey(x.After.Shape))
            .OrderByDescending(x => x.After.Score()).FirstOrDefault();
        if (alternative.After is not null)
        {
            var (from, to) = table.ToCells(alternative.Move);
            return Encode(from, to);
        }
        var any = GetAvailableMoves(board, player).Select(f => (From: f, To: GetValidDestinations(board, f, player))).FirstOrDefault(x => x.To.Count > 0);
        return any.To is { Count: > 0 } ? Encode(any.From, any.To[0]) : null;
    }

    private static int Encode(int from, int to) => (from + 1) * 10000 + to;

    /// <summary>A Spider position for the computer to look ahead on: the face-up and face-down cards of each column.</summary>
    internal sealed class Table
    {
        internal readonly record struct Move(int From, int Depth, int To); // columns; Depth: the first card moved

        private readonly Column[] _cols;
        private readonly int _cleared;
        private readonly bool _multiSuit;
        private readonly int _stockRows;

        /// <summary>A deal from the stock, as a look-ahead move: the new cards are unknown until they land.</summary>
        public static readonly Move DealRow = new(-1, 0, -1);

        /// <summary>What dealing a row is worth: it brings new cards, but covers every column.</summary>
        private int DealWorth => _multiSuit ? 1 : 8;

        /// <summary>One column, with what the look-ahead asks of it again and again worked out once.</summary>
        private sealed class Column
        {
            public readonly int[] Cards;     // top of the table first; -1 for one that can't be seen
            public readonly int Down;        // how many are face down
            public readonly int RunStart;    // where the run in suit at its end begins
            public readonly int Worth;       // its part of the score; an empty column's depends on the stock
            public readonly ulong Hash;      // of the cards face up and the number face down

            public Column(int[] cards, int down, bool multiSuit)
            {
                Cards = cards;
                Down = down;
                int i = cards.Length - 1;
                while (i > down && InSuit(cards[i], cards[i - 1])) i--;
                RunStart = i;
                ulong h = Mix((ulong)down + 1);
                for (int k = down; k < cards.Length; k++) h = Mix(h ^ (ulong)(cards[k] + 2));
                Hash = h;
                Worth = cards.Length == 0 ? 0 : ScoreOf(this, multiSuit);
            }
        }

        private static ulong Mix(ulong x)
        {
            x += 0x9E3779B97F4A7C15;
            x = (x ^ x >> 30) * 0xBF58476D1CE4E5B9;
            x = (x ^ x >> 27) * 0x94D049BB133111EB;
            return x ^ x >> 31;
        }

        private Table(Column[] cols, int cleared, int stockRows, bool multiSuit)
        {
            _cols = cols;
            _cleared = cleared;
            _stockRows = stockRows;
            _multiSuit = multiSuit;
            ulong rest = Mix((ulong)(cleared * 16 + stockRows)), key = rest, shape = rest;
            foreach (var col in cols)
            {
                key = Mix(key ^ col.Hash);
                shape += col.Hash;
            }
            Key = key;
            Shape = shape;
        }

        public bool HasEmptyColumn => _cols.Any(c => c.Cards.Length == 0);

        public static Table FromBoard(Board board)
        {
            var cols = new Column[Columns];
            bool multiSuit = SuitCount(board) > 1;
            for (int c = 0; c < Columns; c++)
            {
                int h = Height(board, c);
                cols[c] = new Column(Enumerable.Range(0, h).Select(d => IsFaceDown(board, Tableau(c, d)) ? -1 : CardAt(board, Tableau(c, d))).ToArray(),
                    Enumerable.Range(0, h).Count(d => IsFaceDown(board, Tableau(c, d))), multiSuit);
            }
            return new Table(cols, ClearedCount(board), StockCount(board) / Columns, multiSuit);
        }

        /// <summary>Stands for this position (a hash).</summary>
        public ulong Key { get; }

        /// <summary>The same position whatever order the columns are in.</summary>
        public ulong Shape { get; }

        private static bool InSuit(int card, int above) => card >= 0 && above >= 0 && Card.Suit(card) == Card.Suit(above) && Card.Rank(card) == Card.Rank(above) - 1;

        public IEnumerable<Move> Moves()
        {
            for (int c = 0; c < Columns; c++)
            {
                var col = _cols[c].Cards;
                if (col.Length == 0 || col[^1] < 0) continue; // a card only just turned over: the look-ahead doesn't know it
                for (int d = _cols[c].RunStart; d < col.Length; d++)
                {
                    bool emptyDone = false;
                    for (int t = 0; t < Columns; t++)
                    {
                        if (t == c) continue;
                        var target = _cols[t].Cards;
                        if (target.Length == 0)
                        {
                            // Moving a whole column into an empty one gains nothing.
                            if (!emptyDone && d > 0) { emptyDone = true; yield return new(c, d, t); }
                        }
                        else if (target[^1] >= 0 && Card.Rank(target[^1]) == Card.Rank(col[d]) + 1 && target.Length + col.Length - d <= Depth)
                            yield return new(c, d, t);
                    }
                }
            }
            if (_stockRows > 0 && _cols.All(c => c.Cards.Length > 0 && c.Cards.Length < Depth)) yield return DealRow;
        }

        public Table After(Move m)
        {
            if (m == DealRow)
                return new Table([.. _cols.Select(c => new Column([.. c.Cards, -1], c.Down, _multiSuit))], _cleared, _stockRows - 1, _multiSuit);
            var cols = (Column[])_cols.Clone();
            int cleared = _cleared;
            var source = _cols[m.From];
            cols[m.From] = Uncovered(source.Cards[..m.Depth], source.Down);
            int[] to = [.. _cols[m.To].Cards, .. source.Cards[m.Depth..]];
            int down = _cols[m.To].Down;
            bool run = to.Length >= 13 && to[^13] >= 0 && Card.Rank(to[^13]) == 13 && to.Length - 13 >= down;
            for (int i = to.Length - 12; i < to.Length && run; i++) run = InSuit(to[i], to[i - 1]);
            if (run) cleared++;
            cols[m.To] = run ? Uncovered(to[..^13], down) : new Column(to, down, _multiSuit);
            return new Table(cols, cleared, _stockRows, _multiSuit);

            // A face-down card left at the end turns over.
            Column Uncovered(int[] cards, int hidden) => new(cards, hidden >= cards.Length ? Math.Max(0, cards.Length - 1) : hidden, _multiSuit);
        }

        /// <summary>
        /// Looks up to <paramref name="budget"/> positions ahead (without dealing from the stock) for the best
        /// one reachable, skipping positions in <paramref name="avoid"/>. Returns the moves there, and its score.
        /// </summary>
        public (List<Move> Path, int Score) Search(int budget, Func<ulong, bool> avoid)
        {
            var parents = new Dictionary<ulong, (Table? Parent, Move Move)> { [Key] = (null, default) };
            var shapes = new HashSet<ulong> { Shape };
            var queue = new PriorityQueue<(Table Table, int Depth), int>();
            queue.Enqueue((this, 0), -Score());
            Table best = this;
            int bestScore = Score();
            for (int n = 0; n < budget && queue.TryDequeue(out var item, out _); n++)
            {
                var (table, depth) = item;
                foreach (var m in table.Moves())
                {
                    var next = table.After(m);
                    if (parents.ContainsKey(next.Key)) continue;
                    var shape = next.Shape;
                    if ((_multiSuit && !shapes.Add(shape)) || avoid(shape)) continue;
                    parents[next.Key] = (table, m);
                    int score = next.Score();
                    // Ties go to the shorter path: no shuffling cards about for nothing.
                    if (score > bestScore) { best = next; bestScore = score; }
                    // Replan once the newly dealt cards become visible. With several suits the sooner of two good positions
                    // comes first, or a long line of small gains uses up the whole search.
                    if (!_multiSuit || m != DealRow) queue.Enqueue((next, depth + 1), -score + depth * (_multiSuit ? 12 : 1));
                }
            }
            var path = new List<Move>();
            for (var t = best; parents[t.Key].Parent is { } parent; t = parent) path.Add(parents[t.Key].Move);
            path.Reverse();
            return (path, bestScore);
        }

        public (int From, int To) ToCells(Move m)
        {
            if (m == DealRow) return (StockCell, DealRowCell);
            int from = Tableau(m.From, m.Depth);
            int to = _cols[m.To].Cards.Length == 0 ? Tableau(m.To, 0) : Tableau(m.To, _cols[m.To].Cards.Length - 1);
            return (from, to);
        }

        /// <summary>How good the position looks: runs cleared, cards turned over, cards in suit order, empty columns.</summary>
        public int Score()
        {
            int score = _cleared * 400 - _stockRows * DealWorth;
            // An empty column is a great help, but while rows are left to deal it has to be filled again first.
            int empty = _stockRows == 0 ? 25 : _multiSuit ? 32 : -15;
            foreach (var col in _cols) score += col.Cards.Length == 0 ? empty : col.Worth;
            return score;
        }

        private static int ScoreOf(Column column, bool multiSuit)
        {
            var col = column.Cards;
            int down = column.Down, score = -down * 30;
            // Deep piles weigh more for each card, so that none is left buried to the end; a column with none left is free.
            if (multiSuit && down > 0) score -= 22 + 2 * down * (down - 1);
            // A single movable sequence can recover a space even after a deal.
            if (multiSuit && down == 0 && column.RunStart == 0) score += 15;
            int inSuit = 0;
            for (int i = down + 1; i < col.Length; i++)
            {
                bool follows = col[i] >= 0 && col[i - 1] >= 0 && Card.Rank(col[i]) == Card.Rank(col[i - 1]) - 1;
                inSuit = follows && Card.Suit(col[i]) == Card.Suit(col[i - 1]) ? inSuit + 1 : 0;
                if (!follows) continue;
                // One long run is worth more than two short ones: only a whole one leaves the table.
                score += inSuit == 0 ? 3 : multiSuit ? 18 + 3 * inSuit : 10;
            }
            // A king heading a column has nothing to lose by sitting there.
            if (down == 0 && col[0] >= 0 && Card.Rank(col[0]) == 13) score += 4;
            return score;
        }
    }

    // ── Words ───────────────────────────────────────────────────────

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (IsDeal(from)) return $"Deal #{from - DealFrom}";
        if (!IsValidBoard(before)) return null;
        int cleared = ClearedCount(after) - ClearedCount(before);
        string extra = cleared > 0 ? $" ({(cleared == 1 ? "a run" : $"{cleared} runs")} cleared)" : "";
        if (from == StockCell) return $"Deal a row{extra}";
        int card = CardAt(before, from);
        if (card < 0) return null;
        int run = Height(before, ColumnOf(from)) - DepthOf(from);
        string what = run > 1 ? $"{Card.Name(card)} and {run - 1} more" : Card.Name(card);
        string text = before[to] == Player.None ? $"{what} to column {ColumnOf(to) + 1}" : $"{what} on {Card.Name(CardAt(before, to))}";
        return text + extra;
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!IsValidBoard(board) || player != Player.X) return [];
        if (!IsDealt(board)) return [new GameAction("🃏 Deal", DealFrom + _random.Next(1, MaxDeal + 1), StockCell, Primary: true, Cell: StockCell)];
        if (CheckResult(board) != GameResult.InProgress) return [];
        return CanDealRow(board) ? [new GameAction($"Deal a row ({StockCount(board) / Columns} left)", StockCell, DealRowCell, Cell: StockCell)] : [];
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board)) return null;
        if (!IsDealt(board)) return "Shuffle and deal the cards to begin.";
        if (CheckResult(board) != GameResult.InProgress) return null;
        int rows = StockCount(board) / Columns;
        string stock = rows == 0 ? "the stock is empty"
            : Enumerable.Range(0, Columns).Any(c => Height(board, c) == 0) ? $"{Counted.Of(rows, "row")} to deal, once every column has a card"
            : $"{Counted.Of(rows, "row")} left to deal";
        return $"Deal #{DealNumber(board)} · {ClearedCount(board)} of 8 runs cleared · {stock}";
    }
}
