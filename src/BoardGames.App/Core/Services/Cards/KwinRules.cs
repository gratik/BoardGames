using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>Kwin, the Papua New Guinea card game: make sets of three, add a fourth, and be first to lay down.</summary>
public sealed class KwinRules(Random random) : CardRules(random)
{
    public KwinRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [4, 5];
    public static readonly string[] Variants = ["Three hands", "One hand", "Five hands"];

    public const int TakeStage = 1, LayStage = 2;
    public const int Draw = 100;
    public const int FirstSetCode = 1000, AddCode = 2000;

    private const int SeedAt = CardTable.Free, ReshuffleAt = CardTable.Free + 1,
        WonAt = CardTable.Free + 2, VoidAt = CardTable.Free + 3;

    private static readonly int[] AllCards = [.. Enumerable.Range(0, Card.Count)];
    private static readonly IReadOnlyList<IReadOnlyList<int>> ThreeSets = MakeThreeSets();
    private static readonly ulong[] ThreeMasks = MakeThreeMasks();
    private static readonly ulong[] FourMasks = MakeFourMasks();
    public static IReadOnlyList<IReadOnlyList<int>> AllThreeSets => ThreeSets;

    public override GameType Type => GameType.Kwin;
    protected override bool PlaysWith(int players) => players is 4 or 5;

    protected override void DealHand(CardTable t, Random rng)
    {
        int seed = rng.Next(1_000_000);
        t.Numbers[SeedAt] = seed;
        t.Numbers[ReshuffleAt] = 0;
        t.Numbers[WonAt] = 0;
        t.Numbers[VoidAt] = 0;

        var pack = Shuffle(AllCards, rng);
        int seat = t.Next(t.Dealer);
        for (int dealt = 0; dealt < t.Players; dealt++)
        {
            t.Hands[seat].AddRange(Take(pack, 7));
            seat = t.Next(seat);
        }

        t.Turned = Take(pack, 1)[0];
        t.Where[t.Turned] = CardTable.Gone;
        t.Stock.AddRange(pack);
        t.Turn = t.Next(t.Dealer);
        t.Stage = TakeStage;
    }

    private static IReadOnlyList<IReadOnlyList<int>> MakeThreeSets()
    {
        var sets = new List<IReadOnlyList<int>>(104);
        for (int rank = 1; rank <= 13; rank++)
            for (int a = 0; a < 4; a++)
                for (int b = a + 1; b < 4; b++)
                    for (int c = b + 1; c < 4; c++)
                        sets.Add([Card.Of(a, rank), Card.Of(b, rank), Card.Of(c, rank)]);
        for (int suit = 0; suit < 4; suit++)
            for (int start = 1; start <= 13; start++)
                sets.Add([Card.Of(suit, start), Card.Of(suit, start == 13 ? 1 : start + 1),
                    Card.Of(suit, start >= 12 ? start - 11 : start + 2)]);
        return sets;
    }

    private static ulong[] MakeThreeMasks()
    {
        var masks = new ulong[ThreeSets.Count];
        for (int k = 0; k < ThreeSets.Count; k++)
        {
            ulong mask = 0;
            foreach (int card in ThreeSets[k]) mask |= 1UL << card;
            masks[k] = mask;
        }
        return masks;
    }

    private static ulong[] MakeFourMasks()
    {
        var masks = new ulong[65];
        int k = 0;
        for (int rank = 1; rank <= 13; rank++)
        {
            ulong mask = 0;
            for (int suit = 0; suit < 4; suit++) mask |= 1UL << Card.Of(suit, rank);
            masks[k++] = mask;
        }
        for (int suit = 0; suit < 4; suit++)
            for (int start = 1; start <= 13; start++)
            {
                ulong mask = 0;
                for (int n = 0; n < 4; n++) mask |= 1UL << Card.Of(suit, NextRank(start, n));
                masks[k++] = mask;
            }
        return masks;
    }

