using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// Cribbage for two, as Pagat gives the six-card game, played to 121 (or a short game to 61):
/// <list type="bullet">
/// <item>The dealer gives six cards each. Each player puts two in the crib, which counts for the dealer.</item>
/// <item>The non-dealer's cut turns up the starter; a jack ("his heels") pegs the dealer 2.</item>
/// <item>The play: in turn, from the non-dealer, each lays a card and calls the running count, which can't
/// pass 31. Fifteen pegs 2 and 31 pegs 2; a pair 2, three of a kind 6, four 12; a run of three or more
/// (in any order) one per card. A player who can't play says go, and the other plays on while they can;
/// the last card before a go pegs 1. Then the count starts again. The last card of all pegs 1 (or 2 at 31).</item>
/// <item>The show: each hand (the four cards with the starter) counts fifteens 2, pairs 2, runs one per card,
/// a flush 4 (5 with the starter; the crib only with all five), and the jack of the starter's suit 1
/// ("his nobs"). The non-dealer counts first, then the dealer, then the dealer's crib.</item>
/// <item>The deal alternates, and the first to reach the target wins the moment they reach it.</item>
/// </list>
/// Each shuffle is part of its deal move (a seed), so replays, undo and shared games deal the same cards.
/// <para>
/// Board cells: a 20×20 grid with nothing to look at in grid order. Row 0 keeps the bookkeeping and the
/// scores; the stock's order (<see cref="StockStart"/>) and the crib (<see cref="CribStart"/>) are kept
/// secret; the cards of the current count wait in row 4 (<see cref="SeqStart"/>); row 7 holds the stock,
/// the starter, the crib pile and the spot to play on; row 8 the crib once shown; <see cref="PegStart"/>
/// the four pegs (each player's front and back peg, the count being the score + 1); and rows 10–11 each
/// seat's hand and the cards it has played. A card's count is the card (see <see cref="Card"/>) + 1.
/// </para>
/// </summary>
public sealed class CribbageRules : IGameRules, IAiMoveProvider, IGameActions, IPhaseDescriber, IMoveNotation
{
    public GameType Type => GameType.Cribbage;

    public const int Size = 20;
    public const int TurnCell = 0, StageCell = 1, DealerCell = 2, CountCell = 3, LastCell = 4, SeqLenCell = 5,
        ScoreStart = 6, ShowNonDealerCell = 10, ShowDealerCell = 11, ShowCribCell = 12, HeelsCell = 13, HandsDealtCell = 14, GoPointCell = 15;
    public const int StockStart = 20, SeqStart = 80, CribStart = 100;
    public const int StockCell = 145, StarterCell = 147, CribCell = 149, PlayCell = 151, CribShowStart = 160, PegStart = 170;
    public const int HandStart = 200, HandSlots = 6, PlayedStart = 220, PlayedSlots = 4;
    public const int DealFrom = 1000, Seeds = 100_000;
    public static readonly string[] Variants = ["Game to 121", "Short game to 61"];

    /// <summary>Where a deal stands: waiting to be dealt, players putting two in the crib, or the play.</summary>
    public enum Stage { Deal = 0, Discard = 1, Play = 2 }

    private readonly Random _random;

    public CribbageRules() : this(new Random()) { }

    public CribbageRules(Random random) => _random = random;

    private static bool IsValidBoard(Board board) => board.Size == Size && board.Depth == 1;

    public static int Target(Board board) => board.Variant == 1 ? 61 : 121;

    // ── Seats, cards and scores ─────────────────────────────────────

    public static int SeatOf(Player p) => (int)p - 1;
    public static Player PlayerAt(int seat) => (Player)(seat + 1);

    public static int HandCell(int seat, int slot) => HandStart + seat * HandSlots + slot;
    public static bool IsHandCell(int cell) => cell >= HandStart && cell < HandStart + 2 * HandSlots;
    public static int HandSeat(int cell) => (cell - HandStart) / HandSlots;
    public static int PlayedCell(int seat, int slot) => PlayedStart + seat * PlayedSlots + slot;
    public static bool IsPlayedCell(int cell) => cell >= PlayedStart && cell < PlayedStart + 2 * PlayedSlots;
    public static int PegCell(int seat, bool back) => PegStart + seat * 2 + (back ? 1 : 0);

