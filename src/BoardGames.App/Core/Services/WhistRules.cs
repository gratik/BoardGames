using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Whist for four in two partnerships, as Pagat gives short whist, played hand after hand until a side reaches
/// 5 points (or 10 in long whist):
/// <list type="bullet">
/// <item>Partners sit opposite: X with player 3, O with player 4.</item>
/// <item>Thirteen cards each. The dealer's last card is turned up, and its suit is trumps for the hand.</item>
/// <item>The player to the dealer's left leads. Players must follow suit if they can; otherwise they may trump
/// or throw any card. The highest trump wins the trick, or if none, the highest card of the suit led.</item>
/// <item>A side that takes more than six tricks scores a point for each trick over six. The deal passes left.</item>
/// <item>With honours (variants 2 and 3), a side dealt all four of the ace, king, queen and jack of trumps scores
/// 4 more, and three of them 2, whoever wins the tricks. Tricks are counted first, so a side that gets home on
/// them wins before honours are looked at, and a side one point from game can't score honours at all.</item>
/// </list>
/// Each shuffle is part of its deal move (a seed), so replays, undo and shared games deal the same cards.
/// <para>
/// Board cells: a 20×20 grid with nothing to look at in grid order. Row 0 keeps the bookkeeping, row 1 the
/// scores; row 7 holds the current trick, one cell per seat (<see cref="TrickStart"/>), the tricks each seat has
/// won (<see cref="WonStart"/>) and the turned-up trump card (<see cref="TrumpCardCell"/>); rows 10–12 each
/// seat's hand. A card's count is the card (see <see cref="Card"/>) + 1.
/// </para>
/// </summary>
public sealed class WhistRules : IGameRules, IAiMoveProvider, IGameActions, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.Whist;

    public const int Size = 20, Seats = 4;
    public const int TurnCell = 0, StageCell = 1, DealerCell = 2, LeaderCell = 3, TrickCountCell = 4, TrumpCell = 5,
        HandNoCell = 6, TricksPlayedCell = 7, VoidStart = 10;
    public const int ScoreStart = 20, TricksStart = 24, HonoursStart = 26, LastHandCell = 28, LastHonoursCell = 29;
    public const int TrickStart = 140, WonStart = 150, TrumpCardCell = 158;
    public const int HandStart = 200, HandSlots = 13;
    public const int DealFrom = 1000, Seeds = 100_000;
    public static readonly int[] PlayerCounts = [4];
    public static readonly string[] Variants = ["Short whist to 5", "Long whist to 10", "Short whist with honours", "Long whist with honours"];

    public enum Stage { Deal = 0, Play = 1 }

    private readonly Random _random;

    public WhistRules() : this(new Random()) { }

    public WhistRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1 && board.Players == Seats;

    public static int Target(Board board) => board.Variant % 2 == 1 ? 10 : 5;

    /// <summary>Whether holding the top trumps scores.</summary>
    public static bool ScoresHonours(Board board) => board.Variant >= 2;

    /// <summary>The honours a side has shown this hand: those of the ace, king, queen and jack of trumps it has played.</summary>
    public static int Honours(Board board, int side) => board.GetCount(HonoursStart + side);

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

    public static Stage StageOf(Board board) => (Stage)board.GetCount(StageCell);
    public static Player ToMove(Board board) => PlayerAt(board.GetCount(TurnCell));
    public static int Score(Board board, int side) => board.GetCount(ScoreStart + side);
    public static int Tricks(Board board, int side) => board.GetCount(TricksStart + side);
    /// <summary>The trump suit, or -1 before the first deal.</summary>
    public static int Trumps(Board board) => board.GetCount(TrumpCell) - 1;

    public static int Rank(int card) => Card.Rank(card) == 1 ? 14 : Card.Rank(card);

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

    /// <summary>Who's winning a trick so far: the highest trump, else the highest card of the suit led.</summary>
    public static int Winning(IReadOnlyList<(int Seat, int Card)> trick, int trumps)
    {
        int led = Card.Suit(trick[0].Card);
        var best = trick[0];
        foreach (var t in trick.Skip(1))
        {
            bool bestTrump = Card.Suit(best.Card) == trumps, trump = Card.Suit(t.Card) == trumps;
            if (trump && !bestTrump) best = t;
            else if (Card.Suit(t.Card) == Card.Suit(best.Card) && Rank(t.Card) > Rank(best.Card)) best = t;
            else if (!bestTrump && !trump && Card.Suit(t.Card) == led && Card.Suit(best.Card) != led) best = t;
        }
        return best.Seat;
    }

    /// <summary>Hands are kept by suit, alternating colours, with trumps on the right, and by rank.</summary>
    private static int SortKey(int card, int trumps)
    {
        int[] order = [3, 1, 0, 2]; // clubs, hearts, spades, diamonds
        int s = Card.Suit(card);
        return (s == trumps ? 4 : Array.IndexOf(order, s)) * 20 + Rank(card);
    }

    private static void SetHand(Board board, int seat, IEnumerable<int> cards)
    {
        int trumps = Trumps(board);
        var sorted = cards.OrderBy(c => SortKey(c, trumps)).ToList();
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
        // Dealt one at a time from the dealer's left; the last card, the dealer's, is turned up for trumps.
        int trumpCard = pack[^1];
        board.SetCount(TrumpCell, Card.Suit(trumpCard) + 1);
        for (int seat = 0; seat < Seats; seat++)
        {
            int k = (seat - dealer - 1 + 2 * Seats) % Seats;
            SetHand(board, seat, Enumerable.Range(0, 13).Select(r => pack[r * Seats + k]));
            SetCard(board, TrickCell(seat), -1);
            SetPile(board, WonStart + seat, 0);
            board.SetCount(VoidStart + seat, 0);
        }
        SetCard(board, TrumpCardCell, trumpCard, PlayerAt(dealer));
        board.SetCount(TricksStart, 0);
        board.SetCount(TricksStart + 1, 0);
        board.SetCount(HonoursStart, 0);
        board.SetCount(HonoursStart + 1, 0);
        board.SetCount(HandNoCell, board.GetCount(HandNoCell) + 1);
        board.SetCount(DealerCell, dealer);
        board.SetCount(TrickCountCell, 0);
        board.SetCount(TricksPlayedCell, 0);
        board.SetCount(StageCell, (int)Stage.Play);
        int eldest = (dealer + 1) % Seats;
        board.SetCount(LeaderCell, eldest);
        board.SetCount(TurnCell, eldest);
    }

    /// <summary>Lays out a hand in play as given (for tests): the four hands, trumps, and <paramref name="leader"/> to lead.</summary>
    public static void Arrange(Board board, IReadOnlyList<IReadOnlyList<int>> hands, int trumps, int leader, int tricksPlayed = 1)
    {
        board.SetCount(TrumpCell, trumps + 1);
        for (int seat = 0; seat < Seats; seat++)
        {
            SetHand(board, seat, hands[seat]);
            SetCard(board, TrickCell(seat), -1);
        }
        board.SetCount(HandNoCell, 1);
        board.SetCount(StageCell, (int)Stage.Play);
        board.SetCount(LeaderCell, leader);
        board.SetCount(TurnCell, leader);
        board.SetCount(TrickCountCell, 0);
        board.SetCount(TricksPlayedCell, tricksPlayed);
    }

    // ── Moves ───────────────────────────────────────────────────────

    public static List<int> Legal(Board board, int seat)
    {
        var hand = Hand(board, seat);
        var trick = Trick(board);
        if (hand.Count == 0 || trick.Count is 0 or Seats) return hand;
        var follow = hand.Where(c => Card.Suit(c) == Card.Suit(trick[0].Card)).ToList();
        return follow.Count > 0 ? follow : hand;
    }

    private static bool Turn(Board board, Player player) =>
        IsValidBoard(board) && player != Player.None && SeatOf(player) < Seats && ToMove(board) == player && !Over(board);

    private static IEnumerable<int> Destinations(Board board, int from, Player player)
    {
        int seat = SeatOf(player);
        if (StageOf(board) == Stage.Deal)
        {
            if (from >= DealFrom && from < DealFrom + Seeds) yield return TrumpCardCell;
        }
        else if (IsHandCell(from) && HandSeat(from) == seat && board.GetCount(from) > 0 && Legal(board, seat).Contains(board.GetCount(from) - 1))
            yield return TrickCell(seat);
    }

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
        return [new GameAction(label, DealFrom + _random.Next(Seeds), TrumpCardCell, Primary: true, Cell: TrumpCardCell)];
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        Apply(board, from, player);
    }

    private static void Apply(Board board, int from, Player player)
    {
        int seat = SeatOf(player);
        if (from >= DealFrom) { Deal(board, from - DealFrom, seat); return; }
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
        if (trick.Count > 0 && Card.Suit(card) != Card.Suit(trick[0].Card))
            board.SetCount(VoidStart + seat, board.GetCount(VoidStart + seat) | 1 << Card.Suit(trick[0].Card));
        SetCard(board, TrickCell(seat), card, player);
        if (Card.Suit(card) == Trumps(board) && Rank(card) >= 11) board.SetCount(HonoursStart + SideOf(seat), Honours(board, SideOf(seat)) + 1);
        int count = trick.Count + 1;
        board.SetCount(TrickCountCell, count);
        if (board.GetCount(TricksPlayedCell) == 0 && seat == board.GetCount(DealerCell)) SetCard(board, TrumpCardCell, -1); // the dealer takes up the trump card
        if (count < Seats) { board.SetCount(TurnCell, (seat + 1) % Seats); return; }

        int winner = Winning(Trick(board), Trumps(board));
        board.SetCount(TricksStart + SideOf(winner), Tricks(board, SideOf(winner)) + 1);
        SetPile(board, WonStart + winner, board.GetCount(WonStart + winner) + 1);
        int played = board.GetCount(TricksPlayedCell) + 1;
        board.SetCount(TricksPlayedCell, played);
        board.SetCount(LeaderCell, winner);
        board.SetCount(TurnCell, winner);
        if (played == 13) EndHand(board);
    }

    /// <summary>The side with more than six tricks scores the odd tricks, then honours if they count; the deal passes left.</summary>
    private static void EndHand(Board board)
    {
        int side = Tricks(board, 0) > 6 ? 0 : 1, odd = Tricks(board, side) - 6;
        board.SetCount(ScoreStart + side, Score(board, side) + odd);
        board.SetCount(LastHandCell, side * 100 + odd + 1);
        board.SetCount(LastHonoursCell, 0);
        if (ScoresHonours(board) && Score(board, side) < Target(board))
        {
            int holder = Honours(board, 0) >= 3 ? 0 : Honours(board, 1) >= 3 ? 1 : -1;
            int before = holder < 0 ? 0 : Score(board, holder) - (holder == side ? odd : 0);
            if (holder >= 0 && before < Target(board) - 1)
            {
                int points = Honours(board, holder) == 4 ? 4 : 2;
                board.SetCount(ScoreStart + holder, Score(board, holder) + points);
                board.SetCount(LastHonoursCell, holder * 100 + points);
            }
        }
        board.SetCount(StageCell, (int)Stage.Deal);
        board.SetCount(TurnCell, (board.GetCount(DealerCell) + 1) % Seats);
    }

    // ── Result ──────────────────────────────────────────────────────

    private static bool Over(Board board) => StageOf(board) == Stage.Deal && (Score(board, 0) >= Target(board) || Score(board, 1) >= Target(board));

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board) || !Over(board)) return GameResult.InProgress;
        // A side home on tricks stops honours being counted, so only one side can reach the target. The result names the side's first player.
        return Score(board, 0) >= Target(board) ? GameResult.XWins : GameResult.OWins;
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

    private static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    private static string SideName(int side) => side == 0 ? "X and player 3" : "O and player 4";

    public static string HandText(Board board)
    {
        int last = board.GetCount(LastHandCell) - 1;
        if (last < 0) return "";
        int side = last / 100, odd = last % 100;
        return $"{SideName(side)} took {6 + odd} tricks: {odd} point{(odd == 1 ? "" : "s")}." + (board.GetCount(LastHonoursCell) is var h and > 0
            ? $" {SideName(h / 100)} held {(h % 100 == 4 ? "all four honours" : "three honours")}: {h % 100} points."
            : "");
    }

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (from >= DealFrom) return $"{(before.GetCount(HandNoCell) == 0 ? "shuffles and deals" : "deals the next hand")}; {Card.SuitWords[Trumps(after)]} are trumps";
        if (!IsTrickCell(to)) return null;
        string text = $"plays the {Card.Name(before.GetCount(from) - 1)}";
        if (after.GetCount(TrickCountCell) == Seats)
        {
            text += $"; {Name(after.GetCount(LeaderCell))} takes the trick";
            if (StageOf(after) == Stage.Deal) text += ". " + HandText(after);
        }
        return text;
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || Over(board) || ToMove(board) != toMove) return null;
        int seat = SeatOf(toMove);
        string scores = $"Points: you and {Name((seat + 2) % Seats)} {Score(board, SideOf(seat))}, the other side {Score(board, 1 - SideOf(seat))}. ";
        if (StageOf(board) == Stage.Deal)
            return board.GetCount(HandNoCell) == 0 ? "Shuffle the cards and deal thirteen each." : $"{HandText(board)} {scores}Deal the next hand.";
        string tricks = $"Tricks: yours {Tricks(board, SideOf(seat))}, theirs {Tricks(board, 1 - SideOf(seat))}. {Capital(Card.SuitWords[Trumps(board)])} are trumps. ";
        var trick = Trick(board);
        if (trick.Count is 0 or Seats) return $"{scores}{tricks}Your lead.";
        string led = Card.SuitWords[Card.Suit(trick[0].Card)];
        return Hand(board, seat).Any(c => Card.Suit(c) == Card.Suit(trick[0].Card))
            ? $"{scores}{tricks}Follow suit: play one of your {led}."
            : $"{scores}{tricks}You have no {led}: trump, or throw any card.";
    }

    // ── Computer player ─────────────────────────────────────────────
    //
    // It sees only its own hand, the turned-up trump, the cards played, and who has shown out of a suit.
    // Easy plays at random. Medium plays by the old whist maxims: lead a winner, or low from its longest
    // suit; second hand low, third hand high; win as cheaply as it can, and don't beat its partner; with no
    // card of the suit led, trump if the other side is winning, else throw its lowest card. Hard plays each
    // legal card out against many deals of the unseen cards, everyone playing Medium's way, and keeps the
    // card that wins its side most tricks on average.

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        int side = SideOf(SeatOf(maximizer));
        return (Score(board, side) - Score(board, 1 - side)) * 20 + Tricks(board, side) - Tricks(board, 1 - side);
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!Turn(board, player)) return null;
        if (StageOf(board) == Stage.Deal) return Encode(DealFrom + _random.Next(Seeds), TrumpCardCell);
        int seat = SeatOf(player);
        var hand = Hand(board, seat);
        var legal = Legal(board, seat);
        var trick = Trick(board);
        if (trick.Count == Seats) trick = [];
        int card = difficulty switch
        {
            Difficulty.Easy => legal[_random.Next(legal.Count)],
            Difficulty.Hard when legal.Count > 1 => Simulate(board, seat, legal),
            _ => MediumPlay(seat, hand, legal, trick, Trumps(board), Played(board)),
        };
        return Encode(HandCell(seat, hand.IndexOf(card)), TrickCell(seat));
    }

    /// <summary>The cards played to finished tricks this hand: everything not in a hand or on the table.</summary>
    private static HashSet<int> Played(Board board)
    {
        var held = new HashSet<int>();
        for (int s = 0; s < Seats; s++) foreach (int c in Hand(board, s)) held.Add(c);
        if (board.GetCount(TrickCountCell) < Seats) foreach (var t in Trick(board)) held.Add(t.Card);
        return Enumerable.Range(0, Card.Count).Where(c => !held.Contains(c)).ToHashSet();
    }

    /// <summary>Whether a card is the highest of its suit still out, so it will win unless trumped.</summary>
    private static bool IsTop(int card, List<int> hand, ISet<int> played, IEnumerable<int> table) =>
        Enumerable.Range(Rank(card) + 1, 14 - Rank(card)).All(r =>
        {
            int c = Card.Of(Card.Suit(card), r == 14 ? 1 : r);
            return played.Contains(c) || hand.Contains(c) || table.Contains(c);
        });

    private static int MediumPlay(int seat, List<int> hand, List<int> legal, List<(int Seat, int Card)> trick, int trumps, ISet<int> played)
    {
        if (legal.Count == 1) return legal[0];
        var table = trick.Select(t => t.Card).ToList();
        if (trick.Count == 0)
        {
            // Lead a sure winner outside trumps, or with plenty of trumps draw them; otherwise low from the longest side suit.
            var winner = legal.Where(c => Card.Suit(c) != trumps && IsTop(c, hand, played, table)).OrderByDescending(Rank).FirstOrDefault(-1);
            if (winner >= 0) return winner;
            if (hand.Count(c => Card.Suit(c) == trumps) >= 5) return legal.Where(c => Card.Suit(c) == trumps).MaxBy(Rank);
            var side = legal.Where(c => Card.Suit(c) != trumps).ToList();
            if (side.Count == 0) side = legal;
            int longest = side.GroupBy(Card.Suit).MaxBy(g => g.Count())!.Key;
            return side.Where(c => Card.Suit(c) == longest).MinBy(Rank);
        }
        int winning = Winning(trick, trumps);
        bool partnerWinning = SideOf(winning) == SideOf(seat);
        int led = Card.Suit(trick[0].Card);
        bool following = Card.Suit(legal[0]) == led && legal.All(c => Card.Suit(c) == led);
        var beats = legal.Where(c => Winning([.. trick, (seat, c)], trumps) == seat).ToList();
        bool last = trick.Count == Seats - 1;
        if (following)
        {
            if (partnerWinning && (last || IsTop(trick.First(t => t.Seat == winning).Card, hand, played, table))) return legal.MinBy(Rank);
            if (beats.Count == 0) return legal.MinBy(Rank);
            if (trick.Count == 1) // second hand low, unless it holds the top card
            {
                var top = beats.Where(c => IsTop(c, hand, played, table)).ToList();
                return top.Count > 0 ? top.MinBy(Rank) : legal.MinBy(Rank);
            }
            return last ? beats.MinBy(Rank) : beats.MaxBy(Rank); // third hand high, fourth just enough
        }
        // No card of the suit led.
        if (!partnerWinning && beats.Count > 0) return beats.MinBy(Rank);
        var discards = legal.Where(c => Card.Suit(c) != trumps).ToList();
        if (discards.Count == 0) discards = legal;
        // Throw the lowest card from the shortest side suit.
        return discards.OrderBy(c => hand.Count(h => Card.Suit(h) == Card.Suit(c))).ThenBy(Rank).First();
    }

    private const int Samples = 40;

    private int Simulate(Board board, int seat, List<int> legal)
    {
        var mine = Hand(board, seat);
        var played = Played(board);
        var trick = Trick(board);
        if (trick.Count == Seats) trick = [];
        var table = trick.Select(t => t.Card).ToHashSet();
        var unseen = Enumerable.Range(0, Card.Count).Where(c => !played.Contains(c) && !mine.Contains(c) && !table.Contains(c)).ToList();
        var counts = Enumerable.Range(0, Seats).Select(s => Hand(board, s).Count).ToArray();
        var voids = Enumerable.Range(0, Seats).Select(s => board.GetCount(VoidStart + s)).ToArray();
        int trumps = Trumps(board), dealer = board.GetCount(DealerCell);
        int trumpCard = board.GetCount(TrumpCardCell) - 1; // still face up: the dealer holds it
        var tricks = new[] { Tricks(board, 0), Tricks(board, 1) };
        var score = new double[legal.Count];
        var rng = new Random(_random.Next());
        for (int n = 0; n < Samples; n++)
        {
            var hands = Guess(unseen, counts, voids, seat, dealer, trumpCard, rng);
            hands[seat] = [.. mine];
            for (int k = 0; k < legal.Count; k++)
            {
                var sim = new Sim(hands, trick, tricks, trumps, played);
                sim.Play(seat, legal[k]);
                sim.PlayOut();
                score[k] += sim.Tricks(SideOf(seat));
            }
        }
        double best = score.Max();
        var pool = Enumerable.Range(0, legal.Count).Where(k => score[k] >= best - 1e-9).ToList();
        return legal[pool[rng.Next(pool.Count)]];
    }

    private static List<int>[] Guess(List<int> unseen, int[] counts, int[] voids, int me, int dealer, int trumpCard, Random rng)
    {
        for (int attempt = 0; ; attempt++)
        {
            var pool = unseen.OrderBy(_ => rng.Next()).ToList();
            var hands = new List<int>[Seats];
            for (int s = 0; s < Seats; s++) hands[s] = [];
            if (trumpCard >= 0 && dealer != me && pool.Remove(trumpCard)) hands[dealer].Add(trumpCard);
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
        private readonly int[] _tricks;
        private readonly int _trumps;
        private readonly HashSet<int> _played;
        private int _next;

        public Sim(List<int>[] hands, List<(int Seat, int Card)> trick, int[] tricks, int trumps, ISet<int> played)
        {
            _hands = hands.Select(h => new List<int>(h)).ToArray();
            _trick = [.. trick];
            _tricks = [.. tricks];
            _trumps = trumps;
            _played = [.. played];
        }

        public int Tricks(int side) => _tricks[side];

        private List<int> Legal(int seat)
        {
            var hand = _hands[seat];
            if (_trick.Count == 0) return hand;
            var follow = hand.Where(c => Card.Suit(c) == Card.Suit(_trick[0].Card)).ToList();
            return follow.Count > 0 ? follow : hand;
        }

        public void Play(int seat, int card)
        {
            _hands[seat].Remove(card);
            _trick.Add((seat, card));
            _next = (seat + 1) % Seats;
            if (_trick.Count < Seats) return;
            int winner = Winning(_trick, _trumps);
            _tricks[SideOf(winner)]++;
            foreach (var t in _trick) _played.Add(t.Card);
            _trick.Clear();
            _next = winner;
        }

        public void PlayOut()
        {
            while (_hands.Any(h => h.Count > 0))
            {
                int seat = _next;
                var legal = Legal(seat);
                if (legal.Count == 0) break;
                Play(seat, MediumPlay(seat, _hands[seat], legal, _trick, _trumps, _played));
            }
        }
    }

    private static int Encode(int from, int to) => (from + 1) * 10000 + to;
}