    public override IReadOnlyList<int> Moves(CardTable t)
    {
        if (t.Stage == TakeStage)
        {
            var moves = new List<int> { Draw };
            if (t.Turned >= 0)
                foreach (int place in TurnedSetPlaces(t)) moves.Add(FirstSetCode + place);
            return moves;
        }
        if (t.Stage != LayStage) return [];

        var lay = new List<int>();
        for (int place = 0; place < ThreeSets.Count; place++)
        {
            var set = ThreeSets[place];
            if (set.All(c => t.Hands[t.Turn].Contains(c))) lay.Add(FirstSetCode + place);
        }
        foreach (int card in t.Hands[t.Turn].Distinct())
            for (int set = 0; set < 10; set++)
            {
                int slot = set / 2 * 8 + set % 2 * 4;
                if (FitsFourth(t, slot, card)) lay.Add(AddCode + card * 10 + set);
            }
        lay.AddRange(t.Hands[t.Turn].Distinct());
        return lay;
    }

    private IEnumerable<int> TurnedSetPlaces(CardTable t)
    {
        var hand = t.Hands[t.Turn];
        for (int place = 0; place < ThreeSets.Count; place++)
        {
            var set = ThreeSets[place];
            if (!set.Contains(t.Turned)) continue;
            var two = set.Where(c => c != t.Turned).ToArray();
            if (two.All(hand.Contains)) yield return place;
        }
    }

    public override void Play(CardTable t, int code)
    {
        if (!Moves(t).Contains(code)) throw new InvalidOperationException("That move isn't allowed.");
        int seat = t.Turn;

        if (t.Stage == TakeStage)
        {
            if (code == Draw)
            {
                if (t.Stock.Count == 0)
                {
                    if (!Reshuffle(t)) { VoidHand(t); return; }
                }
                if (t.Stock.Count == 0) { VoidHand(t); return; }
                int card = Take(t.Stock, 1)[0];
                t.Hands[seat].Add(card);
                t.Where[card] = 0;
                t.Stage = LayStage;
                return;
            }
            LayTurnedSet(t, code - FirstSetCode);
            if (t.Hands[seat].Count <= 1) EndWin(t, seat);
            else t.Stage = LayStage;
            return;
        }

        if (code >= AddCode)
        {
            DecodeAdd(code, out int card, out int set);
            int slot = set / 2 * 8 + set % 2 * 4;
            if (FitsFourth(t, slot, card))
            {
                t.Hands[seat].Remove(card);
                AddFourth(t, slot, card);
                if (t.Hands[seat].Count <= 1) EndWin(t, seat);
            }
            return;
        }
        if (code >= FirstSetCode)
        {
            LayThreeSet(t, ThreeSets[code - FirstSetCode]);
            if (t.Hands[seat].Count <= 1) EndWin(t, seat);
            return;
        }

        t.Hands[seat].Remove(code);
        t.Where[code] = CardTable.Gone;
        if (t.Turned >= 0) t.Where[t.Turned] = CardTable.Gone;
        t.Turned = code;
        t.Turn = t.Next(seat);
        t.Stage = TakeStage;
    }

    private bool Reshuffle(CardTable t)
    {
        int count = t.Numbers[ReshuffleAt];
        if (count >= 4) return false;
        var discards = new List<int>();
        for (int card = 0; card < Card.Count; card++)
            if (card != t.Turned && t.Where[card] == CardTable.Gone) discards.Add(card);
        if (discards.Count == 0) return false;

        int seed = t.Numbers[SeedAt], reshuffles = count + 1;
        unchecked
        {
            seed ^= reshuffles * 1_000_003;
            seed = (seed * 16_777_619) ^ (reshuffles * 32_452_735);
        }
        discards = Shuffle(discards, new Random(seed));
        t.Stock.AddRange(discards);
        foreach (int card in discards) t.Where[card] = 0;
        t.Numbers[ReshuffleAt] = reshuffles;
        return true;
    }

    private void LayTurnedSet(CardTable t, int place)
    {
        var set = ThreeSets[place];
        int seat = t.Turn;
        foreach (int card in set)
        {
            if (card != t.Turned) t.Hands[seat].Remove(card);
            t.Where[card] = seat + 1;
        }
        t.Turned = -1;
        PutThreeSet(t, seat, set);
    }

