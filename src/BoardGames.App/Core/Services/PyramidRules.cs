using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Pyramid, the patience of pairs adding to 13, for one player:
/// <list type="bullet">
/// <item>28 cards make a pyramid of seven rows, all face up, each row overlapping the one above. The other
/// 24 are the stock.</item>
/// <item>A card is free when no card of the row below still covers it. Two free cards whose ranks add to
/// 13 (jack 11, queen 12) are taken off together; a king (13) goes on its own.</item>
/// <item>The stock turns one card at a time onto the waste, whose top card is free too. The waste can be
/// turned back over twice: three times through the stock in all.</item>
/// <item>Win by clearing the pyramid. Lost when no move is left.</item>
/// </list>
/// O never has a move, so every turn comes back to X.
/// <para>
/// Board cells: a 20×20 grid of which 13 columns and 8 rows show. Row r of the pyramid (0–6) holds its
/// r + 1 cards in every other column, centred (<see cref="Peak"/>); row 7 holds the stock (column 0), the
/// waste (2) and the cards taken off (12). The stock's and the waste's cards wait in hidden columns 14–17,
/// the state in column 19. A card cell's count is the card (see <see cref="Card"/>) + 1.
/// </para>
/// </summary>
public sealed class PyramidRules : IGameRules, IAiMoveProvider, IMoveNotation, IGameActions, IPhaseDescriber
{
    public GameType Type => GameType.Pyramid;

    public const int Size = 20, Rows = 8, Columns = 13, PyramidRows = 7, PyramidCards = 28, Passes = 3;
    public const int FaceDown = KlondikeRules.FaceDown;
    public const int DealFrom = 100_000, MaxDeal = 99_999;

    public static readonly int StockCell = Cell(7, 0), WasteCell = Cell(7, 2), DiscardCell = Cell(7, 12);

    private const int StateCol = 19;
    private static readonly int DealCell = Cell(0, StateCol), WasteCountCell = Cell(1, StateCol), PassCell = Cell(2, StateCol);

    private readonly Random _random;

    public PyramidRules() : this(new Random()) { }

    public PyramidRules(Random random) => _random = random;

    // ── Geometry ────────────────────────────────────────────────────

    private static int Cell(int row, int col) => row * Size + col;

    /// <summary>The cell of the pyramid's card <paramref name="k"/> of row <paramref name="row"/>.</summary>
    public static int Peak(int row, int k) => Cell(row, 6 - row + 2 * k);

    /// <summary>The pyramid's cells, row by row, top first.</summary>
    public static readonly int[] PyramidCells = Enumerable.Range(0, PyramidRows).SelectMany(r => Enumerable.Range(0, r + 1).Select(k => Peak(r, k))).ToArray();

    public static bool IsPyramid(int cell) => Array.IndexOf(PyramidCells, cell) >= 0;
    private static int StockSlot(int k) => Cell(k % Size, 14 + k / Size);
    private static int WasteSlot(int k) => Cell(k % Size, 16 + k / Size);

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    /// <summary>The cards of the row below that cover a pyramid card (none for the bottom row).</summary>
    private static (int Left, int Right)? Below(int cell)
    {
        int row = cell / Size;
        if (row >= PyramidRows - 1) return null;
        return (cell + Size - 1, cell + Size + 1);
    }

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
        for (int i = 0; i < PyramidCards; i++) Put(board, PyramidCells[i], pack[i]);
        int stock = Card.Count - PyramidCards;
        // The stock's top card (the next to turn) is its last slot.
        for (int k = 0; k < stock; k++) Put(board, StockSlot(k), pack[Card.Count - 1 - k]);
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

    public static int StockCount(Board board) => IsDealt(board) ? Math.Max(0, board.GetCount(StockCell) - FaceDown) : 0;
    public static int WasteCount(Board board) => board.GetCount(WasteCountCell);
    public static int PassesUsed(Board board) => board.GetCount(PassCell);
    public static int Left(Board board) => PyramidCells.Count(c => board[c] != Player.None);

    private static void ShowWaste(Board board)
    {
        int n = WasteCount(board);
        if (n == 0) Clear(board, WasteCell);
        else Put(board, WasteCell, CardAt(board, WasteSlot(n - 1)));
    }

    private static bool CanTurn(Board board) => StockCount(board) > 0 || (WasteCount(board) > 0 && PassesUsed(board) < Passes - 1);

    // ── Moves ───────────────────────────────────────────────────────

    /// <summary>Whether a cell's card may be taken: the waste's top card, or a pyramid card nothing covers.</summary>
    public static bool IsFree(Board board, int cell)
    {
        if (board[cell] == Player.None) return false;
        if (cell == WasteCell) return true;
        if (!IsPyramid(cell)) return false;
        return Below(cell) is not { } b || (board[b.Left] == Player.None && board[b.Right] == Player.None);
    }

