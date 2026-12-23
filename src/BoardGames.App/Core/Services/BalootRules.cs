using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Baloot, the partnership trick game of Saudi Arabia and the Gulf (a cousin of French Belote), as Pagat
/// describes it, played hand after hand until a side reaches 152 game points:
/// <list type="bullet">
/// <item>Four players in two partnerships (X with player 3, O with player 4) and a 32-card pack, 7 to ace.</item>
/// <item>Five cards each, then one turned up. In turn from the dealer's left, each player may pass, buy the
/// turned card as <b>Hokm</b> (its suit trumps) or as <b>Sun</b> (no trumps). Sun beats Hokm: after a Hokm bid
/// the rest of the round may still call Sun. If all four pass, a second round lets a player name Hokm in
/// another suit, or Sun. If all pass again the deal moves on.</item>
/// <item>The buyer takes the turned card and two more; everyone else takes three, so eight each.</item>
/// <item>Follow suit. In Hokm, a player who can't follow must trump (unless their partner is winning the
/// trick), and a trump played must beat the trumps already in the trick if it can.</item>
/// <item>Card points: in plain suits A 11, 10 10, K 4, Q 3, J 2; in trumps J 20, 9 14, A 11, 10 10, K 4, Q 3.
/// The last trick is worth 10. A hand has 130 points in Sun and 162 in Hokm.</item>
/// <item>Projects, declared automatically: a run of three in a suit (sira) 20, four 50, five 100, and four of a
/// kind (A, K, Q, J or 10) 100; four aces in Sun are 200. Only the side holding the best project scores its
/// projects. In Hokm, the king and queen of trumps together (baloot) are 20 to whoever holds them.</item>
/// <item>Points become game points: a tenth in Hokm (16 for the cards) and a fifth in Sun (26 for the cards).
/// The buying side must take more points than the other side, or the other side scores the cards and every
/// project. Taking all eight tricks (kaboot) scores 25 in Hokm, 44 in Sun.</item>
/// </list>
/// That is the simple game. The <see cref="Full"/> rule sets add doubling up to gahwa (<see cref="Raises"/>),
/// ashkal, projects the players declare themselves in the first trick (<see cref="Declarable"/>), and play
/// going round to the right as it does in the Gulf. Each shuffle is part of its deal move (a seed), so replays,
/// undo and shared games deal the same cards.
/// <para>
/// Board cells follow <see cref="WhistRules"/>, so the table is drawn the same way: row 0 the bookkeeping,
/// row 1 the scores, row 7 the trick (<see cref="TrickStart"/>), each seat's tricks (<see cref="WonStart"/>)
/// and the turned card (<see cref="UpCardCell"/>); row 8 the bids (<see cref="BidStart"/>, count = bid code + 1);
/// rows 10–12 the hands. A card's count is the card (see <see cref="Card"/>) + 1.
/// </para>
/// </summary>
public sealed class BalootRules : IGameRules, IAiMoveProvider, IGameActions, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.Baloot;

    public const int Size = 20, Seats = 4, HandSize = 8;
    public const int TurnCell = 0, StageCell = 1, DealerCell = 2, LeaderCell = 3, TrickCountCell = 4, TrumpCell = 5,
        HandNoCell = 6, TricksPlayedCell = 7, SeedCell = 8, BuyerCell = 9, VoidStart = 10, RoundCell = 14,
        HokmByCell = 15, SpokenCell = 16, ContractCell = 17, DoubleCell = 18, LockedCell = 19, DoublerCell = 44;
    public const int ScoreStart = 20, LastStart = 26, PointsStart = 30, ProjectStart = 34, BalootStart = 36, DeclaredStart = 40;
    public const int TrickStart = 140, WonStart = 150, UpCardCell = 158, DealSpot = 159, BidStart = 160;
    public const int HandStart = 200, HandSlots = 13;
    public const int DealFrom = 1000, BidFrom = 900, DeclareFrom = 500, Seeds = 100_000;
    public const int Pass = 0, SunBid = 1, HokmBid = 2; // a Hokm bid's code is HokmBid + the trump suit
    /// <summary>Calling Sun on the partner's behalf: the partner takes the turned card and is the buyer.</summary>
    public const int Ashkal = 6;
    /// <summary>The calls after a sale: leave it, double (open or locked), triple, four times (open or locked), and gahwa for the whole game.</summary>
    public const int NoRaise = 10, Double = 11, DoubleLocked = 12, Triple = 13, Four = 14, FourLocked = 15, Gahwa = 16;
    public static readonly int[] PlayerCounts = [4];
    public static readonly string[] Variants = ["Game to 152", "Short game to 76", "Game to 152, full rules", "Short game to 76, full rules"];

    public enum Stage { Deal = 0, Play = 1, Bid = 2, Raise = 3 }
    public enum Contract { None = 0, Sun = 1, Hokm = 2 }

    private readonly Random _random;

    public BalootRules() : this(new Random()) { }

    public BalootRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1 && board.Players == Seats;

    public static int Target(Board board) => board.Variant is 1 or 3 ? 76 : 152;

    /// <summary>Whether doubling, ashkal, declaring for yourself and play to the right are in.</summary>
    public static bool Full(Board board) => board.Variant is 2 or 3;

    private static int Step(Board board) => Full(board) ? Seats - 1 : 1;
    private static int Next(Board board, int seat) => (seat + Step(board)) % Seats;
    /// <summary>A seat's place in the deal, 0 for the player after the dealer and 3 for the dealer.</summary>
    private static int Place(Board board, int seat) => (Step(board) * (seat - board.GetCount(DealerCell)) + 4 * Seats - 1) % Seats;

    /// <summary>What the hand is multiplied by: 1, or 2 to 4 once doubled, or 5 for gahwa, where it decides the game.</summary>
    public static int Level(Board board) => Math.Max(1, board.GetCount(DoubleCell));
    /// <summary>Whether trumps may not be led (unless a hand holds nothing else).</summary>
    public static bool Locked(Board board) => board.GetCount(LockedCell) == 1;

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
    public static Contract ContractOf(Board board) => (Contract)board.GetCount(ContractCell);
    /// <summary>The trump suit, or −1 in Sun or before the bidding is over.</summary>
    public static int Trumps(Board board) => ContractOf(board) == Contract.Hokm ? board.GetCount(TrumpCell) : -1;
    public static int Buyer(Board board) => board.GetCount(BuyerCell) - 1;
    /// <summary>A seat's latest bid code, or −1 if it hasn't spoken this deal.</summary>
    public static int Bid(Board board, int seat) => board.GetCount(BidCell(seat)) - 1;
    public static int TricksOf(Board board, int seat) => board.GetCount(WonStart + seat);
    public static int UpCard(Board board) => board.GetCount(UpCardCell) - 1;

    /// <summary>The 32 cards: ace and 7 to king of each suit.</summary>
    public static readonly int[] Pack = Enumerable.Range(0, Card.Count).Where(c => Card.Rank(c) is 1 or >= 7).ToArray();

    /// <summary>Order within a suit, 1 (lowest) to 8: plain A 10 K Q J 9 8 7, trumps J 9 A 10 K Q 8 7.</summary>
    public static int Strength(int card, bool trump) => (trump, Card.Rank(card)) switch
    {
        (false, 1) => 8, (false, 10) => 7, (false, 13) => 6, (false, 12) => 5, (false, 11) => 4, (false, 9) => 3, (false, 8) => 2,
        (true, 11) => 8, (true, 9) => 7, (true, 1) => 6, (true, 10) => 5, (true, 13) => 4, (true, 12) => 3, (true, 8) => 2,
        _ => 1,
    };

    public static int Points(int card, bool trump) => (trump, Card.Rank(card)) switch
    {
        (_, 1) => 11, (_, 10) => 10, (_, 13) => 4, (_, 12) => 3,
        (true, 11) => 20, (true, 9) => 14, (false, 11) => 2,
        _ => 0,
    };

    public static int Winning(IReadOnlyList<(int Seat, int Card)> trick, int trumps)
    {
        var best = trick[0];
        foreach (var t in trick.Skip(1))
        {
            bool bestTrump = Card.Suit(best.Card) == trumps, trump = Card.Suit(t.Card) == trumps;
            if (trump && !bestTrump) best = t;
            else if (Card.Suit(t.Card) == Card.Suit(best.Card) && Strength(t.Card, trump) > Strength(best.Card, bestTrump)) best = t;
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

    private static void SetHand(Board board, int seat, IEnumerable<int> cards, int trumps)
    {
        var sorted = cards.OrderBy(c => Card.Suit(c) == trumps ? 1 : 0).ThenBy(c => Card.Suit(c) switch { 2 => 0, 3 => 1, 1 => 2, _ => 3 })
            .ThenBy(c => Strength(c, Card.Suit(c) == trumps)).ToList();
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

    /// <summary>The pack in the order a seed shuffles it.</summary>
    public static int[] Shuffled(int seed)
    {
        var pack = Pack.ToArray();
        var rng = new Random(seed);
        for (int i = pack.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (pack[i], pack[j]) = (pack[j], pack[i]);
        }
        return pack;
    }

    private static void Deal(Board board, int seed, int dealer)
    {
        var pack = Shuffled(seed);
        board.SetCount(DealerCell, dealer);
        for (int seat = 0; seat < Seats; seat++)
        {
            int k = Place(board, seat); // the player after the dealer gets the first five
            SetHand(board, seat, pack.Skip(k * 5).Take(5), -1);
            SetCard(board, TrickCell(seat), -1);
            SetPile(board, WonStart + seat, 0);
            board.UndoMove(BidCell(seat));
            board.SetCount(VoidStart + seat, 0);
            board.SetCount(DeclaredStart + seat, 0);
        }
        board.SetCount(DoubleCell, 0);
        board.SetCount(LockedCell, 0);
        board.SetCount(DoublerCell, 0);
        SetCard(board, UpCardCell, pack[20]);
        for (int side = 0; side < 2; side++)
        {
            board.SetCount(PointsStart + side, 0);
            board.SetCount(ProjectStart + side, 0);
            board.SetCount(BalootStart + side, 0);
        }
        board.SetCount(SeedCell, seed);
        board.SetCount(HandNoCell, board.GetCount(HandNoCell) + 1);
        board.SetCount(TrickCountCell, 0);
        board.SetCount(TricksPlayedCell, 0);
        board.SetCount(ContractCell, 0);
        board.SetCount(TrumpCell, 0);
        board.SetCount(BuyerCell, 0);
        board.SetCount(RoundCell, 1);
        board.SetCount(HokmByCell, 0);
        board.SetCount(SpokenCell, 0);
        board.SetCount(StageCell, (int)Stage.Bid);
        int eldest = Next(board, dealer);
        board.SetCount(LeaderCell, eldest);
        board.SetCount(TurnCell, eldest);
    }

    /// <summary>Lays out a hand in play as given (for tests): the four hands, the contract and <paramref name="leader"/> to lead.</summary>
    public static void Arrange(Board board, IReadOnlyList<IReadOnlyList<int>> hands, Contract contract, int trumps, int buyer, int leader, int tricksPlayed = 0)
    {
        board.SetCount(ContractCell, (int)contract);
        board.SetCount(TrumpCell, contract == Contract.Hokm ? trumps : 0);
        int t = contract == Contract.Hokm ? trumps : -1;
        for (int seat = 0; seat < Seats; seat++)
        {
            SetHand(board, seat, hands[seat], t);
            SetCard(board, TrickCell(seat), -1);
            SetPile(board, WonStart + seat, 0);
            board.SetCount(VoidStart + seat, 0);
        }
        SetCard(board, UpCardCell, -1);
        board.SetCount(BuyerCell, buyer + 1);
        board.SetCount(HandNoCell, 1);
        board.SetCount(StageCell, (int)Stage.Play);
        board.SetCount(LeaderCell, leader);
        board.SetCount(TurnCell, leader);
        board.SetCount(TrickCountCell, 0);
        board.SetCount(TricksPlayedCell, tricksPlayed);
        if (!Full(board)) Declare(board);
    }

    // ── Projects ────────────────────────────────────────────────────

    /// <summary>A project: its points (before the Sun doubling), a name, and a rank against others (points × 10, then the higher top card).</summary>
    public readonly record struct Project(int Points, string Name, int Rank);

    private static readonly int[] RunOrder = [1, 13, 12, 11, 10, 9, 8, 7]; // A K Q J 10 9 8 7

    /// <summary>The projects in a hand of eight: fours of a kind first, then runs in a suit from the cards left.</summary>
    public static List<Project> Projects(IReadOnlyList<int> hand, Contract contract)
    {
        var found = new List<Project>();
        var used = new HashSet<int>();
        foreach (int rank in new[] { 1, 10, 13, 12, 11 })
        {
            var four = hand.Where(c => Card.Rank(c) == rank).ToList();
            if (four.Count < 4) continue;
            if (rank == 1 && contract == Contract.Sun) found.Add(new(200, "four hundred (four aces)", 2009));
            else found.Add(new(100, $"a hundred (four {RankPlural(rank)})", 1000 + 8 - Array.IndexOf(RunOrder, rank)));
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
                    var (points, name) = len switch { 5 => (100, "a hundred"), 4 => (50, "a fifty"), _ => (20, "a sira") };
                    // Longer runs rank first; of equal runs, the higher top card.
                    found.Add(new(points, $"{name} ({RunWords(suit, top, len)})", points * 10 + 8 - top));
                    run -= len; top += len;
                }
                run = 0;
            }
        }
        return found;
    }

    private static string RankPlural(int rank) => rank switch { 1 => "aces", 13 => "kings", 12 => "queens", 11 => "jacks", _ => "tens" };
    private static string RunWords(int suit, int top, int len) =>
        string.Join(" ", Enumerable.Range(top, len).Select(k => Card.Name(Card.Of(suit, RunOrder[k]))));

    /// <summary>Works out both sides' projects and baloot once the hands are full, and records their points.</summary>
    private static void Declare(Board board)
    {
        var contract = ContractOf(board);
        int trumps = Trumps(board), eldest = board.GetCount(LeaderCell);
        int bestSide = -1, bestRank = 0;
        var points = new int[2];
        for (int k = 0; k < Seats; k++)
        {
            int seat = (eldest + k) % Seats, side = SideOf(seat);
            var hand = Hand(board, seat);
            var projects = Projects(hand, contract);
            points[side] += projects.Sum(p => p.Points);
            foreach (var p in projects)
                if (p.Rank > bestRank) { bestRank = p.Rank; bestSide = side; } // the earlier seat keeps a tie
            if (trumps >= 0 && hand.Contains(Card.Of(trumps, 13)) && hand.Contains(Card.Of(trumps, 12)))
                board.SetCount(BalootStart + side, 20);
        }
        for (int side = 0; side < 2; side++) board.SetCount(ProjectStart + side, side == bestSide ? points[side] : 0);
    }

    /// <summary>
    /// The projects a player may declare (one of them), in the full rules, before their card to the first trick.
    /// </summary>
    public static List<Project> Declarable(Board board, int seat)
    {
        if (!Full(board) || StageOf(board) != Stage.Play || board.GetCount(TricksPlayedCell) > 0 || board.GetCount(DeclaredStart + seat) > 0) return [];
        var hand = Hand(board, seat);
        return hand.Count < HandSize ? [] : Projects(hand, ContractOf(board));
    }

    /// <summary>
    /// Compares what was declared once the first trick is full. The side that declared the best project scores
    /// every project it holds, the partner's too, declared or not; the other side scores none.
    /// </summary>
    private static void Compare(Board board)
    {
        var trick = Trick(board);
        var held = trick.ToDictionary(t => t.Seat, t => Projects([.. Hand(board, t.Seat), t.Card], ContractOf(board)));
        int bestSide = -1, bestRank = 0;
        foreach (var (seat, _) in trick) // in turn, so the earlier player keeps a tie
            if (board.GetCount(DeclaredStart + seat) is int k and > 0 && held[seat][k - 1].Rank > bestRank) (bestRank, bestSide) = (held[seat][k - 1].Rank, SideOf(seat));
        for (int side = 0; side < 2; side++)
            board.SetCount(ProjectStart + side, side == bestSide ? held[side].Concat(held[side + 2]).Sum(p => p.Points) : 0);
    }

    /// <summary>The cards the scoring side shows after the first trick, in words.</summary>
    private static string ShownText(Board board)
    {
        var parts = new List<string>();
        foreach (var (seat, card) in Trick(board))
            if (board.GetCount(ProjectStart + SideOf(seat)) > 0)
                foreach (var p in Projects([.. Hand(board, seat), card], ContractOf(board))) parts.Add($"{Name(seat)} shows {p.Name}");
        return string.Join(", ", parts);
    }

    /// <summary>The projects the scoring side declared, in words, for the log.</summary>
    public static string ProjectText(Board board)
    {
        var contract = ContractOf(board);
        var parts = new List<string>();
        for (int side = 0; side < 2; side++)
        {
            if (board.GetCount(ProjectStart + side) == 0) continue;
            foreach (int seat in new[] { side, side + 2 })
                foreach (var p in Projects(Hand(board, seat), contract))
                    parts.Add($"{Name(seat)} declares {p.Name}");
        }
        for (int side = 0; side < 2; side++)
            if (board.GetCount(BalootStart + side) > 0)
            {
                int t = Trumps(board);
                int seat = Hand(board, side).Contains(Card.Of(t, 13)) ? side : side + 2;
                parts.Add($"{Name(seat)} holds baloot");
            }
        return string.Join("; ", parts);
    }

    // ── Moves ───────────────────────────────────────────────────────

    public static List<int> Legal(Board board, int seat)
    {
        var trick = Trick(board);
        return Legal(Hand(board, seat), trick.Count == Seats ? [] : trick, Trumps(board), Locked(board));
    }

    public static List<int> Legal(List<int> hand, IReadOnlyList<(int Seat, int Card)> trick, int trumps, bool locked = false)
    {
        if (trick.Count == 0 && locked && hand.Any(c => Card.Suit(c) != trumps)) return hand.Where(c => Card.Suit(c) != trumps).ToList();
        if (hand.Count == 0 || trick.Count == 0) return hand;
        int led = Card.Suit(trick[0].Card);
        var follow = hand.Where(c => Card.Suit(c) == led).ToList();
        int topTrump = trick.Where(t => Card.Suit(t.Card) == trumps).Select(t => Strength(t.Card, true)).DefaultIfEmpty(0).Max();
        if (follow.Count > 0)
        {
            if (led != trumps) return follow;
            var over = follow.Where(c => Strength(c, true) > topTrump).ToList();
            return over.Count > 0 ? over : follow;
        }
        if (trumps < 0) return hand;
        if (SideOf(Winning(trick, trumps)) == SideOf(trick[0].Seat + trick.Count)) return hand; // partner is winning: any card
        var mine = hand.Where(c => Card.Suit(c) == trumps).ToList();
        if (mine.Count == 0) return hand;
        var beat = mine.Where(c => Strength(c, true) > topTrump).ToList();
        return beat.Count > 0 ? beat : mine;
    }

    private static bool Turn(Board board, Player player) =>
        IsValidBoard(board) && player != Player.None && SeatOf(player) < Seats && ToMove(board) == player && !Over(board);

    public static bool IsDeal(int from) => from >= DealFrom && from < DealFrom + Seeds;
    public static bool IsBid(int from) => from >= BidFrom && from <= BidFrom + Gahwa;
    public static bool IsDeclare(int from) => from >= DeclareFrom && from < DeclareFrom + HandSize;

    /// <summary>The bids open to the player to speak.</summary>
    public static List<int> Bids(Board board)
    {
        int up = Card.Suit(UpCard(board));
        var bids = new List<int> { Pass, SunBid };
        if (board.GetCount(HokmByCell) > 0) return bids;
        // Ashkal is for the last two to speak in the first round, once everyone before them has passed.
        if (Full(board) && board.GetCount(RoundCell) == 1 && Place(board, board.GetCount(TurnCell)) >= 2) bids.Add(Ashkal);
        if (board.GetCount(RoundCell) == 1) bids.Add(HokmBid + up);
        else bids.AddRange(Enumerable.Range(0, 4).Where(s => s != up).Select(s => HokmBid + s));
        return bids;
    }

    /// <summary>
    /// The calls open after a sale. Against Hokm either opponent may double; the buyer may then say triple, the
    /// doubler four, and the buyer gahwa. A double or a four may be locked, so trumps can't be led. Against Sun
    /// there is only a plain double, and only when just one side is past two thirds of the way.
    /// </summary>
    public static List<int> Raises(Board board) => board.GetCount(DoubleCell) switch
    {
        0 => ContractOf(board) == Contract.Sun ? [NoRaise, Double] : [NoRaise, Double, DoubleLocked],
        2 => [NoRaise, Triple],
        3 => [NoRaise, Four, FourLocked],
        _ => [NoRaise, Gahwa],
    };

    private static bool MayDouble(Board board)
    {
        if (!Full(board)) return false;
        if (ContractOf(board) == Contract.Hokm) return true;
        int line = Target(board) == 152 ? 100 : 50, a = Score(board, 0), b = Score(board, 1);
        return Math.Max(a, b) > line && Math.Min(a, b) < line;
    }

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
            case Stage.Raise:
                if (IsBid(from) && Raises(board).Contains(from - BidFrom)) yield return BidCell(seat);
                break;
            default:
                if (IsDeclare(from) && from - DeclareFrom < Declarable(board, seat).Count) yield return DealSpot;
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
        if (StageOf(board) == Stage.Raise) return Raises(board).Select(b => BidFrom + b).ToList();
        int seat = SeatOf(player);
        return Enumerable.Range(0, HandSlots).Select(j => HandCell(seat, j)).Where(c => Destinations(board, c, player).Any())
            .Concat(Enumerable.Range(DeclareFrom, Declarable(board, seat).Count)).ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        Turn(board, player) ? Destinations(board, from, player).ToList() : [];

    public static string BidWords(int code) => code switch
    {
        Pass => "Pass",
        SunBid => "Sun",
        Ashkal => "Ashkal",
        NoRaise => "Leave it",
        Double => "Double",
        DoubleLocked => "Double, locked",
        Triple => "Triple",
        Four => "Four",
        FourLocked => "Four, locked",
        Gahwa => "Gahwa",
        _ => $"Hokm {Card.Suits[code - HokmBid]}",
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
        {
            var projects = Declarable(board, SeatOf(player));
            int best = projects.Count == 0 ? 0 : projects.Max(p => p.Rank);
            return projects.Select((p, i) => new GameAction($"Declare {p.Name}", DeclareFrom + i, DealSpot, Primary: p.Rank == best)).ToList();
        }
        if (StageOf(board) == Stage.Raise)
        {
            int guess = SuggestRaise(board, SeatOf(player), 0);
            return Raises(board).Select(b => new GameAction(b == Gahwa ? "☕ Gahwa" : BidWords(b), BidFrom + b, BidCell(SeatOf(player)), Primary: b == guess)).ToList();
        }
        int seat = SeatOf(player), suggested = SuggestBid(board, seat, 0);
        return Bids(board)
            .Select(b => new GameAction(b == Pass ? "Pass" : b == SunBid ? "☀️ Sun" : b == Ashkal ? "🤝 Ashkal" : $"Hokm {Card.Suits[b - HokmBid]}", BidFrom + b, BidCell(seat), Primary: b == suggested))
            .ToList();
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
        if (IsBid(from) && StageOf(board) == Stage.Raise) { ApplyRaise(board, seat, from - BidFrom); return; }
        if (IsBid(from)) { ApplyBid(board, seat, from - BidFrom); return; }
        if (IsDeclare(from)) { board.SetCount(DeclaredStart + seat, from - DeclareFrom + 1); return; }

        int trumps = Trumps(board);
        int card = board.GetCount(from) - 1;
        var hand = Hand(board, seat);
        hand.Remove(card);
        SetHand(board, seat, hand, trumps);
        if (Full(board) && Card.Suit(card) == trumps && Card.Rank(card) is 12 or 13 && hand.Contains(Card.Of(trumps, 25 - Card.Rank(card))))
            board.SetCount(BalootStart + SideOf(seat), 20);

        // A finished trick stays on the table until the next card is led.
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
        if (Full(board) && board.GetCount(TricksPlayedCell) == 0) Compare(board);

        var full = Trick(board);
        int winner = Winning(full, trumps);
        int played = board.GetCount(TricksPlayedCell) + 1;
        int points = full.Sum(t => Points(t.Card, Card.Suit(t.Card) == trumps)) + (played == HandSize ? 10 : 0);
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
        int spoken = board.GetCount(SpokenCell) + 1;
        board.SetCount(SpokenCell, spoken);
        int dealer = board.GetCount(DealerCell), eldest = Next(board, dealer);
        if (code == Ashkal) { Buy(board, (seat + 2) % Seats, Contract.Sun, -1); return; }
        if (code == SunBid) { Buy(board, seat, Contract.Sun, -1); return; }
        if (code >= HokmBid)
        {
            board.SetCount(HokmByCell, seat + 1);
            board.SetCount(TrumpCell, code - HokmBid);
        }
        if (spoken < Seats) { board.SetCount(TurnCell, Next(board, seat)); return; }
        if (board.GetCount(HokmByCell) > 0)
        {
            Buy(board, board.GetCount(HokmByCell) - 1, Contract.Hokm, board.GetCount(TrumpCell));
            return;
        }
        if (board.GetCount(RoundCell) == 1)
        {
            board.SetCount(RoundCell, 2);
            board.SetCount(SpokenCell, 0);
            board.SetCount(TurnCell, eldest);
            return;
        }
        // Nobody bought: the deal passes on.
        SetCard(board, UpCardCell, -1);
        for (int s = 0; s < Seats; s++) SetHand(board, s, [], -1);
        board.SetCount(LastStart, 0);
        board.SetCount(LastStart + 1, 0);
        board.SetCount(StageCell, (int)Stage.Deal);
        board.SetCount(TurnCell, eldest);
    }

    private static void Buy(Board board, int buyer, Contract contract, int trumps)
    {
        board.SetCount(ContractCell, (int)contract);
        board.SetCount(TrumpCell, Math.Max(0, trumps));
        board.SetCount(BuyerCell, buyer + 1);
        var pack = Shuffled(board.GetCount(SeedCell));
        int dealer = board.GetCount(DealerCell), next = 21;
        var hands = Enumerable.Range(0, Seats).Select(s => Hand(board, s)).ToArray();
        hands[buyer].Add(pack[20]);
        for (int k = 1; k <= Seats; k++)
        {
            int seat = (dealer + k * Step(board)) % Seats, more = seat == buyer ? 2 : 3;
            hands[seat].AddRange(pack.Skip(next).Take(more));
            next += more;
        }
        int t = contract == Contract.Hokm ? trumps : -1;
        for (int s = 0; s < Seats; s++) SetHand(board, s, hands[s], t);
        SetCard(board, UpCardCell, -1);
        int eldest = Next(board, dealer);
        board.SetCount(StageCell, (int)Stage.Play);
        board.SetCount(LeaderCell, eldest);
        board.SetCount(TurnCell, eldest);
        if (!Full(board)) { Declare(board); return; }
        if (!MayDouble(board)) return;
        board.SetCount(StageCell, (int)Stage.Raise);
        if (SideOf(eldest) == SideOf(buyer)) board.SetCount(TurnCell, Next(board, eldest));
    }

    private static void ApplyRaise(Board board, int seat, int code)
    {
        int level = board.GetCount(DoubleCell), buyer = Buyer(board);
        if (code == NoRaise)
        {
            int partner = (seat + 2) % Seats;
            // The first opponent leaves it: their partner may still double.
            if (level == 0 && Place(board, seat) < 2) board.SetCount(TurnCell, partner);
            else StartPlay(board);
            return;
        }
        board.MakeMove(BidCell(seat), PlayerAt(seat), PieceType.Mark);
        board.SetCount(BidCell(seat), code + 1);
        board.SetCount(LockedCell, code is DoubleLocked or FourLocked ? 1 : 0);
        level = code switch { Double or DoubleLocked => 2, Triple => 3, Four or FourLocked => 4, _ => 5 };
        board.SetCount(DoubleCell, level);
        if (level == 2) board.SetCount(DoublerCell, seat + 1);
        if (level == 5 || ContractOf(board) == Contract.Sun) StartPlay(board);
        else board.SetCount(TurnCell, seat == buyer ? board.GetCount(DoublerCell) - 1 : buyer);
    }

    private static void StartPlay(Board board)
    {
        board.SetCount(StageCell, (int)Stage.Play);
        board.SetCount(TurnCell, board.GetCount(LeaderCell));
    }

    /// <summary>
    /// A hand's game points for each side, from the contract, the buyer's side, each side's card points
    /// (last trick included) and tricks, and each side's scoring projects and baloot (in points).
    /// </summary>
    public static int[] HandScore(Contract contract, int buyerSide, int[] cards, int[] tricks, int[] projects, int[] baloot)
    {
        bool sun = contract == Contract.Sun;
        int total = sun ? 26 : 16;
        int Game(int points) => sun ? (points * 2 + 5) / 10 : (points + 4) / 10; // Sun rounds half up, Hokm half down
        int other = 1 - buyerSide;
        var score = new int[2];
        for (int side = 0; side < 2; side++) score[side] = Game(baloot[side]);
        if (tricks[0] == 0 || tricks[1] == 0)
        {
            int taker = tricks[0] == 0 ? 1 : 0;
            score[taker] += (sun ? 44 : 25) + Game(projects[taker]);
            return score;
        }
        int bought = cards[buyerSide] + projects[buyerSide] + baloot[buyerSide];
        int against = cards[other] + projects[other] + baloot[other];
        if (bought <= against)
        {
            score[other] += total + Game(projects[0] + projects[1]);
            return score;
        }
        int mine = Game(cards[buyerSide]);
        score[buyerSide] += mine + Game(projects[buyerSide]);
        score[other] += total - mine + Game(projects[other]);
        return score;
    }

    /// <summary>
    /// A hand's game points under the full rules. The buying side also wins an equal split. Once doubled, the
    /// winners take everything times <paramref name="level"/>, projects counting twice and no more; baloot is
    /// always 2 to its holder.
    /// </summary>
    public static int[] FullScore(Contract contract, int buyerSide, int[] cards, int[] tricks, int[] projects, int[] baloot, int level)
    {
        bool sun = contract == Contract.Sun;
        int times = Math.Min(level, 4), total = sun ? 26 : 16, other = 1 - buyerSide;
        int Game(int points) => sun ? points / 5 : points / 10;
        int[] score = [Game(baloot[0]), Game(baloot[1])];
        if (tricks[0] == 0 || tricks[1] == 0)
        {
            int taker = tricks[0] == 0 ? 1 : 0;
            score[taker] += (sun ? 44 : 25) * times + Game(projects[taker]) * Math.Min(times, 2);
            return score;
        }
        int Raw(int side) => cards[side] + projects[side] + baloot[side];
        bool made = Raw(buyerSide) >= Raw(other);
        if (times == 1 && made)
        {
            // The other side's cards are rounded (a 5 goes down in Hokm, and counts as it is in Sun), and the buyers have the rest.
            int theirs = sun ? (cards[other] % 5 == 0 ? cards[other] : (cards[other] + 5) / 10 * 10) / 5 : (cards[other] + 4) / 10;
            score[other] += theirs + Game(projects[other]);
            score[buyerSide] += total - theirs + Game(projects[buyerSide]);
        }
        else score[made ? buyerSide : other] += total * times + Game(projects[0] + projects[1]) * Math.Min(times, 2);
        return score;
    }

    private static int[] ScoreHand(Board board, int[] cards, int[] tricks, int[] projects, int[] baloot)
    {
        int buyerSide = SideOf(Buyer(board));
        return Full(board) ? FullScore(ContractOf(board), buyerSide, cards, tricks, projects, baloot, Level(board))
            : HandScore(ContractOf(board), buyerSide, cards, tricks, projects, baloot);
    }

    private static void EndHand(Board board)
    {
        int[] Pair(int start) => [board.GetCount(start), board.GetCount(start + 1)];
        var tricks = new[] { TricksOf(board, 0) + TricksOf(board, 2), TricksOf(board, 1) + TricksOf(board, 3) };
        var score = ScoreHand(board, Pair(PointsStart), tricks, Pair(ProjectStart), Pair(BalootStart));
        for (int side = 0; side < 2; side++)
        {
            board.SetCount(ScoreStart + side, Score(board, side) + score[side]);
            board.SetCount(LastStart + side, score[side] + 1);
        }
        if (Level(board) == 5)
        {
            // Gahwa: this hand's winners have the game.
            int side = score[0] > score[1] ? 0 : 1;
            board.SetCount(ScoreStart + side, Math.Max(Math.Max(Target(board), Score(board, side)), Score(board, 1 - side) + 1));
        }
        board.SetCount(StageCell, (int)Stage.Deal);
        board.SetCount(TurnCell, Next(board, board.GetCount(DealerCell)));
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

    public static string ContractText(Board board) => ContractOf(board) switch
    {
        Contract.Sun => $"Sun, bought by {Name(Buyer(board))}",
        Contract.Hokm => $"Hokm in {Card.SuitWords[Trumps(board)]}, bought by {Name(Buyer(board))}",
        _ => "",
    } + board.GetCount(DoubleCell) switch { 2 => ", doubled", 3 => ", tripled", 4 => ", four times", 5 => ", gahwa: this hand decides the game", _ => "" }
      + (Locked(board) ? " and locked" : "");

    public static string HandText(Board board)
    {
        if (Last(board, 0) is not int a || Last(board, 1) is not int b) return "";
        if (Level(board) == 5) return $"Gahwa: {SideName(a > b ? 0 : 1)} won the hand, and the game with it.";
        return $"Last hand: {SideName(0)} +{a}, {SideName(1)} +{b}.";
    }

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (IsDeal(from)) return $"deals; {Card.Name(UpCard(after))} is turned up";
        if (IsDeclare(from)) return $"declares {ProjectKind(Declarable(before, SeatOf(mover))[from - DeclareFrom])}";
        if (IsBid(from))
        {
            int code = from - BidFrom;
            if (code == NoRaise) return "leaves it" + (StageOf(after) == Stage.Play ? $". {ContractText(after)}" : "");
            if (code > NoRaise) return code switch
            {
                Double => "doubles",
                DoubleLocked => "doubles, locked: trumps may not be led",
                Triple => "says triple",
                Four => "says four",
                FourLocked => "says four, locked: trumps may not be led",
                _ => "says gahwa: this hand decides the game",
            };
            string text = code == Pass ? "passes" : code == SunBid ? "calls Sun" : code == Ashkal ? "calls ashkal, so their partner takes the turned card and plays Sun" : $"calls Hokm in {Card.SuitWords[code - HokmBid]}";
            if (StageOf(after) is Stage.Play or Stage.Raise)
            {
                text += $". {ContractText(after)}";
                string projects = Full(after) ? "" : ProjectText(after);
                if (projects.Length > 0) text += $". {projects}";
            }
            else if (StageOf(after) == Stage.Deal) text += ". Nobody buys, so the deal passes on";
            return text;
        }
        if (!IsTrickCell(to)) return null;
        string play = $"plays the {Card.Name(before.GetCount(from) - 1)}";
        if (Full(before) && after.GetCount(BalootStart + SideOf(SeatOf(mover))) > before.GetCount(BalootStart + SideOf(SeatOf(mover)))) play += " and announces baloot";
        if (after.GetCount(TrickCountCell) == Seats)
        {
            if (Full(before) && before.GetCount(TricksPlayedCell) == 0 && ShownText(after) is { Length: > 0 } shown) play += $"; {shown}";
            play += $"; {Name(after.GetCount(LeaderCell))} takes the trick";
            if (StageOf(after) == Stage.Deal) play += ". " + HandText(after);
        }
        return play;
    }

    /// <summary>A project's name without its cards, which stay secret until the first trick is over.</summary>
    private static string ProjectKind(Project p) => p.Name[..p.Name.IndexOf(" (", StringComparison.Ordinal)];

    public string? DescribePhase(Board board, Player toMove) => DescribePhase(board, toMove, p => Name(SeatOf(p)));

    public string? DescribePhase(Board board, Player toMove, Func<Player, string> name)
    {
        if (!IsValidBoard(board) || Over(board) || ToMove(board) != toMove) return null;
        int seat = SeatOf(toMove), side = SideOf(seat);
        string scores = $"Score: your side {Score(board, side)}, theirs {Score(board, 1 - side)} (to {Target(board)}). ";
        switch (StageOf(board))
        {
            case Stage.Deal:
                return board.GetCount(HandNoCell) == 0 ? "Shuffle and deal five cards each, and turn one up." : $"{HandText(board)} {scores}Deal the next hand.";
            case Stage.Bid:
                string up = Card.Words(UpCard(board));
                if (board.GetCount(HokmByCell) > 0)
                    return $"{scores}{name(PlayerAt(board.GetCount(HokmByCell) - 1))} called Hokm in {Card.SuitWords[board.GetCount(TrumpCell)]}. Call Sun to take it over, or pass.";
                return board.GetCount(RoundCell) == 1
                    ? $"{scores}The {up} is turned up. Buy it as Hokm (its suit trumps) or Sun (no trumps), or pass. The highlighted bid is a fair guess."
                    : $"{scores}Everyone passed. Name Hokm in another suit, call Sun, or pass.";
        }
        string contract = $"{ContractText(board)}. ";
        if (StageOf(board) == Stage.Raise)
            return scores + contract + board.GetCount(DoubleCell) switch
            {
                0 when ContractOf(board) == Contract.Sun => "Leave it, or double: the winners of the hand then take everything, twice over.",
                0 => "Leave it, or double: the winners of the hand then take everything, twice over. Locked means nobody may lead a trump.",
                2 => "They doubled. Leave it, or say triple.",
                3 => "They tripled. Leave it, or say four.",
                _ => "They said four. Leave it, or say gahwa, and the winners of this hand win the game.",
            };
        if (Declarable(board, seat).Count > 0) contract += "You hold a project: declare it now, before your first card, or it may not count. ";
        var trick = Trick(board);
        if (trick.Count is 0 or Seats) return $"{contract}Your lead.{(Locked(board) ? " Trumps may not be led while you hold anything else." : "")}";
        int led = Card.Suit(trick[0].Card), trumps = Trumps(board);
        var hand = Hand(board, seat);
        if (hand.Any(c => Card.Suit(c) == led))
            return led == trumps ? $"{contract}Follow with a trump, higher than those played if you can." : $"{contract}Follow suit: play one of your {Card.SuitWords[led]}.";
        if (trumps < 0 || Legal(board, seat).Count == hand.Count) return $"{contract}You have no {Card.SuitWords[led]}: play any card.";
        return $"{contract}You have no {Card.SuitWords[led]}, so you must trump (higher than any trump played, if you can).";
    }

    // ── Computer player ─────────────────────────────────────────────
    //
    // It sees only its own hand, the bids, the cards played, and who has shown out of a suit.
    // Bidding values the five cards (and the turned card, which the buyer gets) for Hokm in each suit and for
    // Sun. Easy bids loosely and plays at random. Medium plays by rules of thumb: cash sure winners, draw
    // trumps when strong in them, don't beat a partner who is winning, and give the partner points. Hard plays
    // each legal card out against many deals of the unseen cards, everyone playing Medium's way, and keeps
    // the card that does best on the hand's score.

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        int side = SideOf(SeatOf(maximizer));
        return Score(board, side) - Score(board, 1 - side);
    }

    /// <summary>How strong a hand is for Hokm in <paramref name="trumps"/>.</summary>
    public static double HokmValue(IReadOnlyList<int> hand, int trumps)
    {
        double v = 0;
        var t = hand.Where(c => Card.Suit(c) == trumps).Select(Card.Rank).ToList();
        if (t.Contains(11)) v += 3;
        if (t.Contains(9)) v += t.Contains(11) ? 2.2 : 1.4;
        if (t.Contains(1)) v += 1;
        if (t.Contains(10)) v += 0.6;
        v += t.Count * 0.9;
        foreach (int c in hand.Where(c => Card.Suit(c) != trumps))
            if (Card.Rank(c) == 1) v += 1.1;
            else if (Card.Rank(c) == 10 && hand.Contains(Card.Of(Card.Suit(c), 1))) v += 0.6;
        return v;
    }

    /// <summary>How strong a hand is for Sun.</summary>
    public static double SunValue(IReadOnlyList<int> hand)
    {
        double v = 0;
        foreach (int c in hand)
            v += Card.Rank(c) switch
            {
                1 => 2.2,
                10 => hand.Contains(Card.Of(Card.Suit(c), 1)) ? 1.3 : hand.Count(h => Card.Suit(h) == Card.Suit(c)) >= 3 ? 0.6 : 0.2,
                13 => hand.Contains(Card.Of(Card.Suit(c), 1)) && hand.Contains(Card.Of(Card.Suit(c), 10)) ? 0.8 : 0.2,
                _ => 0,
            };
        return v;
    }

    /// <summary>A bid for the player to speak; <paramref name="looser"/> lowers the bar (Easy bids loosely).</summary>
    public static int SuggestBid(Board board, int seat, double looser)
    {
        var bids = Bids(board);
        var hand = Hand(board, seat);
        // Strong enough for Sun without the turned card: let the partner have it.
        if (bids.Contains(Ashkal) && SunValue(hand) >= 5.6 - looser) return Ashkal;
        int up = UpCard(board);
        var withUp = hand.Append(up).ToList();
        double sun = SunValue(withUp);
        if (bids.Contains(SunBid) && sun >= 5.6 - looser) return SunBid;
        int best = Pass;
        double bestValue = (board.GetCount(RoundCell) == 2 ? 5.4 : 6.0) - looser;
        foreach (int b in bids.Where(b => b >= HokmBid))
        {
            int suit = b - HokmBid;
            // In the first round the turned card is bought with the contract; in the second it still comes to the buyer.
            double v = HokmValue(withUp, suit);
            if (v > bestValue) { bestValue = v; best = b; }
        }
        return best;
    }

    /// <summary>Whether to raise the stakes, from the eight cards held; <paramref name="looser"/> lowers the bar.</summary>
    public static int SuggestRaise(Board board, int seat, double looser)
    {
        var hand = Hand(board, seat);
        int level = board.GetCount(DoubleCell), trumps = Trumps(board);
        if (trumps < 0) return SunValue(hand) >= 6.5 - looser ? Double : NoRaise;
        double value = HokmValue(hand, trumps), need = level switch { 0 => 6.6, 2 => 9.8, 3 => 8.6, _ => 11.5 };
        if (value < need - looser) return NoRaise;
        bool longTrumps = hand.Count(c => Card.Suit(c) == trumps) >= 4;
        return level switch { 0 => longTrumps ? Double : DoubleLocked, 2 => Triple, 3 => longTrumps ? Four : FourLocked, _ => Gahwa };
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!Turn(board, player)) return null;
        int seat = SeatOf(player);
        if (StageOf(board) == Stage.Deal) return Encode(DealFrom + _random.Next(Seeds), DealSpot);
        if (StageOf(board) == Stage.Bid)
        {
            int bid = SuggestBid(board, seat, difficulty == Difficulty.Easy ? _random.NextDouble() * 3 - 1 : 0);
            return Encode(BidFrom + bid, BidCell(seat));
        }
        if (StageOf(board) == Stage.Raise)
            return Encode(BidFrom + SuggestRaise(board, seat, difficulty == Difficulty.Easy ? _random.NextDouble() * 2 - 0.7 : 0), BidCell(seat));
        if (Declarable(board, seat) is { Count: > 0 } mineToDeclare)
            return Encode(DeclareFrom + mineToDeclare.IndexOf(mineToDeclare.MaxBy(p => p.Rank)), DealSpot);
        var hand = Hand(board, seat);
        var legal = Legal(board, seat);
        var trick = Trick(board);
        if (trick.Count == Seats) trick = [];
        int card = difficulty switch
        {
            Difficulty.Easy => legal[_random.Next(legal.Count)],
            Difficulty.Hard when legal.Count > 1 => Simulate(board, seat, legal),
            _ => MediumPlay(seat, hand, legal, trick, Played(board), Trumps(board)),
        };
        return Encode(HandCell(seat, hand.IndexOf(card)), TrickCell(seat));
    }

    /// <summary>The cards played to finished tricks this hand.</summary>
    private static HashSet<int> Played(Board board)
    {
        var held = new HashSet<int>();
        for (int s = 0; s < Seats; s++) foreach (int c in Hand(board, s)) held.Add(c);
        if (board.GetCount(TrickCountCell) < Seats) foreach (var t in Trick(board)) held.Add(t.Card);
        return Pack.Where(c => !held.Contains(c)).ToHashSet();
    }

    /// <summary>Whether a card is the highest of its suit still out.</summary>
    private static bool IsTop(int card, int trumps, List<int> hand, ISet<int> played, IEnumerable<int> table)
    {
        int suit = Card.Suit(card);
        bool trump = suit == trumps;
        return Pack.Where(c => Card.Suit(c) == suit && Strength(c, trump) > Strength(card, trump))
            .All(c => played.Contains(c) || hand.Contains(c) || table.Contains(c));
    }

    private static int Value(int card, int trumps) => Points(card, Card.Suit(card) == trumps);

    private static int MediumPlay(int seat, List<int> hand, List<int> legal, List<(int Seat, int Card)> trick, ISet<int> played, int trumps)
    {
        if (legal.Count == 1) return legal[0];
        int partner = (seat + 2) % Seats;
        var table = trick.Select(t => t.Card).ToList();
        int Low(IEnumerable<int> cards) => cards.OrderBy(c => Value(c, trumps)).ThenBy(c => Card.Suit(c) == trumps ? 1 : 0).ThenBy(c => Strength(c, Card.Suit(c) == trumps)).First();
        if (trick.Count == 0)
        {
            var myTrumps = legal.Where(c => Card.Suit(c) == trumps).ToList();
            int outTrumps = trumps < 0 ? 0 : Pack.Count(c => Card.Suit(c) == trumps && !played.Contains(c) && !hand.Contains(c));
            // Draw trumps with the top trump while the others still hold some.
            if (myTrumps.Count > 0 && outTrumps > 0 && IsTop(myTrumps.MaxBy(c => Strength(c, true)), trumps, hand, played, table))
                return myTrumps.MaxBy(c => Strength(c, true));
            var winners = legal.Where(c => Card.Suit(c) != trumps && IsTop(c, trumps, hand, played, table)).ToList();
            if (winners.Count > 0) return winners.MaxBy(c => Value(c, trumps));
            var plain = legal.Where(c => Card.Suit(c) != trumps).ToList();
            return Low(plain.Count > 0 ? plain : legal);
        }
        int winning = Winning(trick, trumps);
        bool partnerWinning = winning == partner;
        var winningCard = trick.First(t => t.Seat == winning).Card;
        bool last = trick.Count == Seats - 1;
        var beats = legal.Where(c => Winning([.. trick, (seat, c)], trumps) == seat).ToList();
        if (partnerWinning && (last || IsTop(winningCard, trumps, hand, played, table)))
        {
            // Feed points to the partner, but don't waste a trump or a card that would win later.
            var feed = legal.Where(c => Card.Suit(c) != trumps && !IsTop(c, trumps, hand, played, table)).ToList();
            return feed.Count > 0 ? feed.MaxBy(c => Value(c, trumps)) : Low(legal);
        }
        if (beats.Count == 0) return Low(legal);
        if (last) return beats.OrderBy(c => Card.Suit(c) == trumps ? 1 : 0).ThenByDescending(c => Value(c, trumps)).First();
        var safe = beats.Where(c => IsTop(c, trumps, hand, played, table)).ToList();
        if (safe.Count > 0) return safe.OrderBy(c => Card.Suit(c) == trumps ? 1 : 0).ThenBy(c => Strength(c, Card.Suit(c) == trumps)).First();
        int points = table.Sum(c => Value(c, trumps));
        if (points >= 10 || beats.All(c => Card.Suit(c) == trumps)) return beats.MinBy(c => Strength(c, Card.Suit(c) == trumps) + (Card.Suit(c) == trumps ? 10 : 0));
        return Low(legal);
    }

    private const int Samples = 40;

    private int Simulate(Board board, int seat, List<int> legal)
    {
        int trumps = Trumps(board);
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
        var projects = new[] { board.GetCount(ProjectStart), board.GetCount(ProjectStart + 1) };
        var baloot = new[] { board.GetCount(BalootStart), board.GetCount(BalootStart + 1) };
        int playedTricks = board.GetCount(TricksPlayedCell), side = SideOf(seat), step = Step(board);
        bool locked = Locked(board);
        if (Full(board) && mine.Contains(Card.Of(Math.Max(0, trumps), 13)) && mine.Contains(Card.Of(Math.Max(0, trumps), 12)) && trumps >= 0) baloot[side] = 20;
        var score = new double[legal.Count];
        var rng = new Random(_random.Next());
        for (int n = 0; n < Samples; n++)
        {
            var hands = Guess(unseen, counts, voids, seat, trumps, rng);
            hands[seat] = [.. mine];
            for (int k = 0; k < legal.Count; k++)
            {
                var sim = new Sim(hands, trick, played, trumps, points, tricks, playedTricks, step, locked);
                sim.Play(seat, legal[k]);
                sim.PlayOut();
                var result = ScoreHand(board, sim.Points, sim.Tricks, projects, baloot);
                score[k] += result[side] - result[1 - side];
            }
        }
        double best = score.Max();
        var pool = Enumerable.Range(0, legal.Count).Where(k => score[k] >= best - 1e-9).ToList();
        return legal[pool[rng.Next(pool.Count)]];
    }

    private static List<int>[] Guess(List<int> unseen, int[] counts, int[] voids, int me, int trumps, Random rng)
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
        private readonly int _trumps;
        private readonly int _step;
        private readonly bool _locked;
        private int _next, _playedTricks;

        public int[] Points { get; }
        public int[] Tricks { get; }

        public Sim(List<int>[] hands, List<(int Seat, int Card)> trick, ISet<int> played, int trumps, int[] points, int[] tricks, int playedTricks, int step, bool locked)
        {
            _step = step;
            _locked = locked;
            _hands = hands.Select(h => new List<int>(h)).ToArray();
            _trick = [.. trick];
            _played = [.. played];
            _trumps = trumps;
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
            int winner = Winning(_trick, _trumps);
            _playedTricks++;
            Points[SideOf(winner)] += _trick.Sum(t => BalootRules.Points(t.Card, Card.Suit(t.Card) == _trumps)) + (_playedTricks == HandSize ? 10 : 0);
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
                var legal = Legal(_hands[seat], _trick, _trumps, _locked);
                if (legal.Count == 0) break;
                Play(seat, MediumPlay(seat, _hands[seat], legal, _trick, _played, _trumps));
            }
        }
    }

    private static int Encode(int from, int to) => (from + 1) * 10000 + to;
}