    private void LayThreeSet(CardTable t, IReadOnlyList<int> set)
    {
        int seat = t.Turn;
        foreach (int card in set)
        {
            t.Hands[seat].Remove(card);
            t.Where[card] = seat + 1;
        }
        PutThreeSet(t, seat, set);
    }

    private static int SeatSetBase(CardTable t, int seat)
    {
        int first = seat * 8;
        if (Enumerable.Range(first, 4).All(k => t.Table[k] < 0)) return first;
        int second = first + 4;
        if (Enumerable.Range(second, 4).All(k => t.Table[k] < 0)) return second;
        return -1;
    }

    private void PutThreeSet(CardTable t, int seat, IReadOnlyList<int> set)
    {
        int baseSlot = SeatSetBase(t, seat);
        if (baseSlot < 0) return;
        var cards = OrderedSet(set);
        for (int k = 0; k < cards.Count; k++) t.Table[baseSlot + k] = cards[k];
    }

    private static IReadOnlyList<int> OrderedSet(IReadOnlyList<int> set)
    {
        if (set.Count == 3 && set.Select(Card.Rank).Distinct().Count() == 1)
            return set.OrderBy(Card.Suit).ToList();
        int suit = set.Count == 0 ? 0 : Card.Suit(set[0]);
        var ranks = set.Select(Card.Rank).Distinct().ToList();
        if (ranks.Count != 3) return set.ToList();
        int start = Enumerable.Range(1, 13).First(s => Enumerable.Range(0, 3).All(k => ranks.Contains(NextRank(s, k))));
        var result = new List<int>(3);
        for (int k = 0; k < 3; k++) result.Add(Card.Of(suit, NextRank(start, k)));
        return result;
    }

    private static int NextRank(int rank, int step)
    {
        int r = (rank - 1 + step) % 13;
        return r + 1;
    }

    /// <summary>Whether the card makes a fourth in the set of three at the slot.</summary>
    private static bool FitsFourth(CardTable t, int slot, int card)
    {
        int a = t.Table[slot], b = t.Table[slot + 1], c = t.Table[slot + 2];
        if (a < 0 || t.Table[slot + 3] >= 0) return false;
        if (Card.Rank(a) == Card.Rank(b)) return Card.Rank(card) == Card.Rank(a) && card != a && card != b && card != c;
        return Card.Suit(card) == Card.Suit(a) && (Card.Rank(card) == NextRank(Card.Rank(a), 12) || Card.Rank(card) == NextRank(Card.Rank(c), 1));
    }

    private static void AddFourth(CardTable t, int slot, int card)
    {
        var old = new List<int>(3);
        for (int k = slot; k < slot + 4; k++) if (t.Table[k] >= 0) old.Add(t.Table[k]);
        t.Where[card] = slot / 8 + 1;
        if (old.All(c => Card.Rank(c) == Card.Rank(old[0])))
        {
            var result = new List<int>(4);
            result.AddRange(old);
            result.Add(card);
            result.Sort((a, b) => Card.Suit(a).CompareTo(Card.Suit(b)));
            for (int k = 0; k < 4; k++) t.Table[slot + k] = k < result.Count ? result[k] : -1;
            return;
        }
        int suit = Card.Suit(card), start = -1;
        for (int s = 1; s <= 13; s++)
            if (Enumerable.Range(0, 3).All(k => old.Any(c => Card.Rank(c) == NextRank(s, k))))
            { start = s; break; }
        int rank = Card.Rank(card);
        int newStart = rank == NextRank(start, -1) ? rank : start;
        for (int k = 0; k < 4; k++)
        {
            int r = NextRank(newStart, k);
            t.Table[slot + k] = r == rank ? card : Card.Of(suit, r);
        }
    }

    private static void DecodeAdd(int code, out int card, out int set)
    {
        int rest = code - AddCode;
        card = rest / 10;
        set = rest % 10;
    }

    private void EndWin(CardTable t, int seat)
    {
        if (t.Hands[seat].Count == 1)
        {
            int left = t.Hands[seat][0];
            t.Where[left] = CardTable.Gone;
            t.Turned = left;
        }
        else t.Turned = -1;
        t.Hands[seat].Clear();
        t.Numbers[WonAt] = seat + 1;
        t.AddScore(seat, 1);
        t.Piles[seat] = t.Score(seat);
        t.Stage = DealStage;
        t.Turn = NextDealer(t);
    }