    /// <summary>Cells whose counts would give hidden cards away: the stock's order and the crib.</summary>
    public static bool IsSecret(int cell) => cell >= StockStart && cell < StockStart + Card.Count || cell >= CribStart && cell < CribStart + 4;

    public static Stage StageOf(Board board) => (Stage)board.GetCount(StageCell);
    public static Player ToMove(Board board) => PlayerAt(board.GetCount(TurnCell));
    public static int Score(Board board, int seat) => board.GetCount(ScoreStart + seat);
    public static int RunningCount(Board board) => board.GetCount(CountCell);

    /// <summary>A card's value in the count: aces 1, court cards 10, the rest their pips.</summary>
    public static int Value(int card) => Math.Min(Card.Rank(card), 10);

    private static List<int> Cards(Board board, Func<int, int> cell, int slots)
    {
        var cards = new List<int>();
        for (int j = 0; j < slots && board.GetCount(cell(j)) > 0; j++) cards.Add(board.GetCount(cell(j)) - 1);
        return cards;
    }

    public static List<int> Hand(Board board, int seat) => Cards(board, j => HandCell(seat, j), HandSlots);
    public static List<int> Played(Board board, int seat) => Cards(board, j => PlayedCell(seat, j), PlayedSlots);
    public static List<int> Sequence(Board board) => Enumerable.Range(0, board.GetCount(SeqLenCell)).Select(i => board.GetCount(SeqStart + i) - 1).ToList();
    private static List<int> Crib(Board board) => Enumerable.Range(0, 4).Select(i => board.GetCount(CribStart + i) - 1).Where(c => c >= 0).ToList();
    public static int Starter(Board board) => board.GetCount(StarterCell) - 1;

    private static void SetRow(Board board, Func<int, int> cell, int slots, IReadOnlyList<int> cards, Player owner)
    {
        for (int j = 0; j < slots; j++)
        {
            int c = cell(j);
            board.UndoMove(c);
            board.SetCount(c, 0);
            if (j >= cards.Count) continue;
            board.MakeMove(c, owner, PieceType.Pawn);
            board.SetCount(c, cards[j] + 1);
        }
    }

    private static void SetHand(Board board, int seat, IEnumerable<int> cards) =>
        SetRow(board, j => HandCell(seat, j), HandSlots, cards.OrderBy(c => Card.Rank(c)).ThenBy(Card.Suit).ToList(), PlayerAt(seat));

    private static void SetPile(Board board, int cell, int count)
    {
        board.UndoMove(cell);
        if (count > 0) board.MakeMove(cell, Player.None, PieceType.Pawn);
        board.SetCount(cell, count);
    }

    private static void SetCard(Board board, int cell, int card)
    {
        board.UndoMove(cell);
        board.SetCount(cell, 0);
        if (card < 0) return;
        board.MakeMove(cell, Player.None, PieceType.Pawn);
        board.SetCount(cell, card + 1);
    }

    /// <summary>Pegs points for a seat: the back peg jumps to where the front one was. Returns true if that wins.</summary>
    private static bool Peg(Board board, int seat, int points)
    {
        if (points <= 0) return Won(board);
        int before = Score(board, seat), after = Math.Min(before + points, Target(board));
        board.SetCount(ScoreStart + seat, after);
        board.SetCount(ScoreStart + 2 + seat, before);
        ShowPegs(board, seat);
        return Won(board);
    }

    private static void ShowPegs(Board board, int seat)
    {
        foreach (var (back, score) in new[] { (false, Score(board, seat)), (true, board.GetCount(ScoreStart + 2 + seat)) })
        {
            int cell = PegCell(seat, back);
            board.UndoMove(cell);
            board.MakeMove(cell, PlayerAt(seat), PieceType.Pawn);
            board.SetCount(cell, score + 1);
        }
    }

    private static bool Won(Board board) => Score(board, 0) >= Target(board) || Score(board, 1) >= Target(board);

    // ── Scoring ─────────────────────────────────────────────────────

