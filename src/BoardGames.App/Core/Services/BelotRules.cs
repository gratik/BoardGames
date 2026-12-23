using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Belot, the Bulgarian form of belote, played across the Balkans, as the Bulgarian Belot Federation's rules
/// give it, hand after hand until a side reaches 151:
/// <list type="bullet">
/// <item>Four players in two partnerships (X with player 3, O with player 4) and a 32-card pack, 7 to ace.
/// Five cards each, then an auction, then three more each.</item>
/// <item>From the dealer's left, each player passes or names a higher contract: clubs, diamonds, hearts or
/// spades as trumps, then No trumps, then All trumps. Three passes after a bid end the auction; four passes at
/// the start throw the hand in.</item>
/// <item>Follow suit. With a trump suit: if you can't follow and an opponent is winning, trump; a trump played
/// on trumps must beat them if it can. In All trumps every suit ranks as trumps and you must beat the cards of
/// the suit led if you can. In No trumps just follow suit.</item>
/// <item>Trumps rank J 9 A 10 K Q 8 7 and score J 20, 9 14, A 11, 10 10, K 4, Q 3; other suits rank A 10 K Q
/// J 9 8 7 and score A 11, 10 10, K 4, Q 3, J 2. The last trick is worth 10; taking every trick (valat) 90 more.</item>
/// <item>Declarations (not in No trumps): runs of three (tierce) 20, four (quarte) 50, five (quint) 100; four
/// jacks 200, four nines 150, four aces, kings, queens or tens 100; the king and queen of a trump suit
/// together (belot) 20. Only the side with the best run scores runs, and only the side with the best four
/// scores fours.</item>
/// <item>Points become game points, a tenth (No trumps doubled first). If the bidders take more points than
/// the other side, each side scores its own; if fewer, the other side scores everything.</item>
/// </list>
/// That is the simple game: no doubling, declarations are worked out for you, and equal points lose the bidders'
/// points. The <see cref="Full"/> rule sets add contra and recontra, declarations made by the player with their
/// first card (<see cref="Announcements"/>), points left hanging after a tie, exact rounding, and play going
/// round to the right. The <see cref="Bela"/> rule sets are the Croatian game: six cards seen before choosing
/// trumps, a dealer who must choose, and plain points to 1001; a player dealt all eight cards of a suit wins the game
/// by declaring them, and two of the sets let the other side say kontra (<see cref="Kontra"/>). Each shuffle is part of its deal move (a seed).
/// <para>
/// Board cells follow <see cref="WhistRules"/>: row 0 the bookkeeping, row 1 the scores, row 7 the trick
/// (<see cref="TrickStart"/>) and tricks won (<see cref="WonStart"/>), row 8 the bids (<see cref="BidStart"/>,
/// count = bid code + 1), rows 10–12 the hands. A card's count is the card + 1.
/// </para>
/// </summary>
public sealed class BelotRules : IGameRules, IAiMoveProvider, IGameActions, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.Belot;

    public const int Size = 20, Seats = 4, HandSize = 8;
    public const int TurnCell = 0, StageCell = 1, DealerCell = 2, LeaderCell = 3, TrickCountCell = 4, ContractCell = 5,
        HandNoCell = 6, TricksPlayedCell = 7, SeedCell = 8, BidderCell = 9, VoidStart = 10, PassesCell = 14,
        DoubleCell = 15, HangCell = 16, ValatCell = 17, EightCell = 18;
    public const int ScoreStart = 20, LastStart = 26, PointsStart = 30, DeclStart = 34, BelotStart = 36, AnnounceStart = 40;
    public const int TrickStart = 140, WonStart = 150, DealSpot = 159, BidStart = 160;
    public const int HandStart = 200, HandSlots = 13;
    public const int DealFrom = 1000, BidFrom = 900, AnnounceFrom = 500, Seeds = 100_000;
    /// <summary>Bid codes: 0 pass, 1–4 a trump suit (clubs, diamonds, hearts, spades), 5 No trumps, 6 All trumps, 7 contra, 8 recontra.</summary>
    public const int Pass = 0, NoTrumps = 5, AllTrumps = 6, Contra = 7, Recontra = 8;
    public static readonly int[] PlayerCounts = [4];
    public static readonly string[] Variants = 
    [
        "Game to 151", "Short game to 76", "Game to 151, full Bulgarian rules", "Short game to 76, full Bulgarian rules",
        "Bela to 1001, Croatian rules", "Short bela to 501, Croatian rules",
        "Bela to 1001, with kontra", "Short bela to 501, with kontra",
    ];

    /// <summary>The card suit of a trump bid 1–4 (♣ ♦ ♥ ♠).</summary>
    public static int SuitOfBid(int code) => code switch { 1 => 3, 2 => 2, 3 => 1, _ => 0 };
    public static int BidOfSuit(int suit) => suit switch { 3 => 1, 2 => 2, 1 => 3, _ => 4 };

    public enum Stage { Deal = 0, Play = 1, Bid = 2, Kontra = 3 }

    private readonly Random _random;

    public BelotRules() : this(new Random()) { }

    public BelotRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1 && board.Players == Seats;

    public static int Target(Board board) => board.Variant switch { 1 or 3 => 76, 4 or 6 => 1001, 5 or 7 => 501, _ => 151 };

    /// <summary>The full Bulgarian rules: contra, declaring as you play, hanging points and exact rounding.</summary>
    public static bool Full(Board board) => board.Variant is 2 or 3;
    /// <summary>The Croatian game.</summary>
    public static bool Bela(Board board) => board.Variant is >= 4 and <= 7;
    /// <summary>Bela in which the side that didn't choose trumps may say kontra once it has seen all its cards.</summary>
    public static bool Kontra(Board board) => board.Variant is 6 or 7;
    /// <summary>The side that won outright by declaring all eight cards of a suit, or −1.</summary>
    public static int EightSide(Board board) => board.GetCount(EightCell) - 1;
    /// <summary>Whether the players declare for themselves, and play goes round to the right.</summary>
    public static bool Announcing(Board board) => Full(board) || Bela(board);

    /// <summary>Seats from one turn to the next: 1, or 3 (one back) where play goes round to the right.</summary>
    private static int Step(Board board) => Announcing(board) ? Seats - 1 : 1;
    private static int Next(Board board, int seat) => (seat + Step(board)) % Seats;
    /// <summary>What the points are multiplied by: 1, 2 after contra, 4 after recontra.</summary>
    public static int Multiplier(Board board) => 1 << board.GetCount(DoubleCell);

    // ── Seats, sides and cards ──────────────────────────────────────

    public static int SeatOf(Player p) => (int)p - 1;
    public static Player PlayerAt(int seat) => (Player)(seat + 1);
    public static int SideOf(int seat) => seat % 2;

    public static int HandCell(int seat, int slot) => HandStart + seat * HandSlots + slot;
    public static bool IsHandCell(int cell) => cell >= HandStart && cell < HandStart + Seats * HandSlots;
    public static int HandSeat(int cell) => (cell - HandStart) / HandSlots;
    public static int TrickCell(int seat) => TrickStart + seat;
    public static bool IsTrickCell(int cell) => cell >= TrickStart && cell < TrickStart + Seats;
    public static int BidCell(int seat) => BidStart + seat;

    public static Stage StageOf(Board board) => (Stage)board.GetCount(StageCell);
    public static Player ToMove(Board board) => PlayerAt(board.GetCount(TurnCell));
    public static int Score(Board board, int side) => board.GetCount(ScoreStart + side);
    public static int? Last(Board board, int side) => board.GetCount(LastStart + side) == 0 ? null : board.GetCount(LastStart + side) - 1;
    /// <summary>The contract's bid code (0 until the auction is won).</summary>
    public static int Contract(Board board) => board.GetCount(ContractCell);
    public static int Bidder(Board board) => board.GetCount(BidderCell) - 1;
    /// <summary>A seat's latest call this deal, or −1 before it has spoken.</summary>
    public static int Bid(Board board, int seat) => board.GetCount(BidCell(seat)) - 1;
    public static int TricksOf(Board board, int seat) => board.GetCount(WonStart + seat);

    public static readonly int[] Pack = Enumerable.Range(0, Card.Count).Where(c => Card.Rank(c) is 1 or >= 7).ToArray();

    /// <summary>Whether a card ranks as a trump under a contract.</summary>
    public static bool IsTrump(int card, int contract) => contract == AllTrumps || contract is >= 1 and <= 4 && Card.Suit(card) == SuitOfBid(contract);

    /// <summary>Order within a suit, 1 (lowest) to 8.</summary>
    public static int Strength(int card, bool trump) => BalootRules.Strength(card, trump);
    public static int Points(int card, int contract) => BalootRules.Points(card, IsTrump(card, contract));

    public static int Winning(IReadOnlyList<(int Seat, int Card)> trick, int contract)
    {
        int trumps = contract is >= 1 and <= 4 ? SuitOfBid(contract) : -1;
        var best = trick[0];
        foreach (var t in trick.Skip(1))
        {
            bool bestTrump = Card.Suit(best.Card) == trumps, trump = Card.Suit(t.Card) == trumps;
            if (trump && !bestTrump) best = t;
            else if (Card.Suit(t.Card) == Card.Suit(best.Card) && Strength(t.Card, IsTrump(t.Card, contract)) > Strength(best.Card, IsTrump(best.Card, contract))) best = t;
        }
        return best.Seat;
    }

    public static List<int> Hand(Board board, int seat)
    {
        var cards = new List<int>();
        for (int j = 0; j < HandSlots && board.GetCount(HandCell(seat, j)) > 0; j++) cards.Add(board.GetCount(HandCell(seat, j)) - 1);
        return cards;
    }

    public static List<(int Seat, int Card)> Trick(Board board)
    {
        int leader = board.GetCount(LeaderCell), n = board.GetCount(TrickCountCell), step = Step(board);
        var trick = new List<(int, int)>();
        for (int k = 0; k < n; k++)
        {
            int seat = (leader + k * step) % Seats;
            trick.Add((seat, board.GetCount(TrickCell(seat)) - 1));
        }
        return trick;
    }

    private static void SetHand(Board board, int seat, IEnumerable<int> cards, int contract)
    {
        var sorted = cards.OrderBy(c => contract is >= 1 and <= 4 && Card.Suit(c) == SuitOfBid(contract) ? 1 : 0)
            .ThenBy(c => Card.Suit(c) switch { 2 => 0, 3 => 1, 1 => 2, _ => 3 })
            .ThenBy(c => Strength(c, IsTrump(c, contract))).ToList();
        for (int j = 0; j < HandSlots; j++)
        {
            int cell = HandCell(seat, j);
            board.UndoMove(cell);
            if (j >= sorted.Count) continue;
            board.MakeMove(cell, PlayerAt(seat), PieceType.Pawn);
            board.SetCount(cell, sorted[j] + 1);
        }
    }

    private static void SetCard(Board board, int cell, int card, Player owner = Player.None)
    {
        board.UndoMove(cell);
        if (card < 0) return;
        board.MakeMove(cell, owner, PieceType.Pawn);
        board.SetCount(cell, card + 1);
    }

    private static void SetPile(Board board, int cell, int count)
    {
        board.UndoMove(cell);
        if (count > 0) board.MakeMove(cell, Player.None, PieceType.Pawn);
        board.SetCount(cell, count);
    }

    // ── Setting up ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        board.SetCount(DealerCell, 0);
    }

    /// <summary>The cards each player sees before the auction.</summary>
    private static int FirstCards(Board board) => Bela(board) ? 6 : 5;

    /// <summary>A seat's place in the deal, 0 for the player after the dealer.</summary>
    private static int Place(Board board, int seat, int dealer) => (Step(board) * (seat - dealer) + 4 * Seats - 1) % Seats;

    private static void Deal(Board board, int seed, int dealer)
    {
        var pack = BalootRules.Shuffled(seed);
        int first = FirstCards(board);
        for (int seat = 0; seat < Seats; seat++)
        {
            SetHand(board, seat, pack.Skip(Place(board, seat, dealer) * first).Take(first), 0);
            SetCard(board, TrickCell(seat), -1);
            SetPile(board, WonStart + seat, 0);
            board.UndoMove(BidCell(seat));
            board.SetCount(VoidStart + seat, 0);
        }
        for (int side = 0; side < 2; side++)
        {
            board.SetCount(PointsStart + side, 0);
            board.SetCount(DeclStart + side, 0);
            board.SetCount(BelotStart + side, 0);
        }
        for (int k = 0; k < Seats * MaxAnnounced; k++) board.SetCount(AnnounceStart + k, 0);
        board.SetCount(DoubleCell, 0);
        board.SetCount(SeedCell, seed);
        board.SetCount(HandNoCell, board.GetCount(HandNoCell) + 1);
        board.SetCount(DealerCell, dealer);
        board.SetCount(TrickCountCell, 0);
        board.SetCount(TricksPlayedCell, 0);
        board.SetCount(ContractCell, 0);
        board.SetCount(BidderCell, 0);
        board.SetCount(PassesCell, 0);
        board.SetCount(StageCell, (int)Stage.Bid);
        int eldest = Next(board, dealer);
        board.SetCount(LeaderCell, eldest);
        board.SetCount(TurnCell, eldest);
    }

    /// <summary>Lays out a hand in play as given (for tests).</summary>
    public static void Arrange(Board board, IReadOnlyList<IReadOnlyList<int>> hands, int contract, int bidder, int leader, int tricksPlayed = 0)
    {
        board.SetCount(ContractCell, contract);
        for (int seat = 0; seat < Seats; seat++)
        {
            SetHand(board, seat, hands[seat], contract);
            SetCard(board, TrickCell(seat), -1);
            SetPile(board, WonStart + seat, 0);
            board.SetCount(VoidStart + seat, 0);
        }
        board.SetCount(BidderCell, bidder + 1);
        board.SetCount(HandNoCell, 1);
        board.SetCount(StageCell, (int)Stage.Play);
        board.SetCount(LeaderCell, leader);
        board.SetCount(TurnCell, leader);
        board.SetCount(TrickCountCell, 0);
        board.SetCount(TricksPlayedCell, tricksPlayed);
        if (!Announcing(board)) Declare(board);
    }

    // ── Declarations ────────────────────────────────────────────────

    /// <summary>A declaration: its points, a name, whether it is a run (else a four), and a rank to compare like with like.</summary>
    public readonly record struct Declaration(int Points, string Name, bool Run, int Rank);

    private static readonly int[] RunOrder = [1, 13, 12, 11, 10, 9, 8, 7]; // A K Q J 10 9 8 7

    /// <summary>A hand's declarations: fours first, then runs in a suit from the cards left. None in No trumps.</summary>
    public static List<Declaration> Declarations(IReadOnlyList<int> hand, int contract)
    {
        var found = new List<Declaration>();
        if (contract == NoTrumps) return found;
        var used = new HashSet<int>();
        foreach (int rank in new[] { 11, 9, 1, 10, 13, 12 })
        {
            var four = hand.Where(c => Card.Rank(c) == rank).ToList();
            if (four.Count < 4) continue;
            int points = rank switch { 11 => 200, 9 => 150, _ => 100 };
            found.Add(new(points, $"four {RankPlural(rank)} ({points})", false, points * 10 + Strength(Card.Of(0, rank), true)));
            used.UnionWith(four);
        }
        for (int suit = 0; suit < 4; suit++)
        {
            int run = 0, top = -1;
            for (int k = 0; k <= RunOrder.Length; k++)
            {
                bool has = k < RunOrder.Length && hand.Contains(Card.Of(suit, RunOrder[k])) && !used.Contains(Card.Of(suit, RunOrder[k]));
                if (has) { if (run == 0) top = k; run++; continue; }
                while (run >= 3)
                {
                    int len = Math.Min(run, 5);
                    var (points, name) = len switch { 5 => (100, "a quint"), 4 => (50, "a quarte"), _ => (20, "a tierce") };
                    found.Add(new(points, $"{name} ({string.Join(" ", Enumerable.Range(top, len).Select(j => Card.Name(Card.Of(suit, RunOrder[j]))))})", true, len * 10 + 8 - top));
                    run -= len; top += len;
                }
                run = 0;
            }
        }
        return found;
    }

    private static string RankPlural(int rank) => rank switch { 1 => "aces", 13 => "kings", 12 => "queens", 11 => "jacks", 9 => "nines", _ => "tens" };

    /// <summary>The belots (king and queen together) in a hand: of the trump suit, or of every suit in All trumps.</summary>
    public static int Belots(IReadOnlyList<int> hand, int contract)
    {
        if (contract is Pass or NoTrumps) return 0;
        return Enumerable.Range(0, 4).Count(s => (contract == AllTrumps || s == SuitOfBid(contract)) && hand.Contains(Card.Of(s, 13)) && hand.Contains(Card.Of(s, 12)));
    }

    /// <summary>Works out both sides' declarations once the hands are full: the best runs and the best fours score.</summary>
    private static void Declare(Board board)
    {
        int contract = Contract(board);
        var all = Enumerable.Range(0, Seats).Select(s => (Seat: s, List: Declarations(Hand(board, s), contract))).ToList();
        int Best(int side, bool run) => all.Where(x => SideOf(x.Seat) == side).SelectMany(x => x.List).Where(d => d.Run == run).Select(d => d.Rank).DefaultIfEmpty(0).Max();
        var points = new int[2];
        foreach (bool run in new[] { true, false })
        {
            int a = Best(0, run), b = Best(1, run);
            if (a == b) continue; // equal best runs (or none) score nothing
            int side = a > b ? 0 : 1;
            points[side] += all.Where(x => SideOf(x.Seat) == side).SelectMany(x => x.List).Where(d => d.Run == run).Sum(d => d.Points);
        }
        for (int side = 0; side < 2; side++)
        {
            board.SetCount(DeclStart + side, points[side]);
            board.SetCount(BelotStart + side, 20 * (Belots(Hand(board, side), contract) + Belots(Hand(board, side + 2), contract)));
        }
    }

    // ── Declaring for yourself (the full and Croatian rules) ────────

    /// <summary>The most one hand of eight can declare: two fours, a four and a run, or two runs.</summary>
    private const int MaxAnnounced = 2;

    /// <summary>
    /// A declaration a player can make, as a code: a four is its rank (1–13), a run is 100 + suit × 64 + its top
    /// place in <see cref="RunOrder"/> × 8 + its length less one.
    /// </summary>
    private static int RunCode(int suit, int top, int len) => 100 + suit * 64 + top * 8 + len - 1;

    /// <summary>The cards in a declaration, highest first.</summary>
    public static List<int> CardsOf(int code)
    {
        if (code < 100) return Enumerable.Range(0, 4).Select(s => Card.Of(s, code)).ToList();
        int suit = (code - 100) / 64, top = (code - 100) % 64 / 8, len = (code - 100) % 8 + 1;
        return Enumerable.Range(top, len).Select(k => Card.Of(suit, RunOrder[k])).ToList();
    }

    public static Declaration Declared(int code)
    {
        if (code < 100)
        {
            int four = code switch { 11 => 200, 9 => 150, _ => 100 };
            return new(four, $"four {RankPlural(code)}", false, Strength(Card.Of(0, code), true));
        }
        int top = (code - 100) % 64 / 8, len = (code - 100) % 8 + 1;
        var (points, name) = len switch { HandSize => (100, "belot, all eight of a suit"), >= 5 => (100, "a quint"), 4 => (50, "a quarte"), _ => (20, "a tierce") };
        return new(points, name, true, len * 10 + 8 - top);
    }

    /// <summary>What a seat has declared this hand.</summary>
    public static List<int> Announced(Board board, int seat) =>
        Enumerable.Range(0, MaxAnnounced).Select(k => board.GetCount(AnnounceStart + seat * MaxAnnounced + k)).Where(c => c > 0).ToList();

    /// <summary>
    /// What a seat may still declare: any four, and the longest runs, from the cards it hasn't declared yet, before
    /// its first card is played. A card counts in one declaration only, so with a four and a run through it the
    /// player chooses.
    /// </summary>
    public static List<int> Announcements(Board board, int seat)
    {
        if (!Announcing(board) || StageOf(board) != Stage.Play || Contract(board) == NoTrumps || board.GetCount(TricksPlayedCell) > 0) return [];
        var hand = Hand(board, seat);
        if (hand.Count < HandSize) return [];
        var made = Announced(board, seat);
        if (made.Count >= MaxAnnounced) return [];
        var used = made.SelectMany(CardsOf).ToHashSet();
        var free = hand.Where(c => !used.Contains(c)).ToHashSet();
        var found = new List<int>();
        foreach (int rank in new[] { 11, 9, 1, 10, 13, 12 })
            if (CardsOf(rank).All(free.Contains)) found.Add(rank);
        int longest = Bela(board) ? HandSize : 5; // a longer run in Bulgaria is a quint and what is left
        for (int suit = 0; suit < 4; suit++)
            for (int k = 0; k < RunOrder.Length;)
            {
                int len = 0;
                while (k + len < RunOrder.Length && len < longest && free.Contains(Card.Of(suit, RunOrder[k + len]))) len++;
                if (len >= 3) found.Add(RunCode(suit, k, len));
                k += Math.Max(1, len);
            }
        return found.OrderByDescending(c => Declared(c).Points).ToList();
    }

    /// <summary>The points each side's declarations score once they are compared.</summary>
    public static int[] Compared(Board board)
    {
        var points = new int[2];
        int leader = board.GetCount(LeaderCell);
        if (board.GetCount(TricksPlayedCell) > 0) return [board.GetCount(DeclStart), board.GetCount(DeclStart + 1)];
        var all = Enumerable.Range(0, Seats).Select(k => (leader + k * Step(board)) % Seats)
            .SelectMany(s => Announced(board, s).Select(c => (Side: SideOf(s), What: Declared(c)))).ToList();
        if (Bela(board))
        {
            // The dearest declaration wins, a four before a run, then the longer or higher run, then the earlier player.
            if (all.Count == 0) return points;
            int side = all.OrderByDescending(d => d.What.Points).ThenBy(d => d.What.Run).ThenByDescending(d => d.What.Rank).First().Side;
            points[side] = all.Where(d => d.Side == side).Sum(d => d.What.Points);
            return points;
        }
        foreach (bool run in new[] { true, false })
        {
            int Best(int side) => all.Where(d => d.Side == side && d.What.Run == run).Select(d => d.What.Points * 100 + d.What.Rank).DefaultIfEmpty(0).Max();
            int a = Best(0), b = Best(1);
            if (a != b) points[a > b ? 0 : 1] += all.Where(d => d.Side == (a > b ? 0 : 1) && d.What.Run == run).Sum(d => d.What.Points);
        }
        return points;
    }

    /// <summary>Whether playing a card announces a belot: the first of a trump king and queen, and in All trumps only when leading or following suit.</summary>
    private static bool CallsBelot(Board board, int seat, int card)
    {
        int contract = Contract(board);
        if (!Announcing(board) || contract == NoTrumps || Card.Rank(card) is not (12 or 13) || !IsTrump(card, contract)) return false;
        if (!Hand(board, seat).Contains(Card.Of(Card.Suit(card), 25 - Card.Rank(card)))) return false;
        var trick = Trick(board);
        return contract != AllTrumps || trick.Count is 0 or Seats || Card.Suit(trick[0].Card) == Card.Suit(card);
    }

    public static string DeclarationText(Board board)
    {
        int contract = Contract(board);
        var parts = new List<string>();
        for (int side = 0; side < 2; side++)
        {
            int total = board.GetCount(DeclStart + side);
            if (total == 0) continue;
            foreach (int seat in new[] { side, side + 2 })
                foreach (var d in Declarations(Hand(board, seat), contract))
                    parts.Add($"{Name(seat)} declares {d.Name}");
        }
        for (int seat = 0; seat < Seats; seat++)
            if (Belots(Hand(board, seat), contract) is int n and > 0) parts.Add($"{Name(seat)} holds {(n == 1 ? "a belot" : $"{n} belots")}");
        return string.Join("; ", parts);
    }

    // ── Moves ───────────────────────────────────────────────────────

    public static List<int> Legal(Board board, int seat)
    {
        var trick = Trick(board);
        return Legal(Hand(board, seat), trick.Count == Seats ? [] : trick, Contract(board), Bela(board));
    }

    public static List<int> Legal(List<int> hand, IReadOnlyList<(int Seat, int Card)> trick, int contract, bool bela = false)
    {
        if (hand.Count == 0 || trick.Count == 0) return hand;
        if (bela) return BelaLegal(hand, trick, contract);
        int led = Card.Suit(trick[0].Card);
        var follow = hand.Where(c => Card.Suit(c) == led).ToList();
        if (contract == NoTrumps) return follow.Count > 0 ? follow : hand;
        if (contract == AllTrumps)
        {
            if (follow.Count == 0) return hand;
            int top = trick.Where(t => Card.Suit(t.Card) == led).Max(t => Strength(t.Card, true));
            var over = follow.Where(c => Strength(c, true) > top).ToList();
            return over.Count > 0 ? over : follow;
        }
        int trumps = SuitOfBid(contract);
        int topTrump = trick.Where(t => Card.Suit(t.Card) == trumps).Select(t => Strength(t.Card, true)).DefaultIfEmpty(0).Max();
        if (follow.Count > 0)
        {
            if (led != trumps) return follow;
            var over = follow.Where(c => Strength(c, true) > topTrump).ToList();
            return over.Count > 0 ? over : follow;
        }
        if (SideOf(Winning(trick, contract)) == SideOf(trick[0].Seat + trick.Count)) return hand; // partner is winning: any card
        var mine = hand.Where(c => Card.Suit(c) == trumps).ToList();
        if (mine.Count == 0) return hand;
        var beat = mine.Where(c => Strength(c, true) > topTrump).ToList();
        if (beat.Count > 0) return beat;
        return topTrump > 0 ? hand : mine; // can't beat the trump played: any card
    }

    /// <summary>
    /// The Croatian duties: follow suit, and beat the best card of it unless the trick has been trumped; with none of
    /// the suit, trump, even over a partner, and higher than the trumps played if you can.
    /// </summary>
    private static List<int> BelaLegal(List<int> hand, IReadOnlyList<(int Seat, int Card)> trick, int contract)
    {
        int led = Card.Suit(trick[0].Card), trumps = SuitOfBid(contract);
        bool trumped = led != trumps && trick.Any(t => Card.Suit(t.Card) == trumps);
        var follow = hand.Where(c => Card.Suit(c) == led).ToList();
        if (follow.Count > 0 && trumped) return follow;
        var play = follow.Count > 0 ? follow : hand.Where(c => Card.Suit(c) == trumps).ToList();
        if (play.Count == 0) return hand;
        int suit = follow.Count > 0 ? led : trumps;
        int top = trick.Where(t => Card.Suit(t.Card) == suit).Select(t => Strength(t.Card, suit == trumps)).DefaultIfEmpty(0).Max();
        var over = play.Where(c => Strength(c, suit == trumps) > top).ToList();
        return over.Count > 0 ? over : play;
    }

    private static bool Turn(Board board, Player player) =>
        IsValidBoard(board) && player != Player.None && SeatOf(player) < Seats && ToMove(board) == player && !Over(board);

    public static bool IsDeal(int from) => from >= DealFrom && from < DealFrom + Seeds;
    public static bool IsBid(int from) => from >= BidFrom && from <= BidFrom + Recontra;
    public static bool IsAnnounce(int from) => from > AnnounceFrom && from < BidFrom;

    /// <summary>
    /// The calls open to the player to speak: pass, or any contract above the one standing, and in the full rules
    /// contra against the other side's contract or recontra to their contra. In bela a dealer the others have
    /// passed to must choose trumps.
    /// </summary>
    public static List<int> Bids(Board board)
    {
        if (StageOf(board) == Stage.Kontra) return [Pass, board.GetCount(DoubleCell) == 0 ? Contra : Recontra];
        if (Bela(board)) return board.GetCount(PassesCell) == Seats - 1 ? [1, 2, 3, 4] : [Pass, 1, 2, 3, 4];
        List<int> bids = [Pass, .. Enumerable.Range(Contract(board) + 1, AllTrumps - Contract(board))];
        if (!Full(board) || Contract(board) == 0) return bids;
        bool ours = SideOf(board.GetCount(TurnCell)) == SideOf(Bidder(board));
        if (!ours && board.GetCount(DoubleCell) == 0) bids.Add(Contra);
        if (ours && board.GetCount(DoubleCell) == 1) bids.Add(Recontra);
        return bids;
    }

    private static IEnumerable<int> Destinations(Board board, int from, Player player)
    {
        int seat = SeatOf(player);
        switch (StageOf(board))
        {
            case Stage.Deal:
                if (IsDeal(from)) yield return DealSpot;
                break;
            case Stage.Bid or Stage.Kontra:
                if (IsBid(from) && Bids(board).Contains(from - BidFrom)) yield return BidCell(seat);
                break;
            default:
                if (IsAnnounce(from) && Announcements(board, seat).Contains(from - AnnounceFrom)) yield return DealSpot;
                if (IsHandCell(from) && HandSeat(from) == seat && board.GetCount(from) > 0 && Legal(board, seat).Contains(board.GetCount(from) - 1))
                    yield return TrickCell(seat);
                break;
        }
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!Turn(board, player)) return [];
        if (StageOf(board) == Stage.Deal) return [DealFrom];
        if (StageOf(board) is Stage.Bid or Stage.Kontra) return Bids(board).Select(b => BidFrom + b).ToList();
        int seat = SeatOf(player);
        return Enumerable.Range(0, HandSlots).Select(j => HandCell(seat, j)).Where(c => Destinations(board, c, player).Any())
            .Concat(Announcements(board, seat).Select(a => AnnounceFrom + a)).ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        Turn(board, player) ? Destinations(board, from, player).ToList() : [];

    public static string BidWords(int code) => code switch
    {
        Pass => "Pass",
        NoTrumps => "No trumps",
        AllTrumps => "All trumps",
        Contra => "Contra ×2",
        Recontra => "Recontra ×4",
        _ => Card.Suits[SuitOfBid(code)],
    };

    public static string ContractWords(int code) => code switch
    {
        NoTrumps => "No trumps",
        AllTrumps => "All trumps",
        >= 1 and <= 4 => $"{Card.SuitWords[SuitOfBid(code)]} trumps",
        _ => "",
    };

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!Turn(board, player)) return [];
        if (StageOf(board) == Stage.Deal)
        {
            string label = board.GetCount(HandNoCell) == 0 ? "🃏 Shuffle and deal" : "🃏 Deal the next hand";
            return [new GameAction(label, DealFrom + _random.Next(Seeds), DealSpot, Primary: true, Cell: DealSpot)];
        }
        if (StageOf(board) == Stage.Play)
            return Announcements(board, SeatOf(player)).Select((a, i) =>
                new GameAction($"Declare {Declared(a).Name}: {CardNames(a)} ({Declared(a).Points})", AnnounceFrom + a, DealSpot, Primary: i == 0)).ToList();
        int seat = SeatOf(player), suggested = SuggestBid(board, seat, 0);
        return Bids(board).Select(b => new GameAction(b is >= 1 and <= 4 ? $"Trumps {BidWords(b)}" : Call(board, b), BidFrom + b, BidCell(seat), Primary: b == suggested)).ToList();
    }

    /// <summary>A pass or a double in words: contra in Bulgaria, kontra in Croatia.</summary>
    private static string Call(Board board, int code) => Bela(board) ? BidWords(code).Replace("Contra", "Kontra").Replace("Recontra", "Rekontra") : BidWords(code);

    private static string CardNames(int announcement) => string.Join(" ", CardsOf(announcement).Select(Card.Name));

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        Apply(board, from, player);
    }

    private static void Apply(Board board, int from, Player player)
    {
        int seat = SeatOf(player);
        if (IsDeal(from)) { Deal(board, from - DealFrom, seat); return; }
        if (IsBid(from) && StageOf(board) == Stage.Kontra) { ApplyKontra(board, seat, from - BidFrom); return; }
        if (IsBid(from)) { ApplyBid(board, seat, from - BidFrom); return; }
        if (IsAnnounce(from))
        {
            board.SetCount(AnnounceStart + seat * MaxAnnounced + Announced(board, seat).Count, from - AnnounceFrom);
            if (CardsOf(from - AnnounceFrom).Count == HandSize)
            {
                // Belot in the Croatian sense: the game is won on the spot.
                board.SetCount(EightCell, SideOf(seat) + 1);
                board.SetCount(StageCell, (int)Stage.Deal);
            }
            return;
        }

        int contract = Contract(board);
        int card = board.GetCount(from) - 1;
        if (CallsBelot(board, seat, card)) board.SetCount(BelotStart + SideOf(seat), board.GetCount(BelotStart + SideOf(seat)) + 20);
        var hand = Hand(board, seat);
        hand.Remove(card);
        SetHand(board, seat, hand, contract);

        if (board.GetCount(TrickCountCell) == Seats)
        {
            for (int s = 0; s < Seats; s++) SetCard(board, TrickCell(s), -1);
            board.SetCount(TrickCountCell, 0);
        }
        var trick = Trick(board);
        if (trick.Count > 0 && Card.Suit(card) != Card.Suit(trick[0].Card))
            board.SetCount(VoidStart + seat, board.GetCount(VoidStart + seat) | 1 << Card.Suit(trick[0].Card));
        SetCard(board, TrickCell(seat), card, player);
        int count = trick.Count + 1;
        board.SetCount(TrickCountCell, count);
        if (count < Seats) { board.SetCount(TurnCell, Next(board, seat)); return; }
        if (Announcing(board) && board.GetCount(TricksPlayedCell) == 0)
        {
            var compared = Compared(board);
            for (int side = 0; side < 2; side++) board.SetCount(DeclStart + side, compared[side]);
        }

        var full = Trick(board);
        int winner = Winning(full, contract);
        int played = board.GetCount(TricksPlayedCell) + 1;
        int points = full.Sum(t => Points(t.Card, contract)) + (played == HandSize ? 10 : 0);
        board.SetCount(PointsStart + SideOf(winner), board.GetCount(PointsStart + SideOf(winner)) + points);
        SetPile(board, WonStart + winner, board.GetCount(WonStart + winner) + 1);
        board.SetCount(TricksPlayedCell, played);
        board.SetCount(LeaderCell, winner);
        board.SetCount(TurnCell, winner);
        if (played == HandSize) EndHand(board);
    }

    private static void ApplyBid(Board board, int seat, int code)
    {
        board.MakeMove(BidCell(seat), PlayerAt(seat), PieceType.Mark);
        board.SetCount(BidCell(seat), code + 1);
        int dealer = board.GetCount(DealerCell), eldest = Next(board, dealer);
        if (code is Contra or Recontra)
        {
            board.SetCount(DoubleCell, code == Contra ? 1 : 2);
            board.SetCount(PassesCell, 0);
            if (code == Recontra && Contract(board) == AllTrumps) { board.SetCount(PassesCell, 3); Finish(board); return; } // nothing can follow
            board.SetCount(TurnCell, Next(board, seat));
            return;
        }
        if (code != Pass)
        {
            board.SetCount(DoubleCell, 0);
            board.SetCount(ContractCell, code);
            board.SetCount(BidderCell, seat + 1);
            board.SetCount(PassesCell, 0);
            if (Bela(board) || code == AllTrumps && !Full(board)) { board.SetCount(PassesCell, 3); Finish(board); return; } // nothing can follow All trumps
            board.SetCount(TurnCell, Next(board, seat));
            return;
        }
        int passes = board.GetCount(PassesCell) + 1;
        board.SetCount(PassesCell, passes);
        if (Contract(board) > 0 && passes == 3) { Finish(board); return; }
        if (Contract(board) == 0 && passes == 4)
        {
            // Nobody bid: the hand is thrown in and the deal passes on.
            for (int s = 0; s < Seats; s++) SetHand(board, s, [], 0);
            board.SetCount(LastStart, 0);
            board.SetCount(LastStart + 1, 0);
            board.SetCount(StageCell, (int)Stage.Deal);
            board.SetCount(TurnCell, eldest);
            return;
        }
        board.SetCount(TurnCell, Next(board, seat));
    }

    private static void Finish(Board board)
    {
        int contract = Contract(board);
        var pack = BalootRules.Shuffled(board.GetCount(SeedCell));
        int dealer = board.GetCount(DealerCell), first = FirstCards(board), more = HandSize - first;
        for (int seat = 0; seat < Seats; seat++)
        {
            var hand = Hand(board, seat);
            hand.AddRange(pack.Skip(Seats * first + Place(board, seat, dealer) * more).Take(more));
            SetHand(board, seat, hand, contract);
        }
        int eldest = Next(board, dealer);
        board.SetCount(StageCell, (int)Stage.Play);
        board.SetCount(LeaderCell, eldest);
        board.SetCount(TurnCell, eldest);
        if (!Announcing(board)) Declare(board);
        if (!Kontra(board)) return;
        board.SetCount(StageCell, (int)Stage.Kontra);
        board.SetCount(PassesCell, 0);
        board.SetCount(TurnCell, SideOf(eldest) == SideOf(Bidder(board)) ? Next(board, eldest) : eldest);
    }

    /// <summary>
    /// Both players of the side that didn't choose trumps may say kontra, in turn; after it, both of the side that did,
    /// the chooser first, may answer rekontra. Then the hand is played.
    /// </summary>
    private static void ApplyKontra(Board board, int seat, int code)
    {
        if (code != Pass)
        {
            board.MakeMove(BidCell(seat), PlayerAt(seat), PieceType.Mark);
            board.SetCount(BidCell(seat), code + 1);
            board.SetCount(DoubleCell, code == Contra ? 1 : 2);
            board.SetCount(PassesCell, 0);
            if (code == Contra) { board.SetCount(TurnCell, Bidder(board)); return; }
        }
        else if (board.GetCount(PassesCell) == 0)
        {
            board.SetCount(PassesCell, 1);
            board.SetCount(TurnCell, (seat + 2) % Seats);
            return;
        }
        board.SetCount(StageCell, (int)Stage.Play);
        board.SetCount(TurnCell, board.GetCount(LeaderCell));
    }

    /// <summary>
    /// A hand's game points for each side, from the contract, the bidders' side, each side's card points
    /// (last trick included) and tricks, and each side's scoring declarations and belots.
    /// </summary>
    public static int[] HandScore(int contract, int bidderSide, int[] cards, int[] tricks, int[] declared, int[] belots)
    {
        int factor = contract == NoTrumps ? 2 : 1;
        int total = contract is NoTrumps or AllTrumps ? 26 : 16;
        int other = 1 - bidderSide;
        var raw = new int[2];
        for (int side = 0; side < 2; side++) raw[side] = cards[side] + declared[side] + belots[side];
        int valat = tricks[0] == 0 ? 1 : tricks[1] == 0 ? 0 : -1;
        var score = new int[2];
        int Game(int points) => (points * factor + 5) / 10;
        if (raw[bidderSide] < raw[other] || (raw[bidderSide] == raw[other] && valat != bidderSide))
        {
            // Inside: the other side takes everything. On equal points ("hanging") the bidders score nothing.
            score[other] = raw[bidderSide] == raw[other] ? Game(raw[other]) : Game(raw[0] + raw[1]);
        }
        else
        {
            int mine = Game(cards[bidderSide]);
            score[bidderSide] = mine + Game(declared[bidderSide] + belots[bidderSide]);
            score[other] = total - mine + Game(declared[other] + belots[other]);
        }
        if (valat >= 0) score[valat] += 9;
        return score;
    }

    /// <summary>
    /// A hand's game points under the full Bulgarian rules, and the points left hanging for the next hand's winner.
    /// After contra the winners of the hand take everything, times <paramref name="multiplier"/>.
    /// </summary>
    public static (int[] Score, int Hanging) FullScore(int contract, int bidderSide, int[] cards, int[] tricks, int[] declared, int[] belots, int multiplier)
    {
        int factor = contract == NoTrumps ? 2 : 1, other = 1 - bidderSide;
        var raw = Enumerable.Range(0, 2).Select(s => cards[s] + declared[s] + belots[s]).ToArray();
        // A last digit rounds up from 6 with a trump suit and from 5 otherwise. When both sides end in the digit
        // just short of a clean split (6 and 6, or 4 and 4 in All trumps), only the side with fewer points rounds up.
        int Game(int points, bool fewer)
        {
            int p = points * factor, digit = p % 10;
            bool up = contract switch { NoTrumps => digit >= 5, AllTrumps => digit >= 5 || digit == 4 && fewer, _ => digit > 6 || digit == 6 && fewer };
            return p / 10 + (up ? 1 : 0);
        }
        int all = Game(raw[0] + raw[1], false);
        var score = new int[2];
        int hanging = 0;
        if (raw[0] == raw[1])
        {
            if (multiplier == 1) score[other] = Game(raw[other], false);
            hanging = all * multiplier - score[other];
        }
        else if (multiplier > 1 || raw[bidderSide] < raw[other]) score[raw[0] > raw[1] ? 0 : 1] = all * multiplier;
        else for (int side = 0; side < 2; side++) score[side] = Game(raw[side], raw[side] < raw[1 - side]);
        int valat = tricks[0] == 0 ? 1 : tricks[1] == 0 ? 0 : -1;
        if (valat >= 0) score[valat] += 9 * multiplier;
        return (score, hanging);
    }

    /// <summary>
    /// A hand of bela: plain points, and everything to the other side unless the side that chose trumps has more than
    /// half. After kontra whichever side wins the hand takes everything, times <paramref name="multiplier"/>.
    /// </summary>
    public static int[] BelaScore(int bidderSide, int[] cards, int[] tricks, int[] declared, int[] belots, int multiplier = 1)
    {
        var score = Enumerable.Range(0, 2).Select(s => cards[s] + (tricks[s] > 0 ? declared[s] + belots[s] : 0)).ToArray();
        int other = 1 - bidderSide;
        if (score[bidderSide] <= score[other]) { score[other] += score[bidderSide]; score[bidderSide] = 0; }
        else if (multiplier > 1) { score[bidderSide] += score[other]; score[other] = 0; }
        if (tricks[0] == 0 || tricks[1] == 0) score[tricks[0] == 0 ? 1 : 0] += 90;
        for (int side = 0; side < 2; side++) score[side] *= multiplier;
        return score;
    }

    private static (int[] Score, int Hanging) ScoreHand(Board board, int[] cards, int[] tricks, int[] declared, int[] belots)
    {
        int bidderSide = SideOf(Bidder(board));
        if (Full(board)) return FullScore(Contract(board), bidderSide, cards, tricks, declared, belots, Multiplier(board));
        return (Bela(board) ? BelaScore(bidderSide, cards, tricks, declared, belots, Multiplier(board)) : HandScore(Contract(board), bidderSide, cards, tricks, declared, belots), 0);
    }

    private static void EndHand(Board board)
    {
        int[] Pair(int start) => [board.GetCount(start), board.GetCount(start + 1)];
        var tricks = new[] { TricksOf(board, 0) + TricksOf(board, 2), TricksOf(board, 1) + TricksOf(board, 3) };
        var (score, hanging) = ScoreHand(board, Pair(PointsStart), tricks, Pair(DeclStart), Pair(BelotStart));
        if (Full(board))
        {
            // Hanging points wait for the next hand that one side wins. A valat can't end the game.
            int a = board.GetCount(PointsStart) + board.GetCount(DeclStart) + board.GetCount(BelotStart);
            int b = board.GetCount(PointsStart + 1) + board.GetCount(DeclStart + 1) + board.GetCount(BelotStart + 1);
            if (a != b) score[a > b ? 0 : 1] += board.GetCount(HangCell);
            board.SetCount(HangCell, a == b ? board.GetCount(HangCell) + hanging : 0);
            board.SetCount(ValatCell, tricks.Contains(0) ? 1 : 0);
        }
        for (int side = 0; side < 2; side++)
        {
            board.SetCount(ScoreStart + side, Score(board, side) + score[side]);
            board.SetCount(LastStart + side, score[side] + 1);
        }
        board.SetCount(StageCell, (int)Stage.Deal);
        board.SetCount(TurnCell, Next(board, board.GetCount(DealerCell)));
    }

    // ── Result ──────────────────────────────────────────────────────

    private static bool Over(Board board)
    {
        if (IsValidBoard(board) && EightSide(board) >= 0) return true;
        if (!IsValidBoard(board) || StageOf(board) != Stage.Deal || board.GetCount(HandNoCell) == 0 || board.GetCount(ValatCell) == 1) return false;
        int a = Score(board, 0), b = Score(board, 1);
        return Math.Max(a, b) >= Target(board) && a != b;
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!Over(board)) return GameResult.InProgress;
        if (EightSide(board) is int eight and >= 0) return eight == 0 ? GameResult.XWins : GameResult.OWins;
        return Score(board, 0) > Score(board, 1) ? GameResult.XWins : GameResult.OWins;
    }

    public string? DescribeResult(Board board, Func<Player, string> name)
    {
        var result = CheckResult(board);
        if (result == GameResult.InProgress) return null;
        int side = result == GameResult.XWins ? 0 : 1;
        if (EightSide(board) >= 0) return $"{name(PlayerAt(side))} and {name(PlayerAt(side + 2))} win outright: one of them held belot, all eight cards of a suit.";
        return $"{name(PlayerAt(side))} and {name(PlayerAt(side + 2))} win, {Score(board, side)} to {Score(board, 1 - side)}.";
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Notation and prompts ────────────────────────────────────────

    private static string Name(int seat) => seat switch { 0 => "X", 1 => "O", _ => $"player {seat + 1}" };
    private static string SideName(int side) => side == 0 ? "X and player 3" : "O and player 4";

    public static string ContractText(Board board) => Contract(board) == 0 ? "" : 
        $"{ContractWords(Contract(board))}, {(Bela(board) ? "chosen" : "bid")} by {Name(Bidder(board))}" + board.GetCount(DoubleCell) switch { 1 => Bela(board) ? ", kontra (×2)" : ", contra (×2)", 2 => Bela(board) ? ", rekontra (×4)" : ", recontra (×4)", _ => "" };

    public static string HandText(Board board)
    {
        if (Last(board, 0) is not int a || Last(board, 1) is not int b) return "";
        int hanging = board.GetCount(HangCell);
        return $"Last hand: {SideName(0)} +{a}, {SideName(1)} +{b}." + (hanging > 0 ? $" {hanging} left hanging for the next hand's winners." : "")
            + (board.GetCount(ValatCell) == 1 && Math.Max(Score(board, 0), Score(board, 1)) >= Target(board) ? " A valat can't end the game, so play another hand." : "");
    }

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (IsDeal(from)) return $"deals {(Bela(before) ? "six" : "five")} each";
        if (IsAnnounce(from)) return $"declares {Declared(from - AnnounceFrom).Name}";
        if (IsBid(from))
        {
            int code = from - BidFrom;
            if (StageOf(before) == Stage.Kontra) return code == Pass ? "passes" : code == Contra ? "says kontra: the hand counts double" : "says rekontra: the hand counts four times";
            string text = code == Pass ? "passes" : code == Contra ? "says contra" : code == Recontra ? "says recontra" : $"{(Bela(before) ? "chooses" : "bids")} {ContractWords(code)}";
            if (StageOf(after) is Stage.Play or Stage.Kontra)
            {
                text += $". {ContractText(after)}; {(Bela(before) ? "two" : "three")} more cards each";
                string decl = Announcing(after) ? "" : DeclarationText(after);
                if (decl.Length > 0) text += $". {decl}";
            }
            else if (StageOf(after) == Stage.Deal) text += ". Nobody bids, so the deal passes on";
            return text;
        }
        if (!IsTrickCell(to)) return null;
        string play = $"plays the {Card.Name(before.GetCount(from) - 1)}";
        if (Announcing(before) && after.GetCount(BelotStart + SideOf(SeatOf(mover))) > before.GetCount(BelotStart + SideOf(SeatOf(mover)))) play += $" and announces {(Bela(before) ? "bela" : "belot")}";
        if (after.GetCount(TrickCountCell) == Seats)
        {
            if (Announcing(before) && before.GetCount(TricksPlayedCell) == 0) play += ScoredText(after);
            play += $"; {Name(after.GetCount(LeaderCell))} takes the trick";
            if (StageOf(after) == Stage.Deal) play += ". " + HandText(after);
        }
        return play;
    }

    /// <summary>What the first trick's declarations score, with the cards of those that count shown.</summary>
    private static string ScoredText(Board board)
    {
        var parts = new List<string>();
        for (int side = 0; side < 2; side++)
        {
            int points = board.GetCount(DeclStart + side);
            if (points == 0) continue;
            var shown = new[] { side, side + 2 }.SelectMany(s => Announced(board, s)).ToList();
            // In Bulgaria runs and fours are compared apart, so show only the kind that scored.
            var kinds = new[] { true, false }.Where(run => shown.Where(c => Declared(c).Run == run).Sum(c => Declared(c).Points) == points).ToList();
            if (kinds.Count > 0) shown = shown.Where(c => Declared(c).Run == kinds[0]).ToList();
            parts.Add($"{SideName(side)} score {points} for {string.Join(" and ", shown.Select(CardNames))}");
        }
        return parts.Count == 0 ? "" : "; " + string.Join(", ", parts);
    }

    public string? DescribePhase(Board board, Player toMove) => DescribePhase(board, toMove, p => Name(SeatOf(p)));

    public string? DescribePhase(Board board, Player toMove, Func<Player, string> name)
    {
        if (!IsValidBoard(board) || Over(board) || ToMove(board) != toMove) return null;
        int seat = SeatOf(toMove), side = SideOf(seat);
        string scores = $"Score: your side {Score(board, side)}, theirs {Score(board, 1 - side)} (to {Target(board)}). ";
        switch (StageOf(board))
        {
            case Stage.Deal:
                return board.GetCount(HandNoCell) == 0 ? $"Shuffle and deal {(Bela(board) ? "six" : "five")} cards each." : $"{HandText(board)} {scores}Deal the next hand.";
            case Stage.Kontra:
                return $"{scores}{ContractText(board)}. " + (board.GetCount(DoubleCell) == 0
                    ? "Say kontra if you think they'll fail: whoever wins the hand then takes all its points, doubled. Or pass."
                    : "The other side said kontra, so the winner takes everything, doubled. Say rekontra to make it four times, or pass.");
            case Stage.Bid when Bela(board):
                return scores + (Bids(board).Contains(Pass) ? "Choose the trump suit, or pass." : "Everyone passed, so you must choose the trump suit.") + " Your last two cards come afterwards. The highlighted choice is a fair guess.";
            case Stage.Bid:
                string doubled = board.GetCount(DoubleCell) switch { 1 => "Contra: the points count double. ", 2 => "Recontra: the points count four times. ", _ => "" };
                string standing = Contract(board) > 0 ? $"{name(PlayerAt(Bidder(board)))} bid {ContractWords(Contract(board))}. " : "";
                return $"{scores}{standing}{doubled}Pass, or bid a higher contract: a trump suit (♣ ♦ ♥ ♠), No trumps or All trumps. The highlighted bid is a fair guess.";
        }
        string contract = $"{ContractText(board)}. ";
        if (Announcements(board, seat).Count > 0) contract += "You have something to declare: do it now, before your first card. ";
        var trick = Trick(board);
        if (trick.Count is 0 or Seats) return $"{contract}Your lead.";
        int led = Card.Suit(trick[0].Card), code = Contract(board);
        var hand = Hand(board, seat);
        if (Bela(board))
            return contract + (hand.Any(c => Card.Suit(c) == led) ? $"Follow suit in {Card.SuitWords[led]}, beating the best one if you can (not once the trick is trumped)."
                : hand.Any(c => IsTrump(c, code)) ? $"You have no {Card.SuitWords[led]}, so you must trump, as high as it takes if you can." : $"You have no {Card.SuitWords[led]} and no trumps: play any card.");
        if (hand.Any(c => Card.Suit(c) == led))
            return code == AllTrumps || IsTrump(trick[0].Card, code)
                ? $"{contract}Follow suit, beating the cards played if you can."
                : $"{contract}Follow suit: play one of your {Card.SuitWords[led]}.";
        if (code is NoTrumps or AllTrumps || Legal(board, seat).Count == hand.Count) return $"{contract}You have no {Card.SuitWords[led]}: play any card.";
        return $"{contract}You have no {Card.SuitWords[led]} and an opponent is winning, so you must trump.";
    }

    // ── Computer player ─────────────────────────────────────────────
    //
    // It sees only its own hand, the calls, the cards played, and who has shown out of a suit. In the auction
    // it values its five cards for each contract and bids the highest one it rates good enough, if that is
    // above the one standing. Easy bids loosely and plays at random; Medium plays by rules of thumb; Hard
    // plays each legal card out against many deals of the unseen cards and keeps the best on the hand's score.

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        int side = SideOf(SeatOf(maximizer));
        return Score(board, side) - Score(board, 1 - side);
    }

    /// <summary>How strong five (or eight) cards are for a contract, on the scale where a suit bid needs about 3.9.</summary>
    public static double Value(IReadOnlyList<int> hand, int contract)
    {
        double v = 0;
        if (contract is >= 1 and <= 4) return BalootRules.HokmValue(hand, SuitOfBid(contract)) * 0.75;
        if (contract == NoTrumps) return BalootRules.SunValue(hand) * 0.95;
        foreach (int c in hand)
            v += Card.Rank(c) switch { 11 => 2.2, 9 => hand.Contains(Card.Of(Card.Suit(c), 11)) ? 1.4 : 0.6, 1 => 0.5, _ => 0 };
        return v;
    }

    private static readonly double[] Need = [0, 3.9, 3.9, 3.9, 3.9, 4.8, 5.0];

    // What a hand of eight needs, on the scale of Value, to say kontra to the other side's trumps, or rekontra to
    // theirs, with something for side aces. Over 8,000 hands the choosers failed 22% of the time, 74% against a hand
    // of 6 or more; kontra needs about 64% to pay, since the winner takes everything.
    private const double KontraNeed = 6.0, RekontraNeed = 8.0, SideAces = 0.4;

    private static int Announceable(IReadOnlyList<int> hand, int contract) => Declarations(hand, contract).Sum(d => d.Points);

    public static int SuggestBid(Board board, int seat, double looser)
    {
        var hand = Hand(board, seat);
        var open = Bids(board);
        if (StageOf(board) == Stage.Kontra)
        {
            double held = Value(hand, Contract(board)) + SideAces * hand.Count(c => Card.Rank(c) == 1 && !IsTrump(c, Contract(board)))
                + Announceable(hand, Contract(board)) / 40.0;
            return board.GetCount(DoubleCell) == 0 ? held >= KontraNeed - looser ? Contra : Pass : held >= RekontraNeed - looser ? Recontra : Pass;
        }
        if (Bela(board))
        {
            int suit = Enumerable.Range(1, 4).MaxBy(code => Value(hand, code));
            return Value(hand, suit) >= 4.3 - looser || !open.Contains(Pass) ? suit : Pass;
        }
        // A hand that would nearly have bid the other side's contract itself makes it expensive for them.
        if (open.Contains(Contra) && Value(hand, Contract(board)) >= Need[Contract(board)] - looser) return Contra;
        if (open.Contains(Recontra) && Value(hand, Contract(board)) >= Need[Contract(board)] + 1.6 - looser) return Recontra;
        if (board.GetCount(DoubleCell) > 0) return Pass;
        int best = Pass;
        foreach (int code in open.Where(b => b is > Pass and <= AllTrumps))
            if (Value(hand, code) >= Need[code] - looser) best = code;
        // Don't outbid the partner's own suit with another suit bid.
        int partner = (seat + 2) % Seats;
        if (best is >= 1 and <= 4 && Bidder(board) == partner) return Pass;
        return best;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!Turn(board, player)) return null;
        int seat = SeatOf(player);
        if (StageOf(board) == Stage.Deal) return Encode(DealFrom + _random.Next(Seeds), DealSpot);
        if (StageOf(board) is Stage.Bid or Stage.Kontra)
        {
            int bid = SuggestBid(board, seat, difficulty == Difficulty.Easy ? _random.NextDouble() * 2 - 0.7 : 0);
            return Encode(BidFrom + bid, BidCell(seat));
        }
        if (Announcements(board, seat) is { Count: > 0 } declare) return Encode(AnnounceFrom + declare[0], DealSpot);
        var hand = Hand(board, seat);
        var legal = Legal(board, seat);
        var trick = Trick(board);
        if (trick.Count == Seats) trick = [];
        int card = difficulty switch
        {
            Difficulty.Easy => legal[_random.Next(legal.Count)],
            Difficulty.Hard when legal.Count > 1 => Simulate(board, seat, legal),
            _ => MediumPlay(seat, hand, legal, trick, Played(board), Contract(board)),
        };
        return Encode(HandCell(seat, hand.IndexOf(card)), TrickCell(seat));
    }

    private static HashSet<int> Played(Board board)
    {
        var held = new HashSet<int>();
        for (int s = 0; s < Seats; s++) foreach (int c in Hand(board, s)) held.Add(c);
        if (board.GetCount(TrickCountCell) < Seats) foreach (var t in Trick(board)) held.Add(t.Card);
        return Pack.Where(c => !held.Contains(c)).ToHashSet();
    }

    private static bool IsTop(int card, int contract, List<int> hand, ISet<int> played, IEnumerable<int> table)
    {
        int suit = Card.Suit(card);
        bool trump = IsTrump(card, contract);
        return Pack.Where(c => Card.Suit(c) == suit && Strength(c, trump) > Strength(card, trump))
            .All(c => played.Contains(c) || hand.Contains(c) || table.Contains(c));
    }

    private static int MediumPlay(int seat, List<int> hand, List<int> legal, List<(int Seat, int Card)> trick, ISet<int> played, int contract)
    {
        if (legal.Count == 1) return legal[0];
        int partner = (seat + 2) % Seats;
        int trumps = contract is >= 1 and <= 4 ? SuitOfBid(contract) : -1;
        var table = trick.Select(t => t.Card).ToList();
        int Rank(int c) => Strength(c, IsTrump(c, contract));
        int Low(IEnumerable<int> cards) => cards.OrderBy(c => Points(c, contract)).ThenBy(c => Card.Suit(c) == trumps ? 1 : 0).ThenBy(Rank).First();
        if (trick.Count == 0)
        {
            var myTrumps = legal.Where(c => Card.Suit(c) == trumps).ToList();
            int outTrumps = trumps < 0 ? 0 : Pack.Count(c => Card.Suit(c) == trumps && !played.Contains(c) && !hand.Contains(c));
            if (myTrumps.Count > 0 && outTrumps > 0 && IsTop(myTrumps.MaxBy(Rank), contract, hand, played, table)) return myTrumps.MaxBy(Rank);
            var winners = legal.Where(c => Card.Suit(c) != trumps && IsTop(c, contract, hand, played, table)).ToList();
            if (winners.Count > 0) return winners.MaxBy(c => Points(c, contract));
            var plain = legal.Where(c => Card.Suit(c) != trumps).ToList();
            return Low(plain.Count > 0 ? plain : legal);
        }
        int winning = Winning(trick, contract);
        var winningCard = trick.First(t => t.Seat == winning).Card;
        bool last = trick.Count == Seats - 1;
        var beats = legal.Where(c => Winning([.. trick, (seat, c)], contract) == seat).ToList();
        if (winning == partner && (last || IsTop(winningCard, contract, hand, played, table)))
        {
            var feed = legal.Where(c => Card.Suit(c) != trumps && !IsTop(c, contract, hand, played, table)).ToList();
            return feed.Count > 0 ? feed.MaxBy(c => Points(c, contract)) : Low(legal);
        }
        if (beats.Count == 0) return Low(legal);
        if (last) return beats.OrderBy(c => Card.Suit(c) == trumps ? 1 : 0).ThenByDescending(c => Points(c, contract)).First();
        var safe = beats.Where(c => IsTop(c, contract, hand, played, table)).ToList();
        if (safe.Count > 0) return safe.OrderBy(c => Card.Suit(c) == trumps ? 1 : 0).ThenBy(Rank).First();
        int points = table.Sum(c => Points(c, contract));
        if (points >= 10 || beats.All(c => Card.Suit(c) == trumps)) return beats.MinBy(c => Rank(c) + (Card.Suit(c) == trumps ? 10 : 0));
        return Low(legal);
    }

    private const int Samples = 40;

    private int Simulate(Board board, int seat, List<int> legal)
    {
        int contract = Contract(board);
        var mine = Hand(board, seat);
        var played = Played(board);
        var trick = Trick(board);
        if (trick.Count == Seats) trick = [];
        var table = trick.Select(t => t.Card).ToHashSet();
        var unseen = Pack.Where(c => !played.Contains(c) && !mine.Contains(c) && !table.Contains(c)).ToList();
        var counts = Enumerable.Range(0, Seats).Select(s => Hand(board, s).Count).ToArray();
        var voids = Enumerable.Range(0, Seats).Select(s => board.GetCount(VoidStart + s)).ToArray();
        var points = new[] { board.GetCount(PointsStart), board.GetCount(PointsStart + 1) };
        var tricks = new[] { TricksOf(board, 0) + TricksOf(board, 2), TricksOf(board, 1) + TricksOf(board, 3) };
        var declared = Compared(board);
        var belots = new[] { board.GetCount(BelotStart), board.GetCount(BelotStart + 1) };
        int playedTricks = board.GetCount(TricksPlayedCell), side = SideOf(seat), step = Step(board);
        bool bela = Bela(board);
        if (Announcing(board)) belots[side] += 20 * Belots(mine, contract); // its own, still to be announced
        var score = new double[legal.Count];
        var rng = new Random(_random.Next());
        for (int n = 0; n < Samples; n++)
        {
            var hands = Guess(unseen, counts, voids, seat, rng);
            hands[seat] = [.. mine];
            for (int k = 0; k < legal.Count; k++)
            {
                var sim = new Sim(hands, trick, played, contract, points, tricks, playedTricks, step, bela);
                sim.Play(seat, legal[k]);
                sim.PlayOut();
                var result = ScoreHand(board, sim.Points, sim.Tricks, declared, belots).Score;
                score[k] += result[side] - result[1 - side];
            }
        }
        double best = score.Max();
        var pool = Enumerable.Range(0, legal.Count).Where(k => score[k] >= best - 1e-9).ToList();
        return legal[pool[rng.Next(pool.Count)]];
    }

    private static List<int>[] Guess(List<int> unseen, int[] counts, int[] voids, int me, Random rng)
    {
        for (int attempt = 0; ; attempt++)
        {
            var pool = unseen.OrderBy(_ => rng.Next()).ToList();
            var hands = new List<int>[Seats];
            for (int s = 0; s < Seats; s++) hands[s] = [];
            bool ok = true;
            foreach (int s in Enumerable.Range(0, Seats).Where(s => s != me).OrderByDescending(s => System.Numerics.BitOperations.PopCount((uint)voids[s])))
            {
                foreach (int c in pool.ToList())
                {
                    if (hands[s].Count == counts[s]) break;
                    if ((voids[s] >> Card.Suit(c) & 1) == 1 && attempt < 20) continue;
                    hands[s].Add(c); pool.Remove(c);
                }
                if (hands[s].Count < counts[s]) ok = false;
            }
            if (ok || attempt >= 20)
            {
                foreach (int s in Enumerable.Range(0, Seats).Where(s => s != me))
                    while (hands[s].Count < counts[s] && pool.Count > 0) { hands[s].Add(pool[^1]); pool.RemoveAt(pool.Count - 1); }
                hands[me] = [];
                return hands;
            }
        }
    }

    private sealed class Sim
    {
        private readonly List<int>[] _hands;
        private readonly List<(int Seat, int Card)> _trick;
        private readonly HashSet<int> _played;
        private readonly int _contract;
        private readonly int _step;
        private readonly bool _bela;
        private int _next, _playedTricks;

        public int[] Points { get; }
        public int[] Tricks { get; }

        public Sim(List<int>[] hands, List<(int Seat, int Card)> trick, ISet<int> played, int contract, int[] points, int[] tricks, int playedTricks, int step, bool bela)
        {
            _step = step;
            _bela = bela;
            _hands = hands.Select(h => new List<int>(h)).ToArray();
            _trick = [.. trick];
            _played = [.. played];
            _contract = contract;
            Points = [.. points];
            Tricks = [.. tricks];
            _playedTricks = playedTricks;
        }

        public void Play(int seat, int card)
        {
            _hands[seat].Remove(card);
            _trick.Add((seat, card));
            _next = (seat + _step) % Seats;
            if (_trick.Count < Seats) return;
            int winner = Winning(_trick, _contract);
            _playedTricks++;
            Points[SideOf(winner)] += _trick.Sum(t => BelotRules.Points(t.Card, _contract)) + (_playedTricks == HandSize ? 10 : 0);
            Tricks[SideOf(winner)]++;
            foreach (var t in _trick) _played.Add(t.Card);
            _trick.Clear();
            _next = winner;
        }

        public void PlayOut()
        {
            while (_hands.Any(h => h.Count > 0))
            {
                int seat = _next;
                var legal = Legal(_hands[seat], _trick, _contract, _bela);
                if (legal.Count == 0) break;
                Play(seat, MediumPlay(seat, _hands[seat], legal, _trick, _played, _contract));
            }
        }
    }

    private static int Encode(int from, int to) => (from + 1) * 10000 + to;
}
