using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>A playing card as 0–51: suit × 13 + rank − 1, suits in the order ♠ ♥ ♦ ♣.</summary>
public static class Card
{
    public const int Count = 52;
    /// <summary>The two jokers, for games that use them, and the size of a pack with them.</summary>
    public const int LittleJoker = 52, BigJoker = 53, WithJokers = 54;
    private static readonly string[] Ranks = ["A", "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K"];
    private static readonly string[] RankWords = ["ace", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "jack", "queen", "king"];
    public static readonly string[] Suits = ["♠", "♥", "♦", "♣"];
    public static readonly string[] SuitWords = ["spades", "hearts", "diamonds", "clubs"];

    public static bool IsJoker(int card) => card >= LittleJoker;
    public static int Suit(int card) => card / 13;
    /// <summary>1 (ace) to 13 (king).</summary>
    public static int Rank(int card) => card % 13 + 1;
    public static bool IsRed(int card) => Suit(card) is 1 or 2 || card == BigJoker;
    public static int Of(int suit, int rank) => suit * 13 + rank - 1;
    /// <summary>"7♥".</summary>
    public static string Name(int card) => IsJoker(card) ? (card == BigJoker ? "Big joker" : "Little joker") : Ranks[Rank(card) - 1] + Suits[Suit(card)];
    /// <summary>"seven of hearts".</summary>
    public static string Words(int card) => IsJoker(card) ? Name(card).ToLowerInvariant() : $"{RankWords[Rank(card) - 1]} of {SuitWords[Suit(card)]}";
}

/// <summary>
/// Klondike, the patience most people simply call solitaire, for one player:
/// <list type="bullet">
/// <item>One shuffled pack. Seven columns of 1 to 7 cards, only the last of each face up; the other 24
/// cards are the stock.</item>
/// <item>Build down the columns in alternating colours (a red 6 on a black 7). A face-up card moves with
/// every card on it. Only a king, or a run headed by one, may go into an empty column. Uncovering a
/// face-down card turns it over.</item>
/// <item>Build each suit up from its ace on its foundation. A foundation's top card may come back down
/// onto a column.</item>
/// <item>Turn the stock one card at a time (or three, in the Draw three rules) onto the waste, whose top
/// card can be played. An empty stock turns the waste back over, as often as you like.</item>
/// <item>Win with all 52 cards on the foundations. The game ends as lost once no move can help: no card
/// can reach a foundation, nor go anywhere it would turn a card over or free a card that can.</item>
/// </list>
/// The computer plays only as X; O never has a move, so every turn comes back to X.
/// <para>
/// Board cells: a 20×20 grid of which 7 columns show. Row 0 holds the stock (column 0), the waste
/// (column 1) and the four foundations (columns 3–6, one per suit); rows 1–19 are the seven columns of
/// cards. Hidden column 7 keeps the state, columns 8–9 the stock's order and 10–11 the waste's.
/// A card cell's count is the card + 1, plus <see cref="FaceDown"/> while it lies face down.
/// </para>
/// <para>
/// The first move is the deal, <c>from = <see cref="DealFrom"/> + its number</c> (1–99,999), so a game
/// replays to the same cards. Clicking the stock is the move stock → waste.
/// </para>
/// </summary>
public sealed class KlondikeRules : IGameRules, IAiMoveProvider, IMoveNotation, IGameActions, IPhaseDescriber, IPatienceAssist
{
    public GameType Type => GameType.Klondike;

    public const int Size = 20, Columns = 7, Depth = 19, FaceDown = 100;
    public const int StockCell = 0, WasteCell = 1;
    public const int DealFrom = 100_000, MaxDeal = 99_999;
    /// <summary>Moves in a row without a card reaching a foundation or turning over before the game is called lost.</summary>
    public const int QuietLimit = 300;

    private const int StateCol = 7;
    private static readonly int StockCountCell = Cell(0, StateCol), WasteCountCell = Cell(1, StateCol),
        DealCell = Cell(2, StateCol), PassesCell = Cell(3, StateCol), QuietCell = Cell(4, StateCol);

    public static readonly IReadOnlyList<string> Variants = ["Draw one", "Draw three"];

    private readonly Random _random;

    public KlondikeRules() : this(new Random()) { }

    public KlondikeRules(Random random) => _random = random;

    // ── Geometry ────────────────────────────────────────────────────

