using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// A card game's whole position, read from and written to a <see cref="Board"/>, so the rules built on
/// <see cref="CardRules"/> work with hands and piles rather than cells.
/// <para>
/// Board cells, on a 25×25 grid of which 20 columns and 15 rows show. Row 0: each seat's plate (what it bid or
/// called), each seat's pile of cards won, the stock, the turned-up card. Rows 1 and 2: the cards on the table
/// (a trick keeps one cell a seat). Rows 3 to 14: the hands, two rows a seat. The rows below hold the game's
/// numbers, where every card that has been seen is, and the order of the stock. A card's count is the card + 1.
/// </para>
/// </summary>
public sealed class CardTable
{
    public const int Size = 25, Columns = 20, Rows = 15, MaxSeats = 6, HandSlots = 40, TableSlots = 40, Cards = 100, NumberCount = 60;
    public const int PlateStart = 0, PileStart = 6, StockCell = 12, TurnedCell = 13, DoubledCell = 15;
    public const int TableStart = 25, HandStart = 75, NumberStart = 375, WhereStart = 435, StockStart = 535;
    private const int StockSlots = 90;

    /// <summary>Marks a card as known to be in a seat's hand (added to the seat's number in <see cref="Where"/>).</summary>
    public const int InHand = 10;
    /// <summary>Marks a card as out of the hand's play, taken by nobody.</summary>
    public const int Gone = 9;
    /// <summary>Lies in <see cref="Table"/> for a card played face down. Which one it was nobody sees: it goes under the stock.</summary>
    public const int FaceDown = 99;

    private const int TurnAt = 0, StageAt = 1, DealerAt = 2, HandNoAt = 3, LeaderAt = 4, CountAt = 5, OpenAt = 6, AsideAt = 7, ScoreAt = 8, VoidAt = 14;
    /// <summary>The first number free for a game's own use, in <see cref="Numbers"/>. Trick games keep theirs from Free + 26 on.</summary>
    public const int Free = 20;

    /// <summary>The seats at the table.</summary>
    public int Players { get; private init; }
    /// <summary>
    /// Whether two people play four seats between them. Seats 0 and 1 are the hands, and 2 and 3 the cards lying
    /// face up before the same two. The leader and the other player play from the leader's kind of cards, and then
    /// each from their other kind. The rules mark such a board with <see cref="Double"/> when it is set up.
    /// </summary>
    public bool Doubled { get; init; }
    public static void Double(Board board) => board.SetCount(DoubledCell, 1);
    /// <summary>The seat of the person who plays a seat.</summary>
    public int Person(int seat) => Doubled ? seat % 2 : seat;
    /// <summary>On a doubled table, the face-up cards that lie on a face-down one.</summary>
    public HashSet<int> Covering { get; private init; } = [];
    public int Variant { get; private init; }

    /// <summary>The game's numbers; those from <see cref="Free"/> on are its own. Any of them may be negative.</summary>
    public int[] Numbers { get; private init; } = new int[NumberCount + ExtraCount];
    // Additional public counters fit in the five unused columns to the right
    // of each row. Keep the original counter, card and stock offsets intact.
    private const int ExtraCount = 12;
    private static int ExtraCell(int k) => TableStart + Columns + k / 5 * Size + k % 5;
    public List<int>[] Hands { get; private init; } = [];
    /// <summary>The cards on the table by slot, −1 for none.</summary>
    public int[] Table { get; private init; } = new int[TableSlots];
    /// <summary>What each seat's plate says (see <see cref="CardWords.Plate"/>); 0 for no plate.</summary>
    public int[] Plates { get; private init; } = new int[MaxSeats];
    /// <summary>How many cards or tricks each seat's face-down pile shows.</summary>
    public int[] Piles { get; private init; } = new int[MaxSeats];
    /// <summary>The cards still to draw, the next one last.</summary>
    public List<int> Stock { get; private init; } = [];
    /// <summary>The card turned up beside the stock, or −1.</summary>
    public int Turned { get; set; } = -1;
    /// <summary>Where each card seen so far is: 0 unseen, a seat + 1 for a card it took, <see cref="Gone"/>, or <see cref="InHand"/> + a seat + 1 for a card everyone knows it holds.</summary>
    public int[] Where { get; private init; } = new int[TwoPacks];
    // Keep the original 100 locations and stock offsets. Eight unused header cells
    // hold public locations for the last eight physical cards of a second pack.
    public const int TwoPacks = 2 * Card.WithJokers;
    private const int ExtraWhere = 16;
    /// <summary>The cards the player to move has picked out, for plays of several cards.</summary>
    public HashSet<int> Picked { get; private init; } = [];