    public static bool IsKing(int card) => Card.Rank(card) == 13;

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
        if (from == StockCell) return CanTurn(board) ? [WasteCell] : [];
        if (!IsFree(board, from)) return [];
        int card = CardAt(board, from);
        if (IsKing(card)) return [DiscardCell];
        var partners = new List<int>();
        foreach (int cell in PyramidCells.Append(WasteCell))
            if (cell != from && IsFree(board, cell) && Card.Rank(CardAt(board, cell)) + Card.Rank(card) == 13)
                partners.Add(cell);
        return partners;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!IsValidBoard(board)) throw new ArgumentException("Not a Pyramid board.", nameof(board));
        if (IsDeal(from))
        {
            if (IsDealt(board)) throw new InvalidOperationException("The cards are already dealt.");
            Deal(board, from - DealFrom);
            return;
        }
        if (!IsDealt(board)) throw new InvalidOperationException("Deal with an encoded deal move first.");
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("Those cards can't go.");

        if (from == StockCell)
        {
            int stock = StockCount(board), waste = WasteCount(board);
            if (stock > 0)
            {
                Put(board, WasteSlot(waste), CardAt(board, StockSlot(stock - 1)));
                Clear(board, StockSlot(stock - 1));
                board.SetCount(StockCell, FaceDown + stock - 1);
                board.SetCount(WasteCountCell, waste + 1);
            }
            else
            {
                // Turn the waste over: its first card turned becomes the stock's top again.
                for (int k = 0; k < waste; k++) { Put(board, StockSlot(k), CardAt(board, WasteSlot(waste - 1 - k))); Clear(board, WasteSlot(waste - 1 - k)); }
                board.SetCount(StockCell, FaceDown + waste);
                board.SetCount(WasteCountCell, 0);
                board.SetCount(PassCell, PassesUsed(board) + 1);
            }
            ShowWaste(board);
            return;
        }

        int last = CardAt(board, from);
        foreach (int cell in to == DiscardCell ? [from] : new[] { from, to })
        {
            last = CardAt(board, cell);
            if (cell == WasteCell)
            {
                int waste = WasteCount(board);
                Clear(board, WasteSlot(waste - 1));
                board.SetCount(WasteCountCell, waste - 1);
                ShowWaste(board);
            }
            else Clear(board, cell);
        }
        Put(board, DiscardCell, last);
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
        int score = (PyramidCards - Left(board)) * 10 + PyramidCells.Count(c => IsFree(board, c));
        return maximizer == Player.X ? score : -score;
    }

    // ── The computer ────────────────────────────────────────────────

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board) || player != Player.X) return null;
        if (!IsDealt(board)) return Encode(DealFrom + _random.Next(1, MaxDeal + 1), StockCell);
        if (CheckResult(board) != GameResult.InProgress) return null;

        var removals = Removals(board).ToList();
        if (removals.Count > 0)
        {
            if (difficulty == Difficulty.Easy)
            {
                var (f, t) = removals[_random.Next(removals.Count)];
                return Encode(f, t);
            }
            // Look through every order of taking the pairs showing now (and those they uncover, and the waste
            // cards already seen beneath its top), for the most pyramid cards taken.
            int budget = difficulty == Difficulty.Hard ? 40_000 : 4_000;
            var best = removals.Select(m => (Move: m, Value: Plan(board, m, ref budget))).MaxBy(x => x.Value).Move;
            return Encode(best.From, best.To);
        }
        return CanTurn(board) ? Encode(StockCell, WasteCell) : null;
    }

    private IEnumerable<(int From, int To)> Removals(Board board)
    {
        foreach (int cell in PyramidCells.Append(WasteCell))
            foreach (int to in GetValidDestinations(board, cell, Player.X))
                if (to == DiscardCell || cell < to) // each pair once
                    yield return (cell, to);
    }

    /// <summary>
    /// How good taking <paramref name="move"/> is: the most pyramid cards that can be taken after it without
    /// turning the stock (×100), then how many cards are left free.
    /// </summary>
    private int Plan(Board board, (int From, int To) move, ref int budget)
    {
        var next = board.Clone();
        ExecuteMove(next, move.From, move.To, Player.X);
        budget--;
        int best = (PyramidCards - Left(next)) * 100 + PyramidCells.Count(c => IsFree(next, c));
        if (Left(next) == 0) return best + 10_000;
        if (budget <= 0) return best;
        foreach (var m in Removals(next).ToList())
        {
            best = Math.Max(best, Plan(next, m, ref budget));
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
        if (from == StockCell) return StockCount(before) > 0 ? "Turn a card" : "Turn the waste over";
        int card = CardAt(before, from);
        if (card < 0) return null;
        return to == DiscardCell ? Card.Name(card) : $"{Card.Name(card)} and {Card.Name(CardAt(before, to))}";
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!IsValidBoard(board) || player != Player.X) return [];
        if (!IsDealt(board)) return [new GameAction("🃏 Deal", DealFrom + _random.Next(1, MaxDeal + 1), StockCell, Primary: true, Cell: StockCell)];
        if (CheckResult(board) != GameResult.InProgress) return [];
        if (StockCount(board) > 0) return [new GameAction("Turn a card", StockCell, WasteCell, Cell: StockCell)];
        if (CanTurn(board)) return [new GameAction("↻ Turn the waste over", StockCell, WasteCell, Cell: StockCell)];
        return [];
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board)) return null;
        if (!IsDealt(board)) return "Shuffle and deal the cards to begin.";
        if (CheckResult(board) != GameResult.InProgress) return null;
        int pass = PassesUsed(board) + 1;
        return $"Deal #{DealNumber(board)} · {Counted.Of(Left(board), "card")} left in the pyramid · pass {pass} of {Passes} through the stock";
    }
}