    private static int Cell(int row, int col) => row * Size + col;
    public static int Foundation(int suit) => Cell(0, 3 + suit);
    /// <summary>The cell of the <paramref name="depth"/>-th card (0 = the bottom) of column <paramref name="col"/>.</summary>
    public static int Tableau(int col, int depth) => Cell(1 + depth, col);
    private static int StockSlot(int i) => Cell(i % Size, 8 + i / Size);
    private static int WasteSlot(int i) => Cell(i % Size, 10 + i / Size);

    public static bool IsFoundation(int cell) => cell >= Foundation(0) && cell <= Foundation(3);
    public static bool IsTableau(int cell) => cell >= Size && cell < Size * Size && cell % Size < Columns;
    public static int ColumnOf(int cell) => cell % Size;
    public static int DepthOf(int cell) => cell / Size - 1;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;
    private static int DrawCount(Board board) => board.Variant == 1 ? 3 : 1;

    // ── Reading the cards ───────────────────────────────────────────

    /// <summary>The card in a cell, or -1.</summary>
    public static int CardAt(Board board, int cell)
    {
        if (board[cell] == Player.None) return -1;
        int n = board.GetCount(cell) % FaceDown;
        return n is >= 1 and <= Card.Count ? n - 1 : -1;
    }

    public static bool IsFaceDown(Board board, int cell) => board[cell] != Player.None && board.GetCount(cell) >= FaceDown;

    public static bool IsDealt(Board board) => board.GetCount(DealCell) > 0;
    public static int DealNumber(Board board) => board.GetCount(DealCell);
    public static int StockCount(Board board) => board.GetCount(StockCountCell);

    public int? HomeFor(Board board, int from) =>
        IsValidBoard(board) && CheckResult(board) == GameResult.InProgress && !IsFoundation(from)
            ? GetValidDestinations(board, from, Player.X).Where(IsFoundation).Cast<int?>().FirstOrDefault()
            : null;

    /// <summary>With the stock and waste used up and every card face up, the deal is won: each card can go home in turn.</summary>
    public bool CanFinish(Board board) =>
        IsValidBoard(board) && CheckResult(board) == GameResult.InProgress && StockCount(board) == 0 && WasteCount(board) == 0
        && !Enumerable.Range(Size, Size * (Size - 1)).Any(c => IsTableau(c) && IsFaceDown(board, c));
    public static int WasteCount(Board board) => board.GetCount(WasteCountCell);
    /// <summary>How many times the waste has been turned back over.</summary>
    public static int Passes(Board board) => board.GetCount(PassesCell);

    /// <summary>Cards in column <paramref name="col"/>.</summary>
    public static int Height(Board board, int col)
    {
        int h = 0;
        while (h < Depth && board[Tableau(col, h)] != Player.None) h++;
        return h;
    }

    /// <summary>The top rank on a suit's foundation, 0 if empty.</summary>
    public static int FoundationRank(Board board, int suit) => CardAt(board, Foundation(suit)) is var c and >= 0 ? Card.Rank(c) : 0;

    private static int Stock(Board board, int i) => board.GetCount(StockSlot(i)) - 1;
    private static int Waste(Board board, int i) => board.GetCount(WasteSlot(i)) - 1;
    private static int WasteTop(Board board) => WasteCount(board) > 0 ? Waste(board, WasteCount(board) - 1) : -1;

    /// <summary>The waste's top three cards, top first (-1 where there are fewer), for drawing the fan.</summary>
    public static (int Top, int Second, int Third) WasteFan(Board board)
    {
        int n = WasteCount(board);
        return (n > 0 ? Waste(board, n - 1) : -1, n > 1 ? Waste(board, n - 2) : -1, n > 2 ? Waste(board, n - 3) : -1);
    }

    // ── Writing the cards ───────────────────────────────────────────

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

    private static void SetStock(Board board, List<int> cards)
    {
        for (int i = 0; i < 24; i++) board.SetCount(StockSlot(i), i < cards.Count ? cards[i] + 1 : 0);
        board.SetCount(StockCountCell, cards.Count);
    }

    private static void SetWaste(Board board, List<int> cards)
    {
        for (int i = 0; i < 24; i++) board.SetCount(WasteSlot(i), i < cards.Count ? cards[i] + 1 : 0);
        board.SetCount(WasteCountCell, cards.Count);
    }

    /// <summary>Sets the stock (last card on top) and the waste (last card on top), for tests and set positions.</summary>
    public static void SetPiles(Board board, IEnumerable<int> stock, IEnumerable<int> waste)
    {
        SetStock(board, stock.ToList());
        SetWaste(board, waste.ToList());
        ShowPiles(board);
    }

