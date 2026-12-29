using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// The shared part of the traditional card games: dealing from a seed kept in the move, playing by a click on a
/// card and its place, buttons for calls, picking several cards for one play, what is hidden from whom, and a
/// computer player that plays each choice out against many deals of the cards it can't see.
/// <para>
/// A game says what it does with a <see cref="CardTable"/> and small whole-number codes: a code under
/// <see cref="CardTable.Cards"/> plays that card, the others are calls or plays of its own. Codes with a card and
/// a cell (<see cref="PlayedTo"/>) are played on the board, codes with cards to pick (<see cref="CardsOf"/>) by
/// picking them and pressing Play, and the rest are buttons.
/// </para>
/// <para>
/// Moves: the deal is <c>from = <see cref="DealFrom"/> + seed</c>, a card <c>its hand cell → the target cell</c>,
/// picking a card up or putting it back <c>−1 → its hand cell</c>, and any other code from <see cref="CodeFrom"/> up.
/// </para>
/// </summary>
public abstract class CardRules(Random random) : IGameRules, IAiMoveProvider, IGameActions, IPhaseDescriber, IMoveNotation, ICellLook, IPartnerships
{
    public const int Size = CardTable.Size, DealFrom = 1000, Seeds = 100_000, CodeFrom = 200_000, CodeStride = 14_000;
    /// <summary>The stage every game waits for a deal in.</summary>
    public const int DealStage = 0;

    protected Random Random { get; } = random;

    // ── What a game provides ────────────────────────────────────────

    public abstract GameType Type { get; }
    /// <summary>The pack its faces are drawn from.</summary>
    public virtual Pack Pack => Pack.French;
    protected abstract bool PlaysWith(int players);

    /// <summary>Deals a hand on a cleared table, and sets the stage and the seat to begin. The dealer is already set.</summary>
    protected abstract void DealHand(CardTable t, Random rng);

    /// <summary>What the seat to move may do.</summary>
    public abstract IReadOnlyList<int> Moves(CardTable t);

    /// <summary>Does it: the cards move, the turn and stage follow, and a finished hand is scored (stage 0).</summary>
    public abstract void Play(CardTable t, int code);

    /// <summary>The seat that has won the game (for partners, the side's first seat), −1 for none yet, or −2 for a draw.</summary>
    protected abstract int Winner(CardTable t);

    /// <summary>How well the hand is going for a seat, so that the best choice is the one with the highest average at its end.</summary>
    protected abstract double Value(CardTable t, int seat);

    /// <summary>The Medium computer's choice, from its own hand and what everyone has seen.</summary>
    protected abstract int Policy(CardTable t, IReadOnlyList<int> moves, Random rng);

    /// <summary>What a code's button says.</summary>
    protected virtual string Label(CardTable t, int code) => "Play";
    /// <summary>A cell of the table that does the same as a code's button when clicked, or null.</summary>
    protected virtual int? ButtonCell(CardTable t, int code) => null;
    /// <summary>Whether a code's button is the one to stand out.</summary>
    protected virtual bool IsMain(CardTable t, int code) => false;
    /// <summary>What a code did, for the list of moves ("bids 7 hearts").</summary>
    protected abstract string Tell(CardTable before, CardTable after, int code);
    /// <summary>What the seat to move should do.</summary>
    protected abstract string Prompt(CardTable t, Func<int, string> name);
    /// <summary>The score and what is left to know between hands.</summary>
    protected abstract string ScoreText(CardTable t, Func<int, string> name);
    /// <summary>How the last hand ended, for the prompt before the next deal.</summary>
    protected virtual string HandText(CardTable t, Func<int, string> name) => "";

