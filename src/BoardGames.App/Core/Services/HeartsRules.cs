using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Hearts for four, as Pagat gives the standard game, played hand after hand until someone reaches 100
/// (or 50 in the short game):
/// <list type="bullet">
/// <item>Thirteen cards each. Before play, each player passes three cards: to the left, then the right,
/// then across, then no pass, and round again.</item>
/// <item>Whoever holds the 2♣ leads it to the first trick. Players must follow suit if they can; the highest
/// card of the suit led wins the trick, and its winner leads next.</item>
/// <item>No hearts or Q♠ on the first trick unless a player has nothing else. Hearts can't be led until one
/// has been played (unless the leader has only hearts).</item>
/// <item>Each heart taken costs 1, the Q♠ 13. Taking all of them "shoots the moon": the others take 26 each.</item>
/// <item>When someone reaches the target, the lowest score wins (a tie for lowest is a draw).</item>
/// </list>
/// Each shuffle is part of its deal move (a seed), so replays, undo and shared games deal the same cards.
/// <para>
/// Board cells: a 20×20 grid with nothing to look at in grid order. Row 0 keeps the bookkeeping, row 1 the
/// scores; the cards on their way to another player (<see cref="PassStart"/>) are kept secret; row 7 holds
/// the current trick, one cell per seat (<see cref="TrickStart"/>), the tricks each seat has won
/// (<see cref="WonStart"/>) and the spot to pass on; rows 10–12 each seat's hand, <see cref="HandSlots"/>
/// slots from <see cref="HandStart"/>. A card's count is the card (see <see cref="Card"/>) + 1.
/// </para>
/// </summary>
public sealed class HeartsRules : IGameRules, IAiMoveProvider, IGameActions, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.Hearts;

    public const int Size = 20, Seats = 4;
    public const int TurnCell = 0, StageCell = 1, DealerCell = 2, LeaderCell = 3, TrickCountCell = 4, BrokenCell = 5,
        HandNoCell = 6, TricksPlayedCell = 7, PassedCell = 8, VoidStart = 10;
    public const int ScoreStart = 20, TakenStart = 24, LastHandStart = 28, MoonCell = 32;
    public const int PassStart = 60;
    public const int TrickStart = 140, WonStart = 150, PassCell = 158;
    public const int HandStart = 200, HandSlots = 13;
    public const int DealFrom = 1000, Seeds = 100_000;
    public static readonly int[] PlayerCounts = [4];
    public static readonly string[] Variants = ["Game to 100", "Short game to 50"];
    public static readonly int TwoOfClubs = Card.Of(3, 2), QueenOfSpades = Card.Of(0, 12);

    /// <summary>Where a hand stands: waiting to be dealt, passing, or the play.</summary>
    public enum Stage { Deal = 0, Pass = 1, Play = 2 }

    private readonly Random _random;

    public HeartsRules() : this(new Random()) { }

    public HeartsRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1 && board.Players == Seats;

    public static int Target(Board board) => board.Variant == 1 ? 50 : 100;

    // ── Seats and cards ─────────────────────────────────────────────

    public static int SeatOf(Player p) => (int)p - 1;
    public static Player PlayerAt(int seat) => (Player)(seat + 1);

    public static int HandCell(int seat, int slot) => HandStart + seat * HandSlots + slot;
    public static bool IsHandCell(int cell) => cell >= HandStart && cell < HandStart + Seats * HandSlots;
    public static int HandSeat(int cell) => (cell - HandStart) / HandSlots;
    public static int TrickCell(int seat) => TrickStart + seat;
    public static bool IsTrickCell(int cell) => cell >= TrickStart && cell < TrickStart + Seats;

    /// <summary>Cells whose counts would give hidden cards away: the cards being passed.</summary>
    public static bool IsSecret(int cell) => cell >= PassStart && cell < PassStart + Seats * 3;

    public static Stage StageOf(Board board) => (Stage)board.GetCount(StageCell);
    public static Player ToMove(Board board) => PlayerAt(board.GetCount(TurnCell));
    public static int Score(Board board, int seat) => board.GetCount(ScoreStart + seat);
    public static int Taken(Board board, int seat) => board.GetCount(TakenStart + seat);
    public static bool HeartsBroken(Board board) => board.GetCount(BrokenCell) == 1;

    /// <summary>Points a card costs: a heart 1, the Q♠ 13.</summary>
    public static int Points(int card) => card == QueenOfSpades ? 13 : Card.Suit(card) == 1 ? 1 : 0;

    /// <summary>Which way this hand's passes go: 1 to the left, 3 to the right, 2 across, 0 kept.</summary>
    public static int PassShift(Board board) => (board.GetCount(HandNoCell) % 4) switch { 1 => 1, 2 => 3, 3 => 2, _ => 0 };

    public static string PassWords(int shift) => shift switch { 1 => "to the left", 3 => "to the right", 2 => "across", _ => "" };

    public static List<int> Hand(Board board, int seat)
    {
        var cards = new List<int>();
        for (int j = 0; j < HandSlots && board.GetCount(HandCell(seat, j)) > 0; j++) cards.Add(board.GetCount(HandCell(seat, j)) - 1);
        return cards;
    }

    /// <summary>The cards on the table in this trick, in the order played (seat and card).</summary>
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

    /// <summary>Hands are kept by suit (clubs, diamonds, spades, hearts, alternating colours) and rank.</summary>
    private static int SortKey(int card) => Array.IndexOf(new[] { 3, 2, 0, 1 }, Card.Suit(card)) * 20 + (Card.Rank(card) == 1 ? 14 : Card.Rank(card));

    /// <summary>Ace high, as in all trick games.</summary>
    public static int Rank(int card) => Card.Rank(card) == 1 ? 14 : Card.Rank(card);

    private static void SetHand(Board board, int seat, IEnumerable<int> cards)
    {
        var sorted = cards.OrderBy(SortKey).ToList();
        for (int j = 0; j < HandSlots; j++)
        {
            int cell = HandCell(seat, j);
            board.UndoMove(cell);
            board.SetCount(cell, 0);
            if (j >= sorted.Count) continue;
            board.MakeMove(cell, PlayerAt(seat), PieceType.Pawn);
            board.SetCount(cell, sorted[j] + 1);
        }
    }

    private static void SetCard(Board board, int cell, int card, Player owner = Player.None)
    {
        board.UndoMove(cell);
        board.SetCount(cell, 0);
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
        var pack = Enumerable.Range(0, Card.Count).ToArray();
        var rng = new Random(seed);
        for (int i = pack.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (pack[i], pack[j]) = (pack[j], pack[i]);
        }
        for (int seat = 0; seat < Seats; seat++)
        {
            SetHand(board, seat, pack.Skip(((seat - dealer - 1 + 2 * Seats) % Seats) * 13).Take(13));
            SetCard(board, TrickCell(seat), -1);
            SetPile(board, WonStart + seat, 0);
            board.SetCount(TakenStart + seat, 0);
            board.SetCount(VoidStart + seat, 0);
        }
        for (int i = 0; i < Seats * 3; i++) board.SetCount(PassStart + i, 0);
        board.SetCount(HandNoCell, board.GetCount(HandNoCell) + 1);
        board.SetCount(DealerCell, dealer);
        board.SetCount(BrokenCell, 0);
        board.SetCount(TrickCountCell, 0);
        board.SetCount(TricksPlayedCell, 0);
        board.SetCount(PassedCell, 0);
        board.SetCount(MoonCell, 0);
        if (PassShift(board) == 0) StartPlay(board);
        else
        {
            board.SetCount(StageCell, (int)Stage.Pass);
            board.SetCount(TurnCell, (dealer + 1) % Seats);
            SetPile(board, PassCell, 0);
        }
    }

    private static void StartPlay(Board board)
    {
        int first = Enumerable.Range(0, Seats).First(s => Hand(board, s).Contains(TwoOfClubs));
        board.SetCount(StageCell, (int)Stage.Play);
        board.SetCount(LeaderCell, first);
        board.SetCount(TurnCell, first);
        SetPile(board, PassCell, 0);
    }

    /// <summary>Lays out a hand in play as given (for tests): the four hands, with <paramref name="leader"/> to lead.</summary>
    public static void Arrange(Board board, IReadOnlyList<IReadOnlyList<int>> hands, int leader, bool broken = false, int tricksPlayed = 1, int handNo = 1)
    {
        for (int seat = 0; seat < Seats; seat++)
        {
            SetHand(board, seat, hands[seat]);
            SetCard(board, TrickCell(seat), -1);
        }
        board.SetCount(HandNoCell, handNo);
        board.SetCount(StageCell, (int)Stage.Play);
        board.SetCount(LeaderCell, leader);
        board.SetCount(TurnCell, leader);
        board.SetCount(TrickCountCell, 0);
        board.SetCount(BrokenCell, broken ? 1 : 0);
        board.SetCount(TricksPlayedCell, tricksPlayed);
    }

    // ── Moves ───────────────────────────────────────────────────────

    /// <summary>The cards a seat may play now.</summary>
    public static List<int> Legal(Board board, int seat)
    {
        var hand = Hand(board, seat);
        if (hand.Count == 0) return [];
        var trick = Trick(board);
        bool first = board.GetCount(TricksPlayedCell) == 0;
        if (trick.Count is 0 or Seats)
        {
            if (first) return hand.Contains(TwoOfClubs) ? [TwoOfClubs] : hand;
            var leads = HeartsBroken(board) ? hand : hand.Where(c => Card.Suit(c) != 1).ToList();
            return leads.Count > 0 ? leads : hand;
        }
        int led = Card.Suit(trick[0].Card);
        var follow = hand.Where(c => Card.Suit(c) == led).ToList();
        if (follow.Count > 0) return follow;
        if (first)
        {
            var clean = hand.Where(c => Points(c) == 0).ToList();
            if (clean.Count > 0) return clean;
        }
        return hand;
    }

    private static IEnumerable<int> Destinations(Board board, int from, Player player)
    {
        int seat = SeatOf(player);
        switch (StageOf(board))
        {
            case Stage.Deal:
                if (from >= DealFrom && from < DealFrom + Seeds) yield return PassCell;
                break;
            case Stage.Pass:
                if (IsHandCell(from) && HandSeat(from) == seat && board.GetCount(from) > 0) yield return PassCell;
                break;
            case Stage.Play:
                if (IsHandCell(from) && HandSeat(from) == seat && board.GetCount(from) > 0 && Legal(board, seat).Contains(board.GetCount(from) - 1))
                    yield return TrickCell(seat);
                break;
        }
    }

    private static bool Turn(Board board, Player player) =>
        IsValidBoard(board) && player != Player.None && SeatOf(player) < Seats && ToMove(board) == player && !Over(board);

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!Turn(board, player)) return [];
        if (StageOf(board) == Stage.Deal) return [DealFrom];
        int seat = SeatOf(player);
        return Enumerable.Range(0, HandSlots).Select(j => HandCell(seat, j)).Where(c => Destinations(board, c, player).Any()).ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        Turn(board, player) ? Destinations(board, from, player).ToList() : [];

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!Turn(board, player) || StageOf(board) != Stage.Deal) return [];
        string label = board.GetCount(HandNoCell) == 0 ? "🃏 Shuffle and deal" : "🃏 Deal the next hand";
        return [new GameAction(label, DealFrom + _random.Next(Seeds), PassCell, Primary: true, Cell: PassCell)];
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        Apply(board, from, to, player);
    }

    private static void Apply(Board board, int from, int to, Player player)
    {
        int seat = SeatOf(player);
        if (from >= DealFrom) { Deal(board, from - DealFrom, seat); return; }
        int card = board.GetCount(from) - 1;
        var hand = Hand(board, seat);
        hand.Remove(card);
        SetHand(board, seat, hand);

        if (StageOf(board) == Stage.Pass)
        {
            int passed = Enumerable.Range(0, 3).Count(k => board.GetCount(PassStart + seat * 3 + k) > 0);
            board.SetCount(PassStart + seat * 3 + passed, card + 1);
            int total = board.GetCount(PassedCell) + 1;
            board.SetCount(PassedCell, total);
            SetPile(board, PassCell, total);
            if (passed < 2) return; // three to pass
            if (total < Seats * 3) { board.SetCount(TurnCell, (seat + 1) % Seats); return; }
            // Everyone has passed: the cards change hands.
            int shift = PassShift(board);
            var incoming = Enumerable.Range(0, Seats).Select(_ => new List<int>()).ToArray();
            for (int s = 0; s < Seats; s++)
                for (int k = 0; k < 3; k++)
                {
                    incoming[(s + shift) % Seats].Add(board.GetCount(PassStart + s * 3 + k) - 1);
                    board.SetCount(PassStart + s * 3 + k, 0);
                }
            for (int s = 0; s < Seats; s++) SetHand(board, s, Hand(board, s).Concat(incoming[s]));
            StartPlay(board);
            return;
        }

        // The play: a finished trick stays on the table until the next card is led.
        if (board.GetCount(TrickCountCell) == Seats)
        {
            for (int s = 0; s < Seats; s++) SetCard(board, TrickCell(s), -1);
            board.SetCount(TrickCountCell, 0);
        }
        var trick = Trick(board);
        if (trick.Count > 0 && Card.Suit(card) != Card.Suit(trick[0].Card))
            board.SetCount(VoidStart + seat, board.GetCount(VoidStart + seat) | 1 << Card.Suit(trick[0].Card));
        SetCard(board, TrickCell(seat), card, player);
        if (Card.Suit(card) == 1) board.SetCount(BrokenCell, 1);
        int count = trick.Count + 1;
        board.SetCount(TrickCountCell, count);
        if (count < Seats) { board.SetCount(TurnCell, (seat + 1) % Seats); return; }

        // The trick is complete.
        trick = Trick(board);
        int led = Card.Suit(trick[0].Card);
        int winner = trick.Where(t => Card.Suit(t.Card) == led).MaxBy(t => Rank(t.Card)).Seat;
        board.SetCount(TakenStart + winner, Taken(board, winner) + trick.Sum(t => Points(t.Card)));
        SetPile(board, WonStart + winner, board.GetCount(WonStart + winner) + 1);
        int played = board.GetCount(TricksPlayedCell) + 1;
        board.SetCount(TricksPlayedCell, played);
        board.SetCount(LeaderCell, winner);
        board.SetCount(TurnCell, winner);
        if (played == 13) EndHand(board);
    }

    /// <summary>The hand's points go on the scores (or, if one player took them all, on everyone else's).</summary>
    private static void EndHand(Board board)
    {
        var taken = Enumerable.Range(0, Seats).Select(s => Taken(board, s)).ToArray();
        int moon = Array.IndexOf(taken, 26);
        for (int s = 0; s < Seats; s++)
        {
            int add = moon >= 0 ? (s == moon ? 0 : 26) : taken[s];
            board.SetCount(LastHandStart + s, add + 1);
            board.SetCount(ScoreStart + s, Score(board, s) + add);
        }
        board.SetCount(MoonCell, moon + 1);
        board.SetCount(StageCell, (int)Stage.Deal);
        board.SetCount(TurnCell, (board.GetCount(DealerCell) + 1) % Seats);
    }

    // ── Result ──────────────────────────────────────────────────────

    private static bool Over(Board board) => Enumerable.Range(0, Seats).Any(s => Score(board, s) >= Target(board)) && StageOf(board) == Stage.Deal;

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || !Over(board)) return GameResult.InProgress;
        var scores = Enumerable.Range(0, Seats).Select(s => Score(board, s)).ToList();
        int low = scores.Min();
        var lowest = Enumerable.Range(0, Seats).Where(s => scores[s] == low).ToList();
        return lowest.Count == 1 ? PlayerAt(lowest[0]).WinFor() : GameResult.Draw;
    }

    public string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (CheckResult(board) == GameResult.InProgress) return null;
        return "Final scores: " + string.Join(", ", Enumerable.Range(0, Seats).OrderBy(s => Score(board, s)).Select(s => $"{name(PlayerAt(s))} {Score(board, s)}")) + ".";
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Notation and prompts ────────────────────────────────────────

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (from >= DealFrom) return before.GetCount(HandNoCell) == 0 ? "shuffles and deals" : "deals the next hand";
        if (to == PassCell) return StageOf(after) == Stage.Play && StageOf(before) == Stage.Pass ? "passes a card; the cards change hands" : "passes a card";
        if (!IsTrickCell(to)) return null;
        string text = $"plays the {Card.Name(before.GetCount(from) - 1)}";
        if (after.GetCount(TrickCountCell) == Seats)
        {
            int winner = after.GetCount(LeaderCell), points = Trick(after).Sum(t => Points(t.Card));
            text += $"; {Name(winner)} takes the trick{(points > 0 ? $" ({points} point{(points == 1 ? "" : "s")})" : "")}";
            if (StageOf(after) == Stage.Deal) text += ". " + HandText(after, Name);
        }
        return text;
    }

    private static string Name(int seat) => seat switch { 0 => "X", 1 => "O", _ => $"player {seat + 1}" };

    /// <summary>The last hand's points in words: "X 3, O 13, player 3 0, player 4 10", or who shot the moon.</summary>
    public static string HandText(Board board, Func<int, string> name)
    {
        int moon = board.GetCount(MoonCell) - 1;
        if (moon >= 0) return $"{name(moon)} shot the moon: 26 to everyone else.";
        return "This hand: " + string.Join(", ", Enumerable.Range(0, Seats).Select(s => $"{name(s)} {board.GetCount(LastHandStart + s) - 1}")) + ".";
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || Over(board) || ToMove(board) != toMove) return null;
        int seat = SeatOf(toMove);
        string scores = "Scores: " + string.Join(" · ", Enumerable.Range(0, Seats).Select(s => $"{Name(s)} {Score(board, s)}")) + ". ";
        switch (StageOf(board))
        {
            case Stage.Deal:
                return board.GetCount(HandNoCell) == 0 ? "Shuffle the cards and deal thirteen each." : $"{HandText(board, Name)} {scores}Deal the next hand.";
            case Stage.Pass:
                int left = 3 - Enumerable.Range(0, 3).Count(k => board.GetCount(PassStart + seat * 3 + k) > 0);
                return $"{scores}Pass {left} card{(left == 1 ? "" : "s")} {PassWords(PassShift(board))}: pick a card, then the pass spot.";
            default:
                var trick = Trick(board);
                if (trick.Count is 0 or Seats)
                    return board.GetCount(TricksPlayedCell) == 0 ? $"{scores}Lead the 2♣." : $"{scores}Your lead{(HeartsBroken(board) ? "" : " (hearts aren't broken yet)")}.";
                string led = Card.SuitWords[Card.Suit(trick[0].Card)];
                return Hand(board, seat).Any(c => Card.Suit(c) == Card.Suit(trick[0].Card))
                    ? $"{scores}Follow suit: play one of your {led}."
                    : $"{scores}You have no {led}: play any card{(board.GetCount(TricksPlayedCell) == 0 ? " without points if you can" : "")}.";
        }
    }

    // ── Computer player ─────────────────────────────────────────────
    //
    // It sees only its own hand, the cards played, and which players have shown themselves out of a suit.
    // Easy passes and plays at random among the legal cards. Medium passes its most dangerous cards (the Q♠,
    // high spades, high hearts), ducks under the trick when it can, and when void dumps the Q♠ or its highest
    // heart. Hard plays each legal card out against many deals of the unseen cards to the other hands,
    // keeping what they're known to lack, with everyone playing Medium's way, and keeps the card that costs
    // it least on average.

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        int me = SeatOf(maximizer);
        return -(Score(board, me) + Taken(board, me));
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!Turn(board, player)) return null;
        if (StageOf(board) == Stage.Deal) return Encode(DealFrom + _random.Next(Seeds), PassCell);
        int seat = SeatOf(player);
        var hand = Hand(board, seat);
        int Cell(int card) => HandCell(seat, hand.IndexOf(card));
        if (StageOf(board) == Stage.Pass)
        {
            int pick = difficulty == Difficulty.Easy ? hand[_random.Next(hand.Count)] : hand.MaxBy(c => Danger(hand, c) + _random.NextDouble() * 0.01);
            return Encode(Cell(pick), PassCell);
        }
        var legal = Legal(board, seat);
        int card = difficulty switch
        {
            Difficulty.Easy => legal[_random.Next(legal.Count)],
            Difficulty.Hard when legal.Count > 1 => Simulate(board, seat, legal),
            _ => MediumPlay(hand, legal, Trick(board).Select(t => t.Card).ToList(), board.GetCount(TricksPlayedCell) == 0 ? -1 : 0, HeartsBroken(board), QueenGone(board, seat)),
        };
        return Encode(Cell(card), TrickCell(seat));
    }

    /// <summary>Whether the Q♠ is out of play or in this hand: if so, high spades are safe.</summary>
    private static bool QueenGone(Board board, int seat) => Hand(board, seat).Contains(QueenOfSpades) || !Unseen(board, seat).Contains(QueenOfSpades);

    /// <summary>How much a card is worth passing: the Q♠ most, then the A♠ and K♠, high hearts, then any high card in a short suit.</summary>
    private static double Danger(List<int> hand, int card)
    {
        int rank = Rank(card), suit = Card.Suit(card);
        int length = hand.Count(c => Card.Suit(c) == suit);
        double d = rank;
        if (card == QueenOfSpades) d += hand.Count(c => Card.Suit(c) == 0) >= 5 ? 0 : 40; // with long spades the queen is safe at home
        if (suit == 0 && rank > 12) d += hand.Contains(QueenOfSpades) ? 5 : 25;
        if (suit == 1) d += rank >= 10 ? 10 : 0;
        if (length <= 3 && suit != 0) d += 6 - length; // help make a void
        return d;
    }

    /// <summary>
    /// Medium's card: lead low and safe; follow under the winning card if it can, or win high when last
    /// and the trick is clean; with no card of the suit, throw the Q♠, then the highest heart, then the highest card.
    /// </summary>
    private static int MediumPlay(List<int> hand, List<int> legal, List<int> trick, int firstTrick, bool broken, bool queenGone)
    {
        if (legal.Count == 1) return legal[0];
        if (trick.Count is 0 or Seats)
        {
            // Lead: the lowest card of a suit that isn't hearts or (with the queen out) high spades.
            return legal.OrderBy(c => (Card.Suit(c) == 1 ? 20 : 0) + (Card.Suit(c) == 0 && Rank(c) >= 12 && !queenGone ? 30 : 0) + Rank(c)).First();
        }
        int led = Card.Suit(trick[0]);
        int high = trick.Where(c => Card.Suit(c) == led).Max(Rank);
        bool following = Card.Suit(legal[0]) == led;
        if (following)
        {
            var under = legal.Where(c => Rank(c) < high).ToList();
            if (under.Count > 0) return under.MaxBy(Rank);
            bool last = trick.Count == Seats - 1;
            int points = trick.Sum(Points);
            // Must win it: if last and it's clean, take it with the highest (but not the Q♠); otherwise the lowest.
            if (last && points == 0) return legal.Where(c => c != QueenOfSpades).DefaultIfEmpty(legal[0]).MaxBy(Rank);
            return legal.Where(c => c != QueenOfSpades).DefaultIfEmpty(legal[0]).MinBy(Rank);
        }
        if (legal.Contains(QueenOfSpades)) return QueenOfSpades;
        var hearts = legal.Where(c => Card.Suit(c) == 1).ToList();
        if (hearts.Count > 0) return hearts.MaxBy(Rank);
        return legal.MaxBy(c => Rank(c) + (Card.Suit(c) == 0 && Rank(c) > 12 ? 10 : 0));
    }

    private static List<int> Unseen(Board board, int seat)
    {
        var seen = new HashSet<int>(Hand(board, seat));
        for (int s = 0; s < Seats; s++) if (board.GetCount(TrickCell(s)) > 0 && board.GetCount(TrickCountCell) < Seats) seen.Add(board.GetCount(TrickCell(s)) - 1);
        var unseen = new List<int>();
        var played = PlayedCards(board);
        for (int c = 0; c < Card.Count; c++) if (!seen.Contains(c) && !played.Contains(c)) unseen.Add(c);
        return unseen;
    }

    /// <summary>The cards played to finished tricks this hand (everyone saw them), and the current trick.</summary>
    private static HashSet<int> PlayedCards(Board board)
    {
        // Every card dealt is in a hand, on the table, or played; what isn't in any hand or the current trick was played.
        var held = new HashSet<int>();
        for (int s = 0; s < Seats; s++) foreach (int c in Hand(board, s)) held.Add(c);
        foreach (var t in Trick(board)) held.Add(t.Card);
        return Enumerable.Range(0, Card.Count).Where(c => !held.Contains(c)).ToHashSet();
    }

    private const int Samples = 40;

    /// <summary>Hard: each legal card tried against guesses at the other hands, played out Medium's way; the cheapest on average wins.</summary>
    private int Simulate(Board board, int seat, List<int> legal)
    {
        var mine = Hand(board, seat);
        var unseen = Unseen(board, seat);
        var counts = Enumerable.Range(0, Seats).Select(s => Hand(board, s).Count).ToArray();
        var voids = Enumerable.Range(0, Seats).Select(s => board.GetCount(VoidStart + s)).ToArray();
        var trick = Trick(board);
        if (trick.Count == Seats) trick = [];
        var taken = Enumerable.Range(0, Seats).Select(s => Taken(board, s)).ToArray();
        var cost = new double[legal.Count];
        var rng = new Random(_random.Next());
        for (int n = 0; n < Samples; n++)
        {
            var hands = Guess(unseen, counts, voids, seat, rng);
            hands[seat] = [.. mine];
            for (int k = 0; k < legal.Count; k++)
            {
                var sim = new Sim(hands, trick, taken, HeartsBroken(board), board.GetCount(TricksPlayedCell));
                sim.Play(seat, legal[k]);
                sim.PlayOut();
                cost[k] += sim.Cost(seat);
            }
        }
        double best = cost.Min();
        var pool = Enumerable.Range(0, legal.Count).Where(k => cost[k] <= best + 1e-9).ToList();
        return legal[pool[rng.Next(pool.Count)]];
    }

    /// <summary>The other hands guessed: unseen cards dealt out, keeping each player off the suits they've shown they lack.</summary>
    private static List<int>[] Guess(List<int> unseen, int[] counts, int[] voids, int me, Random rng)
    {
        for (int attempt = 0; ; attempt++)
        {
            var pool = unseen.OrderBy(_ => rng.Next()).ToList();
            var hands = new List<int>[Seats];
            bool ok = true;
            // The most constrained hands first.
            foreach (int s in Enumerable.Range(0, Seats).Where(s => s != me).OrderByDescending(s => System.Numerics.BitOperations.PopCount((uint)voids[s])))
            {
                hands[s] = [];
                foreach (int c in pool.ToList())
                {
                    if (hands[s].Count == counts[s]) break;
                    if ((voids[s] >> Card.Suit(c) & 1) == 1 && attempt < 20) continue;
                    hands[s].Add(c); pool.Remove(c);
                }
                if (hands[s].Count < counts[s]) ok = false;
            }
            hands[me] = [];
            if (ok || attempt >= 20)
            {
                // Anything left over (a failed fit) goes wherever there's room.
                foreach (int s in Enumerable.Range(0, Seats).Where(s => s != me))
                    while (hands[s].Count < counts[s] && pool.Count > 0) { hands[s].Add(pool[^1]); pool.RemoveAt(pool.Count - 1); }
                return hands;
            }
        }
    }

    /// <summary>A quick copy of a hand in play, for playing out.</summary>
    private sealed class Sim
    {
        private readonly List<int>[] _hands;
        private readonly List<(int Seat, int Card)> _trick;
        private readonly int[] _taken;
        private bool _broken;
        private int _played;
        private int _next;

        public Sim(List<int>[] hands, List<(int Seat, int Card)> trick, int[] taken, bool broken, int played)
        {
            _hands = hands.Select(h => new List<int>(h)).ToArray();
            _trick = [.. trick];
            _taken = [.. taken];
            _broken = broken;
            _played = played;
        }

        private List<int> Legal(int seat)
        {
            var hand = _hands[seat];
            bool first = _played == 0;
            if (_trick.Count == 0)
            {
                if (first && hand.Contains(TwoOfClubs)) return [TwoOfClubs];
                var leads = _broken ? hand : hand.Where(c => Card.Suit(c) != 1).ToList();
                return leads.Count > 0 ? leads : hand;
            }
            int led = Card.Suit(_trick[0].Card);
            var follow = hand.Where(c => Card.Suit(c) == led).ToList();
            if (follow.Count > 0) return follow;
            if (first) { var clean = hand.Where(c => Points(c) == 0).ToList(); if (clean.Count > 0) return clean; }
            return hand;
        }

        public void Play(int seat, int card)
        {
            _hands[seat].Remove(card);
            _trick.Add((seat, card));
            if (Card.Suit(card) == 1) _broken = true;
            _next = (seat + 1) % Seats;
            if (_trick.Count < Seats) return;
            int led = Card.Suit(_trick[0].Card);
            int winner = _trick.Where(t => Card.Suit(t.Card) == led).MaxBy(t => Rank(t.Card)).Seat;
            _taken[winner] += _trick.Sum(t => Points(t.Card));
            _trick.Clear();
            _played++;
            _next = winner;
        }

        public void PlayOut()
        {
            while (_hands.Any(h => h.Count > 0))
            {
                int seat = _next;
                var legal = Legal(seat);
                if (legal.Count == 0) break;
                bool queenGone = _hands[seat].Contains(QueenOfSpades) || !_hands.Any(h => h.Contains(QueenOfSpades));
                Play(seat, MediumPlay(_hands[seat], legal, _trick.Select(t => t.Card).ToList(), _played == 0 ? -1 : 0, _broken, queenGone));
            }
        }

        /// <summary>What the hand cost this seat: its points, or, if someone shot the moon, 26 unless it was this seat (then -26).</summary>
        public double Cost(int seat)
        {
            int moon = Array.IndexOf(_taken, 26);
            if (moon >= 0) return moon == seat ? -26 : 26;
            return _taken[seat];
        }
    }

    private static int Encode(int from, int to) => (from + 1) * 10000 + to;
}