    private static List<int> StockList(Board board) => Enumerable.Range(0, StockCount(board)).Select(i => Stock(board, i)).ToList();
    private static List<int> WasteList(Board board) => Enumerable.Range(0, WasteCount(board)).Select(i => Waste(board, i)).ToList();

    /// <summary>Redraws the stock and waste cells from the hidden piles: the stock a face-down pack, the waste its top card(s).</summary>
    private static void ShowPiles(Board board)
    {
        if (StockCount(board) > 0) { board.MakeMove(StockCell, Player.X, PieceType.Pawn); board.SetCount(StockCell, FaceDown + StockCount(board)); }
        else Clear(board, StockCell);

        var (a, b, c) = WasteFan(board);
        if (a < 0) { Clear(board, WasteCell); return; }
        board.MakeMove(WasteCell, Player.X, PieceType.Pawn);
        // The top card + 1, and in Draw three the two beneath it as further base-53 digits, for the fan.
        int fan = a + 1;
        if (DrawCount(board) == 3) fan += 53 * (b + 1) + 53 * 53 * (c + 1);
        board.SetCount(WasteCell, fan);
    }

    /// <summary>The waste cell's count as cards, top first: what <see cref="ShowPiles"/> wrote.</summary>
    public static int[] FanOf(int count)
    {
        var cards = new List<int>();
        for (int k = 0; k < 3 && count > 0; k++, count /= 53) if (count % 53 > 0) cards.Add(count % 53 - 1);
        return [.. cards];
    }