    /// <summary>The seat to move.</summary>
    public int Turn { get => Numbers[TurnAt]; set => Numbers[TurnAt] = value; }
    /// <summary>The stage of the hand; 0 is always "waiting for the deal".</summary>
    public int Stage { get => Numbers[StageAt]; set => Numbers[StageAt] = value; }
    public int Dealer { get => Numbers[DealerAt]; set => Numbers[DealerAt] = value; }
    /// <summary>How many hands have been dealt.</summary>
    public int HandNo { get => Numbers[HandNoAt]; set => Numbers[HandNoAt] = value; }
    /// <summary>Who led to the trick on the table.</summary>
    public int Leader { get => Numbers[LeaderAt]; set => Numbers[LeaderAt] = value; }
    /// <summary>How many cards the trick on the table has.</summary>
    public int TrickCount { get => Numbers[CountAt]; set => Numbers[CountAt] = value; }
    /// <summary>A bit for each seat whose hand lies open on the table.</summary>
    public int Open { get => Numbers[OpenAt]; set => Numbers[OpenAt] = value; }

    public static bool BetweenHands(Board board) =>
        board.GetCount(NumberStart + StageAt) == 0 && board.GetCount(NumberStart + HandNoAt) > 0;

    public static bool HasOpenHands(Board board) => board.GetCount(NumberStart + OpenAt) != 0;

    /// <summary>Whether partners have shown each other their hands (the seats opposite).</summary>
    public bool PartnersShow { get => (Open >> 8 & 1) == 1; set => Open = value ? Open | 256 : Open & ~256; }

    /// <summary>Shows only one side's partners each other's hands (0 or 1), or with −1 nobody's.</summary>
    public void ShowSide(int side) => Open = side < 0 ? 0 : 512 << side;
    private bool Shows(int seat) => PartnersShow || (Open >> 9 + seat % 2 & 1) == 1;

    /// <summary>Whether one seat may look at another's hand.</summary>
    public bool Sees(int seat, int other) => Person(seat) == Person(other) || (Open >> other & 1) == 1 || Shows(seat) && (seat + 2) % Players == other;

    public int Score(int side) => Numbers[ScoreAt + side];
    public void AddScore(int side, int points) => Numbers[ScoreAt + side] += points;
    public void SetScore(int side, int points) => Numbers[ScoreAt + side] = points;
    /// <summary>The suits (bits) a seat has shown it has none of.</summary>
    public int Voids(int seat) => Numbers[VoidAt + seat];
    public void ShowVoid(int seat, int suit) => Numbers[VoidAt + seat] |= 1 << suit;