    private void VoidHand(CardTable t)
    {
        t.Numbers[VoidAt] = 1;
        t.Numbers[WonAt] = 0;
        t.Stage = DealStage;
        t.Turn = NextDealer(t);
        t.Turned = -1;
        for (int card = 0; card < Card.Count; card++)
            if (t.Where[card] != CardTable.Gone) t.Where[card] = CardTable.Gone;
        for (int s = 0; s < t.Players; s++) t.Hands[s].Clear();
        t.Stock.Clear();
        t.ClearTable();
    }

    protected override int Winner(CardTable t)
    {
        int target = t.Variant switch { 1 => 1, 2 => 5, _ => 3 };
        for (int seat = 0; seat < t.Players; seat++)
            if (t.Score(seat) >= target) return seat;
        return -1;
    }

    protected override double Value(CardTable t, int seat)
    {
        int best = int.MinValue;
        for (int s = 0; s < t.Players; s++) if (s != seat && t.Score(s) > best) best = t.Score(s);
        if (best == int.MinValue) best = 0;
        double value = t.Score(seat) - best;
        if (t.Stage != DealStage)
        {
            value += 0.5 * (7 - Missing(t, t.Hands[seat])) / 7;
        }
        return value;
    }

    /// <summary>The fewest cards still to come before this hand, held between turns, can go out.</summary>
    public static int Missing(CardTable t, IReadOnlyList<int> hand) => Missing(t, Mask(hand), hand.Count);

    private static ulong Mask(IReadOnlyList<int> cards)
    {
        ulong mask = 0;
        for (int k = 0; k < cards.Count; k++) mask |= 1UL << cards[k];
        return mask;
    }

    /// <summary>
    /// The fewest cards to come before <paramref name="cover"/> cards can be laid. They go in one or two sets of three or
    /// four, and singly on the table's sets of three. A card seen to be gone can't come.
    /// </summary>
    private static int Missing(CardTable t, ulong hand, int cover)
    {
        ulong gone = 0, fits = 0;
        for (int c = 0; c < Card.Count; c++) if (t.Where[c] != 0) gone |= 1UL << c;
        int open = 0;
        for (int slot = 0; slot < t.Players * 8; slot += 4)
        {
            if (t.Table[slot] < 0 || t.Table[slot + 3] >= 0) continue;
            open++;
            for (int c = 0; c < Card.Count; c++) if (FitsFourth(t, slot, c)) fits |= 1UL << c;
        }
        ulong come = hand | ~gone;

        // Only the sets this hand has a card of.
        Span<ulong> sets = stackalloc ulong[ThreeMasks.Length + FourMasks.Length];
        int threes = 0;
        foreach (ulong m in ThreeMasks) if ((m & hand) != 0 && (m & ~come) == 0) sets[threes++] = m;
        int count = threes;
        foreach (ulong m in FourMasks) if ((m & hand) != 0 && (m & ~come) == 0) sets[count++] = m;

        int best = Math.Min(cover, Cost(0));
        for (int i = 0; i < count; i++)
        {
            best = Math.Min(best, Cost(sets[i]));
            // Two fours never beat a four and a three.
            if (cover > 4 && i < threes)
                for (int j = i + 1; j < count; j++)
                    if ((sets[i] & sets[j]) == 0) best = Math.Min(best, Cost(sets[i] | sets[j]));
        }
        return best;

        int Cost(ulong laid)
        {
            int size = System.Numerics.BitOperations.PopCount(laid), cost = size - System.Numerics.BitOperations.PopCount(laid & hand);
            int rest = cover - size;
            if (rest <= 0) return cost;
            if (rest > open) return cover;
            int held = System.Numerics.BitOperations.PopCount(fits & hand & ~laid);
            if (held >= rest) return cost;
            return System.Numerics.BitOperations.PopCount(fits & come & ~laid) >= rest ? cost + rest - held : cover;
        }
    }

