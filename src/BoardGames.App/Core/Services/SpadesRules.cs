using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Spades for four in two partnerships, as Pagat gives the standard partnership game, played hand after hand
/// until a side reaches 500 (or 300 in the short game):
/// <list type="bullet">
/// <item>Partners sit opposite: X with player 3, O with player 4. Thirteen cards each; spades are always trumps.</item>
/// <item>Starting at the dealer's left, everyone bids how many tricks they expect to take, 1 to 13, or nil:
/// to take none at all. A side's bid is its two players' bids added together.</item>
/// <item>The player to the dealer's left leads. Follow suit if you can; otherwise trump or throw any card.
/// Spades can't be led until one has been played on another suit ("broken"), unless you hold only spades.</item>
/// <item>A side that takes at least its bid scores 10 a trick bid, plus 1 for each trick over (a "bag");
/// a side that falls short loses 10 a trick bid. Every ten bags cost 100 points.</item>
/// <item>Nil: +100 if the player takes no tricks, −100 if they take any. A nil bidder's tricks don't count
/// toward the partner's bid; they count as bags.</item>
/// <item>The first side to the target wins (the higher score if both get there in the same hand); a side
/// that falls to −200 loses.</item>
/// <item><b>Blind nil</b> (<see cref="AllowsBlindNil"/>): a player whose side is 100 or more behind may bid nil
/// before looking at their cards, for 200 points either way. Once everyone has bid they pass two cards to
/// their partner, who passes any two back. One player a side.</item>
/// <item><b>Ten for 200</b> (<see cref="TenForTwoHundred"/>): a side whose bids add up to exactly ten scores 200
/// for making it, or loses 200.</item>
/// <item><b>Jokers high</b> (<see cref="JokersHigh"/>): the big and little jokers are the two highest spades,
/// and take the place of the twos of hearts and clubs.</item>
/// </list>
/// Each shuffle is part of its deal move (a seed), so replays, undo and shared games deal the same cards.
/// <para>
/// Board cells follow <see cref="WhistRules"/> (so the table is drawn the same way): row 0 the bookkeeping,
/// row 1 the scores (+<see cref="Offset"/>, as counts can't be negative), bags and last hand; row 7 the
/// trick (<see cref="TrickStart"/>) and each seat's tricks this hand (<see cref="WonStart"/>); row 8 the
/// bids (<see cref="BidStart"/>, count = bid + 1, a <see cref="PieceType.Mark"/> once made); rows 10–12
/// the hands. A card's count is the card (see <see cref="Card"/>) + 1.
/// </para>
/// </summary>
public sealed class SpadesRules : IGameRules, IAiMoveProvider, IGameActions, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.Spades;

    public const int Size = 20, Seats = 4, SpadeSuit = 0, Offset = 10_000;
    public const int TurnCell = 0, StageCell = 1, DealerCell = 2, LeaderCell = 3, TrickCountCell = 4, BrokenCell = 5,
        HandNoCell = 6, TricksPlayedCell = 7, VoidStart = 10;
    public const int ScoreStart = 20, BagsStart = 24, LastStart = 26, PassedStart = 30, BlindCell = 34, PassCountCell = 35;
    public const int TrickStart = 140, WonStart = 150, DealSpot = 158, BidStart = 160;
    public const int HandStart = 200, HandSlots = 13;
    public const int DealFrom = 1000, BidFrom = 900, BlindNilFrom = 920, LookFrom = 921, ReturnFrom = 930, Seeds = 100_000;
    public static readonly int[] PlayerCounts = [4];
    public static readonly string[] Variants = ["Game to 500", "Short game to 300", "500 with blind nil", "500 with ten for 200", "500 with jokers high", "500 with all three extras"];

    public enum Stage { Deal = 0, Play = 1, Bid = 2, Pass = 3 }

    private readonly Random _random;

    public SpadesRules() : this(new Random()) { }

    public SpadesRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1 && board.Players == Seats;

    public static int Target(Board board) => board.Variant == 1 ? 300 : 500;
    public const int Floor = -200, BlindNilBehind = 100;
    public static bool AllowsBlindNil(Board board) => board.Variant is 2 or 5;
    public static bool TenForTwoHundred(Board board) => board.Variant is 3 or 5;
    public static bool JokersHigh(Board board) => board.Variant is 4 or 5;

    /// <summary>The two cards passed with a blind nil, which only the players passing them may see.</summary>
    public static bool IsSecret(int cell) => cell is PassedStart or PassedStart + 1;

    // ── Seats, sides and cards ──────────────────────────────────────

    public static int SeatOf(Player p) => (int)p - 1;
    public static Player PlayerAt(int seat) => (Player)(seat + 1);
    /// <summary>The partnership a seat plays for: 0 for X and player 3, 1 for O and player 4.</summary>
    public static int SideOf(int seat) => seat % 2;

    public static int HandCell(int seat, int slot) => HandStart + seat * HandSlots + slot;
    public static bool IsHandCell(int cell) => cell >= HandStart && cell < HandStart + Seats * HandSlots;
    public static int HandSeat(int cell) => (cell - HandStart) / HandSlots;
    public static int TrickCell(int seat) => TrickStart + seat;
    public static bool IsTrickCell(int cell) => cell >= TrickStart && cell < TrickStart + Seats;
    public static int BidCell(int seat) => BidStart + seat;

    public static Stage StageOf(Board board) => (Stage)board.GetCount(StageCell);
    public static Player ToMove(Board board) => PlayerAt(board.GetCount(TurnCell));
    public static int Score(Board board, int side) => board.GetCount(ScoreStart + side) - Offset;
    public static int Bags(Board board, int side) => board.GetCount(BagsStart + side);
    /// <summary>What the side scored in the last hand, or null before one has been played.</summary>
    public static int? Last(Board board, int side) => board.GetCount(LastStart + side) == 0 ? null : board.GetCount(LastStart + side) - Offset;
    /// <summary>A seat's bid: 0 for nil, −1 until it has bid.</summary>
    public static int Bid(Board board, int seat) => board.GetCount(BidCell(seat)) - 1;
    public static int TricksOf(Board board, int seat) => board.GetCount(WonStart + seat);
    public static int SideTricks(Board board, int side) => TricksOf(board, side) + TricksOf(board, side + 2);
    /// <summary>Whether a seat bid nil without looking at its cards.</summary>
    public static bool BidBlind(Board board, int seat) => (board.GetCount(BlindCell) >> seat & 1) == 1;

    /// <summary>Whether a seat's cards still lie face down: it may yet bid nil blind. They are held as kings until it looks.</summary>
    public static bool Unseen(Board board, int seat) => board.GetPiece(HandCell(seat, 0)) == PieceType.King;

    public static bool Broken(Board board) => board.GetCount(BrokenCell) > 0;

    public static int Rank(int card) => Card.IsJoker(card) ? card - Card.LittleJoker + 15 : Card.Rank(card) == 1 ? 14 : Card.Rank(card);

    /// <summary>A card's suit, the jokers being the two highest spades.</summary>
    public static int SuitOf(int card) => Card.IsJoker(card) ? SpadeSuit : Card.Suit(card);

    /// <summary>The 52 cards played with: with jokers, they take the place of the twos of hearts and clubs.</summary>
    public static IEnumerable<int> Pack(Board board) => JokersHigh(board)
        ? Enumerable.Range(0, Card.WithJokers).Where(c => c != Card.Of(1, 2) && c != Card.Of(3, 2))
        : Enumerable.Range(0, Card.Count);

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

    /// <summary>Who's winning a trick so far: the highest spade, else the highest card of the suit led.</summary>
    public static int Winning(IReadOnlyList<(int Seat, int Card)> trick) => trick.MaxBy(t => (SuitOf(t.Card) == SpadeSuit ? 200 : SuitOf(t.Card) == SuitOf(trick[0].Card) ? 100 : 0) + Rank(t.Card)).Seat;

    /// <summary>Hands are kept by suit, with spades on the right, and by rank.</summary>
    private static int SortKey(int card)
    {
        int place = SuitOf(card) switch { 2 => 0, 3 => 1, 1 => 2, _ => 3 }; // diamonds, clubs, hearts, then spades: colours alternate
        return place * 20 + Rank(card);
    }

    private static void SetHand(Board board, int seat, IEnumerable<int> cards, bool faceDown = false)
    {
        // Face down even to their holder, they stay in the order they were dealt.
        var sorted = faceDown ? cards.ToList() : cards.OrderBy(SortKey).ToList();
        for (int j = 0; j < HandSlots; j++)
        {
            int cell = HandCell(seat, j);
            board.UndoMove(cell);
            if (j >= sorted.Count) continue;
            board.MakeMove(cell, PlayerAt(seat), faceDown ? PieceType.King : PieceType.Pawn);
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
        board.SetCount(ScoreStart, Offset);
        board.SetCount(ScoreStart + 1, Offset);
    }

    private static void Deal(Board board, int seed, int dealer)
    {
        var pack = Pack(board).ToArray();
        var rng = new Random(seed);
        for (int i = pack.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (pack[i], pack[j]) = (pack[j], pack[i]);
        }
        for (int seat = 0; seat < Seats; seat++)
        {
            int k = (seat - dealer - 1 + 2 * Seats) % Seats;
            SetHand(board, seat, Enumerable.Range(0, 13).Select(r => pack[r * Seats + k]), faceDown: MayBidBlind(board, seat));
            SetCard(board, TrickCell(seat), -1);
            SetPile(board, WonStart + seat, 0);
            board.UndoMove(BidCell(seat));
            board.SetCount(VoidStart + seat, 0);
        }
        board.SetCount(HandNoCell, board.GetCount(HandNoCell) + 1);
        board.SetCount(DealerCell, dealer);
        board.SetCount(TrickCountCell, 0);
        board.SetCount(TricksPlayedCell, 0);
        board.SetCount(BrokenCell, 0);
        board.SetCount(BlindCell, 0);
        board.SetCount(PassCountCell, 0);
        board.SetCount(StageCell, (int)Stage.Bid);
        int eldest = (dealer + 1) % Seats;
        board.SetCount(LeaderCell, eldest);
        board.SetCount(TurnCell, eldest);
    }

    private static bool MayBidBlind(Board board, int seat) =>
        AllowsBlindNil(board) && Score(board, 1 - SideOf(seat)) - Score(board, SideOf(seat)) >= BlindNilBehind;

    /// <summary>Lays out a hand in play as given (for tests): the four hands and bids, and <paramref name="leader"/> to lead.</summary>
    public static void Arrange(Board board, IReadOnlyList<IReadOnlyList<int>> hands, IReadOnlyList<int> bids, int leader, bool broken = false, int tricksPlayed = 0)
    {
        for (int seat = 0; seat < Seats; seat++)
        {
            SetHand(board, seat, hands[seat]);
            SetCard(board, TrickCell(seat), -1);
            SetPile(board, WonStart + seat, 0);
            board.MakeMove(BidCell(seat), PlayerAt(seat), PieceType.Mark);
            board.SetCount(BidCell(seat), bids[seat] + 1);
        }
        board.SetCount(HandNoCell, 1);
        board.SetCount(StageCell, (int)Stage.Play);
        board.SetCount(LeaderCell, leader);
        board.SetCount(TurnCell, leader);
        board.SetCount(TrickCountCell, 0);
        board.SetCount(TricksPlayedCell, tricksPlayed);
        board.SetCount(BrokenCell, broken ? 1 : 0);
    }

    // ── Moves ───────────────────────────────────────────────────────

    public static List<int> Legal(Board board, int seat) => Legal(Hand(board, seat), Trick(board) is var t && t.Count == Seats ? [] : t, Broken(board));

    private static List<int> Legal(List<int> hand, IReadOnlyList<(int Seat, int Card)> trick, bool broken)
    {
        if (hand.Count == 0) return hand;
        if (trick.Count == 0)
        {
            if (broken) return hand;
            var side = hand.Where(c => SuitOf(c) != SpadeSuit).ToList();
            return side.Count > 0 ? side : hand;
        }
        var follow = hand.Where(c => SuitOf(c) == SuitOf(trick[0].Card)).ToList();
        return follow.Count > 0 ? follow : hand;
    }

    private static bool Turn(Board board, Player player) =>
        IsValidBoard(board) && player != Player.None && SeatOf(player) < Seats && ToMove(board) == player && !Over(board);

    public static bool IsDeal(int from) => from >= DealFrom && from < DealFrom + Seeds;
    public static bool IsBid(int from) => from >= BidFrom && from <= BidFrom + 13;

    /// <summary>Whether <paramref name="from"/> passes back one of the two cards a blind nil bidder passed over.</summary>
    private static bool IsReturn(int from) => from is ReturnFrom or ReturnFrom + 1;

    private static IEnumerable<int> Destinations(Board board, int from, Player player)
    {
        int seat = SeatOf(player);
        switch (StageOf(board))
        {
            case Stage.Deal:
                if (IsDeal(from)) yield return DealSpot;
                break;
            case Stage.Bid:
                if (Unseen(board, seat) ? from == LookFrom || (from == BlindNilFrom && !BidBlind(board, (seat + 2) % Seats)) : IsBid(from))
                    yield return BidCell(seat);
                break;
            case Stage.Pass:
                if ((IsHandCell(from) && HandSeat(from) == seat && board.GetCount(from) > 0)
                    || (IsReturn(from) && board.GetCount(PassCountCell) >= 2 && board.GetCount(PassedStart + from - ReturnFrom) > 0))
                    yield return BidCell((seat + 2) % Seats);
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
        int seat = SeatOf(player);
        if (StageOf(board) == Stage.Bid)
            return (Unseen(board, seat) ? [BlindNilFrom, LookFrom] : Enumerable.Range(BidFrom, 14)).Where(f => Destinations(board, f, player).Any()).ToList();
        return Enumerable.Range(0, HandSlots).Select(j => HandCell(seat, j)).Where(c => Destinations(board, c, player).Any()).ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        Turn(board, player) ? Destinations(board, from, player).ToList() : [];

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!Turn(board, player)) return [];
        if (StageOf(board) == Stage.Deal)
        {
            string label = board.GetCount(HandNoCell) == 0 ? "🃏 Shuffle and deal" : "🃏 Deal the next hand";
            return [new GameAction(label, DealFrom + _random.Next(Seeds), DealSpot, Primary: true, Cell: DealSpot)];
        }
        int seat = SeatOf(player);
        if (StageOf(board) == Stage.Pass)
            return new[] { ReturnFrom, ReturnFrom + 1 }.Where(f => Destinations(board, f, player).Any())
                .Select(f => new GameAction($"Pass back the {Card.Name(board.GetCount(PassedStart + f - ReturnFrom) - 1)}", f, BidCell((seat + 2) % Seats))).ToList();
        if (StageOf(board) != Stage.Bid) return [];
        if (Unseen(board, seat))
            return new[] { new GameAction("Look at your cards", LookFrom, BidCell(seat), Primary: true), new GameAction("Bid blind nil (200)", BlindNilFrom, BidCell(seat)) }
                .Where(a => Destinations(board, a.From, player).Any()).ToList();
        int suggested = SuggestBid(Hand(board, seat), Bid(board, (seat + 2) % Seats), allowNil: true);
        return Enumerable.Range(0, 14)
            .Select(b => new GameAction(b == 0 ? "Bid nil" : $"Bid {b}", BidFrom + b, BidCell(seat), Primary: b == suggested))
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
        if (from == LookFrom) { SetHand(board, seat, Hand(board, seat)); return; }
        if (StageOf(board) == Stage.Pass) { PassCard(board, seat, from); return; }
        if (IsBid(from) || from == BlindNilFrom)
        {
            bool blind = from == BlindNilFrom;
            if (blind)
            {
                board.SetCount(BlindCell, board.GetCount(BlindCell) | 1 << seat);
                SetHand(board, seat, Hand(board, seat));
            }
            board.MakeMove(BidCell(seat), player, PieceType.Mark);
            board.SetCount(BidCell(seat), blind ? 1 : from - BidFrom + 1);
            int next = (seat + 1) % Seats;
            if (Enumerable.Range(0, Seats).All(s => Bid(board, s) >= 0))
            {
                StartPassOrPlay(board, -1);
                return;
            }
            board.SetCount(TurnCell, next);
            return;
        }
        int card = board.GetCount(from) - 1;
        var hand = Hand(board, seat);
        hand.Remove(card);
        SetHand(board, seat, hand);

        // A finished trick stays on the table until the next card is led.
        if (board.GetCount(TrickCountCell) == Seats)
        {
            for (int s = 0; s < Seats; s++) SetCard(board, TrickCell(s), -1);
            board.SetCount(TrickCountCell, 0);
        }
        var trick = Trick(board);
        if (trick.Count > 0 && SuitOf(card) != SuitOf(trick[0].Card))
            board.SetCount(VoidStart + seat, board.GetCount(VoidStart + seat) | 1 << SuitOf(trick[0].Card));
        if (SuitOf(card) == SpadeSuit) board.SetCount(BrokenCell, 1);
        SetCard(board, TrickCell(seat), card, player);
        int count = trick.Count + 1;
        board.SetCount(TrickCountCell, count);
        if (count < Seats) { board.SetCount(TurnCell, (seat + 1) % Seats); return; }

        int winner = Winning(Trick(board));
        SetPile(board, WonStart + winner, board.GetCount(WonStart + winner) + 1);
        int played = board.GetCount(TricksPlayedCell) + 1;
        board.SetCount(TricksPlayedCell, played);
        board.SetCount(LeaderCell, winner);
        board.SetCount(TurnCell, winner);
        if (played == 13) EndHand(board);
    }

    /// <summary>On to the next blind nil bidder's pass after <paramref name="after"/>, or to the play once there are none.</summary>
    private static void StartPassOrPlay(Board board, int after)
    {
        int bidder = Enumerable.Range(after + 1, Seats - 1 - after).FirstOrDefault(s => BidBlind(board, s), -1);
        board.SetCount(PassCountCell, 0);
        board.SetCount(StageCell, (int)(bidder >= 0 ? Stage.Pass : Stage.Play));
        board.SetCount(TurnCell, bidder >= 0 ? bidder : board.GetCount(LeaderCell));
    }

    /// <summary>
    /// One card of a blind nil's exchange. The bidder's two wait in <see cref="PassedStart"/>; their partner
    /// then passes back any two, from hand or from those, and keeps the rest.
    /// </summary>
    private static void PassCard(Board board, int seat, int from)
    {
        int partner = (seat + 2) % Seats, done = board.GetCount(PassCountCell);
        int card;
        if (IsReturn(from))
        {
            card = board.GetCount(PassedStart + from - ReturnFrom) - 1;
            board.SetCount(PassedStart + from - ReturnFrom, 0);
        }
        else
        {
            card = board.GetCount(from) - 1;
            var hand = Hand(board, seat);
            hand.Remove(card);
            // Room in hand now for a card that was passed over; the bidder's own pass leaves a gap instead.
            SetHand(board, seat, hand);
        }
        board.SetCount(PassCountCell, ++done);
        if (done <= 2)
        {
            board.SetCount(PassedStart + done - 1, card + 1);
            if (done == 2) board.SetCount(TurnCell, partner);
            return;
        }
        SetHand(board, partner, [.. Hand(board, partner), card]);
        if (done < 4) return;
        var kept = Hand(board, seat);
        for (int k = 0; k < 2; k++)
        {
            if (board.GetCount(PassedStart + k) > 0) kept.Add(board.GetCount(PassedStart + k) - 1);
            board.SetCount(PassedStart + k, 0);
        }
        SetHand(board, seat, kept);
        StartPassOrPlay(board, partner);
    }

    /// <summary>
    /// A side's score for a hand and the bags it took, from its bids and each player's tricks;
    /// <paramref name="blindA"/> and <paramref name="blindB"/> mark a nil bid blind, and with <paramref name="ten"/> a
    /// contract of exactly ten is worth 200.
    /// </summary>
    public static (int Points, int Bags) HandScore(int bidA, int bidB, int tricksA, int tricksB, bool blindA = false, bool blindB = false, bool ten = false)
    {
        int points = 0, bags = 0, contract = 0, counted = 0;
        foreach (var (bid, tricks, blind) in new[] { (bidA, tricksA, blindA), (bidB, tricksB, blindB) })
        {
            if (bid == 0) { points += (tricks == 0 ? 100 : -100) * (blind ? 2 : 1); bags += tricks; }
            else { contract += bid; counted += tricks; }
        }
        if (contract > 0)
        {
            int worth = ten && contract == 10 ? 200 : 10 * contract;
            if (counted >= contract) { points += worth + (counted - contract); bags += counted - contract; }
            else points -= worth;
        }
        else bags += counted;
        return (points, bags);
    }

    private static void EndHand(Board board)
    {
        for (int side = 0; side < 2; side++)
        {
            var (points, bags) = HandScore(Bid(board, side), Bid(board, side + 2), TricksOf(board, side), TricksOf(board, side + 2),
                BidBlind(board, side), BidBlind(board, side + 2), TenForTwoHundred(board));
            int total = Bags(board, side) + bags;
            while (total >= 10) { total -= 10; points -= 100; }
            board.SetCount(BagsStart + side, total);
            board.SetCount(ScoreStart + side, Math.Max(0, Score(board, side) + points + Offset));
            board.SetCount(LastStart + side, Math.Max(1, points + Offset));
        }
        board.SetCount(StageCell, (int)Stage.Deal);
        board.SetCount(TurnCell, (board.GetCount(DealerCell) + 1) % Seats);
    }

    // ── Result ──────────────────────────────────────────────────────

    private static bool Over(Board board)
    {
        if (!IsValidBoard(board) || StageOf(board) != Stage.Deal || board.GetCount(HandNoCell) == 0) return false;
        int a = Score(board, 0), b = Score(board, 1);
        bool reached = Math.Max(a, b) >= Target(board) || Math.Min(a, b) <= Floor;
        return reached && a != b;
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
    private static string BidWords(int bid) => bid == 0 ? "nil" : $"{bid}";
    private static string Signed(int n) => n >= 0 ? $"+{n}" : $"−{-n}";

    public static string HandText(Board board)
    {
        if (Last(board, 0) is not int a || Last(board, 1) is not int b) return "";
        return $"Last hand: {SideName(0)} {Signed(a)}, {SideName(1)} {Signed(b)}.";
    }

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (IsDeal(from)) return before.GetCount(HandNoCell) == 0 ? "shuffles and deals" : "deals the next hand";
        if (IsBid(from)) return $"bids {BidWords(from - BidFrom)}";
        if (from == BlindNilFrom) return "bids nil blind";
        if (from == LookFrom) return "looks at their cards";
        if (StageOf(before) == Stage.Pass) return "passes a card to their partner"; // never which: only the two of them know
        if (!IsTrickCell(to)) return null;
        string text = $"plays the {Card.Name(before.GetCount(from) - 1)}";
        if (after.GetCount(TrickCountCell) == Seats)
        {
            text += $"; {Name(after.GetCount(LeaderCell))} takes the trick";
            if (StageOf(after) == Stage.Deal) text += ". " + HandText(after);
        }
        return text;
    }

    public string? DescribePhase(Board board, Player toMove) => DescribePhase(board, toMove, p => Name(SeatOf(p)));

    public string? DescribePhase(Board board, Player toMove, Func<Player, string> name)
    {
        if (!IsValidBoard(board) || Over(board) || ToMove(board) != toMove) return null;
        int seat = SeatOf(toMove), side = SideOf(seat), partner = (seat + 2) % Seats;
        string scores = $"Score: your side {Score(board, side)} ({Counted.Of(Bags(board, side), "bag")}), theirs {Score(board, 1 - side)} ({Counted.Of(Bags(board, 1 - side), "bag")}). ";
        switch (StageOf(board))
        {
            case Stage.Deal:
                return board.GetCount(HandNoCell) == 0 ? "Shuffle the cards and deal thirteen each." : $"{HandText(board)} {scores}Deal the next hand.";
            case Stage.Pass:
                int waiting = board.GetCount(PassCountCell);
                return waiting < 2
                    ? $"You bid nil blind. Pass two cards to {name(PlayerAt(partner))}: pick a card, then their bid. ({2 - waiting} to go.)"
                    : $"{name(PlayerAt(partner))} bid nil blind and passed you {string.Join(" and ", Enumerable.Range(0, 2).Select(k => board.GetCount(PassedStart + k)).Where(c => c > 0).Select(c => Card.Name(c - 1)) is var cards && cards.Any() ? cards : ["two cards"])}. Pass two cards back, from your hand or with the buttons. ({4 - waiting} to go.)";
            case Stage.Bid when Unseen(board, seat):
                return $"{scores}Your side is {BlindNilBehind} or more behind, so you may bid nil before you look at your cards: 200 points if you take no tricks, minus 200 if you take any.";
            case Stage.Bid:
                string partnerBid = Bid(board, partner) >= 0 ? $"{name(PlayerAt(partner))} bid {BidWords(Bid(board, partner))}{(BidBlind(board, partner) ? " blind" : "")}. " : "";
                return $"{scores}{partnerBid}Bid how many tricks you'll take, or nil to take none.{(TenForTwoHundred(board) ? " Bids adding up to exactly 10 are worth 200." : "")} The highlighted bid is a fair guess.";
        }
        string bids = $"Your side bid {SideBidText(board, side)} and has {SideTricks(board, side)}; theirs bid {SideBidText(board, 1 - side)} and has {SideTricks(board, 1 - side)}. ";
        var trick = Trick(board);
        if (trick.Count is 0 or Seats)
            return Broken(board) || Hand(board, seat).All(c => SuitOf(c) == SpadeSuit)
                ? $"{bids}Your lead."
                : $"{bids}Your lead. Spades aren't broken yet, so lead another suit.";
        string led = Card.SuitWords[SuitOf(trick[0].Card)];
        return Hand(board, seat).Any(c => SuitOf(c) == SuitOf(trick[0].Card))
            ? $"{bids}Follow suit: play one of your {led}."
            : $"{bids}You have no {led}: trump with a spade, or throw any card.";
    }

    private static string SideBidText(Board board, int side)
    {
        int a = Bid(board, side), b = Bid(board, side + 2);
        if (a == 0 && b == 0) return "nil and nil";
        if (a == 0 || b == 0) return $"{Math.Max(a, b)} and a nil";
        return $"{a + b}";
    }

    // ── Computer player ─────────────────────────────────────────────
    //
    // It sees only its own hand, the bids, the cards played, and who has shown out of a suit.
    // Bidding counts likely winners: aces, guarded kings and queens, long and high spades, and short side
    // suits it can trump. It bids nil with a hand that holds almost nothing. Easy bids roughly and plays at
    // random. Medium plays by the whist maxims, adjusted to the bids: a nil bidder ducks and throws its
    // high cards; its partner covers; a side that has made its bid stops taking tricks it doesn't need.
    // Hard plays each legal card out against many deals of the unseen cards, everyone playing Medium's way,
    // and keeps the card that does best on the hand's score.

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        int side = SideOf(SeatOf(maximizer));
        return Score(board, side) - Score(board, 1 - side);
    }

    /// <summary>The tricks a hand is likely to take.</summary>
    public static double Estimate(IReadOnlyList<int> hand)
    {
        double tricks = 0;
        int spades = hand.Count(c => SuitOf(c) == SpadeSuit);
        for (int suit = 0; suit < 4; suit++)
        {
            var ranks = hand.Where(c => SuitOf(c) == suit).Select(Rank).OrderByDescending(r => r).ToList();
            int len = ranks.Count;
            if (suit == SpadeSuit)
            {
                tricks += ranks.Count(r => r > 14); // jokers
                if (ranks.Contains(14)) tricks += 1;
                if (ranks.Contains(13)) tricks += len >= 2 ? 0.9 : 0.4;
                if (ranks.Contains(12)) tricks += len >= 3 ? 0.6 : 0.2;
                tricks += Math.Max(0, len - 3) * 0.85; // long spades win late
                continue;
            }
            if (ranks.Contains(14)) tricks += len <= 5 ? 1 : 0.7;
            if (ranks.Contains(13)) tricks += len is >= 2 and <= 5 ? 0.75 : 0.25;
            if (ranks.Contains(12) && len is >= 3 and <= 4) tricks += 0.35;
            // A short side suit lets spades trump in.
            int spare = spades - 3;
            if (len == 0 && spades >= 2) tricks += Math.Min(1.6, 0.8 * Math.Max(1, spare + 1));
            else if (len == 1 && spades >= 3) tricks += 0.5;
        }
        return tricks;
    }

    /// <summary>A bid for a hand: nil for a hand with almost nothing, else its likely tricks (at least 1).</summary>
    public static int SuggestBid(IReadOnlyList<int> hand, int partnerBid, bool allowNil)
    {
        double est = Estimate(hand);
        int highSpades = hand.Count(c => SuitOf(c) == SpadeSuit && Rank(c) >= 11);
        int spades = hand.Count(c => SuitOf(c) == SpadeSuit);
        bool aces = hand.Any(c => Rank(c) == 14);
        if (allowNil && partnerBid != 0 && est < 1.3 && highSpades == 0 && spades <= 3 && !aces) return 0;
        return Math.Clamp((int)Math.Round(est), 1, 13);
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!Turn(board, player)) return null;
        int seat = SeatOf(player);
        if (StageOf(board) == Stage.Deal) return Encode(DealFrom + _random.Next(Seeds), DealSpot);
        if (StageOf(board) == Stage.Bid)
        {
            if (Unseen(board, seat))
            {
                // A blind nil fails more often than not: worth it only when the game is slipping away.
                int them = Score(board, 1 - SideOf(seat)), us = Score(board, SideOf(seat));
                bool desperate = difficulty != Difficulty.Easy && them >= Target(board) - 100 && them - us >= 200 && !BidBlind(board, (seat + 2) % Seats);
                return Encode(desperate ? BlindNilFrom : LookFrom, BidCell(seat));
            }
            var mine = Hand(board, seat);
            int bid = SuggestBid(mine, Bid(board, (seat + 2) % Seats), allowNil: difficulty != Difficulty.Easy);
            if (difficulty == Difficulty.Easy) bid = Math.Clamp(bid + _random.Next(-1, 2), 1, 13);
            return Encode(BidFrom + bid, BidCell(seat));
        }
        if (StageOf(board) == Stage.Pass)
        {
            // The nil bidder sheds what is likeliest to win a trick; their partner gives back what is least likely to.
            var choices = Enumerable.Range(0, HandSlots).Select(j => HandCell(seat, j)).Concat([ReturnFrom, ReturnFrom + 1])
                .Where(f => Destinations(board, f, player).Any())
                .Select(f => (From: f, Card: board.GetCount(IsReturn(f) ? PassedStart + f - ReturnFrom : f) - 1));
            int Danger(int c) => Rank(c) + (SuitOf(c) == SpadeSuit ? 10 : 0);
            var pick = board.GetCount(PassCountCell) < 2 ? choices.MaxBy(c => Danger(c.Card)) : choices.MinBy(c => Danger(c.Card));
            return Encode(pick.From, BidCell((seat + 2) % Seats));
        }
        var hand = Hand(board, seat);
        var legal = Legal(board, seat);
        var trick = Trick(board);
        if (trick.Count == Seats) trick = [];
        var bids = Enumerable.Range(0, Seats).Select(s => Bid(board, s)).ToArray();
        var won = Enumerable.Range(0, Seats).Select(s => TricksOf(board, s)).ToArray();
        int card = difficulty switch
        {
            Difficulty.Easy => legal[_random.Next(legal.Count)],
            Difficulty.Hard when legal.Count > 1 => Simulate(board, seat, legal, bids, won),
            _ => MediumPlay(seat, hand, legal, trick, Played(board), bids, won),
        };
        return Encode(HandCell(seat, hand.IndexOf(card)), TrickCell(seat));
    }

    /// <summary>The cards out of play: those gone in finished tricks, and any not in the pack at all (jokers, or the twos they replace).</summary>
    private static HashSet<int> Played(Board board)
    {
        var held = new HashSet<int>();
        for (int s = 0; s < Seats; s++) foreach (int c in Hand(board, s)) held.Add(c);
        if (board.GetCount(TrickCountCell) < Seats) foreach (var t in Trick(board)) held.Add(t.Card);
        return Enumerable.Range(0, Card.WithJokers).Where(c => !held.Contains(c)).ToHashSet();
    }

    /// <summary>Whether a card is the highest of its suit still out, so it will win unless trumped.</summary>
    private static bool IsTop(int card, List<int> hand, ISet<int> played, IEnumerable<int> table) =>
        Enumerable.Range(Rank(card) + 1, (SuitOf(card) == SpadeSuit ? 16 : 14) - Rank(card)).All(r =>
        {
            int c = r > 14 ? Card.LittleJoker + r - 15 : Card.Of(SuitOf(card), r == 14 ? 1 : r);
            return played.Contains(c) || hand.Contains(c) || table.Contains(c);
        });

    /// <summary>A card that loses the trick if there is one (the highest such, to shed danger), else the lowest.</summary>
    private static int Duck(int seat, List<int> legal, List<(int Seat, int Card)> trick)
    {
        var losers = trick.Count == 0 ? legal : legal.Where(c => Winning([.. trick, (seat, c)]) != seat).ToList();
        if (losers.Count == 0) return legal.OrderBy(c => SuitOf(c) == SpadeSuit ? 1 : 0).ThenBy(Rank).First();
        if (trick.Count == 0) return losers.OrderBy(c => SuitOf(c) == SpadeSuit ? 1 : 0).ThenBy(Rank).First(); // lead low
        return losers.OrderByDescending(c => SuitOf(c) == SuitOf(trick[0].Card) || SuitOf(c) == SpadeSuit ? 0 : 1).ThenByDescending(Rank).First();
    }

    private static int MediumPlay(int seat, List<int> hand, List<int> legal, List<(int Seat, int Card)> trick, ISet<int> played, int[] bids, int[] won)
    {
        if (legal.Count == 1) return legal[0];
        int partner = (seat + 2) % Seats, side = SideOf(seat);
        // Bidding nil: never win a trick if it can be helped.
        if (bids[seat] == 0) return Duck(seat, legal, trick);

        int contract = (bids[seat] > 0 ? bids[seat] : 0) + (bids[partner] > 0 ? bids[partner] : 0);
        int counted = (bids[seat] > 0 ? won[seat] : 0) + (bids[partner] > 0 ? won[partner] : 0);
        bool made = counted >= contract && bids[partner] != 0;
        var table = trick.Select(t => t.Card).ToList();
        if (trick.Count == 0)
        {
            if (made) return Duck(seat, legal, trick);
            // Lead a sure winner outside spades, or with plenty of spades draw them; otherwise low from the longest side suit.
            var winner = legal.Where(c => SuitOf(c) != SpadeSuit && IsTop(c, hand, played, table)).OrderByDescending(Rank).FirstOrDefault(-1);
            if (winner >= 0) return winner;
            if (hand.Count(c => SuitOf(c) == SpadeSuit) >= 5 && legal.Any(c => SuitOf(c) == SpadeSuit)) return legal.Where(c => SuitOf(c) == SpadeSuit).MaxBy(Rank);
            var sideSuits = legal.Where(c => SuitOf(c) != SpadeSuit).ToList();
            if (sideSuits.Count == 0) sideSuits = legal;
            int longest = sideSuits.GroupBy(SuitOf).MaxBy(g => g.Count())!.Key;
            return sideSuits.Where(c => SuitOf(c) == longest).MinBy(Rank);
        }
        int winning = Winning(trick);
        bool partnerWinning = winning == partner;
        // Partner bid nil and is winning: take it from them if possible.
        if (partnerWinning && bids[partner] == 0)
        {
            var over = legal.Where(c => Winning([.. trick, (seat, c)]) == seat).ToList();
            if (over.Count > 0) return over.MinBy(c => (SuitOf(c) == SpadeSuit ? 100 : 0) + Rank(c));
            return legal.MinBy(Rank);
        }
        if (made && !(bids[(seat + 1) % Seats] == 0 || bids[(seat + 3) % Seats] == 0)) return Duck(seat, legal, trick);
        int led = SuitOf(trick[0].Card);
        bool following = legal.All(c => SuitOf(c) == led);
        var beats = legal.Where(c => Winning([.. trick, (seat, c)]) == seat).ToList();
        bool last = trick.Count == Seats - 1;
        if (following)
        {
            if (partnerWinning && (last || IsTop(trick.First(t => t.Seat == winning).Card, hand, played, table))) return legal.MinBy(Rank);
            if (beats.Count == 0) return legal.MinBy(Rank);
            if (trick.Count == 1)
            {
                var top = beats.Where(c => IsTop(c, hand, played, table)).ToList();
                return top.Count > 0 ? top.MinBy(Rank) : legal.MinBy(Rank);
            }
            return last ? beats.MinBy(Rank) : beats.MaxBy(Rank);
        }
        if (!partnerWinning && beats.Count > 0) return beats.MinBy(Rank);
        var discards = legal.Where(c => SuitOf(c) != SpadeSuit).ToList();
        if (discards.Count == 0) discards = legal;
        return discards.OrderBy(c => hand.Count(h => SuitOf(h) == SuitOf(c))).ThenBy(Rank).First();
    }

    private const int Samples = 40;

    /// <summary>What a finished hand is worth to <paramref name="side"/>: its score less the other side's, each bag costing 10.</summary>
    private static int Value(int side, int[] bids, int[] won, int blind, bool ten)
    {
        int Of(int s)
        {
            var (points, bags) = HandScore(bids[s], bids[s + 2], won[s], won[s + 2], (blind >> s & 1) == 1, (blind >> s + 2 & 1) == 1, ten);
            return points - 10 * bags;
        }
        return Of(side) - Of(1 - side);
    }

    private int Simulate(Board board, int seat, List<int> legal, int[] bids, int[] won)
    {
        var mine = Hand(board, seat);
        var played = Played(board);
        var trick = Trick(board);
        if (trick.Count == Seats) trick = [];
        var table = trick.Select(t => t.Card).ToHashSet();
        var unseen = Enumerable.Range(0, Card.WithJokers).Where(c => !played.Contains(c) && !mine.Contains(c) && !table.Contains(c)).ToList();
        var counts = Enumerable.Range(0, Seats).Select(s => Hand(board, s).Count).ToArray();
        var voids = Enumerable.Range(0, Seats).Select(s => board.GetCount(VoidStart + s)).ToArray();
        var score = new double[legal.Count];
        var rng = new Random(_random.Next());
        for (int n = 0; n < Samples; n++)
        {
            var hands = Guess(unseen, counts, voids, seat, rng);
            hands[seat] = [.. mine];
            for (int k = 0; k < legal.Count; k++)
            {
                var sim = new Sim(hands, trick, won, bids, played, Broken(board));
                sim.Play(seat, legal[k]);
                sim.PlayOut();
                score[k] += Value(SideOf(seat), bids, sim.Won, board.GetCount(BlindCell), TenForTwoHundred(board));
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
                    if ((voids[s] >> SuitOf(c) & 1) == 1 && attempt < 20) continue;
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
        private readonly int[] _bids;
        private readonly HashSet<int> _played;
        private bool _broken;
        private int _next;

        public int[] Won { get; }

        public Sim(List<int>[] hands, List<(int Seat, int Card)> trick, int[] won, int[] bids, ISet<int> played, bool broken)
        {
            _hands = hands.Select(h => new List<int>(h)).ToArray();
            _trick = [.. trick];
            Won = [.. won];
            _bids = bids;
            _played = [.. played];
            _broken = broken;
        }

        public void Play(int seat, int card)
        {
            _hands[seat].Remove(card);
            _trick.Add((seat, card));
            if (SuitOf(card) == SpadeSuit) _broken = true;
            _next = (seat + 1) % Seats;
            if (_trick.Count < Seats) return;
            int winner = Winning(_trick);
            Won[winner]++;
            foreach (var t in _trick) _played.Add(t.Card);
            _trick.Clear();
            _next = winner;
        }

        public void PlayOut()
        {
            while (_hands.Any(h => h.Count > 0))
            {
                int seat = _next;
                var legal = Legal(_hands[seat], _trick, _broken);
                if (legal.Count == 0) break;
                Play(seat, MediumPlay(seat, _hands[seat], legal, _trick, _played, _bids, Won));
            }
        }
    }

    private static int Encode(int from, int to) => (from + 1) * 10000 + to;
}