    /// <summary>The seat that has laid its cards down and takes no part, or −1.</summary>
    public int Aside { get => Numbers[AsideAt] % 10 - 1; set => Numbers[AsideAt] = value + 1; }
    /// <summary>With three to a side, both partners of a lone player lie down.</summary>
    public void SetAside(int seat, int other) => Numbers[AsideAt] = seat + 1 + (other + 1) * 10;
    /// <summary>These seats take no part in the hand; a digit each.</summary>
    public void SitOut(IEnumerable<int> seats) => Numbers[AsideAt] = seats.Aggregate(0, (n, s) => n * 10 + s + 1);
    public bool IsAside(int seat)
    {
        for (int n = Numbers[AsideAt]; n > 0; n /= 10) if (n % 10 == seat + 1) return true;
        return false;
    }
    /// <summary>How many cards make a trick.</summary>
    public int TrickSize
    {
        get
        {
            int size = Players;
            for (int n = Numbers[AsideAt]; n > 0; n /= 10) size--;
            return size;
        }
    }
    /// <summary>Whether the trick on the table is finished.</summary>
    public bool TrickFull => TrickCount == TrickSize;

    /// <summary>The seat after this one, passing over one that is sitting out.</summary>
    public int Next(int seat)
    {
        if (Doubled) return Leader ^ (((seat ^ Leader) + 1) % 4);
        do seat = (seat + 1) % Players; while (IsAside(seat));
        return seat;
    }

    public CardTable(int players, int variant = 0)
    {
        Players = players;
        Variant = variant;
        Hands = Enumerable.Range(0, players).Select(_ => new List<int>()).ToArray();
        Array.Fill(Table, -1);
    }

    public CardTable Clone() => new(Players, Variant)
    {
        Numbers = (int[])Numbers.Clone(),
        Hands = Hands.Select(h => new List<int>(h)).ToArray(),
        Table = (int[])Table.Clone(),
        Plates = (int[])Plates.Clone(),
        Piles = (int[])Piles.Clone(),
        Stock = [.. Stock],
        Turned = Turned,
        Where = (int[])Where.Clone(),
        Picked = [.. Picked],
        Doubled = Doubled,
        Covering = [.. Covering],
    };

    /// <summary>Clears the table for a new hand: everything but the scores, the dealer and the number of hands.</summary>
    public void Clear()
    {
        foreach (var hand in Hands) hand.Clear();
        ClearTable();
        Array.Clear(Plates);
        Array.Clear(Piles);
        Stock.Clear();
        Turned = -1;
        Array.Clear(Where);
        Picked.Clear();
        Covering.Clear();
        Open = 0;
        Aside = -1;
        for (int s = 0; s < MaxSeats; s++) Numbers[VoidAt + s] = 0;
        Array.Clear(Numbers, Free, Numbers.Length - Free);
    }

    public void ClearTable()
    {
        Array.Fill(Table, -1);
        TrickCount = 0;
    }

    /// <summary>The trick on the table in the order it was played.</summary>
    public List<(int Seat, int Card)> Trick()
    {
        var trick = new List<(int, int)>(TrickCount);
        for (int k = 0, seat = Leader; k < TrickCount; k++, seat = Next(seat)) trick.Add((seat, Table[seat]));
        return trick;
    }

    // ── On the board ────────────────────────────────────────────────

    public static int HandCell(int seat, int slot) => HandStart + seat * 2 * Size + slot / Columns * Size + slot % Columns;
    public static bool IsHandCell(int cell) => cell >= HandStart && cell < HandStart + MaxSeats * 2 * Size && cell % Size < Columns;
    public static int HandSeat(int cell) => (cell - HandStart) / (2 * Size);
    public static int HandSlot(int cell) => (cell - HandStart) / Size % 2 * Columns + cell % Size;
    public static int TableCell(int slot) => TableStart + slot / Columns * Size + slot % Columns;
    public static bool IsTableCell(int cell) => cell >= TableStart && cell < TableStart + 2 * Size && cell % Size < Columns;
    public static int TableSlot(int cell) => (cell - TableStart) / Size * Columns + cell % Size;
    public static bool IsPlate(int cell) => cell is >= PlateStart and < PlateStart + MaxSeats;
    public static bool IsPile(int cell) => cell is >= PileStart and < PileStart + MaxSeats;

    private static int Fold(int n) => n >= 0 ? n * 2 : -n * 2 - 1;
    private static int Unfold(int n) => n % 2 == 0 ? n / 2 : -(n + 1) / 2;