    /// <summary>What is missing after the best discard.</summary>
    private static int AfterDiscard(CardTable t, int seat)
    {
        if (t.Stage == DealStage) return 0;
        var hand = t.Hands[seat];
        ulong mask = Mask(hand);
        int best = int.MaxValue;
        for (int k = 0; k < hand.Count; k++) best = Math.Min(best, Missing(t, mask & ~(1UL << hand[k]), hand.Count - 1));
        return best;
    }

    /// <summary>The first card or set to lay on a way to win this turn, or −1.</summary>
    private int WinningMove(CardTable t, IReadOnlyList<int> moves)
    {
        var hand = t.Hands[t.Turn];
        if (t.Stage == LayStage && Missing(t, Mask(hand), hand.Count - 1) > 0) return -1;
        foreach (int code in moves)
        {
            if (code < FirstSetCode) continue; // what a draw brings can't be known
            var after = t.Clone();
            Play(after, code);
            if (after.Stage == DealStage || WinningMove(after, Moves(after)) >= 0) return code;
        }
        return -1;
    }

    protected override int Easy(CardTable t, IReadOnlyList<int> moves)
    {
        int seat = t.Turn;
        if (WinningMove(t, moves) is >= 0 and var win) return win;
        if (t.Stage == TakeStage) return Draw;

        int choice = -1;
        for (int k = 0; k < moves.Count; k++)
        {
            int card = moves[k];
            if (card >= 100) continue;
            bool pair = t.Hands[seat].Any(c => c != card && Card.Rank(c) == Card.Rank(card));
            bool neighbour = t.Hands[seat].Any(c =>
            {
                if (c == card || Card.Suit(c) != Card.Suit(card)) return false;
                int a = Card.Rank(c), b = Card.Rank(card);
                int d = Math.Abs(a - b);
                return d == 1 || d == 12;
            });
            if (!pair && !neighbour) { choice = card; break; }
        }
        if (choice >= 0) return choice;
        return moves.Count > 0 ? moves[Random.Next(moves.Count)] : Draw;
    }

    protected override int Policy(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        int seat = t.Turn;
        if (WinningMove(t, moves) is >= 0 and var win) return win;
        int best = t.Stage == TakeStage ? Missing(t, t.Hands[seat]) : AfterDiscard(t, seat), choice = t.Stage == TakeStage ? Draw : -1;
        foreach (int code in moves)
        {
            if (code < FirstSetCode) continue;
            // A set laid from the hand gives the others something to add to, so it waits until the hand may run out of time.
            if (t.Stage == LayStage && code < AddCode && t.Numbers[ReshuffleAt] < LateReshuffles) continue;
            var after = t.Clone();
            Play(after, code);
            int missing = AfterDiscard(after, seat);
            if (t.Stage == TakeStage ? missing >= best : missing > best) continue;
            (best, choice) = (missing, code);
        }
        return choice >= 0 ? choice : AnyDiscard(t, rng);
    }

    private const int LateReshuffles = 2;

    /// <summary>A card whose loss leaves the hand as near as it can be; which one doesn't matter to Medium.</summary>
    private static int AnyDiscard(CardTable t, Random rng)
    {
        var hand = t.Hands[t.Turn];
        ulong mask = Mask(hand);
        return hand.MinBy(c => (Missing(t, mask & ~(1UL << c), hand.Count - 1), rng.Next(100)));
    }

    private static bool FitsTable(CardTable t, int card)
    {
        for (int slot = 0; slot < t.Players * 8; slot += 4) if (FitsFourth(t, slot, card)) return true;
        return false;
    }

    /// <summary>How many cards that go with this one are in the hand or may still come.</summary>
    private static int Partners(CardTable t, int card)
    {
        int count = 0;
        for (int c = 0; c < Card.Count; c++)
        {
            if (c == card || t.Where[c] != 0) continue;
            int step = (Card.Rank(c) - Card.Rank(card) + 13) % 13;
            if (step == 0 || Card.Suit(c) == Card.Suit(card) && step is (1 or 2 or 11 or 12)) count += t.Hands[t.Turn].Contains(c) ? 3 : 1;
        }
        return count;
    }