    // ── Setting up ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        // The pack waits face down on the stock until the deal.
        board.MakeMove(StockCell, Player.X, PieceType.Pawn);
        board.SetCount(StockCell, FaceDown + Card.Count);
    }

    /// <summary>The order of the pack for deal <paramref name="number"/>: the same every time.</summary>
    public static int[] Shuffle(int number)
    {
        var pack = Enumerable.Range(0, Card.Count).ToArray();
        var random = new Random(number);
        for (int i = pack.Length - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (pack[i], pack[j]) = (pack[j], pack[i]);
        }
        return pack;
    }

    private static void Deal(Board board, int number)
    {
        var pack = Shuffle(number);
        int next = 0;
        for (int row = 0; row < Columns; row++)
            for (int col = row; col < Columns; col++)
                Put(board, Tableau(col, row), pack[next++], faceDown: col != row);
        // The rest is the stock; its last card is on top.
        SetStock(board, pack[next..].ToList());
        SetWaste(board, []);
        board.SetCount(DealCell, number);
        ShowPiles(board);
    }

    // ── Moves ───────────────────────────────────────────────────────

    public static bool IsDeal(int from) => from > DealFrom && from <= DealFrom + MaxDeal;

    /// <summary>A card may go onto <paramref name="onto"/> in a column: one lower and the other colour.</summary>
    private static bool Builds(int card, int onto) => Card.Rank(card) == Card.Rank(onto) - 1 && Card.IsRed(card) != Card.IsRed(onto);

    private static bool GoesHome(Board board, int card) => FoundationRank(board, Card.Suit(card)) == Card.Rank(card) - 1;

    /// <summary>Where a card (heading a run of <paramref name="run"/> cards) could go in the columns: a top card's cell, or an empty column's first cell.</summary>
    private static IEnumerable<int> ColumnTargets(Board board, int card, int fromCol = -1)
    {
        for (int col = 0; col < Columns; col++)
        {
            if (col == fromCol) continue;
            int h = Height(board, col);
            if (h == 0) { if (Card.Rank(card) == 13) yield return Tableau(col, 0); }
            else if (h < Depth && CardAt(board, Tableau(col, h - 1)) is var top && !IsFaceDown(board, Tableau(col, h - 1)) && Builds(card, top))
                yield return Tableau(col, h - 1);
        }
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (player != Player.X || !IsValidBoard(board) || Won(board)) return [];
        if (!IsDealt(board)) return [-1]; // the deal, played from its button or by clicking the pack
        return Enumerable.Range(0, Size * Size).Where(c => GetValidDestinations(board, c, player).Count > 0).ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (player != Player.X || !IsValidBoard(board)) return [];
        if (!IsDealt(board)) return from == -1 || IsDeal(from) ? [StockCell] : [];
        if (from < 0 || from >= Size * Size) return [];
        if (from == StockCell) return StockCount(board) + WasteCount(board) > 0 ? [WasteCell] : [];

        int card;
        var targets = new List<int>();
        if (from == WasteCell)
        {
            card = WasteTop(board);
            if (card < 0) return [];
            if (GoesHome(board, card)) targets.Add(Foundation(Card.Suit(card)));
            targets.AddRange(ColumnTargets(board, card));
            return targets;
        }
        if (IsFoundation(from))
        {
            card = CardAt(board, from);
            return card < 0 ? [] : ColumnTargets(board, card).ToList();
        }
        if (!IsTableau(from) || board[from] == Player.None || IsFaceDown(board, from)) return [];
        card = CardAt(board, from);
        int col = ColumnOf(from), depth = DepthOf(from), h = Height(board, col);
        if (depth == h - 1 && GoesHome(board, card)) targets.Add(Foundation(Card.Suit(card)));
        int run = h - depth;
        foreach (int t in ColumnTargets(board, card, col))
        {
            int landing = DepthOf(t) + (board[t] == Player.None ? 0 : 1);
            if (landing + run <= Depth) targets.Add(t);
        }
        return targets;
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!IsValidBoard(board)) throw new ArgumentException("Not a Klondike board.", nameof(board));
        if (IsDeal(from))
        {
            if (IsDealt(board)) throw new InvalidOperationException("The cards are already dealt.");
            Deal(board, from - DealFrom);
            return;
        }
        if (!IsDealt(board)) throw new InvalidOperationException("Deal with an encoded deal move first.");
        if (!GetValidDestinations(board, from, player).Contains(to))
            throw new InvalidOperationException("That card can't go there.");

        bool progress = false;
        if (from == StockCell)
        {
            var stock = StockList(board);
            var waste = WasteList(board);
            if (stock.Count == 0)
            {
                // Turn the waste back over: its first card is the stock's top again.
                waste.Reverse();
                stock = waste;
                waste = [];
                board.SetCount(PassesCell, Passes(board) + 1);
            }
            else
            {
                for (int k = 0; k < DrawCount(board) && stock.Count > 0; k++)
                {
                    waste.Add(stock[^1]);
                    stock.RemoveAt(stock.Count - 1);
                }
            }
            SetStock(board, stock);
            SetWaste(board, waste);
        }
        else
        {
            // Lift the cards: one from the waste or a foundation, or a run from a column.
            var lifted = new List<int>();
            if (from == WasteCell)
            {
                var waste = WasteList(board);
                lifted.Add(waste[^1]);
                waste.RemoveAt(waste.Count - 1);
                SetWaste(board, waste);
            }
            else if (IsFoundation(from))
            {
                int card = CardAt(board, from);
                lifted.Add(card);
                if (Card.Rank(card) == 1) Clear(board, from);
                else Put(board, from, card - 1);
            }
            else
            {
                int col = ColumnOf(from), h = Height(board, col);
                for (int d = DepthOf(from); d < h; d++)
                {
                    lifted.Add(CardAt(board, Tableau(col, d)));
                    Clear(board, Tableau(col, d));
                }
                // Turn over the card the run uncovered.
                int under = DepthOf(from) - 1;
                if (under >= 0 && IsFaceDown(board, Tableau(col, under)))
                {
                    Put(board, Tableau(col, under), CardAt(board, Tableau(col, under)));
                    progress = true;
                }
            }

            if (IsFoundation(to))
            {
                Put(board, to, lifted[0]);
                progress = true;
            }
            else
            {
                int col = ColumnOf(to), landing = board[to] == Player.None ? DepthOf(to) : DepthOf(to) + 1;
                for (int k = 0; k < lifted.Count; k++) Put(board, Tableau(col, landing + k), lifted[k]);
            }
        }
        board.SetCount(QuietCell, progress ? 0 : board.GetCount(QuietCell) + 1);
        ShowPiles(board);
    }

    // ── Result ──────────────────────────────────────────────────────

    private static bool Won(Board board) => Enumerable.Range(0, 4).All(s => FoundationRank(board, s) == 13);

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || !IsDealt(board)) return GameResult.InProgress;
        if (Won(board)) return GameResult.XWins;
        if (board.GetCount(QuietCell) >= QuietLimit || !UsefulMoves(board).Any()) return GameResult.OWins;
        return GameResult.InProgress;
    }

    /// <summary>
    /// The moves that can get somewhere: a card to a foundation; a run that turns a card over, or clears a
    /// column a king is waiting for; a run that uncovers a card that can go home; and any card in the stock
    /// or waste that has somewhere to go (it can be reached by turning the stock). Drawing doesn't count,
    /// and nor do moves down from a foundation. With none, the game is lost.
    /// </summary>
    public static IEnumerable<(int From, int To)> UsefulMoves(Board board)
    {
        // Cards to the foundations, from a column's top.
        for (int col = 0; col < Columns; col++)
        {
            int h = Height(board, col);
            if (h > 0 && !IsFaceDown(board, Tableau(col, h - 1)) && GoesHome(board, CardAt(board, Tableau(col, h - 1))))
                yield return (Tableau(col, h - 1), Foundation(Card.Suit(CardAt(board, Tableau(col, h - 1)))));
        }

        bool kingWaiting = TalonCards(board).Any(c => Card.Rank(c) == 13);
        for (int col = 0; col < Columns && !kingWaiting; col++)
        {
            int h = Height(board, col);
            for (int d = 1; d < h; d++)
                if (!IsFaceDown(board, Tableau(col, d)) && Card.Rank(CardAt(board, Tableau(col, d))) == 13) kingWaiting = true;
        }

        // Runs from the columns.
        for (int col = 0; col < Columns; col++)
        {
            int h = Height(board, col);
            for (int d = 0; d < h; d++)
            {
                int cell = Tableau(col, d);
                if (IsFaceDown(board, cell)) continue;
                int card = CardAt(board, cell);
                bool firstFaceUp = d == 0 || IsFaceDown(board, Tableau(col, d - 1));
                bool helps = firstFaceUp
                    ? d > 0 || (kingWaiting && Card.Rank(card) != 13)  // turns a card over, or frees the column for a king
                    : GoesHome(board, CardAt(board, Tableau(col, d - 1)));  // uncovers a card that can go home
                if (!helps) continue;
                foreach (int t in ColumnTargets(board, card, col))
                    if (DepthOf(t) + (board[t] == Player.None ? 0 : 1) + h - d <= Depth) { yield return (cell, t); break; }
            }
        }

        // The stock and waste: any card there with somewhere to go.
        foreach (int card in TalonCards(board))
        {
            if (GoesHome(board, card) || ColumnTargets(board, card).Any())
            {
                yield return (StockCell, WasteCell);
                yield break;
            }
        }
    }

    /// <summary>
    /// The stock and waste cards. Turning the stock again and again brings each of them to the top of the
    /// waste sooner or later (with three at a time, as the pack thins), so any of them may yet be played.
    /// </summary>
    private static IEnumerable<int> TalonCards(Board board) => StockList(board).Concat(WasteList(board));

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── The computer ────────────────────────────────────────────────

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        int home = Enumerable.Range(0, 4).Sum(s => FoundationRank(board, s));
        int hidden = Enumerable.Range(Size, Size * (Size - 1)).Count(c => IsTableau(c) && IsFaceDown(board, c));
        int score = home * 10 - hidden * 6;
        return maximizer == Player.X ? score : -score;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!IsValidBoard(board) || player != Player.X) return null;
        if (!IsDealt(board)) return Encode(DealFrom + _random.Next(1, MaxDeal + 1), StockCell);
        if (CheckResult(board) != GameResult.InProgress) return null;

        var useful = UsefulMoves(board).Where(m => m.From != StockCell).ToList();
        if (difficulty == Difficulty.Easy)
        {
            // A beginner: plays whatever useful thing catches the eye first, and otherwise turns the stock.
            var all = GetAvailableMoves(board, player).SelectMany(f => GetValidDestinations(board, f, player).Select(t => (f, t))).ToList();
            var fromWaste = all.Where(m => m.f == WasteCell).ToList();
            if (useful.Count > 0 && _random.Next(3) > 0) { var m = useful[_random.Next(useful.Count)]; return Encode(m.From, m.To); }
            if (fromWaste.Count > 0) { var m = fromWaste[_random.Next(fromWaste.Count)]; return Encode(m.f, m.t); }
            if (StockCount(board) + WasteCount(board) > 0) return Encode(StockCell, WasteCell);
            if (useful.Count > 0) { var m = useful[_random.Next(useful.Count)]; return Encode(m.From, m.To); }
            return all.Count > 0 ? Encode(all[0].f, all[0].t) : null;
        }

        // Medium and Hard: score every move that can help, and play the best; otherwise turn the stock.
        var candidates = new List<(int From, int To)>(useful);
        int wasteCard = WasteTop(board);
        if (wasteCard >= 0)
            foreach (int t in GetValidDestinations(board, WasteCell, player)) candidates.Add((WasteCell, t));
        if (candidates.Count > 0)
        {
            var best = candidates
                .Select(m => (Move: m, Score: Score(board, m, difficulty == Difficulty.Hard) + _random.NextDouble()))
                .MaxBy(x => x.Score);
            if (best.Score > 0 || StockCount(board) + WasteCount(board) == 0) return Encode(best.Move.From, best.Move.To);
        }
        return StockCount(board) + WasteCount(board) > 0 ? Encode(StockCell, WasteCell) : null;
    }

    private static int Encode(int from, int to) => (from + 1) * 10000 + to;

    /// <summary>How much good a move does; at most 0 means it's no better than turning the stock.</summary>
    private static double Score(Board board, (int From, int To) m, bool careful)
    {
        int card = m.From == WasteCell ? WasteTop(board) : CardAt(board, m.From);
        double score = 1;
        if (IsFoundation(m.To))
        {
            score += 50;
            // A low card is always safe to send home; a high one may still be wanted in the columns.
            int rank = Card.Rank(card), otherColour = Card.IsRed(card)
                ? Math.Min(FoundationRank(board, 0), FoundationRank(board, 3))
                : Math.Min(FoundationRank(board, 1), FoundationRank(board, 2));
            if (careful && rank > otherColour + 2) score -= 30;
        }
        if (IsTableau(m.From))
        {
            int col = ColumnOf(m.From), d = DepthOf(m.From);
            if (d > 0 && IsFaceDown(board, Tableau(col, d - 1)))
            {
                // Turning a card over: best from the column with the most still hidden.
                int hidden = 0;
                while (hidden < d && IsFaceDown(board, Tableau(col, hidden))) hidden++;
                score += 40 + hidden * 4;
            }
            else if (d == 0 && IsTableau(m.To))
            {
                // Clearing a column only helps if a king is ready for it; a king already at the bottom stays.
                score += Card.Rank(card) == 13 ? -100 : 20;
            }
        }
        if (m.From == WasteCell && IsTableau(m.To)) score += 15;
        if (IsTableau(m.To) && board[m.To] == Player.None && careful)
        {
            // A king into an empty column: prefer one that turns a card over, or from the waste.
            if (IsTableau(m.From) && (DepthOf(m.From) == 0 || !IsFaceDown(board, Tableau(ColumnOf(m.From), DepthOf(m.From) - 1)))) score -= 30;
        }
        return score;
    }

    // ── Words ───────────────────────────────────────────────────────

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (IsDeal(from)) return $"Deal #{from - DealFrom}";
        if (!IsValidBoard(before)) return null;
        if (from == StockCell) return StockCount(before) == 0 ? "Turn the waste over" : DrawCount(before) == 3 ? "Draw three" : "Draw";
        int card = from == WasteCell ? WasteTop(before) : CardAt(before, from);
        if (card < 0) return null;
        string what = IsTableau(from) && DepthOf(from) < Height(before, ColumnOf(from)) - 1
            ? $"{Card.Name(card)} and {Height(before, ColumnOf(from)) - 1 - DepthOf(from)} more"
            : Card.Name(card);
        if (IsFoundation(to)) return $"{what} home";
        if (before[to] == Player.None) return $"{what} to column {ColumnOf(to) + 1}";
        return $"{what} on {Card.Name(CardAt(before, to))}";
    }

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!IsValidBoard(board) || player != Player.X) return [];
        if (!IsDealt(board)) return [new GameAction("🃏 Deal", DealFrom + _random.Next(1, MaxDeal + 1), StockCell, Primary: true, Cell: StockCell)];
        if (CheckResult(board) != GameResult.InProgress) return [];
        if (StockCount(board) > 0) return [new GameAction(DrawCount(board) == 3 ? "Draw three" : "Draw a card", StockCell, WasteCell, Cell: StockCell)];
        if (WasteCount(board) > 0) return [new GameAction("↻ Turn the waste over", StockCell, WasteCell, Cell: StockCell)];
        return [];
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board)) return null;
        if (!IsDealt(board)) return "Shuffle and deal the cards to begin.";
        if (CheckResult(board) != GameResult.InProgress) return null;
        int home = Enumerable.Range(0, 4).Sum(s => FoundationRank(board, s));
        return $"Deal #{DealNumber(board)} · {home} of 52 cards home · {StockCount(board)} in the stock";
    }
}