    /// <summary>What the last card played pegs: fifteen or 31, a pair or more, and a run, from the cards of this count.</summary>
    public static int PegPoints(IReadOnlyList<int> seq)
    {
        int count = seq.Sum(Value), points = count is 15 or 31 ? 2 : 0;
        int same = 1;
        while (same < seq.Count && Card.Rank(seq[^(same + 1)]) == Card.Rank(seq[^1])) same++;
        points += same switch { 2 => 2, 3 => 6, 4 => 12, _ => 0 };
        for (int n = seq.Count; n >= 3; n--)
        {
            var ranks = seq.Skip(seq.Count - n).Select(c => Card.Rank(c)).ToList();
            if (ranks.Distinct().Count() == n && ranks.Max() - ranks.Min() == n - 1) { points += n; break; }
        }
        return points;
    }

    /// <summary>A hand's count in the show: four cards with the starter (<paramref name="starter"/> -1 for none).</summary>
    public static int ShowPoints(IReadOnlyList<int> hand, int starter, bool crib = false)
    {
        var all = starter >= 0 ? hand.Append(starter).ToList() : hand.ToList();
        int points = 0;
        for (int mask = 1; mask < 1 << all.Count; mask++)
        {
            int sum = 0;
            for (int i = 0; i < all.Count; i++) if ((mask >> i & 1) == 1) sum += Value(all[i]);
            if (sum == 15) points += 2;
        }
        var byRank = all.GroupBy(c => Card.Rank(c)).ToDictionary(g => g.Key, g => g.Count());
        points += byRank.Values.Sum(n => n * (n - 1)); // each pair 2
        for (int lo = 1; lo <= 11; lo++)
        {
            if (byRank.ContainsKey(lo - 1)) continue; // only from the start of a run
            int len = 0, ways = 1;
            while (byRank.TryGetValue(lo + len, out int n)) { ways *= n; len++; }
            if (len >= 3) points += len * ways;
        }
        if (hand.Count == 4 && hand.All(c => Card.Suit(c) == Card.Suit(hand[0])))
        {
            bool five = starter >= 0 && Card.Suit(starter) == Card.Suit(hand[0]);
            if (five) points += 5;
            else if (!crib) points += 4;
        }
        if (starter >= 0 && hand.Any(c => Card.Rank(c) == 11 && Card.Suit(c) == Card.Suit(starter))) points += 1;
        return points;
    }

    // ── Setting up ──────────────────────────────────────────────────

    public void InitializeBoard(Board board)
    {
        if (!IsValidBoard(board)) return;
        SetPile(board, StockCell, Card.Count);
        for (int seat = 0; seat < 2; seat++) ShowPegs(board, seat);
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
        int other = 1 - dealer;
        for (int seat = 0; seat < 2; seat++) SetRow(board, j => PlayedCell(seat, j), PlayedSlots, [], PlayerAt(seat));
        SetRow(board, j => CribShowStart + j, 4, [], Player.None);
        for (int i = 0; i < 20; i++) board.SetCount(SeqStart + i, 0);
        for (int i = 0; i < 4; i++) board.SetCount(CribStart + i, 0);
        SetHand(board, other, pack.Take(6));
        SetHand(board, dealer, pack.Skip(6).Take(6));
        var stock = pack.Skip(12).ToList();
        for (int i = 0; i < Card.Count; i++) board.SetCount(StockStart + i, i < stock.Count ? stock[i] + 1 : 0);
        SetPile(board, StockCell, stock.Count);
        SetPile(board, CribCell, 0);
        SetCard(board, StarterCell, -1);
        // The last show's counts stay, for the prompt to recall while the next hand is thrown.
        foreach (int cell in new[] { CountCell, LastCell, SeqLenCell, HeelsCell })
            board.SetCount(cell, 0);
        board.SetCount(DealerCell, dealer);
        board.SetCount(HandsDealtCell, board.GetCount(HandsDealtCell) + 1);
        board.SetCount(StageCell, (int)Stage.Discard);
        board.SetCount(TurnCell, other);
    }

