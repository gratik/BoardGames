using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Golf, the patience of runs up and down, for one player:
/// <list type="bullet">
/// <item>35 cards in seven columns of five, all face up. One more starts the foundation; the other 16 are
/// the stock.</item>
/// <item>A column's last card goes onto the foundation if it's one rank higher or lower, whatever the suit.
/// Nothing goes on a king; in the Turn the corner rules, a king and an ace follow each other too.</item>
/// <item>The stock turns one card at a time onto the foundation, with no second pass.</item>
/// <item>Win by clearing all seven columns. Lost when no move is left.</item>
/// </list>
/// O never has a move, so every turn comes back to X.
/// <para>
/// Board cells: a 20×20 grid of which 7 columns and 6 rows show. Row 0 holds the stock (column 0) and the
/// foundation (column 1); rows 1–5 are the columns of cards. The stock's and foundation's cards wait in
/// hidden columns 8–11, the state in column 19. A card cell's count is the card (see <see cref="Card"/>) + 1.
/// </para>
/// </summary>
public sealed class GolfRules : IGameRules, IAiMoveProvider, IMoveNotation, IGameActions, IPhaseDescriber
{
    public GameType Type => GameType.Golf;

    public const int Size = 20, Rows = 6, Columns = 7, Depth = 5, TableauCards = 35;
    public const int StockCell = 0, FoundationCell = 1, FaceDown = KlondikeRules.FaceDown;
    public const int DealFrom = 100_000, MaxDeal = 99_999;

    public static readonly string[] Variants = ["Classic", "Turn the corner"];

    private const int StateCol = 19;
    private static readonly int DealCell = Cell(0, StateCol), PileCountCell = Cell(1, StateCol);

    private readonly Random _random;

    public GolfRules() : this(new Random()) { }

    public GolfRules(Random random) => _random = random;

    // ── Geometry ────────────────────────────────────────────────────

    private static int Cell(int row, int col) => row * Size + col;
    public static int Tableau(int col, int depth) => Cell(1 + depth, col);
    public static bool IsTableau(int cell) => cell / Size is >= 1 and <= Depth && cell % Size < Columns;
    public static int ColumnOf(int cell) => cell % Size;
    private static int StockSlot(int k) => Cell(k, 8);
    private static int PileSlot(int k) => Cell(k % Size, 9 + k / Size);

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    public static bool TurnsTheCorner(Board board) => board.Variant == 1;

    // ── The deal ────────────────────────────────────────────────────