    /// <summary>The card and the cell it is played to, for a code played on the board; null for the rest.</summary>
    protected virtual (int Card, int Cell)? PlayedTo(CardTable t, int code) => code < CardTable.Cards ? (code, CardTable.TableCell(t.Turn)) : null;
    /// <summary>The cards to pick for a code that plays several, or null.</summary>
    protected virtual IReadOnlyList<int>? CardsOf(CardTable t, int code) => null;
    /// <summary>Whether the player picks cards in this position.</summary>
    protected virtual bool Picks(CardTable t) => false;
    /// <summary>Whether only one card is picked at a time, to choose among what it can do.</summary>
    protected virtual bool PicksOne => false;
    protected virtual bool SinglePick(CardTable t) => PicksOne;
    /// <summary>Whether the cards picked are the ones a code plays; a game may let equal cards stand in for each other.</summary>
    protected virtual bool PickFits(CardTable t, int code, IReadOnlyList<int> cards) => t.Picked.SetEquals(cards);
    /// <summary>The order of a hand, lowest first.</summary>
    protected virtual int SortKey(CardTable t, int card) => SuitOrder(Card.Suit(card)) * 20 + (Card.Rank(card) == 1 ? 14 : Card.Rank(card));
    /// <summary>Whether, as far as everyone can tell, a seat may hold a card.</summary>
    protected virtual bool MayHold(CardTable t, int seat, int card) => (t.Voids(seat) >> SuitOf(t, card) & 1) == 0;
    /// <summary>The suit a card counts as (trumps may be a suit of their own).</summary>
    protected virtual int SuitOf(CardTable t, int card) => Card.Suit(card);
    /// <summary>The moves worth playing out for the Hard computer.</summary>
    protected virtual IReadOnlyList<int> Candidates(CardTable t, IReadOnlyList<int> moves, Random rng) => moves;
    protected virtual int Samples => 40;
    protected virtual int ThinkMs => 450;
    /// <summary>Whether the seats opposite each other play together, with this many players.</summary>
    protected virtual bool Partners(int players) => false;
    /// <summary>The same for a table, where the rule set decides.</summary>
    protected virtual bool Partners(CardTable t) => Partners(t.Players);
    /// <summary>The names of the side that has won, for a side of partners.</summary>
    protected virtual string SideNames(CardTable t, int seat, Func<int, string> name) =>
        t.Players == 6 ? $"{name(seat)}, {name(seat + 2)} and {name(seat + 4)}" : $"{name(seat)} and {name(seat + 2)}";
    protected virtual string DealLabel => "🃏 Shuffle and deal";
    /// <summary>How a cell of the table reads, when the game knows better than "on the table".</summary>
    protected virtual string? TableWord(int slot) => null;

    protected static int SuitOrder(int suit) => suit switch { 3 => 0, 1 => 1, 0 => 2, _ => 3 }; // clubs, hearts, spades, diamonds

    // ── The board ───────────────────────────────────────────────────

    protected virtual bool Valid(Board board) => board.Size == Size && board.Depth == 1 && PlaysWith(board.Players);
    protected static int SeatOf(Player p) => (int)p - 1;

    public bool ArePartners(Board board, Player a, Player b) => Valid(board) && Partners(CardTable.Load(board)) && SeatOf(a) % 2 == SeatOf(b) % 2;

    // A separate range in the recorded deal move keeps old seeded replays deterministic.
    protected virtual int DealVersionSlot(CardTable t) => -1;
    protected virtual int DealLimit(CardTable t) => DealVersionSlot(t) >= 0 ? CodeFrom : DealFrom + Seeds;
    protected virtual int FirstDeal(CardTable t) => DealVersionSlot(t) >= 0 ? DealFrom + Seeds : DealFrom;
    protected virtual void ClearForDeal(CardTable t, int seed) => t.Clear();
    private int NewDeal(CardTable t)
    {
        if (t.HandNo == 0) return Random.Next(FirstDeal(t), DealLimit(t));
        int slot = DealVersionSlot(t);
        return slot >= 0 && t.Numbers[slot] != 0
            ? DealFrom + Seeds + Random.Next(CodeFrom - DealFrom - Seeds) : DealFrom + Random.Next(Seeds);
    }

    public virtual void InitializeBoard(Board board) { }

    private bool Turn(Board board, Player player, out CardTable t)
    {
        t = null!;
        if (!Valid(board) || player == Player.None) return false;
        int seat = board.GetCount(CardTable.NumberStart) / 2;
        if ((board.GetCount(CardTable.DoubledCell) > 0 ? seat % 2 : seat) != SeatOf(player)) return false; // the seat to move is the first number
        t = CardTable.Load(board);
        return !(t.Stage == DealStage && Winner(t) != -1);
    }

    private static int CellOf(CardTable t, int card) => CardTable.HandCell(t.Turn, t.Hands[t.Turn].IndexOf(card));

    private (int From, int To) MoveOf(CardTable t, int code) => PlayedTo(t, code) is { } target && t.Hands[t.Turn].Contains(target.Card)
        ? (CellOf(t, target.Card), target.Cell)
        : (CodeFrom + code % CodeStride, code / CodeStride);