    /// <summary>
    /// Lays out a deal as given (for tests): both hands, the starter and the crib, with the play under way
    /// at the given scores, <paramref name="turn"/> to play and <paramref name="dealer"/> dealing.
    /// </summary>
    public static void Arrange(Board board, IReadOnlyList<int> x, IReadOnlyList<int> o, int starter, IReadOnlyList<int> crib,
        int dealer = 0, int turn = 1, int scoreX = 0, int scoreO = 0, Stage stage = Stage.Play)
    {
        SetHand(board, 0, x);
        SetHand(board, 1, o);
        for (int i = 0; i < 4; i++) board.SetCount(CribStart + i, i < crib.Count ? crib[i] + 1 : 0);
        SetPile(board, CribCell, crib.Count);
        SetCard(board, StarterCell, starter);
        board.SetCount(DealerCell, dealer);
        board.SetCount(TurnCell, turn);
        board.SetCount(StageCell, (int)stage);
        board.SetCount(ScoreStart, scoreX);
        board.SetCount(ScoreStart + 1, scoreO);
        board.SetCount(HandsDealtCell, 1);
        for (int seat = 0; seat < 2; seat++) ShowPegs(board, seat);
    }

    // ── Moves ───────────────────────────────────────────────────────

    private static bool Fits(Board board, int card) => RunningCount(board) + Value(card) <= 31;

    private static bool CanPlay(Board board, int seat) => Hand(board, seat).Any(c => Fits(board, c));

    private static IEnumerable<int> Destinations(Board board, int from, Player player)
    {
        int seat = SeatOf(player);
        switch (StageOf(board))
        {
            case Stage.Deal:
                if (from >= DealFrom && from < DealFrom + Seeds) yield return StockCell;
                break;
            case Stage.Discard:
                if (IsHandCell(from) && HandSeat(from) == seat && board.GetCount(from) > 0) yield return CribCell;
                break;
            case Stage.Play:
                if (IsHandCell(from) && HandSeat(from) == seat && board.GetCount(from) > 0 && Fits(board, board.GetCount(from) - 1)) yield return PlayCell;
                break;
        }
    }

    private static IEnumerable<int> Sources(Board board, Player player)
    {
        int seat = SeatOf(player);
        for (int j = 0; j < HandSlots; j++)
        {
            int cell = HandCell(seat, j);
            if (board.GetCount(cell) == 0) break;
            if (Destinations(board, cell, player).Any()) yield return cell;
        }
    }

