using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Gin Rummy, one hand of it, for two players, as Pagat gives the rules:
/// <list type="bullet">
/// <item>X shuffles and deals ten cards each; the next card is turned up to start the discard pile.</item>
/// <item>O, the non-dealer, may take that upcard or pass; then X may. If both pass, O draws from the stock.</item>
/// <item>After that each turn is: draw the top card of the stock or of the discard pile, then discard one
/// (not the card just taken from the discard pile).</item>
/// <item>Melds are sets of three or four cards of a rank, and runs of three or more in a suit (aces low).
/// Cards in no meld are deadwood: aces 1, court cards 10, the rest their pips.</item>
/// <item>A player whose deadwood after discarding is 10 or less may knock (discard onto the knock spot).
/// With no deadwood at all it's gin.</item>
/// <item>The defender then lays off what deadwood they can on the knocker's melds (not after gin; the app
/// does this for them). The knocker scores the difference in deadwood; if the defender's is no more than
/// the knocker's, it's an undercut, and the defender scores the difference plus 25. Gin scores 25 plus the
/// defender's deadwood. Whoever scores wins the hand.</item>
/// <item>If only two cards are left in the stock and the player who drew discards without knocking, the
/// hand is void: a draw.</item>
/// </list>
/// The shuffle is part of the deal move (a seed), so replays, undo and shared games deal the same cards.
/// <para>
/// Board cells: a 20×20 grid with nothing to look at in grid order. The top row keeps the bookkeeping;
/// the stock's order (<see cref="StockStart"/>, secret) and the discards under the top card
/// (<see cref="DiscardStart"/>) wait in rows 1–6; row 7 holds the stock pile, the top discard and the knock
/// spot; rows 10–11 each seat's hand, <see cref="HandSlots"/> slots from <see cref="HandStart"/>, kept
/// with its melds first; and rows 15–17 (<see cref="KnownStart"/>) which seat, if any, is known to hold
/// each card, having taken it from the discards. A card's count is the card (see <see cref="Card"/>) + 1.
/// </para>
/// </summary>
public sealed class GinRummyRules : IGameRules, IAiMoveProvider, IGameActions, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.GinRummy;

    public const int Size = 20;
    public const int TurnCell = 0, DealtCell = 1, PassCell = 2, SeedCell = 3, PhaseCell = 4, TakenCell = 5, DiscardCountCell = 6,
        OutcomeCell = 7, PointsCell = 8, KnockerDeadwoodCell = 9, DefenderDeadwoodCell = 10, KnockerCell = 11;
    public const int StockStart = 20, DiscardStart = 80;
    public const int StockCell = 145, DiscardCell = 147, KnockCell = 149;
    public const int HandStart = 200, HandSlots = 11, KnownStart = 300;
    public const int DealFrom = 1000, Seeds = 100_000, PassFrom = 900;
    public const int KnockLimit = 10, GinBonus = 25, UndercutBonus = 25;

    /// <summary>What a player does next: take the upcard or pass, draw, draw from the stock only, or discard.</summary>
    public enum Phase { Draw = 0, Discard = 1, Upcard = 2, StockOnly = 3 }

    /// <summary>How a hand ended.</summary>
    public enum Outcome { None = 0, Knock = 1, Gin = 2, Undercut = 3, Void = 4 }

    private readonly Random _random;

    public GinRummyRules() : this(new Random()) { }

    public GinRummyRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    // ── Seats, hands and piles ──────────────────────────────────────

    public static int SeatOf(Player p) => (int)p - 1;
    public static Player PlayerAt(int seat) => (Player)(seat + 1);

    public static int HandCell(int seat, int slot) => HandStart + seat * HandSlots + slot;
    public static bool IsHandCell(int cell) => cell >= HandStart && cell < HandStart + 2 * HandSlots;
    public static int HandSeat(int cell) => (cell - HandStart) / HandSlots;

    /// <summary>Cells whose counts would give the stock's order away.</summary>
    public static bool IsSecret(int cell) => cell >= StockStart && cell < StockStart + Card.Count;

    public static bool Dealt(Board board) => board.GetCount(DealtCell) == 1;
    public static Player ToMove(Board board) => PlayerAt(board.GetCount(TurnCell));
    public static Phase PhaseOf(Board board) => (Phase)board.GetCount(PhaseCell);
    public static int StockLeft(Board board) => board.GetCount(StockCell);
    public static Outcome OutcomeOf(Board board) => (Outcome)board.GetCount(OutcomeCell);
    private static int DiscardsBelow(Board board) => board.GetCount(DiscardCountCell);

    public static List<int> Hand(Board board, int seat)
    {
        var cards = new List<int>();
        for (int j = 0; j < HandSlots && board.GetCount(HandCell(seat, j)) > 0; j++) cards.Add(board.GetCount(HandCell(seat, j)) - 1);
        return cards;
    }

    /// <summary>A hand laid out melds first (each in order), then the deadwood by rank.</summary>
    public static List<int> Arranged(IReadOnlyList<int> cards)
    {
        var (melds, deadwood, _) = Best(cards);
        return melds.SelectMany(m => m.OrderBy(c => Card.Rank(c)).ThenBy(Card.Suit)).Concat(deadwood.OrderBy(c => Card.Rank(c)).ThenBy(Card.Suit)).ToList();
    }

    private static void SetHand(Board board, int seat, IReadOnlyList<int> cards)
    {
        var sorted = Arranged(cards);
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
        if (cards.Count > 0) board.MakeMove(StockCell, Player.None, PieceType.Pawn);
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
        board.SetCount(DiscardCell, 0);
        if (card < 0) return;
        board.MakeMove(DiscardCell, Player.None, PieceType.Pawn);
        board.SetCount(DiscardCell, card + 1);
    }

    /// <summary>Takes the top discard off the pile, bringing up the one beneath.</summary>
    private static int TakeDiscard(Board board)
    {
        int card = TopCard(board);
        int n = DiscardsBelow(board);
        board.UndoMove(DiscardCell);
        board.SetCount(DiscardCell, 0);
        if (n > 0)
        {
            int under = board.GetCount(DiscardStart + n - 1) - 1;
            board.SetCount(DiscardStart + n - 1, 0);
            board.SetCount(DiscardCountCell, n - 1);
            board.MakeMove(DiscardCell, Player.None, PieceType.Pawn);
            board.SetCount(DiscardCell, under + 1);
        }
        return card;
    }

    // ── Melds and deadwood ──────────────────────────────────────────

    /// <summary>A card's deadwood: aces 1, court cards 10, the rest their pips.</summary>
    public static int Value(int card) => Math.Min(Card.Rank(card), 10);

    /// <summary>Every meld in these cards: sets of three or four of a rank, runs of three or more in a suit.</summary>
    public static List<List<int>> Melds(IReadOnlyList<int> cards)
    {
        var melds = new List<List<int>>();
        foreach (var rank in cards.GroupBy(c => Card.Rank(c)).Where(g => g.Count() >= 3))
        {
            var set = rank.ToList();
            melds.Add(set);
            if (set.Count == 4) for (int skip = 0; skip < 4; skip++) melds.Add(set.Where((_, i) => i != skip).ToList());
        }
        foreach (var suit in cards.GroupBy(Card.Suit))
        {
            var ranks = suit.Select(c => Card.Rank(c)).ToHashSet();
            for (int lo = 1; lo <= 11; lo++)
                for (int hi = lo + 2; hi <= 13 && Enumerable.Range(lo, hi - lo + 1).All(ranks.Contains); hi++)
                    melds.Add(Enumerable.Range(lo, hi - lo + 1).Select(r => Card.Of(suit.Key, r)).ToList());
        }
        return melds;
    }

    /// <summary>The way of melding these cards that leaves the least deadwood.</summary>
    public static (List<List<int>> Melds, List<int> Deadwood, int Count) Best(IReadOnlyList<int> cards)
    {
        var list = cards.ToList();
        var index = list.Select((c, i) => (c, i)).ToDictionary(t => t.c, t => t.i);
        var masks = Melds(list).Select(m => (Meld: m, Mask: m.Aggregate(0, (a, c) => a | 1 << index[c]))).ToList();
        var memo = new Dictionary<int, (int Score, int Meld)>();
        (int Score, int Meld) Solve(int mask)
        {
            if (mask == 0) return (0, -1);
            if (memo.TryGetValue(mask, out var known)) return known;
            int low = mask & -mask, i = System.Numerics.BitOperations.TrailingZeroCount(low);
            (int Score, int Meld) best = (Value(list[i]) + Solve(mask & ~low).Score, -1);
            for (int k = 0; k < masks.Count; k++)
            {
                int m = masks[k].Mask;
                if ((m & low) == 0 || (m & mask) != m) continue;
                int score = Solve(mask & ~m).Score;
                if (score < best.Score) best = (score, k);
            }
            return memo[mask] = best;
        }
        int all = (1 << list.Count) - 1;
        var melds = new List<List<int>>();
        var deadwood = new List<int>();
        for (int mask = all; mask != 0;)
        {
            var (_, meld) = Solve(mask);
            if (meld >= 0) { melds.Add(masks[meld].Meld); mask &= ~masks[meld].Mask; }
            else
            {
                int low = mask & -mask;
                deadwood.Add(list[System.Numerics.BitOperations.TrailingZeroCount(low)]);
                mask &= ~low;
            }
        }
        return (melds, deadwood, deadwood.Sum(Value));
    }

    public static int Deadwood(IReadOnlyList<int> cards) => Best(cards).Count;

    /// <summary>The defender's deadwood laid off, one card at a time, on the knocker's melds while any fits.</summary>
    public static List<int> LayOff(List<List<int>> melds, List<int> deadwood)
    {
        var table = melds.Select(m => m.ToList()).ToList();
        var left = deadwood.ToList();
        for (bool laid = true; laid;)
        {
            laid = false;
            foreach (int card in left.ToList())
            {
                var meld = table.FirstOrDefault(m => Extends(m, card));
                if (meld is null) continue;
                meld.Add(card);
                left.Remove(card);
                laid = true;
            }
        }
        return left;
    }

    private static bool Extends(List<int> meld, int card)
    {
        bool set = meld.Select(c => Card.Rank(c)).Distinct().Count() == 1;
        if (set) return meld.Count < 4 && Card.Rank(card) == Card.Rank(meld[0]);
        if (Card.Suit(card) != Card.Suit(meld[0])) return false;
        int lo = meld.Min(c => Card.Rank(c)), hi = meld.Max(c => Card.Rank(c));
        return Card.Rank(card) == lo - 1 || Card.Rank(card) == hi + 1;
    }

    // ── Setting up ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        SetStock(board, Enumerable.Range(0, Card.Count).ToList());
    }

    private static void Deal(Board board, int seed)
    {
        var pack = Enumerable.Range(0, Card.Count).ToArray();
        var rng = new Random(seed);
        for (int i = pack.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (pack[i], pack[j]) = (pack[j], pack[i]);
        }
        // Ten each, the non-dealer (O) first; then the upcard, and the rest is the stock (its last card on top).
        SetHand(board, 1, pack.Take(10).ToList());
        SetHand(board, 0, pack.Skip(10).Take(10).ToList());
        Discard(board, pack[20]);
        SetStock(board, pack.Skip(21).Reverse().ToList());
        board.SetCount(SeedCell, seed);
        board.SetCount(DealtCell, 1);
        board.SetCount(TurnCell, 1);
        board.SetCount(PhaseCell, (int)Phase.Upcard);
    }

    /// <summary>
    /// Lays out a hand as given (for tests and tutorials): both hands, the top discard and the cards beneath it,
    /// and the stock (its last card on top), with <paramref name="turn"/> to draw.
    /// </summary>
    public static void Arrange(Board board, IReadOnlyList<int> x, IReadOnlyList<int> o, int top, IReadOnlyList<int> stock, int turn = 0, Phase phase = Phase.Draw)
    {
        SetHand(board, 0, x);
        SetHand(board, 1, o);
        SetStock(board, stock);
        board.UndoMove(DiscardCell);
        board.SetCount(DiscardCell, 0);
        board.SetCount(DiscardCountCell, 0);
        Discard(board, top);
        board.SetCount(DealtCell, 1);
        board.SetCount(TurnCell, turn);
        board.SetCount(PhaseCell, (int)phase);
    }

    // ── Moves ───────────────────────────────────────────────────────

    /// <summary>The deadwood left if this card were discarded from the hand.</summary>
    public static int DeadwoodWithout(IReadOnlyList<int> hand, int card) => Deadwood(hand.Where(c => c != card).ToList());

    private static IEnumerable<int> Destinations(Board board, int from, Player player)
    {
        int seat = SeatOf(player);
        var phase = PhaseOf(board);
        if (!Dealt(board))
        {
            if (from >= DealFrom && from < DealFrom + Seeds && seat == 0) yield return StockCell;
            yield break;
        }
        int slot = HandCell(seat, Hand(board, seat).Count);
        switch (phase)
        {
            case Phase.Upcard:
                if (from == DiscardCell) yield return slot;
                if (from == PassFrom) yield return PassCell;
                break;
            case Phase.StockOnly:
                if (from == StockCell && StockLeft(board) > 0) yield return slot;
                break;
            case Phase.Draw:
                if (from == StockCell && StockLeft(board) > 0) yield return slot;
                if (from == DiscardCell && TopCard(board) >= 0) yield return slot;
                break;
            case Phase.Discard:
                if (!IsHandCell(from) || HandSeat(from) != seat || board.GetCount(from) == 0) break;
                int card = board.GetCount(from) - 1;
                if (card == board.GetCount(TakenCell) - 1) break; // not the card just taken from the discards
                yield return DiscardCell;
                if (DeadwoodWithout(Hand(board, seat), card) <= KnockLimit) yield return KnockCell;
                break;
        }
    }

    private static IEnumerable<int> Sources(Board board, Player player)
    {
        if (!Dealt(board)) yield break;
        int seat = SeatOf(player);
        switch (PhaseOf(board))
        {
            case Phase.Discard:
                for (int j = 0; j < HandSlots; j++)
                {
                    int cell = HandCell(seat, j);
                    if (board.GetCount(cell) == 0) break;
                    if (Destinations(board, cell, player).Any()) yield return cell;
                }
                break;
            default:
                if (Destinations(board, StockCell, player).Any()) yield return StockCell;
                if (Destinations(board, DiscardCell, player).Any()) yield return DiscardCell;
                break;
        }
    }

    private static bool Turn(Board board, Player player) =>
        IsValidBoard(board) && player is Player.X or Player.O && ToMove(board) == player && !Over(board);

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!Turn(board, player)) return [];
        if (!Dealt(board)) return [DealFrom];
        var moves = Sources(board, player).ToList();
        if (PhaseOf(board) == Phase.Upcard) moves.Add(PassFrom);
        return moves;
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        Turn(board, player) ? Destinations(board, from, player).ToList() : [];

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!Turn(board, player)) return [];
        if (!Dealt(board)) return [new GameAction("🃏 Shuffle and deal", DealFrom + _random.Next(Seeds), StockCell, Primary: true, Cell: StockCell)];
        int slot = HandCell(SeatOf(player), Hand(board, SeatOf(player)).Count);
        return PhaseOf(board) switch
        {
            Phase.Upcard => [new GameAction("Take the upcard", DiscardCell, slot, Primary: true, Cell: DiscardCell), new GameAction("Pass", PassFrom, PassCell)],
            Phase.StockOnly => [new GameAction("Draw from the stock", StockCell, slot, Primary: true, Cell: StockCell)],
            Phase.Draw => [new GameAction("Draw from the stock", StockCell, slot, Primary: true, Cell: StockCell), new GameAction("Take the discard", DiscardCell, slot, Cell: DiscardCell)],
            _ => [],
        };
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        Apply(board, from, to, player);
    }

    private static void Apply(Board board, int from, int to, Player player)
    {
        int seat = SeatOf(player), other = 1 - seat;
        if (from >= DealFrom) { Deal(board, from - DealFrom); return; }
        if (from == PassFrom)
        {
            // The upcard refused: O passes it to X; if X passes too, O draws from the stock.
            int passes = board.GetCount(PassCell) + 1;
            board.SetCount(PassCell, passes);
            board.SetCount(TurnCell, other);
            if (passes >= 2) board.SetCount(PhaseCell, (int)Phase.StockOnly);
            return;
        }
        var hand = Hand(board, seat);
        if (from == StockCell)
        {
            var stock = Stock(board);
            hand.Add(stock[^1]);
            stock.RemoveAt(stock.Count - 1);
            SetStock(board, stock);
            SetHand(board, seat, hand);
            board.SetCount(TakenCell, 0);
            board.SetCount(PhaseCell, (int)Phase.Discard);
            return;
        }
        if (from == DiscardCell)
        {
            int card = TakeDiscard(board);
            hand.Add(card);
            SetHand(board, seat, hand);
            board.SetCount(TakenCell, card + 1);
            // Everyone saw it taken: it's known to be in this hand until discarded.
            board.SetCount(KnownStart + card, seat + 1);
            board.SetCount(PhaseCell, (int)Phase.Discard);
            return;
        }

        // Discarding, and perhaps knocking.
        int discarded = board.GetCount(from) - 1;
        hand.Remove(discarded);
        SetHand(board, seat, hand);
        Discard(board, discarded);
        board.SetCount(KnownStart + discarded, 0);
        board.SetCount(TakenCell, 0);
        if (to == KnockCell) { Score(board, seat); return; }
        if (StockLeft(board) <= 2) { board.SetCount(OutcomeCell, (int)Outcome.Void); return; }
        board.SetCount(TurnCell, other);
        board.SetCount(PhaseCell, (int)Phase.Draw);
    }

    /// <summary>Settles a knock: the defender lays off (unless it's gin), and the deadwood decides the hand.</summary>
    private static void Score(Board board, int knocker)
    {
        int defender = 1 - knocker;
        var (melds, _, knock) = Best(Hand(board, knocker));
        var mine = Best(Hand(board, defender));
        int defend = knock == 0 ? mine.Count : LayOff(melds, mine.Deadwood).Sum(Value);
        var (outcome, points) = knock == 0 ? (Outcome.Gin, GinBonus + defend)
            : defend <= knock ? (Outcome.Undercut, knock - defend + UndercutBonus)
            : (Outcome.Knock, defend - knock);
        board.SetCount(KnockerCell, knocker + 1);
        board.SetCount(KnockerDeadwoodCell, knock);
        board.SetCount(DefenderDeadwoodCell, defend);
        board.SetCount(PointsCell, points);
        board.SetCount(OutcomeCell, (int)outcome);
    }

    // ── Result ──────────────────────────────────────────────────────

    private static bool Over(Board board) => OutcomeOf(board) != Outcome.None;

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        int knocker = board.GetCount(KnockerCell) - 1;
        return OutcomeOf(board) switch
        {
            Outcome.None => GameResult.InProgress,
            Outcome.Void => GameResult.Draw,
            Outcome.Undercut => PlayerAt(1 - knocker).WinFor(),
            _ => PlayerAt(knocker).WinFor(),
        };
    }

    /// <summary>How the hand ended, in words: "X knocks with 6 against 19: X scores 13."</summary>
    public static string? Summary(Board board, Func<Player, string> name)
    {
        int knocker = board.GetCount(KnockerCell) - 1;
        int knock = board.GetCount(KnockerDeadwoodCell), defend = board.GetCount(DefenderDeadwoodCell), points = board.GetCount(PointsCell);
        return OutcomeOf(board) switch
        {
            Outcome.Gin => $"{name(PlayerAt(knocker))} goes gin against {defend} deadwood: {points} points.",
            Outcome.Knock => $"{name(PlayerAt(knocker))} knocks with {knock} against {defend}: {points} points.",
            Outcome.Undercut => $"{name(PlayerAt(knocker))} knocks with {knock}, but {name(PlayerAt(1 - knocker))} has {defend}: undercut, {points} points.",
            Outcome.Void => "Only two cards left in the stock: the hand is void.",
            _ => null,
        };
    }

    public string? DescribeResult(Board board, Func<Player, string> name) => IsValidBoard(board) ? Summary(board, name) : null;

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Notation and prompts ────────────────────────────────────────

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (from >= DealFrom) return "shuffles and deals";
        if (from == PassFrom) return "passes";
        if (from == StockCell) return "draws from the stock";
        if (from == DiscardCell) return $"takes the {Card.Name(TopCard(before))}";
        if (!IsHandCell(from)) return null;
        string card = Card.Name(before.GetCount(from) - 1);
        if (to != KnockCell) return $"discards the {card}";
        return OutcomeOf(after) switch
        {
            Outcome.Gin => $"discards the {card} and goes gin",
            _ => $"discards the {card} and knocks with {after.GetCount(KnockerDeadwoodCell)}",
        };
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || Over(board) || ToMove(board) != toMove) return null;
        if (!Dealt(board)) return "Shuffle the cards and deal them out.";
        int seat = SeatOf(toMove);
        var hand = Hand(board, seat);
        int deadwood = Deadwood(hand);
        string top = TopCard(board) >= 0 ? Card.Name(TopCard(board)) : "nothing";
        return PhaseOf(board) switch
        {
            Phase.Upcard => $"Your deadwood is {deadwood}. Take the upcard ({top}), or pass.",
            Phase.StockOnly => $"Both passed the upcard: draw from the stock. Your deadwood is {deadwood}.",
            Phase.Draw => $"Your deadwood is {deadwood}. Draw from the stock, or take the {top}.",
            _ => hand.Any(c => DeadwoodWithout(hand, c) <= KnockLimit && c != board.GetCount(TakenCell) - 1)
                ? $"Discard a card. You can knock: discard onto the knock spot with {KnockLimit} or less deadwood left{(hand.Any(c => DeadwoodWithout(hand, c) == 0) ? ", or go gin" : "")}."
                : "Discard a card onto the pile.",
        };
    }

    // ── Computer player ─────────────────────────────────────────────
    //
    // It sees what a player at the table would: its own hand, the discards, and the cards its opponent has
    // been seen to take from the discard pile. Easy draws blind and throws its highest deadwood. Medium takes
    // a discard that lowers its deadwood, throws the card that leaves the least, and knocks at once (waiting
    // for gin did worse in trials). Hard also keeps the cards with the most ways left to meld, and won't feed
    // the cards its opponent is known to hold.

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board) || !Dealt(board)) return 0;
        int me = SeatOf(maximizer);
        return -Deadwood(Hand(board, me));
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!Turn(board, player)) return null;
        if (!Dealt(board)) return Encode(DealFrom + _random.Next(Seeds), StockCell);
        int seat = SeatOf(player);
        var hand = Hand(board, seat);
        int slot = HandCell(seat, hand.Count);
        var phase = PhaseOf(board);
        if (phase == Phase.StockOnly) return Encode(StockCell, slot);
        if (phase is Phase.Upcard or Phase.Draw)
        {
            bool take = difficulty != Difficulty.Easy && TopCard(board) >= 0 && WorthTaking(hand, TopCard(board));
            if (take) return Encode(DiscardCell, slot);
            return phase == Phase.Upcard ? Encode(PassFrom, PassCell) : Encode(StockCell, slot);
        }

        // Discard (and knock?).
        int taken = board.GetCount(TakenCell) - 1;
        var options = hand.Where(c => c != taken).ToList();
        int pick = difficulty switch
        {
            Difficulty.Easy => options.OrderByDescending(c => Best(hand).Deadwood.Contains(c) ? Value(c) : -1).ThenBy(_ => _random.Next()).First(),
            Difficulty.Hard => options.OrderBy(c => HardCost(board, seat, hand, c)).First(),
            _ => options.OrderBy(c => DeadwoodWithout(hand, c)).ThenByDescending(Value).ThenBy(_ => _random.Next()).First(),
        };
        int left = DeadwoodWithout(hand, pick);
        int from = Enumerable.Range(0, HandSlots).Select(j => HandCell(seat, j)).First(c => board.GetCount(c) == pick + 1);
        return Encode(from, left <= KnockLimit ? KnockCell : DiscardCell);
    }

    /// <summary>Whether to take the top discard: when it melds, or lowers the best deadwood after a discard.</summary>
    private static bool WorthTaking(List<int> hand, int card)
    {
        var with = hand.Append(card).ToList();
        int now = Deadwood(hand);
        int after = with.Where(c => c != card).Min(c => DeadwoodWithout(with, c));
        bool melds = Best(with).Melds.Any(m => m.Contains(card));
        return melds || after < now;
    }

    /// <summary>Hard's cost of throwing a card: the deadwood left, less the chances its rest still has, plus the risk of feeding the opponent.</summary>
    private static double HardCost(Board board, int seat, List<int> hand, int card)
    {
        var rest = hand.Where(c => c != card).ToList();
        var (melds, deadwood, count) = Best(rest);
        // Cards not seen anywhere: not in my hand, not in the discards, not known in the other hand.
        var gone = new HashSet<int>(hand);
        for (int i = 0; i < DiscardsBelow(board); i++) gone.Add(board.GetCount(DiscardStart + i) - 1);
        if (TopCard(board) >= 0) gone.Add(TopCard(board));
        var theirs = Enumerable.Range(0, Card.Count).Where(c => board.GetCount(KnownStart + c) == 2 - seat).ToList();
        foreach (int c in theirs) gone.Add(c);
        // Outs: unseen cards that would join a deadwood card into a meld.
        double outs = 0;
        foreach (int d in deadwood)
            for (int c = 0; c < Card.Count; c++)
                if (!gone.Contains(c) && Melds(rest.Append(c).ToList()).Any(m => m.Contains(c) && m.Contains(d))) outs += 0.4;
        // Danger: the opponent took cards from the pile; one that melds with those is likely to help them.
        double danger = theirs.Count > 0 && Melds(theirs.Append(card).ToList()).Any(m => m.Contains(card)) ? 8 : 0;
        danger += theirs.Any(t => Card.Rank(t) == Card.Rank(card) || Card.Suit(t) == Card.Suit(card) && Math.Abs(Card.Rank(t) - Card.Rank(card)) <= 2) ? 2 : 0;
        return count - outs * 0.5 + danger - (deadwood.Count == 0 ? 0 : 0.01 * Value(card));
    }

    private static int Encode(int from, int to) => (from + 1) * 10000 + to;
}