    /// <summary>The code a move stands for, or −1.</summary>
    private int CodeOf(CardTable t, int from, int to)
    {
        from = DecodeSource(t, from);
        if (from >= CodeFrom)
        {
            int code = from - CodeFrom + to * CodeStride;
            return (ExtraDestinations(t, from)?.Contains(to) ?? Moves(t).Contains(code)) && MoveOf(t, code) == (from, to) ? code : -1;
        }
        if (!CardTable.IsHandCell(from) || CardTable.HandSeat(from) != t.Turn) return -1;
        from = First(t, from);
        foreach (int code in Moves(t)) if (MoveOf(t, code) == (from, to)) return code;
        return -1;
    }

    public IReadOnlyList<int> GetAvailableMoves(Board board, Player player)
    {
        if (!Turn(board, player, out var t)) return [];
        if (t.Stage == DealStage) return [t.HandNo == 0 ? FirstDeal(t) : DealFrom];
        if (Picks(t)) return [-1];
        var from = Moves(t).Select(c => MoveOf(t, c).From).Distinct().ToList();
        var hand = t.Hands[t.Turn];
        for (int k = 1; k < hand.Count; k++) // a second tile like the first can be clicked too
            if (First(t, CardTable.HandCell(t.Turn, k)) is var first && first != CardTable.HandCell(t.Turn, k) && from.Contains(first)) from.Add(CardTable.HandCell(t.Turn, k));
        return from;
    }

    /// <summary>In a pack with several cards alike, the first cell of the hand that holds the same card as this one.</summary>
    private static int First(CardTable t, int from) =>
        CardTable.IsHandCell(from) && CardTable.HandSeat(from) == t.Turn && CardTable.HandSlot(from) < t.Hands[t.Turn].Count ? CellOf(t, t.Hands[t.Turn][CardTable.HandSlot(from)]) : from;

    // A private choice can travel with a card without adding a turn.
    protected virtual int DecodeSource(CardTable t, int from) => from;

    // Number pickers can supply a range without enumerating every amount as a button.
    protected virtual IReadOnlyList<int>? ExtraDestinations(CardTable t, int from) => null;

    public IReadOnlyList<int> GetValidDestinations(Board board, int from, Player player)
    {
        if (!Turn(board, player, out var t)) return [];
        if (t.Stage == DealStage) return from >= DealFrom && from < DealLimit(t) ? [CardTable.StockCell] : [];
        if (from == -1) return Picks(t) ? Enumerable.Range(0, t.Hands[t.Turn].Count).Select(k => CardTable.HandCell(t.Turn, k)).ToList() : [];
        if (ExtraDestinations(t, from) is { } extra) return extra;
        from = First(t, from);
        return Moves(t).Select(c => MoveOf(t, c)).Where(m => m.From == from).Select(m => m.To).Distinct().ToList();
    }

    public void ExecuteMove(Board board, int from, int to, Player player)
    {
        if (!GetValidDestinations(board, from, player).Contains(to)) throw new InvalidOperationException("That move isn't allowed.");
        var t = CardTable.Load(board);
        if (from == -1)
        {
            int card = t.Hands[t.Turn][CardTable.HandSlot(to)];
            if (!t.Picked.Remove(card))
            {
                if (SinglePick(t)) t.Picked.Clear();
                t.Picked.Add(card);
            }
        }
        else if (t.Stage == DealStage) DealFromSeed(t, from - DealFrom);
        else
        {
            int code = CodeOf(t, from, to);
            Play(t, code); // it may look at the cards picked
            t.Picked.Clear();
            Sort(t);
        }
        t.Save(board);
    }

    internal void DealFromSeed(CardTable t, int seed)
    {
        int dealer = t.HandNo == 0 ? t.Turn : NextDealer(t);
        int slot = DealVersionSlot(t);
        bool modern = slot >= 0 && (t.HandNo == 0 ? seed >= Seeds : t.Numbers[slot] != 0);
        ClearForDeal(t, seed);
        if (modern) t.Numbers[slot] = 1;
        seed %= Seeds;
        t.Dealer = dealer;
        t.HandNo++;
        DealHand(t, new Random(seed));
        Sort(t);
    }

    /// <summary>Who deals the next hand; the deal passes to the left.</summary>
    protected virtual int NextDealer(CardTable t) => t.Next(t.Dealer);