    protected override int? ButtonCell(CardTable t, int code) => code switch
    {
        Draw => CardTable.StockCell,
        >= FirstSetCode when t.Turned >= 0 => CardTable.TurnedCell,
        _ => code < 100 ? CardTable.TurnedCell : null,
    };

    protected override bool IsMain(CardTable t, int code) => code == Draw || code >= FirstSetCode;

    protected override (int Card, int Cell)? PlayedTo(CardTable t, int code) =>
        t.Stage == LayStage && code < 100 && t.Hands[t.Turn].Contains(code)
            ? (code, CardTable.TurnedCell) : null;

    protected override string Label(CardTable t, int code)
    {
        if (code == Draw) return "Draw a card";
        if (code >= AddCode)
        {
            DecodeAdd(code, out int card, out int set);
            int owner = set / 2;
            return $"Add {Card.Name(card)} to {Seat(owner)}'s set";
        }
        if (code >= FirstSetCode)
        {
            var set = OrderedSet(ThreeSets[code - FirstSetCode]);
            if (t.Stage == TakeStage) return $"Take {Name(t.Turned)} and lay {Names(set)}";
            return $"Lay {Names(set)}";
        }
        return $"Discard {Name(code)}";
    }

    protected override string Tell(CardTable before, CardTable after, int code)
    {
        if (code == Draw) return "draws a card";
        if (code >= AddCode)
        {
            DecodeAdd(code, out int card, out int set);
            int owner = set / 2;
            return $"adds the {Name(card)} to {Seat(owner)}'s set";
        }
        if (code >= FirstSetCode)
        {
            var set = OrderedSet(ThreeSets[code - FirstSetCode]);
            if (before.Stage == TakeStage) return $"takes the {Name(before.Turned)} and lays {Names(set)}";
            return $"lays {Names(set)}";
        }
        return $"discards the {Name(code)}";
    }

    protected override string Prompt(CardTable t, Func<int, string> name)
    {
        if (t.Stage == TakeStage)
        {
            string text = "Draw from the stock.";
            if (TurnedSetPlaces(t).Any()) text += " Or take the discard and lay a set with it.";
            return text;
        }
        return "Lay or add cards if you like, then discard one.";
    }

    protected override string HandText(CardTable t, Func<int, string> name)
    {
        int seat = t.Numbers[WonAt] - 1;
        if (seat >= 0) return $"{Capital(name(seat))} wins the hand.";
        return "Nobody won the hand.";
    }

    protected override string ScoreText(CardTable t, Func<int, string> name) =>
        $"Hands won: {string.Join(", ", Enumerable.Range(0, t.Players).Select(s => $"{name(s)} {t.Score(s)}"))}.";

    protected override string TableWord(int slot)
    {
        int seat = slot / 8;
        int set = slot % 8 < 4 ? 1 : 2;
        return $"{Seat(seat)}'s {set switch { 1 => "first", _ => "second" }} set";
    }

    protected override int SortKey(CardTable t, int card) => SuitOrder(Card.Suit(card)) * 20 + (Card.Rank(card) == 1 ? 14 : Card.Rank(card));

    // Playing hands out by chance told Hard less than counting the cards that bring it closer, so it counts them.
    protected override IReadOnlyList<int> Candidates(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        int choice = Policy(t, moves, rng);
        if (t.Stage != LayStage || choice >= FirstSetCode) return [choice];
        var hand = t.Hands[t.Turn];
        ulong mask = Mask(hand);
        double best = double.MaxValue;
        foreach (int card in hand)
        {
            double value = Prospects(t, mask & ~(1UL << card), hand.Count - 1) + (FitsTable(t, card) ? 3 : 0) + 0.01 * Partners(t, card);
            if (value < best) (best, choice) = (value, card);
        }
        return [choice];
    }

    /// <summary>How far off the hand is: 60 for each card missing, less one for each card that would bring it closer.</summary>
    private static double Prospects(CardTable t, ulong hand, int cover)
    {
        int missing = Missing(t, hand, cover), helps = 0;
        for (int c = 0; c < Card.Count; c++)
            if (t.Where[c] == 0 && (hand >> c & 1) == 0 && Missing(t, hand | 1UL << c, cover) < missing) helps++;
        return 60 * missing - helps;
    }
}
