using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Crazy Eights, the shedding game, for 2 to 4 players:
/// <list type="bullet">
/// <item>X shuffles and deals: 7 cards each for two players, 5 each for three or four. The rest are the
/// stock; its top card is turned up to start the discard pile (an eight goes back into the stock).</item>
/// <item>In turn, each player puts down a card of the same suit or the same rank as the top discard.
/// Eights are wild: one goes on anything, and its player names the suit to follow.</item>
/// <item>A player who can't play draws from the stock until they can. Once the stock is empty, a player who
/// can't play passes (the discards aren't reshuffled, as Pagat gives the rules, so every game ends).</item>
/// <item>The first player to empty their hand wins. If everyone passes in turn, the game is blocked and
/// the lowest hand wins, counting eights 50, court cards 10 and the rest their pips (aces 1); a tie for
/// lowest is a draw.</item>
/// <item>The second variant adds action cards, as Uno and the action-card games of the Eights family do: a two makes the
/// next player draw two and miss a turn, a queen skips them, an ace turns the order round (with two players
/// it skips too), and the eight of spades makes them draw four and miss a turn besides calling a suit.
/// A player who can't play draws one card, and the turn passes if that doesn't fit either.</item>
/// <item>The third variant adds three more habits of that family. A two may be answered with another two, so that the
/// draw grows and passes on. A player about to be left with one card says "last card" first, or draws two. And when the
/// stock runs out, the discards under the top one are shuffled into a new stock, up to <see cref="MostReshuffles"/> times.</item>
/// </list>
/// The shuffle is part of the deal move (a seed), so replays, undo and shared games deal the same cards.
/// <para>
/// Board cells: a 20×20 grid with nothing to look at in grid order. The top row keeps the bookkeeping;
/// the stock's order (<see cref="StockStart"/>, kept secret) and the discards beneath the top card
/// (<see cref="DiscardStart"/>) wait in rows 1–6; row 7 holds the stock pile, the top discard and the
/// called suit; row 8 the four suits to call with an eight; and rows 10–19 each seat's hand,
/// <see cref="HandSlots"/> slots from <see cref="HandStart"/>, kept sorted and packed from the first slot.
/// A card's count is the card (see <see cref="Card"/>) + 1.
/// </para>
/// </summary>
public sealed class CrazyEightsRules : IGameRules, IAiMoveProvider, IGameActions, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.CrazyEights;

    public const int Size = 20;
    public const int TurnCell = 0, DealtCell = 1, PassCell = 2, TurnedCell = 3, OwedCell = 4, DiscardCountCell = 5, LacksStart = 6, SaidCell = 10, ReshuffledCell = 11;
    public const int StockStart = 20, DiscardStart = 80;
    public const int StockCell = 145, DiscardCell = 147, CalledCell = 149, SuitStart = 160;
    public const int HandStart = 200, HandSlots = 50;
    public const int DealFrom = 1000, Seeds = 100_000, PassFrom = 900, SayFrom = 901, MostReshuffles = 10;
    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] Variants = ["Crazy Eights", "Action cards", "Action cards: answer a two, say \"last card\""];

    /// <summary>Whether twos, queens, aces and the eight of spades do something to the next player.</summary>
    public static bool HasActions(Board board) => board.Variant is 1 or 2;

    /// <summary>Whether twos can be answered, "last card" must be said and the discards become a new stock.</summary>
    public static bool HasMore(Board board) => board.Variant == 2;

    /// <summary>How many cards the twos on the table make the player to move draw, unless they answer with another.</summary>
    public static int Owed(Board board) => board.GetCount(OwedCell);

    /// <summary>Whether the player to move is about to be left with one card and hasn't said so.</summary>
    public static bool ShouldSay(Board board, int seat) => HasMore(board) && board.GetCount(SaidCell) == 0 && HandCount(board, seat) == 2 && CanPlay(board, seat);

    /// <summary>What a card does to the next player: how many they draw, whether they miss a turn, and whether the order turns round.</summary>
    public static (int Draws, bool Skips, bool Turns) ActionOf(int card) => Card.Rank(card) switch
    {
        2 => (2, true, false),
        8 when Card.Suit(card) == Spades => (4, true, false),
        12 => (0, true, false),
        1 => (0, false, true),
        _ => (0, false, false)
    };

    private static readonly int Spades = Array.FindIndex(Card.SuitWords, w => w.StartsWith("spade", StringComparison.OrdinalIgnoreCase));
    private static bool Reversed(Board board) => board.GetCount(TurnedCell) == 1;
    /// <summary>The seat so many turns on, the way the game is going round.</summary>
    private static int SeatAfter(int seat, int players, bool reversed, int turns = 1) => ((seat + (reversed ? -turns : turns)) % players + players) % players;

    private readonly Random _random;

    public CrazyEightsRules() : this(new Random()) { }

    public CrazyEightsRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1 && board.Players is >= 2 and <= 4;

    // ── Seats, hands and piles ──────────────────────────────────────

    public static int SeatOf(Player p) => (int)p - 1;
    public static Player PlayerAt(int seat) => (Player)(seat + 1);

    public static int HandCell(int seat, int slot) => HandStart + seat * HandSlots + slot;
    public static bool IsHandCell(int cell) => cell >= HandStart && cell < HandStart + 4 * HandSlots;
    public static int HandSeat(int cell) => (cell - HandStart) / HandSlots;
    public static int SuitCell(int suit) => SuitStart + suit;
    public static bool IsSuitCell(int cell) => cell >= SuitStart && cell < SuitStart + 4;

    /// <summary>Cells whose counts would give the stock's order away.</summary>
    public static bool IsSecret(int cell) => cell >= StockStart && cell < StockStart + Card.Count;

    public static bool Dealt(Board board) => board.GetCount(DealtCell) == 1;
    public static Player ToMove(Board board) => PlayerAt(board.GetCount(TurnCell));
    public static int StockLeft(Board board) => board.GetCount(StockCell);
    private static int DiscardsBelow(Board board) => board.GetCount(DiscardCountCell);

    private static int HandSize(int players) => players == 2 ? 7 : 5;

    public static List<int> Hand(Board board, int seat)
    {
        var cards = new List<int>();
        for (int j = 0; j < HandSlots && board.GetCount(HandCell(seat, j)) > 0; j++) cards.Add(board.GetCount(HandCell(seat, j)) - 1);
        return cards;
    }

    public static int HandCount(Board board, int seat) => Hand(board, seat).Count;

    /// <summary>The order a hand is kept in: by suit, then rank, eights last.</summary>
    private static int SortKey(int card) => Card.Rank(card) == 8 ? 1000 + Card.Suit(card) : Card.Suit(card) * 20 + Card.Rank(card);

    private static void SetHand(Board board, int seat, IEnumerable<int> cards)
    {
        var sorted = cards.OrderBy(SortKey).ToList();
        for (int j = 0; j < HandSlots; j++)
        {
            int cell = HandCell(seat, j);
            board.UndoMove(cell);
            board.SetCount(cell, 0);
            if (j < sorted.Count)
            {
                board.MakeMove(cell, PlayerAt(seat), PieceType.Pawn);
                board.SetCount(cell, sorted[j] + 1);
            }
        }
    }

    private static void SetStock(Board board, IReadOnlyList<int> cards)
    {
        for (int i = 0; i < Card.Count; i++) board.SetCount(StockStart + i, i < cards.Count ? cards[i] + 1 : 0);
        board.UndoMove(StockCell);
        board.SetCount(StockCell, cards.Count);
        if (cards.Count > 0) board.MakeMove(StockCell, Player.None, PieceType.Pawn); // the face-down pile
        board.SetCount(StockCell, cards.Count);
    }

    private static List<int> Stock(Board board) => Enumerable.Range(0, StockLeft(board)).Select(i => board.GetCount(StockStart + i) - 1).ToList();

    public static int TopCard(Board board) => board.GetCount(DiscardCell) - 1;

    private static void Discard(Board board, int card)
    {
        int top = TopCard(board);
        if (top >= 0)
        {
            int n = DiscardsBelow(board);
            board.SetCount(DiscardStart + n, top + 1);
            board.SetCount(DiscardCountCell, n + 1);
        }
        board.UndoMove(DiscardCell);
        board.MakeMove(DiscardCell, Player.None, PieceType.Pawn);
        board.SetCount(DiscardCell, card + 1);
    }

    /// <summary>The suit to follow: the one called with an eight, or the top discard's.</summary>
    public static int SuitToFollow(Board board) => board.GetCount(CalledCell) is var called and > 0 ? called - 1 : Card.Suit(TopCard(board));

    private static void Call(Board board, int suit)
    {
        board.UndoMove(CalledCell);
        board.SetCount(CalledCell, 0);
        if (suit < 0) return;
        board.MakeMove(CalledCell, Player.None, PieceType.Mark);
        board.SetCount(CalledCell, suit + 1);
    }

    // ── Setting up ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        // Not yet dealt: the pack waits face down, X to shuffle.
        SetStock(board, Enumerable.Range(0, Card.Count).ToList());
    }

    private static int[] Shuffled(IEnumerable<int> cards, int seed)
    {
        var a = cards.ToArray();
        var rng = new Random(seed);
        for (int i = a.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (a[i], a[j]) = (a[j], a[i]);
        }
        return a;
    }

    private static void Deal(Board board, int seed)
    {
        var pack = Shuffled(Enumerable.Range(0, Card.Count), seed).ToList();
        int players = board.Players, size = HandSize(players);
        for (int seat = 0; seat < players; seat++) SetHand(board, seat, pack.Skip(seat * size).Take(size));
        var stock = pack.Skip(players * size).ToList(); // the last is the top
        // Turn up the starter; an eight goes back into the middle of the stock.
        while (Card.Rank(stock[^1]) == 8)
        {
            int eight = stock[^1];
            stock.RemoveAt(stock.Count - 1);
            stock.Insert(stock.Count / 2, eight);
        }
        int starter = stock[^1];
        stock.RemoveAt(stock.Count - 1);
        SetStock(board, stock);
        Discard(board, starter);
        board.SetCount(DealtCell, 1);
        board.SetCount(TurnCell, 0);
        board.SetCount(TurnedCell, 0);
        foreach (int cell in new[] { OwedCell, SaidCell, ReshuffledCell }) board.SetCount(cell, 0);
    }

    /// <summary>
    /// Shuffles the discards under the top one into a new stock once the old one is gone. The order comes from all the
    /// cards as they lie, hands included, so it is the same in a replay and nobody at the table can work it out.
    /// </summary>
    private static void Refill(Board board)
    {
        int below = DiscardsBelow(board);
        if (!HasMore(board) || StockLeft(board) > 0 || below == 0 || board.GetCount(ReshuffledCell) >= MostReshuffles) return;
        int seed = 17;
        for (int i = DiscardStart; i < HandStart + board.Players * HandSlots; i++) seed = unchecked(seed * 31 + board.GetCount(i));
        var cards = Enumerable.Range(0, below).Select(i => board.GetCount(DiscardStart + i) - 1).ToList();
        for (int i = 0; i < below; i++) board.SetCount(DiscardStart + i, 0);
        board.SetCount(DiscardCountCell, 0);
        SetStock(board, Shuffled(cards, seed));
        board.SetCount(ReshuffledCell, board.GetCount(ReshuffledCell) + 1);
    }

    /// <summary>Gives a seat so many cards from the stock, or as many as there are.</summary>
    private static void Take(Board board, int seat, int cards)
    {
        for (; cards > 0; cards--)
        {
            Refill(board);
            var stock = Stock(board);
            if (stock.Count == 0) break;
            SetHand(board, seat, Hand(board, seat).Append(stock[^1]));
            SetStock(board, stock.Take(stock.Count - 1).ToList());
            board.SetCount(LacksStart + seat, 0); // they may hold anything now
        }
        Refill(board);
    }

    /// <summary>
    /// Lays out a dealt game as given (for tests and tutorials): each seat's hand, the top discard, the cards
    /// beneath it, and the stock (its last card on top).
    /// </summary>
    public static void Arrange(Board board, IReadOnlyList<IReadOnlyList<int>> hands, int top, IReadOnlyList<int> stock, IReadOnlyList<int>? below = null, int turn = 0)
    {
        for (int seat = 0; seat < 4; seat++) SetHand(board, seat, seat < hands.Count ? hands[seat] : []);
        SetStock(board, stock);
        board.UndoMove(DiscardCell);
        board.SetCount(DiscardCell, 0);
        board.SetCount(DiscardCountCell, 0);
        foreach (int card in below ?? []) Discard(board, card);
        Discard(board, top);
        Call(board, -1);
        board.SetCount(DealtCell, 1);
        board.SetCount(TurnCell, turn);
        board.SetCount(PassCell, 0);
    }

    // ── Moves ───────────────────────────────────────────────────────

    public static bool Fits(Board board, int card) => Owed(board) > 0 ? Card.Rank(card) == 2 :
        Card.Rank(card) == 8 || Card.Suit(card) == SuitToFollow(board) || Card.Rank(card) == Card.Rank(TopCard(board));

    private static bool CanPlay(Board board, int seat) => Hand(board, seat).Any(c => Fits(board, c));

    private static bool CanDraw(Board board) => StockLeft(board) > 0;

    private static IEnumerable<int> Destinations(Board board, int from, Player player)
    {
        int seat = SeatOf(player);
        if (!Dealt(board))
        {
            if (from >= DealFrom && from < DealFrom + Seeds && seat == 0) yield return StockCell;
            yield break;
        }
        if (IsHandCell(from) && HandSeat(from) == seat && board.GetCount(from) > 0)
        {
            int card = board.GetCount(from) - 1;
            if (!Fits(board, card)) yield break;
            if (Card.Rank(card) == 8) { for (int s = 0; s < 4; s++) yield return SuitCell(s); }
            else yield return DiscardCell;
            yield break;
        }
        bool canPlay = CanPlay(board, seat);
        if ((!canPlay || Owed(board) > 0) && from == StockCell && CanDraw(board)) yield return HandCell(seat, HandCount(board, seat));
        if (from == SayFrom && ShouldSay(board, seat)) yield return SaidCell;
        if (!canPlay && from == PassFrom && !CanDraw(board)) yield return PassCell;
    }

    private static IEnumerable<int> Sources(Board board, Player player)
    {
        int seat = SeatOf(player);
        if (!Dealt(board)) yield break; // dealing is an action
        for (int j = 0; j < HandSlots; j++)
        {
            int cell = HandCell(seat, j);
            if (board.GetCount(cell) == 0) break;
            if (Destinations(board, cell, player).Any()) yield return cell;
        }
        if (Destinations(board, StockCell, player).Any()) yield return StockCell;
    }

    private static bool Turn(Board board, Player player) =>
        IsValidBoard(board) && player != Player.None && SeatOf(player) < board.Players && ToMove(board) == player && !Over(board);

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!Turn(board, player)) return [];
        if (!Dealt(board)) return [DealFrom];
        var moves = Sources(board, player).ToList();
        if (moves.Count == 0 && Destinations(board, PassFrom, player).Any()) moves.Add(PassFrom);
        return moves;
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        Turn(board, player) ? Destinations(board, from, player).ToList() : [];

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!Turn(board, player)) return [];
        if (!Dealt(board)) return [new GameAction("🃏 Shuffle and deal", DealFrom + _random.Next(Seeds), StockCell, Primary: true, Cell: StockCell)];
        if (ShouldSay(board, SeatOf(player))) return [new GameAction("Say \"last card\"", SayFrom, SaidCell)];
        if (Destinations(board, StockCell, player).FirstOrDefault(-1) is var slot and >= 0)
            return [new GameAction(Owed(board) is var owed and > 0 ? $"Draw {Counted.Of(owed, "card")}" : "Draw a card", StockCell, slot, Primary: true, Cell: StockCell)];
        if (Destinations(board, PassFrom, player).Any()) return [new GameAction("Pass", PassFrom, PassCell, Primary: true)];
        return [];
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        Apply(board, from, to, player);
    }

    private static void Apply(Board board, int from, int to, Player player)
    {
        int seat = SeatOf(player), players = board.Players;
        if (from >= DealFrom)
        {
            Deal(board, from - DealFrom);
            return;
        }
        if (from == SayFrom)
        {
            board.SetCount(SaidCell, 1);
            return;
        }
        if (from == StockCell && Owed(board) is var owed and > 0)
        {
            Take(board, seat, owed);
            board.SetCount(OwedCell, 0);
            board.SetCount(PassCell, 0);
            board.SetCount(TurnCell, SeatAfter(seat, players, Reversed(board)));
            return;
        }
        if (from == StockCell)
        {
            var stock = Stock(board);
            int card = stock[^1];
            stock.RemoveAt(stock.Count - 1);
            SetStock(board, stock);
            var hand = Hand(board, seat);
            hand.Add(card);
            SetHand(board, seat, hand);
            // Drawing shows they held nothing of this suit (and no eight).
            board.SetCount(LacksStart + seat, board.GetCount(LacksStart + seat) | (1 << SuitToFollow(board)));
            board.SetCount(PassCell, 0);
            Refill(board);
            // The same player goes on, drawing until they can play; with action cards, one card is all they get.
            if (HasActions(board) && !CanPlay(board, seat)) board.SetCount(TurnCell, SeatAfter(seat, players, Reversed(board)));
            return;
        }
        if (from == PassFrom)
        {
            board.SetCount(PassCell, board.GetCount(PassCell) + 1);
            board.SetCount(OwedCell, 0);
            board.SetCount(TurnCell, SeatAfter(seat, players, Reversed(board)));
            return;
        }

        // Playing a card from the hand onto the discards.
        int played = board.GetCount(from) - 1;
        var rest = Hand(board, seat);
        rest.Remove(played);
        SetHand(board, seat, rest);
        Discard(board, played);
        board.SetCount(LacksStart + seat, board.GetCount(LacksStart + seat) & ~(1 << Card.Suit(played)));
        Call(board, IsSuitCell(to) ? to - SuitStart : -1);
        board.SetCount(PassCell, 0);
        bool turned = Reversed(board);
        var (draws, skips, turns) = HasActions(board) ? ActionOf(played) : default;
        if (turns)
        {
            turned = !turned;
            board.SetCount(TurnedCell, turned ? 1 : 0);
            skips = players == 2;
        }
        int next = SeatAfter(seat, players, turned);
        if (HasMore(board))
        {
            if (rest.Count == 1 && board.GetCount(SaidCell) == 0) Take(board, seat, 2); // forgot to say "last card"
            board.SetCount(SaidCell, 0);
            if (Card.Rank(played) == 2 && rest.Count > 0)
            {
                // The next player may answer with a two, so they draw nothing yet and have their turn.
                board.SetCount(OwedCell, Owed(board) + draws);
                (draws, skips) = (0, false);
            }
        }
        if (draws > 0 && rest.Count > 0) Take(board, next, draws);
        Refill(board);
        board.SetCount(TurnCell, SeatAfter(seat, players, turned, skips ? 2 : 1));
    }

    // ── Result ──────────────────────────────────────────────────────

    private static bool Over(Board board) => Result(board) != GameResult.InProgress;

    public GameResult CheckResult(Board board, Player playerToMove = Player.None) => IsValidBoard(board) ? Result(board) : GameResult.InProgress;

    /// <summary>A card's penalty in a blocked game: eights 50, court cards 10, the rest their pips.</summary>
    public static int Penalty(int card) => Card.Rank(card) switch { 8 => 50, >= 11 => 10, var r => r };

    public static int PenaltyInHand(Board board, int seat) => Hand(board, seat).Sum(Penalty);

    /// <summary>Whether everyone has passed in turn: nobody can play and nothing is left to draw.</summary>
    public static bool Blocked(Board board) => Dealt(board) && board.GetCount(PassCell) >= board.Players;

    private static GameResult Result(Board board)
    {
        if (!Dealt(board)) return GameResult.InProgress;
        for (int seat = 0; seat < board.Players; seat++)
            if (HandCount(board, seat) == 0) return PlayerAt(seat).WinFor();
        if (!Blocked(board)) return GameResult.InProgress;
        var totals = Enumerable.Range(0, board.Players).Select(s => PenaltyInHand(board, s)).ToList();
        int low = totals.Min();
        var lowest = Enumerable.Range(0, board.Players).Where(s => totals[s] == low).ToList();
        return lowest.Count == 1 ? PlayerAt(lowest[0]).WinFor() : GameResult.Draw;
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Notation and prompts ────────────────────────────────────────

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (from >= DealFrom) return "shuffles and deals";
        if (from == SayFrom) return "says \"last card\"";
        if (from == StockCell) return Owed(before) > 0 ? $"draws {HandCount(after, SeatOf(mover)) - HandCount(before, SeatOf(mover))}" : "draws";
        if (from == PassFrom) return "passes";
        if (!IsHandCell(from)) return null;
        string card = Card.Name(before.GetCount(from) - 1);
        string did = !HasActions(before) || HandCount(after, SeatOf(mover)) == 0 ? "" : ActionOf(before.GetCount(from) - 1) switch
        {
            (var n and > 0, _, _) => $", next player draws {n}",
            (_, true, _) => ", next player misses a turn",
            (_, _, true) => before.Players == 2 ? ", plays again" : ", the other way round",
            _ => ""
        };
        if (HasMore(before))
        {
            if (Owed(after) is var owed and > 0) did = $", next player answers it or draws {owed}";
            if (HandCount(before, SeatOf(mover)) == 2 && before.GetCount(SaidCell) == 0) did += "; forgot to say \"last card\" and draws two";
        }
        return (IsSuitCell(to) ? $"{card}, calls {Card.SuitWords[to - SuitStart]}" : card) + did;
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || Over(board) || ToMove(board) != toMove) return null;
        if (!Dealt(board)) return "Shuffle the cards and deal them out.";
        int top = TopCard(board), suit = SuitToFollow(board);
        string on = board.GetCount(CalledCell) > 0
            ? $"{Card.Name(top)} called {Card.SuitWords[suit]}: play a {Card.SuitWords[suit][..^1]} or an eight."
            : $"On the {Card.Words(top)}: play a {Card.SuitWords[suit][..^1]}, a {RankWord(top)}, or an eight.";
        int seat = SeatOf(toMove);
        if (Owed(board) is var owed and > 0)
            return !CanPlay(board, seat) ? CanDraw(board) ? $"You have no two to answer with: draw {owed} and miss your turn." : "You have no two, and there's nothing to draw: pass."
                : $"Answer with a two of yours, and the next player faces {owed + 2}. Or keep it and draw {owed}.";
        if (CanPlay(board, seat)) return $"{on} An eight goes on anything: then pick the suit to call.";
        return CanDraw(board) ? $"{on} You can't: draw {(HasActions(board) ? "a card" : "from the stock")}." : $"{on} You can't, and there's nothing to draw: pass.";
    }

    private static string RankWord(int card) => Card.Words(card).Split(' ')[0];

    // ── Computer player ─────────────────────────────────────────────
    //
    // It sees only what a player at the table would: its own hand, the discards, how many cards the
    // others hold, and the suits a player has been seen to lack (they drew rather than follow it).
    // Easy plays any card that fits; Medium keeps its eights back and follows its longest suit; Hard tries
    // each card it could play against many guesses at the hidden cards, playing each guess out Medium's way,
    // and keeps the card that wins most often.

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        int me = SeatOf(maximizer);
        int others = Enumerable.Range(0, board.Players).Where(s => s != me).Select(s => HandCount(board, s)).DefaultIfEmpty(0).Min();
        return (others - HandCount(board, me)) * 10;
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!Turn(board, player)) return null;
        if (!Dealt(board)) return Encode(DealFrom + _random.Next(Seeds), StockCell);
        int seat = SeatOf(player);
        var plays = Sources(board, player).Where(IsHandCell)
            .SelectMany(from => Destinations(board, from, player).Select(to => (From: from, To: to))).ToList();
        if (plays.Count == 0)
        {
            if (Destinations(board, StockCell, player).FirstOrDefault(-1) is var slot and >= 0) return Encode(StockCell, slot);
            return Encode(PassFrom, PassCell);
        }
        // Easy forgets to say it now and then.
        if (ShouldSay(board, seat) && (difficulty != Difficulty.Easy || _random.Next(3) > 0)) return Encode(SayFrom, SaidCell);
        if (difficulty == Difficulty.Easy)
        {
            var (f, _) = plays[_random.Next(plays.Count)];
            var options = plays.Where(p => p.From == f).ToList();
            return Encode(options[_random.Next(options.Count)]);
        }
        if (difficulty == Difficulty.Hard && plays.Count > 1) return Encode(Simulate(board, seat, plays));
        var scored = plays.Select(m => (Move: m, Score: Score(board, seat, m.From, m.To))).ToList();
        int best = scored.Max(s => s.Score);
        var pool = scored.Where(s => s.Score == best).ToList();
        return Encode(pool[_random.Next(pool.Count)].Move);
    }

    private static int Score(Board board, int seat, int from, int to)
    {
        int card = board.GetCount(from) - 1;
        var hand = Hand(board, seat);
        hand.Remove(card);
        return Medium(hand, card, IsSuitCell(to) ? to - SuitStart : Card.Suit(card));
    }

    /// <summary>Medium's liking for a play: going out, then keeping cards that follow on, and eights in reserve.</summary>
    private static int Medium(List<int> rest, int card, int suitAfter)
    {
        if (rest.Count == 0) return 100_000;
        int follow = rest.Count(c => Card.Suit(c) == suitAfter || Card.Rank(c) == Card.Rank(card) || Card.Rank(c) == 8);
        return follow * 10 - (Card.Rank(card) == 8 ? 40 : 0);
    }

    /// <summary>The suit an eight should call: the one this hand holds most of (eights aside).</summary>
    private static int BestSuit(List<int> rest)
    {
        var counts = new int[4];
        foreach (int c in rest) if (Card.Rank(c) != 8) counts[Card.Suit(c)]++;
        return Array.IndexOf(counts, counts.Max());
    }

    private const int Samples = 200;

    /// <summary>Hard: each play tried against <see cref="Samples"/> guesses at the hidden cards, played out.</summary>
    private (int From, int To) Simulate(Board board, int seat, List<(int From, int To)> plays)
    {
        int players = board.Players;
        var mine = Hand(board, seat);
        var seen = new HashSet<int>(mine) { TopCard(board) };
        for (int i = 0; i < DiscardsBelow(board); i++) seen.Add(board.GetCount(DiscardStart + i) - 1);
        var unseen = Enumerable.Range(0, Card.Count).Where(c => !seen.Contains(c)).ToList();
        var counts = Enumerable.Range(0, players).Select(s => HandCount(board, s)).ToArray();
        var lacks = Enumerable.Range(0, players).Select(s => board.GetCount(LacksStart + s)).ToArray();
        // An eight played: only the calls worth trying (the best suit for what's left, and the others for variety).
        var wins = new int[plays.Count];
        var rng = new Random(_random.Next());
        for (int n = 0; n < Samples; n++)
        {
            var guess = Guess(unseen, counts, lacks, seat, rng);
            for (int k = 0; k < plays.Count; k++)
            {
                var sim = new Sim(players, guess.Hands, guess.Stock, TopCard(board), SuitToFollow(board), seat, HasActions(board), Reversed(board), HasMore(board) ? Enumerable.Range(0, DiscardsBelow(board)).Select(i => board.GetCount(DiscardStart + i) - 1).ToList() : null, Owed(board));
                sim.Hands[seat] = [.. mine];
                sim.Play(seat, board.GetCount(plays[k].From) - 1, IsSuitCell(plays[k].To) ? plays[k].To - SuitStart : -1);
                if (sim.PlayOut(rng) == seat) wins[k]++;
            }
        }
        int best = wins.Max();
        var pool = Enumerable.Range(0, plays.Count).Where(k => wins[k] == best).ToList();
        // Among equals, Medium's taste.
        return plays[pool.OrderByDescending(k => Score(board, seat, plays[k].From, plays[k].To)).First()];
    }

    /// <summary>A guess at the hidden cards: the others' hands (keeping off suits they're known to lack) and the stock.</summary>
    private static (List<int>[] Hands, List<int> Stock) Guess(List<int> unseen, int[] counts, int[] lacks, int me, Random rng)
    {
        var pool = unseen.OrderBy(_ => rng.Next()).ToList();
        var hands = new List<int>[counts.Length];
        for (int s = 0; s < counts.Length; s++)
        {
            hands[s] = [];
            if (s == me) continue;
            // Cards they could hold first; a lacked suit only if nothing else is left.
            foreach (int c in pool.ToList())
            {
                if (hands[s].Count == counts[s]) break;
                if (((lacks[s] >> Card.Suit(c)) & 1) == 1 && Card.Rank(c) != 8) continue;
                hands[s].Add(c); pool.Remove(c);
            }
            while (hands[s].Count < counts[s] && pool.Count > 0) { hands[s].Add(pool[^1]); pool.RemoveAt(pool.Count - 1); }
        }
        return (hands, pool);
    }

    /// <summary>A quick copy of a game for playing out: hands, stock, top card and suit to follow.</summary>
    private sealed class Sim(int players, List<int>[] hands, List<int> stock, int top, int suit, int turn, bool actions, bool reversed, List<int>? below, int owed)
    {
        public readonly List<int>[] Hands = hands.Select(h => new List<int>(h)).ToArray();
        private readonly List<int> _stock = [.. stock];
        private int _top = top, _suit = suit, _turn = turn, _passes;
        private bool _reversed = reversed;
        private readonly List<int>? _below = below is null ? null : [.. below]; // the discards that can come back, if they can
        private int _owed = owed;

        private bool Fits(int c) => _owed > 0 ? Card.Rank(c) == 2 : Card.Rank(c) == 8 || Card.Suit(c) == _suit || Card.Rank(c) == Card.Rank(_top);

        public void Play(int seat, int card, int call)
        {
            Hands[seat].Remove(card);
            _below?.Add(_top);
            _top = card;
            _suit = Card.Rank(card) == 8 ? (call >= 0 ? call : BestSuit(Hands[seat])) : Card.Suit(card);
            _passes = 0;
            var (draws, skips, turns) = actions ? ActionOf(card) : default;
            if (turns) { _reversed = !_reversed; skips = players == 2; }
            if (_below is not null && Card.Rank(card) == 2 && Hands[seat].Count > 0) { _owed += draws; (draws, skips) = (0, false); }
            Draw(Hands[SeatAfter(seat, players, _reversed)], draws);
            _turn = SeatAfter(seat, players, _reversed, skips ? 2 : 1);
        }

        private void Draw(List<int> hand, int cards)
        {
            for (; cards > 0; cards--)
            {
                if (_stock.Count == 0 && _below is { Count: > 0 })
                {
                    // They went down in no order anyone keeps track of: turning them over will do for a guess.
                    _stock.AddRange(_below);
                    _below.Clear();
                }
                if (_stock.Count == 0) return;
                hand.Add(_stock[^1]);
                _stock.RemoveAt(_stock.Count - 1);
            }
        }

        /// <summary>Plays on, every seat Medium's way, and returns the winner's seat (-1 for a draw).</summary>
        public int PlayOut(Random rng)
        {
            for (int moves = 0; moves < 400; moves++)
            {
                for (int s = 0; s < players; s++) if (Hands[s].Count == 0) return s;
                if (_passes >= players) break;
                var hand = Hands[_turn];
                var fits = hand.Where(Fits).ToList();
                if (fits.Count == 0)
                {
                    if (_owed > 0)
                    {
                        Draw(hand, _owed);
                        (_owed, _passes, _turn) = (0, 0, SeatAfter(_turn, players, _reversed));
                        continue;
                    }
                    if (_stock.Count == 0 && _below is not { Count: > 0 }) { _passes++; _turn = SeatAfter(_turn, players, _reversed); continue; }
                    Draw(hand, 1);
                    int drawn = hand[^1];
                    _passes = 0;
                    if (actions && !Fits(drawn)) _turn = SeatAfter(_turn, players, _reversed);
                    continue;
                }
                int best = int.MinValue, pick = fits[0];
                foreach (int c in fits)
                {
                    var rest = hand.Where(x => x != c).ToList();
                    int score = Medium(rest, c, Card.Rank(c) == 8 ? BestSuit(rest) : Card.Suit(c)) + rng.Next(3);
                    if (score > best) { best = score; pick = c; }
                }
                Play(_turn, pick, -1);
            }
            var totals = Hands.Select(h => h.Sum(Penalty)).ToList();
            int low = totals.Min();
            return totals.Count(t => t == low) == 1 ? totals.IndexOf(low) : -1;
        }
    }

    private static int Encode((int From, int To) m) => Encode(m.From, m.To);
    private static int Encode(int from, int to) => (from + 1) * 10000 + to;
}