    internal void Sort(CardTable t)
    {
        foreach (var hand in t.Hands) hand.Sort((a, b) => SortKey(t, a).CompareTo(SortKey(t, b)));
    }

    public static List<int> Shuffle(IEnumerable<int> cards, Random rng)
    {
        var pack = cards.ToList();
        for (int i = pack.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (pack[i], pack[j]) = (pack[j], pack[i]);
        }
        return pack;
    }

    /// <summary>Takes the next <paramref name="n"/> cards off the end of a pack.</summary>
    public static List<int> Take(List<int> pack, int n)
    {
        n = Math.Min(n, pack.Count);
        var cards = pack.GetRange(pack.Count - n, n);
        pack.RemoveRange(pack.Count - n, n);
        return cards;
    }

    /// <summary>The cards of the four suits with the given ranks (1 for an ace, 13 for a king).</summary>
    public static IEnumerable<int> Suited(params int[] ranks) => Enumerable.Range(0, 4).SelectMany(s => ranks.Select(r => Card.Of(s, r)));

    public IReadOnlyList<GameAction> GetActions(Board board, Player player)
    {
        if (!Turn(board, player, out var t)) return [];
        if (t.Stage == DealStage)
            return [new GameAction(t.HandNo == 0 ? DealLabel : "🃏 Deal the next hand", NewDeal(t), CardTable.StockCell, Primary: true, Cell: CardTable.StockCell)];
        var actions = new List<GameAction>();
        foreach (int code in Moves(t))
        {
            if (PlayedTo(t, code) is not null) continue;
            var cards = CardsOf(t, code);
            if (cards is not null && !PickFits(t, code, cards)) continue;
            var (from, to) = MoveOf(t, code);
            actions.Add(new GameAction(Label(t, code), from, to, Primary: cards is not null || IsMain(t, code), Cell: ButtonCell(t, code)));
        }
        return actions;
    }

    // ── Result and words ────────────────────────────────────────────

    public GameResult CheckResult(Board board, Player playerToMove = Player.None)
    {
        if (!Valid(board)) return GameResult.InProgress;
        var t = CardTable.Load(board);
        if (t.Stage != DealStage) return GameResult.InProgress;
        return Winner(t) switch { -1 => GameResult.InProgress, -2 => GameResult.Draw, var seat => ((Player)(seat + 1)).WinFor() };
    }

    public virtual string? DescribeResult(Board board, Func<Player, string> name)
    {
        if (CheckResult(board) == GameResult.InProgress) return null;
        var t = CardTable.Load(board);
        string N(int seat) => name((Player)(t.Person(seat) + 1));
        string who = Winner(t) is var w and >= 0 ? Partners(t) && !t.Doubled ? $"{SideNames(t, w, N)} win. " : $"{N(w)} wins. " : "";
        return Trim($"{who}{HandText(t, N)} {ScoreText(t, N)}");
    }

