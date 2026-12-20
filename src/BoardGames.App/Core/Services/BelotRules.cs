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
/// Simplified (see the roadmap's "Rules left out"): no doubling or redoubling, declarations are worked out
/// for you, equal points ("hanging") lose the bidders' points instead of carrying them, and play goes round
/// in the same direction as the other card games here. Each shuffle is part of its deal move (a seed).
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
        HandNoCell = 6, TricksPlayedCell = 7, SeedCell = 8, BidderCell = 9, VoidStart = 10, PassesCell = 14;
    public const int ScoreStart = 20, LastStart = 26, PointsStart = 30, DeclStart = 34, BelotStart = 36;
    public const int TrickStart = 140, WonStart = 150, DealSpot = 159, BidStart = 160;
    public const int HandStart = 200, HandSlots = 13;
    public const int DealFrom = 1000, BidFrom = 900, Seeds = 100_000;
    /// <summary>Bid codes: 0 pass, 1–4 a trump suit (clubs, diamonds, hearts, spades), 5 No trumps, 6 All trumps.</summary>
    public const int Pass = 0, NoTrumps = 5, AllTrumps = 6;
    public static readonly int[] PlayerCounts = [4];
    public static readonly string[] Variants = ["Game to 151", "Short game to 76"];

    /// <summary>The card suit of a trump bid 1–4 (♣ ♦ ♥ ♠).</summary>
    public static int SuitOfBid(int code) => code switch { 1 => 3, 2 => 2, 3 => 1, _ => 0 };
    public static int BidOfSuit(int suit) => suit switch { 3 => 1, 2 => 2, 1 => 3, _ => 4 };

    public enum Stage { Deal = 0, Play = 1, Bid = 2 }

    private readonly Random _random;

    public BelotRules() : this(new Random()) { }

    public BelotRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1 && board.Players == Seats;

    public static int Target(Board board) => board.Variant == 1 ? 76 : 151;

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
        int leader = board.GetCount(LeaderCell), n = board.GetCount(TrickCountCell);
        var trick = new List<(int, int)>();
        for (int k = 0; k < n; k++)
        {
            int seat = (leader + k) % Seats;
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

    private static void Deal(Board board, int seed, int dealer)
    {
        var pack = BalootRules.Shuffled(seed);
        for (int seat = 0; seat < Seats; seat++)
        {
            int k = (seat - dealer - 1 + 2 * Seats) % Seats;
            SetHand(board, seat, pack.Skip(k * 5).Take(5), 0);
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
        board.SetCount(SeedCell, seed);
        board.SetCount(HandNoCell, board.GetCount(HandNoCell) + 1);
        board.SetCount(DealerCell, dealer);
        board.SetCount(TrickCountCell, 0);
        board.SetCount(TricksPlayedCell, 0);
        board.SetCount(ContractCell, 0);
        board.SetCount(BidderCell, 0);
        board.SetCount(PassesCell, 0);
        board.SetCount(StageCell, (int)Stage.Bid);
        int eldest = (dealer + 1) % Seats;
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
        Declare(board);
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
        return Legal(Hand(board, seat), trick.Count == Seats ? [] : trick, Contract(board));
    }

    public static List<int> Legal(List<int> hand, IReadOnlyList<(int Seat, int Card)> trick, int contract)
    {
        if (hand.Count == 0 || trick.Count == 0) return hand;
        int led = Card.Suit(trick[0].Card);
        var follow = hand.Where(c => Card.Suit(c) == led).ToList();
        int seat = (trick[0].Seat + trick.Count) % Seats;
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
        if (Winning(trick, contract) == (seat + 2) % Seats) return hand; // partner is winning: any card
        var mine = hand.Where(c => Card.Suit(c) == trumps).ToList();
        if (mine.Count == 0) return hand;
        var beat = mine.Where(c => Strength(c, true) > topTrump).ToList();
        if (beat.Count > 0) return beat;
        return topTrump > 0 ? hand : mine; // can't beat the trump played: any card
    }

    private static bool Turn(Board board, Player player) =>
        IsValidBoard(board) && player != Player.None && SeatOf(player) < Seats && ToMove(board) == player && !Over(board);

    public static bool IsDeal(int from) => from >= DealFrom && from < DealFrom + Seeds;
    public static bool IsBid(int from) => from >= BidFrom && from <= BidFrom + AllTrumps;

    /// <summary>The calls open to the player to speak: pass, or any contract above the one standing.</summary>
    public static List<int> Bids(Board board) => [Pass, .. Enumerable.Range(Contract(board) + 1, AllTrumps - Contract(board))];

    private static IEnumerable<int> Destinations(Board board, int from, Player player)
    {
        int seat = SeatOf(player);
        switch (StageOf(board))
        {
            case Stage.Deal:
                if (IsDeal(from)) yield return DealSpot;
                break;
            case Stage.Bid:
                if (IsBid(from) && Bids(board).Contains(from - BidFrom)) yield return BidCell(seat);
                break;
            default:
                if (IsHandCell(from) && HandSeat(from) == seat && board.GetCount(from) > 0 && Legal(board, seat).Contains(board.GetCount(from) - 1))
                    yield return TrickCell(seat);
                break;
        }
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!Turn(board, player)) return [];
        if (StageOf(board) == Stage.Deal) return [DealFrom];
        if (StageOf(board) == Stage.Bid) return Bids(board).Select(b => BidFrom + b).ToList();
        int seat = SeatOf(player);
        return Enumerable.Range(0, HandSlots).Select(j => HandCell(seat, j)).Where(c => Destinations(board, c, player).Any()).ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        Turn(board, player) ? Destinations(board, from, player).ToList() : [];

    public static string BidWords(int code) => code switch
    {
        Pass => "Pass",
        NoTrumps => "No trumps",
        AllTrumps => "All trumps",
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
        if (StageOf(board) != Stage.Bid) return [];
        int seat = SeatOf(player), suggested = SuggestBid(board, seat, 0);
        return Bids(board).Select(b => new GameAction(b is >= 1 and <= 4 ? $"Trumps {BidWords(b)}" : BidWords(b), BidFrom + b, BidCell(seat), Primary: b == suggested)).ToList();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        Apply(board, from, player);
    }

    private static void Apply(Board board, int from, Player player)
    {
        int seat = SeatOf(player);
        if (IsDeal(from)) { Deal(board, from - DealFrom, seat); return; }
        if (IsBid(from)) { ApplyBid(board, seat, from - BidFrom); return; }

        int contract = Contract(board);
        int card = board.GetCount(from) - 1;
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
        if (count < Seats) { board.SetCount(TurnCell, (seat + 1) % Seats); return; }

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
        int dealer = board.GetCount(DealerCell), eldest = (dealer + 1) % Seats;
        if (code != Pass)
        {
            board.SetCount(ContractCell, code);
            board.SetCount(BidderCell, seat + 1);
            board.SetCount(PassesCell, 0);
            if (code == AllTrumps) { board.SetCount(PassesCell, 3); Finish(board); return; } // nothing can follow All trumps
            board.SetCount(TurnCell, (seat + 1) % Seats);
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
        board.SetCount(TurnCell, (seat + 1) % Seats);
    }

    private static void Finish(Board board)
    {
        int contract = Contract(board);
        var pack = BalootRules.Shuffled(board.GetCount(SeedCell));
        int dealer = board.GetCount(DealerCell);
        for (int seat = 0; seat < Seats; seat++)
        {
            int k = (seat - dealer - 1 + 2 * Seats) % Seats;
            var hand = Hand(board, seat);
            hand.AddRange(pack.Skip(20 + k * 3).Take(3));
            SetHand(board, seat, hand, contract);
        }
        int eldest = (dealer + 1) % Seats;
        board.SetCount(StageCell, (int)Stage.Play);
        board.SetCount(LeaderCell, eldest);
        board.SetCount(TurnCell, eldest);
        Declare(board);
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

    private static void EndHand(Board board)
    {
        int bidderSide = SideOf(Bidder(board));
        int[] Pair(int start) => [board.GetCount(start), board.GetCount(start + 1)];
        var tricks = new[] { TricksOf(board, 0) + TricksOf(board, 2), TricksOf(board, 1) + TricksOf(board, 3) };
        var score = HandScore(Contract(board), bidderSide, Pair(PointsStart), tricks, Pair(DeclStart), Pair(BelotStart));
        for (int side = 0; side < 2; side++)
        {
            board.SetCount(ScoreStart + side, Score(board, side) + score[side]);
            board.SetCount(LastStart + side, score[side] + 1);
        }
        board.SetCount(StageCell, (int)Stage.Deal);
        board.SetCount(TurnCell, (board.GetCount(DealerCell) + 1) % Seats);
    }

    // ── Result ──────────────────────────────────────────────────────

    private static bool Over(Board board)
    {
        if (!IsValidBoard(board) || StageOf(board) != Stage.Deal || board.GetCount(HandNoCell) == 0) return false;
        int a = Score(board, 0), b = Score(board, 1);
        return Math.Max(a, b) >= Target(board) && a != b;
    }

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!Over(board)) return GameResult.InProgress;
        return Score(board, 0) > Score(board, 1) ? GameResult.XWins : GameResult.OWins;
    }

    public string? DescribeResult(Board board, Func<Player, string> name)
    {
        var result = CheckResult(board);
        if (result == GameResult.InProgress) return null;
        int side = result == GameResult.XWins ? 0 : 1;
        return $"{name(PlayerAt(side))} and {name(PlayerAt(side + 2))} win, {Score(board, side)} to {Score(board, 1 - side)}.";
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Notation and prompts ────────────────────────────────────────

    private static string Name(int seat) => seat switch { 0 => "X", 1 => "O", _ => $"player {seat + 1}" };
    private static string SideName(int side) => side == 0 ? "X and player 3" : "O and player 4";

    public static string ContractText(Board board) => Contract(board) == 0 ? "" : $"{ContractWords(Contract(board))}, bid by {Name(Bidder(board))}";

    public static string HandText(Board board)
    {
        if (Last(board, 0) is not int a || Last(board, 1) is not int b) return "";
        return $"Last hand: {SideName(0)} +{a}, {SideName(1)} +{b}.";
    }

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (IsDeal(from)) return "deals five each";
        if (IsBid(from))
        {
            int code = from - BidFrom;
            string text = code == Pass ? "passes" : $"bids {ContractWords(code)}";
            if (StageOf(after) == Stage.Play)
            {
                text += $". {ContractText(after)}; three more cards each";
                string decl = DeclarationText(after);
                if (decl.Length > 0) text += $". {decl}";
            }
            else if (StageOf(after) == Stage.Deal) text += ". Nobody bids, so the deal passes on";
            return text;
        }
        if (!IsTrickCell(to)) return null;
        string play = $"plays the {Card.Name(before.GetCount(from) - 1)}";
        if (after.GetCount(TrickCountCell) == Seats)
        {
            play += $"; {Name(after.GetCount(LeaderCell))} takes the trick";
            if (StageOf(after) == Stage.Deal) play += ". " + HandText(after);
        }
        return play;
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
                return board.GetCount(HandNoCell) == 0 ? "Shuffle and deal five cards each." : $"{HandText(board)} {scores}Deal the next hand.";
            case Stage.Bid:
                string standing = Contract(board) > 0 ? $"{name(PlayerAt(Bidder(board)))} bid {ContractWords(Contract(board))}. " : "";
                return $"{scores}{standing}Pass, or bid a higher contract: a trump suit (♣ ♦ ♥ ♠), No trumps or All trumps. The highlighted bid is a fair guess.";
        }
        string contract = $"{ContractText(board)}. ";
        var trick = Trick(board);
        if (trick.Count is 0 or Seats) return $"{contract}Your lead.";
        int led = Card.Suit(trick[0].Card), code = Contract(board);
        var hand = Hand(board, seat);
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

    public static int SuggestBid(Board board, int seat, double looser)
    {
        var hand = Hand(board, seat);
        int best = Pass;
        foreach (int code in Bids(board).Where(b => b != Pass))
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
        if (StageOf(board) == Stage.Bid)
        {
            int bid = SuggestBid(board, seat, difficulty == Difficulty.Easy ? _random.NextDouble() * 2 - 0.7 : 0);
            return Encode(BidFrom + bid, BidCell(seat));
        }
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
        var declared = new[] { board.GetCount(DeclStart), board.GetCount(DeclStart + 1) };
        var belots = new[] { board.GetCount(BelotStart), board.GetCount(BelotStart + 1) };
        int playedTricks = board.GetCount(TricksPlayedCell), side = SideOf(seat), bidderSide = SideOf(Bidder(board));
        var score = new double[legal.Count];
        var rng = new Random(_random.Next());
        for (int n = 0; n < Samples; n++)
        {
            var hands = Guess(unseen, counts, voids, seat, rng);
            hands[seat] = [.. mine];
            for (int k = 0; k < legal.Count; k++)
            {
                var sim = new Sim(hands, trick, played, contract, points, tricks, playedTricks);
                sim.Play(seat, legal[k]);
                sim.PlayOut();
                var result = HandScore(contract, bidderSide, sim.Points, sim.Tricks, declared, belots);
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
        private int _next, _playedTricks;

        public int[] Points { get; }
        public int[] Tricks { get; }

        public Sim(List<int>[] hands, List<(int Seat, int Card)> trick, ISet<int> played, int contract, int[] points, int[] tricks, int playedTricks)
        {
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
            _next = (seat + 1) % Seats;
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
                var legal = Legal(_hands[seat], _trick, _contract);
                if (legal.Count == 0) break;
                Play(seat, MediumPlay(seat, _hands[seat], legal, _trick, _played, _contract));
            }
        }
    }

    private static int Encode(int from, int to) => (from + 1) * 10000 + to;
}