    public static CardTable Load(Board board)
    {
        bool doubled = board.GetCount(DoubledCell) > 0;
        var t = new CardTable(doubled ? 4 : board.Players, board.Variant) { Doubled = doubled };
        for (int k = 0; k < NumberCount; k++) t.Numbers[k] = Unfold(board.GetCount(NumberStart + k));
        for (int k = 0; k < ExtraCount; k++) t.Numbers[NumberCount + k] = Unfold(board.GetCount(ExtraCell(k)));
        for (int k = 0; k < Cards; k++) t.Where[k] = board.GetCount(WhereStart + k);
        for (int k = Cards; k < TwoPacks; k++) t.Where[k] = board.GetCount(ExtraWhere + k - Cards);
        for (int k = 0; k < StockSlots && board.GetCount(StockStart + k) > 0; k++) t.Stock.Add(board.GetCount(StockStart + k) - 1);
        t.Turned = board.GetCount(TurnedCell) - 1;
        for (int k = 0; k < TableSlots; k++) t.Table[k] = board.GetCount(TableCell(k)) - 1;
        for (int s = 0; s < MaxSeats; s++) { t.Plates[s] = board.GetCount(PlateStart + s); t.Piles[s] = board.GetCount(PileStart + s); }
        for (int s = 0; s < t.Players; s++)
            for (int k = 0; k < HandSlots; k++)
            {
                int cell = HandCell(s, k), n = board.GetCount(cell);
                if (n == 0) break;
                t.Hands[s].Add(n - 1);
                if (board.GetPiece(cell) == PieceType.King) t.Picked.Add(n - 1);
                if (doubled && board.GetPiece(cell) == PieceType.Bishop) t.Covering.Add(n - 1);
            }
        return t;
    }

    public void Save(Board board)
    {
        for (int k = 0; k < NumberCount; k++) board.SetCount(NumberStart + k, Fold(Numbers[k]));
        for (int k = 0; k < ExtraCount; k++) board.SetCount(ExtraCell(k), Fold(Numbers[NumberCount + k]));
        for (int k = 0; k < Cards; k++) board.SetCount(WhereStart + k, Where[k]);
        for (int k = Cards; k < TwoPacks; k++) board.SetCount(ExtraWhere + k - Cards, Where[k]);
        for (int k = 0; k < StockSlots; k++) board.SetCount(StockStart + k, k < Stock.Count ? Stock[k] + 1 : 0);
        Put(board, StockCell, Stock.Count, Player.None);
        Put(board, TurnedCell, Turned + 1, Player.None);
        for (int k = 0; k < TableSlots; k++) Put(board, TableCell(k), Table[k] + 1, k < Players ? (Player)(Person(k) + 1) : Player.None);
        for (int s = 0; s < MaxSeats; s++)
        {
            Put(board, PlateStart + s, Plates[s], (Player)(s + 1), PieceType.Mark);
            Put(board, PileStart + s, Piles[s], (Player)(s + 1), PieceType.Hit);
        }
        for (int s = 0; s < Players; s++)
            for (int k = 0; k < HandSlots; k++)
                Put(board, HandCell(s, k), k < Hands[s].Count ? Hands[s][k] + 1 : 0, (Player)(Person(s) + 1),
                    k < Hands[s].Count && Picked.Contains(Hands[s][k]) ? PieceType.King : k < Hands[s].Count && Covering.Contains(Hands[s][k]) ? PieceType.Bishop : (Open >> s & 1) == 1 ? PieceType.Queen : Shows(s) ? PieceType.Rook : PieceType.Pawn);
    }

    private static void Put(Board board, int cell, int count, Player owner, PieceType piece = PieceType.Pawn)
    {
        board.UndoMove(cell);
        if (count <= 0) return;
        board.MakeMove(cell, owner, piece);
        board.SetCount(cell, count);
    }
}