    private static string Trim(string s) => string.Join(' ', s.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    public int[]? GetWinningLine(Board board) => null;
    public int GetPointers(int index) => 0;

    protected static string Seat(int seat) => seat switch { 0 => "X", 1 => "O", _ => $"player {seat + 1}" };
    protected static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    protected virtual int FaceId(int card) => card;
    protected string Name(int card) => CardWords.Name(Pack, FaceId(card));
    protected string Names(IEnumerable<int> cards) => string.Join(", ", cards.Select(Name));
    protected static string Count(int n, string one, string? many = null) => n == 1 ? $"1 {one}" : $"{n} {many ?? one + "s"}";

    public string? Describe(Board before, Board after, int from, int to, Player mover)
    {
        var b = CardTable.Load(before);
        if (from == -1) return CardTable.IsHandCell(to) ? "picks a card" : null;
        if (b.Stage == DealStage) return b.HandNo == 0 ? "shuffles and deals" : "deals the next hand";
        var a = CardTable.Load(after);
        string text = Tell(b, a, CodeOf(b, from, to));
        if (a.Stage != DealStage) return text;
        string summary = HandText(a, Seat);
        if (Type == GameType.Mus) return summary.Length == 0 ? text : $"{text} · {summary}";
        return Trim($"{text}. {summary}");
    }

    public string? DescribePhase(Board board, Player toMove) => DescribePhase(board, toMove, p => Seat(SeatOf(p)));

    public string? DescribePhase(Board board, Player toMove, Func<Player, string> name)
    {
        if (!Turn(board, toMove, out var t)) return null;
        string N(int seat) => name((Player)(t.Person(seat) + 1));
        if (t.Stage == DealStage) return t.HandNo == 0 ? "Shuffle the cards and deal." : Trim($"{HandText(t, N)} {ScoreText(t, N)} Deal the next hand.");
        return Trim($"{ScoreText(t, N)} {Prompt(t, N)}");
    }

    // ── How the cells look ──────────────────────────────────────────

    public int Columns(int size) => CardTable.Columns;
    public int Rows(int size) => CardTable.Rows;
    public bool HidesInformation => true;
    public bool IsPrivate(int cell, PieceType piece) => CardTable.IsHandCell(cell) && piece is not (PieceType.Queen or PieceType.Bishop);
    /// <summary>Hands partners show each other are marked with a rook.</summary>
    public bool IsSharedWith(Player owner, PieceType piece, Player viewer) => piece == PieceType.Rook && owner != Player.None && viewer != Player.None && Math.Abs(owner - viewer) == 2;
    public bool IsSecret(int cell) => cell >= CardTable.StockStart || cell >= CardTable.NumberStart && cell < CardTable.WhereStart && IsSecretNumber(cell - CardTable.NumberStart);
    /// <summary>Whether a number would give away something hidden.</summary>
    protected virtual bool IsSecretNumber(int number) => false;

    public string Label(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        string who = owner == Player.None ? "" : Capital(Seat(SeatOf(owner)));
        if (Type == GameType.Mus && cell == 5 && count > 0 && CardWords.PlateText(count, Pack).StartsWith("pot ", StringComparison.Ordinal))
            return CardWords.PlateText(count, Pack);
        if (CardTable.IsPlate(cell)) return count > 0 ? $"{who}: {CardWords.PlateText(count, Pack)}" : "No call";
        if (CardTable.IsPile(cell)) return count > 0 ? $"{who} has won {count}" : "Nothing won";
        if (cell == CardTable.StockCell) return count > 0 ? $"Stock, {Count(count, "card")} left" : "No stock";
        if (cell == CardTable.TurnedCell) return count > 0 ? $"Turned up: {Name(count - 1)}" : "No card turned up";
        if (CardTable.IsTableCell(cell))
        {
            string place = owner != Player.None && CardTable.TableSlot(cell) is var slot and < 4 && slot % 2 == SeatOf(owner) && slot != SeatOf(owner) ? $"played from {who}'s face-up cards" : TableWord(CardTable.TableSlot(cell)) ?? "on the table";
            return count == CardTable.FaceDown + 1 && Type == GameType.Truco ? $"A card face down, {place}" : count > 0 ? $"{Name(count - 1)}, {place}" : $"Empty, {place}";
        }
        if (!CardTable.IsHandCell(cell) || piece == PieceType.None) return "Empty";
        if (visible && owner != Player.None && CardTable.HandSeat(cell) != SeatOf(owner)) return $"{Name(count - 1)}, face up before {who}{(piece == PieceType.Bishop ? ", on a face-down card" : "")}";
        return !visible ? $"{who}'s card, face down" : $"{Name(count - 1)}, {who}'s hand{(piece == PieceType.King ? ", picked" : "")}";
    }

    public (string Text, string Class) Face(int cell, int size, Player owner, PieceType piece, int count, bool visible)
    {
        if (piece == PieceType.None) return ("", "");
        if (CardTable.IsPlate(cell)) return (CardWords.PlateText(count, Pack), "look-tile");
        if (CardTable.IsPile(cell) || cell == CardTable.StockCell) return ($"{count}", "playing-card card-back");
        if (!visible || Type == GameType.Truco && count == CardTable.FaceDown + 1) return ("", "playing-card card-back");
        var (text, look) = CardWords.Face(Pack, FaceId(count - 1));
        return (piece == PieceType.King ? $"▲{text}" : text, look);
    }

    // ── Computer player ─────────────────────────────────────────────
    //
    // It uses only its own hand and what everyone has seen. Easy plays anything it may, Medium by the game's own
    // rules of thumb (Policy). Hard deals the unseen cards out many times, plays each choice on to the end of the
    // hand with everybody playing Medium's way, and keeps the choice that does best on average.

    public int HeuristicEvaluate(Board board, Player maximizer) => Valid(board) ? (int)Math.Clamp(Value(CardTable.Load(board), SeatOf(maximizer)) * 10, -900_000, 900_000) : 0;

    public int? ChooseAiMove(Board board, Player player, Difficulty difficulty)
    {
        if (!Turn(board, player, out var t)) return null;
        if (t.Stage == DealStage) return Encode(NewDeal(t), CardTable.StockCell);
        t.Picked.Clear();
        var moves = Moves(t);
        int code = moves.Count == 1 ? moves[0] : difficulty switch
        {
            Difficulty.Easy => Easy(t, moves),
            Difficulty.Hard => Simulate(t, moves),
            _ => Policy(t, moves, Random),
        };
        var (from, to) = MoveOf(t, code);
        return Encode(from, to);
    }

    /// <summary>The Easy computer's choice: anything it may do.</summary>
    protected virtual int Easy(CardTable t, IReadOnlyList<int> moves) => moves[Random.Next(moves.Count)];

    protected virtual int Simulate(CardTable t, IReadOnlyList<int> moves)
    {
        var rng = new Random(Random.Next());
        var choices = Candidates(t, moves, rng).Distinct().ToList();
        if (choices.Count == 1) return choices[0];
        int seat = t.Turn;
        var score = new double[choices.Count];
        var clock = Stopwatch.StartNew();
        for (int n = 0; n < Samples && (n < 4 || clock.ElapsedMilliseconds < ThinkMs); n++)
        {
            var world = t.Clone();
            Guess(world, seat, rng);
            int seed = rng.Next();
            for (int k = 0; k < choices.Count; k++)
            {
                var w = world.Clone();
                var luck = new Random(seed);
                Play(w, choices[k]);
                for (int steps = 0; w.Stage != DealStage && steps < 1000; steps++)
                {
                    var next = Moves(w);
                    Play(w, next.Count == 1 ? next[0] : Policy(w, next, luck));
                }
                score[k] += Value(w, seat);
            }
        }
        int best = 0;
        for (int k = 1; k < choices.Count; k++) if (score[k] > score[best] + 1e-9) best = k;
        return choices[best];
    }

    /// <summary>Deals out again every card the seat can't see, keeping to what everyone knows about the hands.</summary>
    protected virtual void Guess(CardTable t, int me, Random rng)
    {
        var need = t.Hands.Select(h => h.Count).ToArray();
        var pool = KnowsStock(t, me) ? [] : new List<int>(t.Stock);
        var known = new List<int>[t.Players];
        for (int s = 0; s < t.Players; s++)
        {
            known[s] = [];
            if (t.Sees(me, s)) continue;
            foreach (int c in t.Hands[s])
                if (t.Where[c] == CardTable.InHand + s + 1) known[s].Add(c);
                else pool.Add(c);
        }
        int hidden = HideMore(t, me, pool);
        for (int attempt = 0; ; attempt++)
        {
            bool strict = attempt < 12;
            var left = Shuffle(pool, rng);
            var hands = new List<int>[t.Players];
            bool ok = true;
            // The seats that can hold the fewest suits choose first.
            foreach (int s in Enumerable.Range(0, t.Players).Where(s => !t.Sees(me, s))
                         .OrderByDescending(s => System.Numerics.BitOperations.PopCount((uint)t.Voids(s))))
            {
                hands[s] = [.. known[s]];
                for (int k = left.Count - 1; k >= 0 && hands[s].Count < need[s]; k--)
                    if (!strict || MayHold(t, s, left[k])) { hands[s].Add(left[k]); left.RemoveAt(k); }
                if (hands[s].Count < need[s]) ok = false;
            }
            if (!ok && strict) continue;
            for (int s = 0; s < t.Players; s++) if (hands[s] is not null) { t.Hands[s].Clear(); t.Hands[s].AddRange(hands[s]); }
            if (hidden > 0) { PutHidden(t, left.GetRange(0, hidden)); left.RemoveRange(0, hidden); }
            if (KnowsStock(t, me)) return;
            t.Stock.Clear();
            t.Stock.AddRange(left);
            return;
        }
    }

    /// <summary>Whether a seat knows what lies in the stock (a talon it buried itself).</summary>
    protected virtual bool KnowsStock(CardTable t, int seat) => false;

    /// <summary>Adds cards hidden elsewhere (a talon) to the unseen ones, and says how many there are.</summary>
    protected virtual int HideMore(CardTable t, int me, List<int> pool) => 0;
    protected virtual void PutHidden(CardTable t, List<int> cards) { }

    private static int Encode(int from, int to) => (from + 1) * 10000 + to;
}