    private static bool Turn(Board board, Player player) =>
        IsValidBoard(board) && player is Player.X or Player.O && ToMove(board) == player && !Won(board);

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!Turn(board, player)) return [];
        return StageOf(board) == Stage.Deal ? [DealFrom] : Sources(board, player).ToList();
    }

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player) =>
        Turn(board, player) ? Destinations(board, from, player).ToList() : [];

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!Turn(board, player) || StageOf(board) != Stage.Deal) return [];
        string label = board.GetCount(HandsDealtCell) == 0 ? "🃏 Shuffle and deal" : "🃏 Deal the next hand";
        return [new GameAction(label, DealFrom + _random.Next(Seeds), StockCell, Primary: true, Cell: StockCell)];
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        Apply(board, from, to, player);
    }

    private static void Apply(Board board, int from, int to, Player player)
    {
        int seat = SeatOf(player), other = 1 - seat;
        if (from >= DealFrom) { Deal(board, from - DealFrom, seat); return; }
        int card = board.GetCount(from) - 1;
        var hand = Hand(board, seat);
        hand.Remove(card);
        SetHand(board, seat, hand);

        if (StageOf(board) == Stage.Discard)
        {
            var crib = Crib(board);
            board.SetCount(CribStart + crib.Count, card + 1);
            SetPile(board, CribCell, crib.Count + 1);
            if (hand.Count > 4) return; // a second card to put in
            int dealer = board.GetCount(DealerCell);
            if (seat != dealer) { board.SetCount(TurnCell, dealer); return; }
            Cut(board);
            return;
        }

        // The play.
        var played = Played(board, seat);
        board.SetCount(PlayedCell(seat, played.Count), 0);
        board.MakeMove(PlayedCell(seat, played.Count), player, PieceType.Pawn);
        board.SetCount(PlayedCell(seat, played.Count), card + 1);
        int n = board.GetCount(SeqLenCell);
        board.SetCount(SeqStart + n, card + 1);
        board.SetCount(SeqLenCell, n + 1);
        board.SetCount(CountCell, RunningCount(board) + Value(card));
        board.SetCount(LastCell, seat + 1);
        board.SetCount(GoPointCell, 0);
        if (Peg(board, seat, PegPoints(Sequence(board)))) return;
        Advance(board, seat, other);
    }

    /// <summary>After the deal's discards, the cut: the starter turned up, his heels for the dealer, and the play begins.</summary>
    private static void Cut(Board board)
    {
        int dealer = board.GetCount(DealerCell);
        int left = board.GetCount(StockCell);
        // The non-dealer cuts: any card of the stock would do, and with a fair shuffle the middle one is as good as any.
        int at = left / 2, starter = board.GetCount(StockStart + at) - 1;
        for (int i = at; i < left - 1; i++) board.SetCount(StockStart + i, board.GetCount(StockStart + i + 1));
        board.SetCount(StockStart + left - 1, 0);
        SetPile(board, StockCell, left - 1);
        SetCard(board, StarterCell, starter);
        board.SetCount(StageCell, (int)Stage.Play);
        board.SetCount(TurnCell, 1 - dealer);
        if (Card.Rank(starter) == 11)
        {
            board.SetCount(HeelsCell, 2);
            Peg(board, dealer, 2);
        }
    }

    /// <summary>Who plays next: the other player if they can, else the same one; if neither can, a go, and a new count.</summary>
    private static void Advance(Board board, int seat, int other)
    {
        bool reset = RunningCount(board) == 31;
        bool allPlayed = Hand(board, 0).Count == 0 && Hand(board, 1).Count == 0;
        if (allPlayed)
        {
            if (!reset) board.SetCount(GoPointCell, 1);
            if (!reset && Peg(board, seat, 1)) return; // the last card
            Show(board);
            return;
        }
        if (!reset)
        {
            if (CanPlay(board, other)) { board.SetCount(TurnCell, other); return; }
            if (CanPlay(board, seat)) { board.SetCount(TurnCell, seat); return; }
            board.SetCount(GoPointCell, 1);
            if (Peg(board, seat, 1)) return; // a go
        }
        NewCount(board);
        board.SetCount(TurnCell, Hand(board, other).Count > 0 ? other : seat);
    }

    private static void NewCount(Board board)
    {
        int n = board.GetCount(SeqLenCell);
        for (int i = 0; i < n; i++) board.SetCount(SeqStart + i, 0);
        board.SetCount(SeqLenCell, 0);
        board.SetCount(CountCell, 0);
    }

    /// <summary>The show: the non-dealer's hand, the dealer's, then the crib; the first to reach the target wins at once.</summary>
    private static void Show(Board board)
    {
        int dealer = board.GetCount(DealerCell), pone = 1 - dealer, starter = Starter(board);
        NewCount(board);
        var crib = Crib(board);
        SetRow(board, j => CribShowStart + j, 4, crib, PlayerAt(dealer));
        for (int i = 0; i < 4; i++) board.SetCount(CribStart + i, 0);
        SetPile(board, CribCell, 0);
        int first = ShowPoints(Played(board, pone), starter), second = ShowPoints(Played(board, dealer), starter), cribPoints = ShowPoints(crib, starter, crib: true);
        board.SetCount(ShowNonDealerCell, first + 1);
        board.SetCount(ShowDealerCell, second + 1);
        board.SetCount(ShowCribCell, cribPoints + 1);
        board.SetCount(StageCell, (int)Stage.Deal);
        board.SetCount(TurnCell, pone); // the deal passes
        if (Peg(board, pone, first)) return;
        if (Peg(board, dealer, second)) return;
        Peg(board, dealer, cribPoints);
    }

    // ── Result ──────────────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!IsValidBoard(board)) return GameResult.InProgress;
        if (Score(board, 0) >= Target(board)) return GameResult.XWins;
        if (Score(board, 1) >= Target(board)) return GameResult.OWins;
        return GameResult.InProgress;
    }

    public string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (!IsValidBoard(board) || CheckResult(board) == GameResult.InProgress) return null;
        int winner = Score(board, 0) >= Target(board) ? 0 : 1, loser = 1 - winner;
        int behind = Score(board, loser);
        string skunk = behind < Target(board) - 60 ? " A double skunk!" : behind < Target(board) - 30 ? " A skunk!" : "";
        return $"{name(PlayerAt(winner))} pegs out: {Target(board)} to {behind}.{skunk}";
    }

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    // ── Notation and prompts ────────────────────────────────────────

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        if (from >= DealFrom) return before.GetCount(HandsDealtCell) == 0 ? "shuffles and deals" : "deals the next hand";
        if (to == CribCell)
        {
            if (StageOf(after) != Stage.Play) return "puts a card in the crib";
            string cut = Card.Name(Starter(after));
            return after.GetCount(HeelsCell) > 0 ? $"puts a card in the crib; the cut is the {cut}: his heels, 2 for the dealer" : $"puts a card in the crib; the cut is the {cut}";
        }
        if (to != PlayCell) return null;
        int card = before.GetCount(from) - 1;
        var seq = Sequence(before).Append(card).ToList();
        int count = seq.Sum(Value), points = PegPoints(seq);
        bool shown = StageOf(after) == Stage.Deal || CheckResult(after) != GameResult.InProgress && Played(after, 0).Count + Played(after, 1).Count == 8;
        string text = $"plays the {Card.Name(card)}: {count}";
        if (points > 0) text += count is 15 or 31 && points == 2 ? $", {(count == 15 ? "fifteen" : "thirty-one")} for 2" : $", {points} for the play";
        if (after.GetCount(GoPointCell) == 1) text += shown ? ", 1 for the last card" : ", 1 for the go";
        if (StageOf(after) == Stage.Deal) text += ". The show: " + ShowText(after, p => p == Player.X ? "X's" : "O's");
        return text;
    }

    /// <summary>The last show in words, each side named by <paramref name="whose"/>: "O's hand 8, X's hand 4, X's crib 6."</summary>
    public static string ShowText(Board board, Func<Player, string> whose)
    {
        // Once the next hand is dealt, the last show was the other dealer's.
        int dealer = StageOf(board) == Stage.Deal ? board.GetCount(DealerCell) : 1 - board.GetCount(DealerCell), pone = 1 - dealer;
        return $"{whose(PlayerAt(pone))} hand {board.GetCount(ShowNonDealerCell) - 1}, {whose(PlayerAt(dealer))} hand {board.GetCount(ShowDealerCell) - 1}, {whose(PlayerAt(dealer))} crib {board.GetCount(ShowCribCell) - 1}.";
    }

    public string? DescribePhase(Board board, Player toMove)
    {
        if (!IsValidBoard(board) || Won(board) || ToMove(board) != toMove) return null;
        int seat = SeatOf(toMove), dealer = board.GetCount(DealerCell);
        string scores = $"X {Score(board, 0)} · O {Score(board, 1)}. ";
        return StageOf(board) switch
        {
            Stage.Deal when board.GetCount(HandsDealtCell) == 0 => "Shuffle the cards and deal six each.",
            Stage.Deal => $"The show: {ShowText(board, p => p == toMove ? "your" : p == Player.X ? "X's" : "O's")} {scores}Deal the next hand.",
            Stage.Discard when board.GetCount(ShowNonDealerCell) > 0 => $"Last show: {ShowText(board, p => p == toMove ? "your" : p == Player.X ? "X's" : "O's")} {scores}Put {Hand(board, seat).Count - 4} card{(Hand(board, seat).Count - 4 == 1 ? "" : "s")} in {(seat == dealer ? "your" : "the dealer's")} crib.",
            Stage.Discard => $"{scores}Put {Hand(board, seat).Count - 4} card{(Hand(board, seat).Count - 4 == 1 ? "" : "s")} in {(seat == dealer ? "your" : "the dealer's")} crib.",
            _ => $"{scores}The count is {RunningCount(board)}. Play a card that keeps it at 31 or under.",
        };
    }

    // ── Computer player ─────────────────────────────────────────────
    //
    // It sees only its own cards, the starter, and the cards played. Easy throws and plays at random.
    // Medium keeps the four cards that score best on their own, and in the play takes the most points now,
    // keeping off 5 and 21 (a ten makes 15 or 31). Hard keeps the four that score best on average over every
    // starter it could cut, counting what its throw gives the crib, and in the play also weighs the best
    // reply its opponent could make with the cards it hasn't seen.

    public int HeuristicEvaluate(Board board, Player maximizer)
    {
        if (!IsValidBoard(board)) return 0;
        int me = SeatOf(maximizer);
        return Score(board, me) - Score(board, 1 - me);
    }

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!Turn(board, player)) return null;
        if (StageOf(board) == Stage.Deal) return Encode(DealFrom + _random.Next(Seeds), StockCell);
        int seat = SeatOf(player);
        var hand = Hand(board, seat);
        int Cell(int card) => HandCell(seat, hand.IndexOf(card));
        if (StageOf(board) == Stage.Discard)
        {
            int pick = difficulty == Difficulty.Easy ? hand[_random.Next(hand.Count)] : Throw(board, seat, hand, difficulty == Difficulty.Hard);
            return Encode(Cell(pick), CribCell);
        }
        var options = hand.Where(c => Fits(board, c)).ToList();
        if (options.Count == 0) return null;
        if (difficulty == Difficulty.Easy) return Encode(Cell(options[_random.Next(options.Count)]), PlayCell);
        var seq = Sequence(board);
        var unseen = Unseen(board, seat);
        double best = double.MinValue;
        int choice = options[0];
        foreach (int c in options.OrderBy(_ => _random.Next()))
        {
            var after = seq.Append(c).ToList();
            int count = after.Sum(Value);
            double score = PegPoints(after) * 10;
            if (count is 5 or 21) score -= 8;
            if (difficulty == Difficulty.Hard && count < 31)
            {
                // The opponent's best reply, averaged over the cards it could hold.
                double reply = unseen.Where(u => count + Value(u) <= 31).Sum(u => PegPoints(after.Append(u).ToList()));
                score -= reply * 10.0 * Math.Min(4, Hand(board, 1 - seat).Count) / Math.Max(1, unseen.Count);
                // Keep a low card back to play on after a go.
                if (Hand(board, seat).Count > 1) score += hand.Where(x => x != c).Min(Value) <= 4 ? 1 : 0;
            }
            else score += Value(c) * 0.1; // get the big cards out
            if (score > best) { best = score; choice = c; }
        }
        return Encode(Cell(choice), PlayCell);
    }

    private static List<int> Unseen(Board board, int seat)
    {
        var seen = new HashSet<int>(Hand(board, seat));
        for (int s = 0; s < 2; s++) foreach (int c in Played(board, s)) seen.Add(c);
        if (Starter(board) >= 0) seen.Add(Starter(board));
        return Enumerable.Range(0, Card.Count).Where(c => !seen.Contains(c)).ToList();
    }

    /// <summary>The card to throw to the crib: the one that leaves the best four (with the cards already thrown).</summary>
    private int Throw(Board board, int seat, List<int> hand, bool hard)
    {
        int throws = hand.Count - 4;
        bool mine = seat == board.GetCount(DealerCell);
        var unseen = Enumerable.Range(0, Card.Count).Where(c => !hand.Contains(c)).ToList();
        double best = double.MinValue;
        List<int> bestThrow = [hand[0]];
        foreach (var toss in Subsets(hand, throws))
        {
            var keep = hand.Except(toss).ToList();
            double value = hard ? unseen.Average(s => ShowPoints(keep, s)) : ShowPoints(keep, -1);
            double crib = CribGuess(toss);
            value += mine ? crib : -crib;
            value += _random.NextDouble() * 0.01;
            if (value > best) { best = value; bestThrow = toss; }
        }
        return bestThrow[0];
    }

    /// <summary>A rough worth of cards thrown to a crib: fives, pairs, fifteens and near-runs.</summary>
    private static double CribGuess(List<int> toss)
    {
        double v = toss.Count(c => Card.Rank(c) == 5) * 2;
        if (toss.Count == 2)
        {
            int a = toss[0], b = toss[1];
            if (Card.Rank(a) == Card.Rank(b)) v += 2;
            if (Value(a) + Value(b) == 15) v += 2;
            if (Math.Abs(Card.Rank(a) - Card.Rank(b)) is 1 or 2) v += 1;
        }
        return v;
    }

    private static IEnumerable<List<int>> Subsets(List<int> cards, int k)
    {
        if (k == 1) { foreach (int c in cards) yield return [c]; yield break; }
        for (int i = 0; i < cards.Count; i++)
            for (int j = i + 1; j < cards.Count; j++)
                yield return [cards[i], cards[j]];
    }

    private static int Encode(int from, int to) => (from + 1) * 10000 + to;
}