    public static bool IsDealt(Board board) => board.GetCount(DealCell) > 0;
    public static int DealNumber(Board board) => board.GetCount(DealCell);
    public static bool IsDeal(int from) => from > DealFrom && from <= DealFrom + MaxDeal;

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        board.MakeMove(StockCell, Player.X, PieceType.Pawn);
        board.SetCount(StockCell, FaceDown + Card.Count);
    }

    private static void Deal(Board board, int number)
    {
        var pack = KlondikeRules.Shuffle(number);
        int k = 0;
        for (int depth = 0; depth < Depth; depth++)
            for (int col = 0; col < Columns; col++)
                Put(board, Tableau(col, depth), pack[k++]);
        PutOnPile(board, pack[k++]);
        int stock = Card.Count - k;
        for (int s = 0; s < stock; s++) Put(board, StockSlot(s), pack[Card.Count - 1 - s]); // the last slot turns next
        board.SetCount(StockCell, FaceDown + stock);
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

    private static void PutOnPile(Board board, int card)
    {
        int n = board.GetCount(PileCountCell);
        Put(board, PileSlot(n), card);
        board.SetCount(PileCountCell, n + 1);
        Put(board, FoundationCell, card);
    }

    public static int Height(Board board, int col)
    {
        int h = 0;
        while (h < Depth && board[Tableau(col, h)] != Player.None) h++;
        return h;
    }

    public static int StockCount(Board board) => IsDealt(board) ? Math.Max(0, board.GetCount(StockCell) - FaceDown) : 0;
    public static int Left(Board board) => Enumerable.Range(0, Columns).Sum(c => Height(board, c));

    // ── Moves ───────────────────────────────────────────────────────

    /// <summary>Whether a card of rank <paramref name="rank"/> may go on the foundation's <paramref name="top"/> rank.</summary>
    public static bool Follows(int rank, int top, bool corner)
    {
        if (corner && ((rank == 1 && top == 13) || (rank == 13 && top == 1))) return true;
        if (top == 13 && !corner) return false; // nothing on a king
        return Math.Abs(rank - top) == 1;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (player != Player.X || !IsValidBoard(board) || (IsDealt(board) && Left(board) == 0)) return [];
        if (!IsDealt(board)) return [-1];
        return Enumerable.Range(0, Size * Size).Where(c => GetValidDestinations(board, c, player).Count > 0).ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (player != Player.X || !IsValidBoard(board)) return [];
        if (!IsDealt(board)) return from == -1 || IsDeal(from) ? [StockCell] : [];
        if (from == StockCell) return StockCount(board) > 0 ? [FoundationCell] : [];
        if (!IsTableau(from) || board[from] == Player.None) return [];
        int col = ColumnOf(from);
        if (from != Tableau(col, Height(board, col) - 1)) return [];
        return Follows(Card.Rank(CardAt(board, from)), Card.Rank(CardAt(board, FoundationCell)), TurnsTheCorner(board)) ? [FoundationCell] : [];
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!IsValidBoard(board)) throw new ArgumentException("Not a Golf board.", nameof(board));
        if (IsDeal(from))
        {
            if (IsDealt(board)) throw new InvalidOperationException("The cards are already dealt.");
            Deal(board, from - DealFrom);
            return;
        }
        if (!IsDealt(board)) throw new InvalidOperationException("Deal with an encoded deal move first.");
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That card can't go there.");
        if (from == StockCell)
        {
            int stock = StockCount(board);
            int card = CardAt(board, StockSlot(stock - 1));
            Clear(board, StockSlot(stock - 1));
            board.SetCount(StockCell, FaceDown + stock - 1);
            PutOnPile(board, card);
            return;
        }
        int moved = CardAt(board, from);
        Clear(board, from);
        PutOnPile(board, moved);
    }

    // ── Result ──────────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || !IsDealt(board)) return GameResult.InProgress;
        if (Left(board) == 0) return GameResult.XWins;
        return GetAvailableMoves(board, Player.X).Count == 0 ? GameResult.OWins : GameResult.InProgress;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        int score = TableauCards - Left(board);
        return maximizer == Player.X ? score : -score;
    }

    // ── The computer ────────────────────────────────────────────────

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board) || player != Player.X) return null;
        if (!IsDealt(board)) return Encode(DealFrom + _random.Next(1, MaxDeal + 1), StockCell);
        if (CheckResult(board) != GameResult.InProgress) return null;

        var cols = Enumerable.Range(0, Columns).Select(c => Enumerable.Range(0, Height(board, c)).Select(d => Card.Rank(CardAt(board, Tableau(c, d)))).ToArray()).ToArray();
        var heights = cols.Select(c => c.Length).ToArray();
        int top = Card.Rank(CardAt(board, FoundationCell));
        bool corner = TurnsTheCorner(board);
        var playable = Enumerable.Range(0, Columns).Where(c => heights[c] > 0 && Follows(cols[c][heights[c] - 1], top, corner)).ToList();
        if (playable.Count == 0) return StockCount(board) > 0 ? Encode(StockCell, FoundationCell) : null;

        int pick;
        if (difficulty == Difficulty.Easy) pick = playable[_random.Next(playable.Count)];
        else if (difficulty == Difficulty.Hard)
        {
            var plan = new Planner(board, cols, corner);
            int? first = plan.FirstPlay(heights, top);
            if (first is null && StockCount(board) > 0) return Encode(StockCell, FoundationCell);
            pick = first ?? playable[0];
        }
        else
        {
            // Every card is showing, so look for the longest run of plays from here before the stock is needed;
            // between equal runs, leave the most cards in the tallest columns' way.
            int budget = difficulty == Difficulty.Hard ? 300_000 : 20_000;
            pick = playable.MaxBy(c =>
            {
                heights[c]--;
                int run = 1 + Chain(cols, heights, cols[c][heights[c]], corner, ref budget);
                heights[c]++;
                return run * 100 + heights[c];
            });
        }
        return Encode(Tableau(pick, heights[pick] - 1), FoundationCell);
    }

    /// <summary>
    /// Hard's planner. Every column card is in view, and the stock's cards are the ones not yet seen, so it
    /// weighs each place to stop a run (stopping means turning the stock) by the cards played, plus the run
    /// the next stock card is likely to start, averaged over the unseen cards. It never looks at the stock.
    /// </summary>
    private sealed class Planner
    {
        private readonly int[][] _cols;
        private readonly bool _corner;
        private readonly int[] _unseen = new int[14]; // by rank
        private readonly int _unseenTotal;
        private readonly Dictionary<long, double> _best = new();
        private readonly Dictionary<long, int> _chain = new();

        public Planner(Board board, int[][] cols, bool corner)
        {
            _cols = cols;
            _corner = corner;
            if (StockCount(board) == 0) return;
            var seen = new bool[Card.Count];
            for (int c = 0; c < Columns; c++) for (int d = 0; d < Height(board, c); d++) seen[CardAt(board, Tableau(c, d))] = true;
            for (int k = 0; k < board.GetCount(PileCountCell); k++) seen[CardAt(board, PileSlot(k))] = true;
            for (int card = 0; card < Card.Count; card++) if (!seen[card]) { _unseen[Card.Rank(card)]++; _unseenTotal++; }
        }

        private static long Key(int[] heights, int top)
        {
            long key = top;
            foreach (int h in heights) key = key * 6 + h;
            return key;
        }

        /// <summary>The column to play from, or null to stop and turn the stock.</summary>
        public int? FirstPlay(int[] heights, int top)
        {
            double stop = Future(heights);
            int? pick = null;
            double best = stop;
            for (int c = 0; c < Columns; c++)
            {
                if (heights[c] == 0 || !Follows(_cols[c][heights[c] - 1], top, _corner)) continue;
                heights[c]--;
                double value = 1 + Best(heights, _cols[c][heights[c]]);
                heights[c]++;
                if (pick is null || value > best + 1e-9) { best = value; pick = c; }
            }
            return pick;
        }

        /// <summary>The most a position is worth: cards still to play now, or stop and turn the stock.</summary>
        private double Best(int[] heights, int top)
        {
            long key = Key(heights, top);
            if (_best.TryGetValue(key, out double cached)) return cached;
            double best = Future(heights);
            for (int c = 0; c < Columns; c++)
            {
                if (heights[c] == 0 || !Follows(_cols[c][heights[c] - 1], top, _corner)) continue;
                heights[c]--;
                best = Math.Max(best, 1 + Best(heights, _cols[c][heights[c]]));
                heights[c]++;
            }
            return _best[key] = best;
        }

        /// <summary>What turning the stock is worth: the longest run from the card it shows, averaged over the cards it might be.</summary>
        private double Future(int[] heights)
        {
            if (_unseenTotal == 0) return 0;
            double sum = 0;
            for (int rank = 1; rank <= 13; rank++)
                if (_unseen[rank] > 0) sum += _unseen[rank] * Chain(heights, rank);
            return 0.9 * sum / _unseenTotal;
        }

        private int Chain(int[] heights, int top)
        {
            long key = Key(heights, top);
            if (_chain.TryGetValue(key, out int cached)) return cached;
            int best = 0;
            for (int c = 0; c < Columns; c++)
            {
                if (heights[c] == 0 || !Follows(_cols[c][heights[c] - 1], top, _corner)) continue;
                heights[c]--;
                best = Math.Max(best, 1 + Chain(heights, _cols[c][heights[c]]));
                heights[c]++;
            }
            return _chain[key] = best;
        }
    }

    /// <summary>The most cards that can be played in a row onto a foundation showing <paramref name="top"/>.</summary>
    private static int Chain(int[][] cols, int[] heights, int top, bool corner, ref int budget)
    {
        if (--budget <= 0) return 0;
        int best = 0;
        for (int c = 0; c < Columns; c++)
        {
            if (heights[c] == 0) continue;
            int rank = cols[c][heights[c] - 1];
            if (!Follows(rank, top, corner)) continue;
            heights[c]--;
            best = Math.Max(best, 1 + Chain(cols, heights, rank, corner, ref budget));
            heights[c]++;
            if (budget <= 0) break;
        }
        return best;
    }

    private static int Encode(int from, int to) => (from + 1) * 10000 + to;

    // ── Words ───────────────────────────────────────────────────────

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (IsDeal(from)) return $"Deal #{from - DealFrom}";
        if (!IsValidBoard(before)) return null;
        if (from == StockCell) return $"Turn {Card.Name(CardAt(after, FoundationCell))}";
        int card = CardAt(before, from);
        return card < 0 ? null : $"{Card.Name(card)} on {Card.Name(CardAt(before, FoundationCell))}";
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!IsValidBoard(board) || player != Player.X) return [];
        if (!IsDealt(board)) return [new GameAction("🃏 Deal", DealFrom + _random.Next(1, MaxDeal + 1), StockCell, Primary: true, Cell: StockCell)];
        if (CheckResult(board) != GameResult.InProgress || StockCount(board) == 0) return [];
        return [new GameAction($"Turn a card ({StockCount(board)} left)", StockCell, FoundationCell, Cell: StockCell)];
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board)) return null;
        if (!IsDealt(board)) return "Shuffle and deal the cards to begin.";
        if (CheckResult(board) != GameResult.InProgress) return $"{Counted.Of(Left(board), "card")} left in the columns";
        return $"Deal #{DealNumber(board)} · {Counted.Of(Left(board), "card")} left in the columns · {StockCount(board)} in the stock";
    }
}
