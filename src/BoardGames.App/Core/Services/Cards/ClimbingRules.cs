using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>What can be played at once in a climbing game.</summary>
public enum Combo { Single, Pair, Triple, Four, Run, PairRun, TripleRun, TripleAndSingle, TripleAndPair, FourAndSingles, FourAndPairs, Rocket }

/// <summary>
/// The shared part of the climbing games: play cards of a kind, or a run, and the others must play more of the same
/// or pass; whoever isn't beaten clears the table and leads. The first to be rid of all their cards does best.
/// <para>
/// Ranks go from 3 (0) up to king (10), ace (11), 2 (12) and the two jokers (13 and 14). A play is
/// <c>1000 + kind × 10,000 + length × 100 + top</c>, where the top is a rank, or in games in which suits count
/// (<see cref="SuitsCount"/>) a rank × 4 + a suit's place. Which cards go along with a triple isn't in the code: the
/// player's picked cards say, and the computer gives its lowest.
/// </para>
/// </summary>
public abstract class ClimbingRules(Random random) : CardRules(random)
{
    public const int PlayStage = 1, PassCode = 99;
    private const int LastAt = CardTable.Free, OwnerAt = CardTable.Free + 1, PassedAt = CardTable.Free + 2, PlaceAt = CardTable.Free + 3, OutsAt = CardTable.Free + 9, MustAt = CardTable.Free + 10;
    /// <summary>The first number a game may use itself.</summary>
    protected const int Own = CardTable.Free + 11;
    protected const int Ace = 11, Two = 12, SmallJoker = 13, BigJoker = 14, Ranks = 15;

    public readonly record struct Made(Combo Kind, int Length, int Top)
    {
        public int Code => 1000 + (int)Kind * 10_000 + Length * 100 + Top;
        public static Made From(int code) => new((Combo)((code - 1000) / 10_000), (code - 1000) % 10_000 / 100, (code - 1000) % 100);
    }

    public static int RankOf(int id) => FaceRank(id % Card.WithJokers);
    private static int FaceRank(int card) => card >= Card.Count ? card == Card.BigJoker ? BigJoker : SmallJoker : Card.Rank(card) switch { 1 => Ace, 2 => Two, var r => r - 3 };

    // ── What a game provides ────────────────────────────────────────

    /// <summary>Whether a kind of play exists here, with this length.</summary>
    protected abstract bool Allows(Combo kind, int length);
    /// <summary>The highest rank a run may hold.</summary>
    protected virtual int RunTop => Ace;
    /// <summary>Whether a run may also begin with a 2, or an ace and a 2, below the 3.</summary>
    protected virtual bool LowRuns => false;
    /// <summary>The rank in a step of a run, where the steps below the 3 are a 2 and an ace.</summary>
    private static int Step(int r) => r switch { -1 => Two, -2 => Ace, _ => r };
    /// <summary>Whether suits break ties between equal ranks.</summary>
    protected virtual bool SuitsCount => false;
    /// <summary>A suit's place among the four, lowest first.</summary>
    protected virtual int SuitPlace(int suit) => suit;
    /// <summary>Whether a player who passed is out until the table is cleared.</summary>
    protected virtual bool PassingLocks => false;
    /// <summary>Whether one play beats another.</summary>
    protected virtual bool Beats(Made play, Made last) =>
        play.Kind == Combo.Rocket || last.Kind != Combo.Rocket && (play.Kind == last.Kind && play.Length == last.Length ? play.Top > last.Top : play.Kind == Combo.Four);
    /// <summary>What happens after a play (the hand may be over); true if the hand is finished.</summary>
    protected virtual bool HandDone(CardTable t) => t.Numbers[OutsAt] >= t.Players - 1;
    /// <summary>Scores a finished hand.</summary>
    protected abstract void EndHand(CardTable t);
    protected virtual bool Together(CardTable t, int a, int b) => a == b;

    // ── State ───────────────────────────────────────────────────────

    /// <summary>The play to beat, or null when the table is clear.</summary>
    public static Made? Last(CardTable t) => t.Numbers[LastAt] == 0 ? null : Made.From(t.Numbers[LastAt]);
    /// <summary>Who made it.</summary>
    protected static int LastOwner(CardTable t) => t.Numbers[OwnerAt];
    /// <summary>A seat's place in going out, from 1, or 0 while it plays.</summary>
    public static int Place(CardTable t, int seat) => t.Numbers[PlaceAt + seat];
    protected static bool Playing(CardTable t, int seat) => Place(t, seat) == 0;

    /// <summary>Begins a hand with a seat to lead; it may have to include a card (−1 for none).</summary>
    protected static void Begin(CardTable t, int seat, int mustPlay = -1)
    {
        t.Stage = PlayStage;
        t.Turn = seat;
        t.Numbers[MustAt] = mustPlay + 1;
    }

    protected override int SortKey(CardTable t, int card) => RankOf(card) * 4 + (card < Card.Count ? SuitPlace(Card.Suit(card)) : 0);
    protected override bool MayHold(CardTable t, int seat, int card) => true;

    // ── What can be played ──────────────────────────────────────────

    private int TopOf(int card) => SuitsCount ? RankOf(card) * 4 + SuitPlace(Card.Suit(card)) : RankOf(card);
    private int RankOfTop(int top) => SuitsCount ? top / 4 : top;

    private static int[] Counts(IEnumerable<int> cards)
    {
        var counts = new int[Ranks];
        foreach (int c in cards) counts[RankOf(c)]++;
        return counts;
    }

    /// <summary>How many of each rank a kind holds in its body.</summary>
    protected static int Thickness(Combo kind) => kind switch
    {
        Combo.Pair or Combo.PairRun => 2, Combo.Triple or Combo.TripleRun or Combo.TripleAndSingle or Combo.TripleAndPair => 3,
        Combo.Four or Combo.FourAndSingles or Combo.FourAndPairs => 4, _ => 1,
    };

    protected static int CardCount(Made m) => m.Kind switch
    {
        Combo.Four when m.Length >= 4 => m.Length, Combo.Rocket => 2 * m.Length, Combo.TripleAndSingle => 4 * m.Length, Combo.TripleAndPair => 5 * m.Length, Combo.FourAndSingles => 6, Combo.FourAndPairs => 8,
        _ => Thickness(m.Kind) * m.Length,
    };

    /// <summary>Everything a hand can play on what lies there.</summary>
    public List<Made> Plays(IReadOnlyList<int> hand, Made? last, bool twoPacks = false)
        => Patterns(hand, Counts(hand), last, twoPacks);

    protected List<Made> Patterns(IReadOnlyList<int> hand, int[] counts, Made? last, bool twoPacks)
    {
        bool Allowed(Combo kind, int length) =>
            !(twoPacks && kind is Combo.TripleAndSingle or Combo.FourAndSingles or Combo.FourAndPairs) && Allows(kind, length);
        var plays = new List<Made>();
        void Add(Combo kind, int length, int rank)
        {
            if (!SuitsCount || kind == Combo.Rocket) { Try(new Made(kind, length, rank)); return; }
            // One play for each card that can be the highest.
            int below = Thickness(kind) - 1;
            foreach (int c in hand)
                if (RankOf(c) == rank && (below == 0 || hand.Count(x => RankOf(x) == rank && SuitPlace(Card.Suit(x)) < SuitPlace(Card.Suit(c))) >= below)) Try(new Made(kind, length, TopOf(c)));
        }
        void Try(Made m) { if (last is not { } l || Beats(m, l)) plays.Add(m); }

        for (int r = 0; r < Ranks; r++)
        {
            int n = counts[r];
            if (n == 0) continue;
            Add(Combo.Single, 1, r);
            if (n >= 2) Add(Combo.Pair, 1, r);
            if (n >= 3 && Allowed(Combo.Triple, 1)) Add(Combo.Triple, 1, r);
            if (twoPacks)
            {
                for (int size = 4; size <= n; size++) Add(Combo.Four, size, r);
            }
            else if (n >= 4) Add(Combo.Four, 1, r);
            if (n >= 4 && Allowed(Combo.FourAndSingles, 1) && Along(counts, r, 1, 2, false)) Add(Combo.FourAndSingles, 1, r);
            if (n >= 4 && Allowed(Combo.FourAndPairs, 1) && Along(counts, r, 1, 2, true)) Add(Combo.FourAndPairs, 1, r);
            if (n >= 3 && Allowed(Combo.TripleAndSingle, 1) && Along(counts, r, 1, 1, false)) Add(Combo.TripleAndSingle, 1, r);
            if (n >= 3 && Allowed(Combo.TripleAndPair, 1) && Along(counts, r, 1, 1, true)) Add(Combo.TripleAndPair, 1, r);
            foreach (var (kind, thick) in RunKinds)
                for (int length = 2; r - length + 1 >= (!LowRuns || kind != Combo.Run ? 0 : r == Ace ? -1 : -2) && r <= RunTop; length++)
                {
                    if (counts[Step(r - length + 1)] < thick || counts[r] < thick) break;
                    if (!Allowed(kind, length)) continue;
                    if (kind == Combo.TripleAndSingle && !Along(counts, r, length, length, false) || kind == Combo.TripleAndPair && !Along(counts, r, length, length, true)) continue;
                    Add(kind, length, r);
                }
        }
        int jokers = twoPacks ? 2 : 1;
        if (Allowed(Combo.Rocket, 1) && counts[SmallJoker] >= jokers && counts[BigJoker] >= jokers) Add(Combo.Rocket, jokers, BigJoker);
        return plays;
    }

    private static readonly (Combo Kind, int Thick)[] RunKinds =
        [(Combo.Run, 1), (Combo.PairRun, 2), (Combo.TripleRun, 3), (Combo.TripleAndSingle, 3), (Combo.TripleAndPair, 3)];

    /// <summary>Whether there are cards to go along with a body ending at a rank.</summary>
    private static bool Along(int[] counts, int top, int length, int need, bool pairs)
    {
        int found = 0;
        for (int r = 0; r < Ranks; r++)
        {
            if (r <= top && r > top - length) continue;
            found += pairs ? counts[r] >= 2 ? 1 : 0 : counts[r];
        }
        if (!pairs && counts[SmallJoker] > 0 && counts[BigJoker] > 0) found--; // never both jokers
        return found >= need;
    }

    /// <summary>The cards a play uses: the top card it names, the lowest of each rank, and the cheapest cards to go along.</summary>
    public List<int> CardsFor(IReadOnlyList<int> hand, Made m)
    {
        if (m.Kind == Combo.Rocket) return hand.Where(c => RankOf(c) >= SmallJoker).OrderBy(RankOf).ToList();
        if (m.Kind == Combo.Four && m.Length >= 4) return hand.Where(c => RankOf(c) == m.Top).Take(m.Length).ToList();
        int top = RankOfTop(m.Top), thick = Thickness(m.Kind);
        var cards = new List<int>();
        if (SuitsCount) cards.Add(hand.First(c => TopOf(c) == m.Top));
        for (int r = top - m.Length + 1; r <= top; r++)
            cards.AddRange(hand.Where(c => RankOf(c) == Step(r) && !cards.Contains(c) && (!SuitsCount || r < top || TopOf(c) < m.Top)).OrderBy(TopOf).Take(thick - (SuitsCount && r == top ? 1 : 0)));
        int need = m.Kind switch { Combo.TripleAndSingle or Combo.TripleAndPair => m.Length, Combo.FourAndSingles or Combo.FourAndPairs => 2, _ => 0 };
        if (need == 0) return cards;
        bool pairs = m.Kind is Combo.TripleAndPair or Combo.FourAndPairs;
        var groups = hand.GroupBy(RankOf).Where(g => g.Key > top || g.Key <= top - m.Length).ToList();
        if (pairs)
            foreach (var g in groups.Where(g => g.Count() >= 2).OrderBy(g => g.Key + (g.Count() - 2) * 8).Take(need)) cards.AddRange(g.Take(2));
        else
        {
            bool joker = false;
            foreach (var (c, _) in groups.SelectMany(g => g.Select((c, k) => (c, k))).OrderBy(x => RankOf(x.c) + (hand.Count(y => RankOf(y) == RankOf(x.c)) - 1) * 5 + x.k * 0.1))
            {
                if (need == 0) break;
                if (RankOf(c) >= SmallJoker && joker) continue;
                joker |= RankOf(c) >= SmallJoker;
                cards.Add(c);
                need--;
            }
        }
        return cards;
    }

    /// <summary>Whether a set of cards makes a play.</summary>
    public bool IsMade(IReadOnlyCollection<int> cards, Made m)
    {
        if (cards.Count != CardCount(m)) return false;
        var counts = Counts(cards);
        if (m.Kind == Combo.Rocket) return counts[SmallJoker] == m.Length && counts[BigJoker] == m.Length;
        if (m.Kind == Combo.Four && m.Length >= 4) return counts[m.Top] == m.Length;
        int top = RankOfTop(m.Top), thick = Thickness(m.Kind);
        if (SuitsCount && cards.Max(TopOf) != m.Top) return false;
        for (int r = top - m.Length + 1; r <= top; r++)
        {
            if (counts[Step(r)] != thick) return false;
            counts[Step(r)] = 0;
        }
        return m.Kind switch
        {
            Combo.TripleAndSingle or Combo.FourAndSingles => counts[SmallJoker] + counts[BigJoker] < 2,
            Combo.TripleAndPair or Combo.FourAndPairs => counts.All(n => n is 0 or 2),
            _ => true,
        };
    }

    // ── Playing ─────────────────────────────────────────────────────

    /// <summary>Whether a seat that passed may still make a play against what lies there.</summary>
    protected virtual bool MayReturn(CardTable t, int seat) => !PassingLocks;

    protected virtual bool UsesTwoPacks(CardTable t) => false;

    public override IReadOnlyList<int> Moves(CardTable t)
    {
        if (t.Stage != PlayStage) return Calls(t);
        var hand = t.Hands[t.Turn];
        var plays = Plays(hand, Last(t), UsesTwoPacks(t)).Select(m => m.Code).ToList();
        if (t.Numbers[MustAt] is > 0 and var must) return plays.Where(c => MustFit(hand, Made.From(c), must - 1)).ToList();
        if (Last(t) is not null) plays.Add(PassCode);
        return plays;
    }

    /// <summary>Whether a play can hold a given card. The first card of the game is the lowest there is, so it is always the lowest of its rank.</summary>
    private bool MustFit(IReadOnlyList<int> hand, Made m, int card) => CardsFor(hand, m).Contains(card);

    protected virtual IReadOnlyList<int> Calls(CardTable t) => [];
    protected virtual void Call(CardTable t, int code) { }

    public override void Play(CardTable t, int code)
    {
        if (t.Stage != PlayStage) { Call(t, code); return; }
        int seat = t.Turn;
        if (code == PassCode)
        {
            t.Numbers[PassedAt] |= 1 << seat;
            t.Plates[seat] = CardWords.Plate("pass");
        }
        else
        {
            var made = Made.From(code);
            var cards = t.Picked.Count > 0 && IsMade(t.Picked, made) ? t.Picked.ToList() : CardsFor(t.Hands[seat], made);
            t.ClearTable();
            int slot = Math.Max(0, (CardTable.Columns - cards.Count) / 2); // in the middle of the table
            foreach (int c in cards.OrderBy(c => SortKey(t, c)))
            {
                t.Hands[seat].Remove(c);
                t.Where[c] = CardTable.Gone;
                t.Table[slot++] = c;
            }
            t.Numbers[LastAt] = code;
            t.Numbers[OwnerAt] = seat;
            t.Numbers[MustAt] = 0;
            t.Plates[seat] = 0;
            if (!PassingLocks) { t.Numbers[PassedAt] = 0; for (int s = 0; s < t.Players; s++) if (Playing(t, s)) t.Plates[s] = 0; }
            Played(t, seat, made);
            if (t.Hands[seat].Count == 0)
            {
                t.Numbers[PlaceAt + seat] = ++t.Numbers[OutsAt];
                t.Plates[seat] = CardWords.Plate("out", t.Numbers[OutsAt]);
                if (HandDone(t))
                {
                    int last = Enumerable.Range(0, t.Players).FirstOrDefault(s => Playing(t, s), -1);
                    if (last >= 0 && t.Numbers[OutsAt] == t.Players - 1) t.Numbers[PlaceAt + last] = t.Players;
                    EndHand(t);
                    t.Stage = DealStage;
                    t.Turn = NextDealer(t);
                    return;
                }
            }
        }
        // On to the next who may play; if that is the owner of the last play again, the table is cleared.
        int owner = LastOwner(t), next = seat;
        for (int k = 0; k < t.Players; k++)
        {
            next = (next + 1) % t.Players;
            if (next == owner) break;
            if (Playing(t, next) && ((t.Numbers[PassedAt] >> next & 1) == 0 || PassingLocks && MayReturn(t, next) && next != seat)) { t.Turn = next; return; }
        }
        t.Numbers[LastAt] = t.Numbers[PassedAt] = 0;
        for (int s = 0; s < t.Players; s++) if (Playing(t, s)) t.Plates[s] = 0;
        while (!Playing(t, next)) next = (next + 1) % t.Players;
        t.Turn = next;
    }

    /// <summary>Something the game keeps count of (bombs).</summary>
    protected virtual void Played(CardTable t, int seat, Made made) { }

    protected override bool Picks(CardTable t) => t.Stage == PlayStage;
    protected override (int Card, int Cell)? PlayedTo(CardTable t, int code) => null;
    protected override IReadOnlyList<int>? CardsOf(CardTable t, int code) => t.Stage == PlayStage && code != PassCode ? CardsFor(t.Hands[t.Turn], Made.From(code)) : null;
    protected override bool PickFits(CardTable t, int code, IReadOnlyList<int> cards) =>
        IsMade(t.Picked, Made.From(code)) && (t.Numbers[MustAt] == 0 || t.Picked.Contains(t.Numbers[MustAt] - 1));

    // ── The computer ────────────────────────────────────────────────

    /// <summary>
    /// About how many plays a hand needs to be rid of its cards, less something for the high cards that win the lead
    /// back.
    /// </summary>
    protected double Burden(int[] counts)
    {
        double plays = 0;
        int triples = 0, singles = 0, pairs = 0;
        for (int r = 0; r < Ranks; r++)
        {
            int n = counts[r];
            if (n == 0) continue;
            plays += 1;
            if (n == 3) triples++;
            if (n == 1 && r < Ace) singles++;
            if (n == 2 && r < Ace) pairs++;
            plays -= n == 4 ? 1.3 : r switch { BigJoker => 1.15, SmallJoker => 0.95, Two => 0.45 + n * 0.3, Ace => 0.4, 10 => 0.15, _ => 0 };
        }
        if (Allows(Combo.TripleAndSingle, 1)) plays -= Math.Min(triples, singles + pairs);
        // A run saves a play for each single in it but one.
        for (int r = 0; r <= RunTop; r++)
        {
            if (counts[r] == 0) continue;
            int end = r, ones = 0, twos = 0, twoLength = 0, bestTwo = 0;
            while (end <= RunTop && counts[end] > 0)
            {
                if (counts[end] == 1) ones++;
                twoLength = counts[end] >= 2 ? twoLength + 1 : 0;
                bestTwo = Math.Max(bestTwo, twoLength);
                if (counts[end] == 2) twos++;
                end++;
            }
            if (end - r >= 3 && Allows(Combo.Run, end - r) && ones > 1) plays -= ones - 1;
            else if (bestTwo >= 3 && Allows(Combo.PairRun, bestTwo) && twos > 2) plays -= bestTwo - 1;
            r = end;
        }
        return plays;
    }

    protected override int Policy(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        if (t.Stage != PlayStage) return CallPolicy(t, moves, rng);
        int seat = t.Turn;
        var hand = t.Hands[seat];
        var counts = Counts(hand);
        double now = Burden(counts), most = double.NegativeInfinity;
        int best = PassCode;
        int least = Enumerable.Range(0, t.Players).Where(s => !Together(t, seat, s) && Playing(t, s)).Select(s => t.Hands[s].Count).DefaultIfEmpty(20).Min();
        bool leading = Last(t) is null, friend = !leading && Together(t, seat, LastOwner(t));
        foreach (int code in moves)
        {
            if (code == PassCode) continue;
            var m = Made.From(code);
            var cards = CardsFor(hand, m);
            if (cards.Count == hand.Count) return code;
            var after = (int[])counts.Clone();
            foreach (int c in cards) after[RankOf(c)]--;
            int top = RankOfTop(m.Top);
            double gain = now - Burden(after) + cards.Count * (leading ? 0.06 : 0) - top * (leading ? 0.05 : 0.02);
            if (m.Kind is Combo.Four or Combo.Rocket && least > 5) gain -= 0.8;
            if (leading && CardCount(m) == least && least <= 2) gain -= 0.12 * (14 - top); // don't let them out
            if (gain > most) { most = gain; best = code; }
        }
        if (leading) return best;
        if (best == PassCode) return PassCode;
        double wanted = friend ? least <= 2 ? 1.2 : 0.75 : least <= 2 ? -1.5 : least <= 5 ? -0.4 : 0.15;
        return most >= wanted ? best : PassCode;
    }

    protected virtual int CallPolicy(CardTable t, IReadOnlyList<int> moves, Random rng) => moves[0];

    /// <summary>The Hard computer plays out the best few by the same reckoning, and passing.</summary>
    protected override IReadOnlyList<int> Candidates(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        if (t.Stage != PlayStage || moves.Count <= 7) return moves;
        var hand = t.Hands[t.Turn];
        var counts = Counts(hand);
        double Rate(int code)
        {
            var m = Made.From(code);
            var after = (int[])counts.Clone();
            foreach (int c in CardsFor(hand, m)) after[RankOf(c)]--;
            return Burden(after) - CardCount(m) * 0.06 + RankOfTop(m.Top) * 0.03;
        }
        var some = moves.Where(m => m != PassCode).OrderBy(Rate).Take(6).ToList();
        some.Add(Policy(t, moves, rng));
        if (moves.Contains(PassCode)) some.Add(PassCode);
        return some;
    }

    // ── Words ───────────────────────────────────────────────────────

    protected static string ComboWord(Made m) => m.Kind switch
    {
        Combo.Four when m.Length >= 4 => $"a bomb of {m.Length}", Combo.Rocket when m.Length == 2 => "all four jokers",
        Combo.Single => "", Combo.Pair => "a pair", Combo.Triple => "three of a kind", Combo.Four => "four of a kind", Combo.Run => $"a run of {m.Length}",
        Combo.PairRun => $"a run of {m.Length} pairs", Combo.TripleRun => $"a run of {m.Length} triples",
        Combo.TripleAndSingle => m.Length == 1 ? "a triple with a card" : $"a run of {m.Length} triples with cards", Combo.TripleAndPair => m.Length == 1 ? "a triple with a pair" : $"a run of {m.Length} triples with pairs",
        Combo.FourAndSingles => "a four with two cards", Combo.FourAndPairs => "a four with two pairs", _ => "both jokers",
    };

    protected override string Label(CardTable t, int code) => code == PassCode ? "Pass" : $"Play {(ComboWord(Made.From(code)) is { Length: > 0 } word ? word : "the card")}";

    protected override string Tell(CardTable before, CardTable after, int code)
    {
        if (before.Stage != PlayStage) return TellCall(before, after, code);
        if (code == PassCode) return "passes";
        var m = Made.From(code);
        string cards = string.Join(" ", after.Table.Where(c => c >= 0).Select(Name));
        return m.Kind == Combo.Single ? $"plays {cards}" : $"plays {ComboWord(m)}: {cards}";
    }

    protected virtual string TellCall(CardTable before, CardTable after, int code) => Label(before, code);
    protected override string? TableWord(int slot) => "on the table";

    /// <summary>What is to be beaten, or that the player leads.</summary>
    protected string PlayPrompt(CardTable t, Func<int, string> name)
    {
        if (t.Numbers[MustAt] > 0) return $"You begin, with a play that has the {Name(t.Numbers[MustAt] - 1)} in it.";
        if (Last(t) is not { } last) return "Your lead: pick any cards that go together.";
        string what = ComboWord(last) is { Length: > 0 } word ? word : $"the {Name(t.Table.First(c => c >= 0))}";
        return $"Beat {name(LastOwner(t))}'s {(what.StartsWith("a ") ? what[2..] : what.StartsWith("the ") ? what[4..] : what)}, or pass.";
    }
}

/// <summary>
/// Climbing games scored by the order the players go out in: the first of four gets 3 points, then 2, 1 and nothing.
/// </summary>
public abstract class PlacedClimbingRules(Random random) : ClimbingRules(random)
{
    /// <summary>Kept beside the scores: who won the last hand, and who came last, + 1.</summary>
    protected const int WonLast = 4, LostLast = 5;
    /// <summary>The seats that came first and last in the hand before, and the second, where cards are traded.</summary>
    protected static int First(CardTable t) => t.Score(WonLast) - 1;
    protected static int LastOne(CardTable t) => t.Score(LostLast) % 10 - 1;
    protected static int Second(CardTable t) => t.Score(LostLast) / 10 - 1;
    protected abstract int Target(CardTable t);

    protected override void EndHand(CardTable t)
    {
        for (int s = 0; s < t.Players; s++)
        {
            t.AddScore(s, t.Players - Place(t, s));
            if (Place(t, s) == 1) t.SetScore(WonLast, s + 1);
            if (Place(t, s) == t.Players) t.SetScore(LostLast, s + 1);
        }
        if (t.Players == 4) t.AddScore(LostLast, 10 * (Enumerable.Range(0, 4).First(s => Place(t, s) == 2) + 1));
    }

    protected override int Winner(CardTable t)
    {
        var scores = Enumerable.Range(0, t.Players).Select(t.Score).ToList();
        int best = scores.Max();
        return best < Target(t) || scores.Count(s => s == best) > 1 ? -1 : scores.IndexOf(best);
    }

    protected override double Value(CardTable t, int seat) => Place(t, seat) > 0 ? t.Players - Place(t, seat) : -t.Hands[seat].Count * 0.1;

    protected override string HandText(CardTable t, Func<int, string> name) =>
        $"Out in this order: {string.Join(", ", Enumerable.Range(0, t.Players).OrderBy(s => Place(t, s)).Select(name))}.";
    protected override string ScoreText(CardTable t, Func<int, string> name) => $"{string.Join(", ", Enumerable.Range(0, t.Players).Select(s => $"{name(s)} {t.Score(s)}"))}, to {Target(t)}.";
    protected override string Prompt(CardTable t, Func<int, string> name) => PlayPrompt(t, name);
}

/// <summary>
/// Murlan, the Albanian climbing game, for four with 54 cards: singles (jokers highest), pairs, triples, runs of five
/// or more (in which 2s are low, and aces high or low), and fours of a kind, which beat anything but a higher four. The
/// three of spades begins the first hand. Afterwards the last player gives the winner their highest card and gets one
/// from 3 to 10 back, unless they hold both jokers. 3, 2 and 1 points for going out first, second and third, to 21; when
/// several get there together, on to 31, 41 and 51.
/// </summary>
public sealed class MurlanRules(Random random) : PlacedClimbingRules(random)
{
    public MurlanRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [4];
    public static readonly string[] Variants = ["To 21", "To 11"];
    public const int GiveStage = 2, Give = 100;
    private static readonly int[] AllCards = [.. Enumerable.Range(0, Card.Count), Card.LittleJoker, Card.BigJoker];

    public override GameType Type => GameType.Murlan;
    protected override bool PlaysWith(int players) => players == 4;
    protected override int Target(CardTable t) => t.Variant == 1 ? 11 : 21;
    protected override bool Allows(Combo kind, int length) => kind is Combo.Triple || kind == Combo.Run && length >= 5;
    protected override bool LowRuns => true;

    protected override int Winner(CardTable t)
    {
        for (int target = Target(t); ; target += 10)
        {
            var there = Enumerable.Range(0, 4).Where(s => t.Score(s) >= target).ToList();
            if (there.Count < 2) return there.Count == 1 ? there[0] : -1;
            if (target >= 51) return -2;
        }
    }

    protected override void DealHand(CardTable t, Random rng)
    {
        var pack = Shuffle(AllCards, rng);
        for (int k = 1; pack.Count > 0; k++) t.Hands[(t.Dealer + k) % 4].AddRange(Take(pack, 1));
        int lowest = Card.Of(0, 3);
        if (t.HandNo == 1) { Begin(t, Enumerable.Range(0, 4).First(s => t.Hands[s].Contains(lowest)), lowest); return; }
        int winner = t.Score(WonLast) - 1, loser = LastOne(t), best = t.Hands[loser].MaxBy(RankOf);
        if (t.Hands[loser].Contains(Card.LittleJoker) && t.Hands[loser].Contains(Card.BigJoker))
        {
            // Both jokers are shown instead, and nothing is given.
            t.Where[Card.LittleJoker] = t.Where[Card.BigJoker] = CardTable.InHand + loser + 1;
            Begin(t, winner);
            return;
        }
        t.Hands[loser].Remove(best);
        t.Hands[winner].Add(best);
        t.Where[best] = CardTable.InHand + winner + 1;
        t.Stage = GiveStage;
        t.Turn = winner;
    }

    protected override IReadOnlyList<int> Calls(CardTable t) => t.Hands[t.Turn].Where(c => RankOf(c) <= 7).Select(c => Give + c).ToList() is { Count: > 0 } low ? low : [.. t.Hands[t.Turn].Select(c => Give + c)];
    protected override (int Card, int Cell)? PlayedTo(CardTable t, int code) => t.Stage == GiveStage ? (code - Give, CardTable.TableCell(CardTable.Columns / 2)) : null;

    protected override void Call(CardTable t, int code)
    {
        int card = code - Give, loser = LastOne(t);
        t.Hands[t.Turn].Remove(card);
        t.Hands[loser].Add(card);
        t.Where[card] = CardTable.InHand + loser + 1;
        Begin(t, t.Turn);
    }

    protected override int CallPolicy(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        var hand = t.Hands[t.Turn];
        return moves.MinBy(m => hand.Count(c => RankOf(c) == RankOf(m - Give)) * 10 + RankOf(m - Give));
    }

    protected override string TellCall(CardTable before, CardTable after, int code) => $"gives {Seat(LastOne(before))} the {Name(code - Give)}";
    protected override string Prompt(CardTable t, Func<int, string> name) =>
        t.Stage == GiveStage ? $"{name(LastOne(t))} came last and gave you their best card. Give one from 3 to 10 back." : base.Prompt(t, name);
}

/// <summary>
/// Tiến lên, "go forward", the national card game of Vietnam, by Pagat's rules: 13 cards each; singles, pairs, triples,
/// fours, runs of three or more, and runs of three or more pairs. Suits break ties (hearts, diamonds, clubs, spades).
/// Whoever passes is out until the table is cleared. A four of a kind or three pairs in a row beat a single 2, four
/// pairs a pair of 2s, and five pairs three of them, even from a player who has passed.
/// </summary>
public sealed class TienLenRules(Random random) : PlacedClimbingRules(random)
{
    public TienLenRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [4, 3, 2];
    public static readonly string[] Variants = ["To 15", "To 10", "To 25", "To 15, four 2s win at once", "To 15, trading cards after each hand"];
    public const int GiveStage = 2, Give = 100;
    private const int InstantAt = Own, GivenAt = Own + 1;
    private static readonly int[] AllCards = [.. Enumerable.Range(0, Card.Count)];

    public override GameType Type => GameType.TienLen;
    protected override bool PlaysWith(int players) => players is >= 2 and <= 4;
    protected override int Target(CardTable t) => t.Variant switch { 1 => 10, 2 => 25, _ => 15 };
    protected override bool Allows(Combo kind, int length) => kind is Combo.Triple || kind is Combo.Run or Combo.PairRun && length >= 3;
    protected override bool SuitsCount => true;
    protected override int SuitPlace(int suit) => suit switch { 0 => 0, 3 => 1, 2 => 2, _ => 3 };
    protected override bool PassingLocks => true;

    protected override bool Beats(Made play, Made last)
    {
        if (play.Kind == last.Kind && play.Length == last.Length) return play.Top > last.Top;
        if (last.Top / 4 != Two) return false;
        return last.Kind switch
        {
            Combo.Single => play.Kind == Combo.Four || play is { Kind: Combo.PairRun, Length: 3 },
            Combo.Pair => play is { Kind: Combo.PairRun, Length: 4 },
            Combo.Triple => play is { Kind: Combo.PairRun, Length: 5 },
            _ => false,
        };
    }

    /// <summary>A player who has passed may still strike down 2s.</summary>
    protected override bool MayReturn(CardTable t, int seat) => Last(t) is { } last && Plays(t.Hands[seat], last).Any(m => m.Kind != last.Kind);

    protected override void DealHand(CardTable t, Random rng)
    {
        var pack = Shuffle(AllCards, rng);
        for (int k = 1; k <= t.Players; k++) t.Hands[(t.Dealer + k) % t.Players].AddRange(Take(pack, 13));
        t.Stock.AddRange(pack);
        if (t.Variant == 3 && Array.FindIndex(t.Hands, h => h.Count(c => RankOf(c) == Two) == 4) is >= 0 and var lucky)
        {
            t.Numbers[InstantAt] = lucky + 1;
            t.AddScore(lucky, t.Players - 1);
            t.SetScore(WonLast, lucky + 1);
            t.SetScore(LostLast, t.Next(t.Dealer) + 1); // who deals next
            t.Stage = DealStage;
            t.Turn = NextDealer(t);
            return;
        }
        if (t.HandNo > 1 && t.Variant == 4)
        {
            // The last gives the first their two best cards, and with four the third gives the second one.
            Trade(t, LastOne(t), First(t), t.Players == 4 ? 2 : 1);
            if (t.Players == 4) Trade(t, 6 - LastOne(t) - First(t) - Second(t), Second(t), 1);
            t.Stage = GiveStage;
            t.Turn = First(t);
            return;
        }
        if (t.HandNo > 1) { Begin(t, First(t)); return; }
        int lowest = t.Hands.SelectMany(h => h).MinBy(c => SortKey(t, c));
        Begin(t, Enumerable.Range(0, t.Players).First(s => t.Hands[s].Contains(lowest)), lowest);
    }

    protected override int NextDealer(CardTable t) => LastOne(t);

    // ── Trading ─────────────────────────────────────────────────────

    private void Trade(CardTable t, int from, int to, int cards)
    {
        foreach (int c in t.Hands[from].OrderByDescending(c => SortKey(t, c)).Take(cards).ToList()) Hand(t, c, from, to);
    }
    private static void Hand(CardTable t, int card, int from, int to)
    {
        t.Hands[from].Remove(card);
        t.Hands[to].Add(card);
        t.Where[card] = CardTable.InHand + to + 1;
    }
    /// <summary>Who gets a card back from the seat to move.</summary>
    private static int Receiver(CardTable t) => t.Turn == First(t) ? LastOne(t) : 6 - LastOne(t) - First(t) - Second(t);

    protected override IReadOnlyList<int> Calls(CardTable t) => [.. t.Hands[t.Turn].Select(c => Give + c)];
    protected override (int Card, int Cell)? PlayedTo(CardTable t, int code) => t.Stage == GiveStage ? (code - Give, CardTable.TableCell(CardTable.Columns / 2)) : null;

    protected override void Call(CardTable t, int code)
    {
        Hand(t, code - Give, t.Turn, Receiver(t));
        int given = ++t.Numbers[GivenAt];
        if (t.Players == 4 && given < 3) { if (given == 2) t.Turn = Second(t); return; }
        Begin(t, First(t));
    }

    protected override int CallPolicy(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        var hand = t.Hands[t.Turn];
        return moves.MinBy(m => hand.Count(c => RankOf(c) == RankOf(m - Give)) * 6 + RankOf(m - Give) * 1.5
            + (hand.Any(c => RankOf(c) == RankOf(m - Give) + 1) && hand.Any(c => RankOf(c) == RankOf(m - Give) + 2) ? 4 : 0));
    }

    protected override string TellCall(CardTable before, CardTable after, int code) => $"gives {Seat(Receiver(before))} the {Name(code - Give)}";
    protected override string HandText(CardTable t, Func<int, string> name) => t.Numbers[InstantAt] > 0 ? $"{name(t.Numbers[InstantAt] - 1)} was dealt all four 2s and wins the hand at once." : base.HandText(t, name);
    protected override string Prompt(CardTable t, Func<int, string> name) => t.Stage == GiveStage
        ? $"{name(Receiver(t))} gave you their best {(t.Turn == First(t) && t.Players == 4 ? "two cards" : "card")}. Give {(t.Turn == First(t) && t.Players == 4 ? $"{2 - t.Numbers[GivenAt]} back" : "one back")}: any you like."
        : base.Prompt(t, name);
}

/// <summary>
/// Dou Dizhu, "fight the landlord", the most played card game in China, by Pagat's rules: three players, 54 cards, 17
/// each and three over. The highest bidder (1 to 3) takes those and plays alone. Suits don't count; runs are of five
/// cards, three pairs or two triples up to the ace, and triples may take cards or pairs along. A four of a kind (a bomb)
/// beats anything, both jokers (the rocket) beat that, and each doubles the stake, as does winning before the other
/// side has played. With four players a second pack adds larger bombs and joker pairs.
/// Bomb length then records its card count and rocket length counts pairs of jokers.
/// </summary>
public sealed class DouDizhuRules(Random random) : ClimbingRules(random)
{
    public DouDizhuRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [3, 4];
    public static readonly string[] Variants = ["6 deals", "12 deals", "24 deals"];
    /// <summary>Bids are <see cref="Bid"/> + 0 (pass) to 3.</summary>
    public const int BidStage = 2, Bid = 100;
    private const int LandlordAt = Own, BidAt = Own + 1, SaidAt = Own + 2, DoublesAt = Own + 3, LordPlaysAt = Own + 4, FarmerPlaysAt = Own + 5, GainAt = Own + 6, FirstAt = Own + 7;
    private static readonly int[] AllCards = [.. Enumerable.Range(0, Card.Count), Card.LittleJoker, Card.BigJoker];

    public override GameType Type => GameType.DouDizhu;
    protected override bool PlaysWith(int players) => players is 3 or 4;
    protected override bool UsesTwoPacks(CardTable t) => t.Players == 4;
    protected override int FaceId(int card) => card % Card.WithJokers;
    protected override int SortKey(CardTable t, int card) => base.SortKey(t, FaceId(card));
    protected override bool Beats(Made play, Made last) =>
        play.Kind == Combo.Four && last.Kind == Combo.Four && play.Length != last.Length
            ? play.Length > last.Length : base.Beats(play, last);
    protected override bool Allows(Combo kind, int length) => kind switch { Combo.Run => length >= 5, Combo.PairRun => length >= 3, _ => true };
    public static int Deals(CardTable t) => t.Variant switch { 1 => 12, 2 => 24, _ => 6 };
    private const int RollingAt = Own + 8;
    protected override int DealVersionSlot(CardTable t) => t.Players == 3 ? RollingAt : -1;

    public static int Landlord(CardTable t) => t.Numbers[LandlordAt] - 1;
    protected override bool Together(CardTable t, int a, int b) => a == b || a != Landlord(t) && b != Landlord(t);

    protected override void DealHand(CardTable t, Random rng)
    {
        int size = UsesTwoPacks(t) ? 25 : 17;
        var pack = Shuffle(UsesTwoPacks(t) ? Enumerable.Range(0, CardTable.TwoPacks) : AllCards, rng);
        for (int k = 1; k <= t.Players; k++) t.Hands[(t.Dealer + k) % t.Players].AddRange(Take(pack, size));
        t.Stock.AddRange(pack);
        // One card is dealt face up, and whoever gets it bids first.
        t.Turn = rng.Next(t.Players);
        int shown = t.Hands[t.Turn][rng.Next(size)];
        t.Where[shown] = CardTable.InHand + t.Turn + 1;
        t.Numbers[FirstAt] = shown + 1;
        t.Stage = BidStage;
    }

    protected override IReadOnlyList<int> Calls(CardTable t) => [Bid, .. Enumerable.Range(1, 3).Where(b => b > t.Numbers[BidAt]).Select(b => Bid + b)];

    protected override void Call(CardTable t, int code)
    {
        int seat = t.Turn, bid = code - Bid;
        t.Numbers[SaidAt]++;
        t.Plates[seat] = bid == 0 ? CardWords.Plate("pass") : CardWords.Plate("bid", bid);
        if (bid > 0) { t.Numbers[BidAt] = bid; t.Numbers[LandlordAt] = seat + 1; }
        // Count the raise itself, then consecutive passes.
        if ((UsesTwoPacks(t) || t.Numbers[RollingAt] != 0) && bid > 0) t.Numbers[SaidAt] = 1;
        if (t.Numbers[SaidAt] < t.Players && bid < 3) { t.Turn = t.Next(seat); return; }
        int lord = Landlord(t);
        if (lord < 0) { t.Stage = DealStage; t.Turn = t.Next(t.Dealer); return; } // thrown in
        foreach (int c in t.Stock) t.Where[c] = CardTable.InHand + lord + 1; // shown to everyone
        t.Hands[lord].AddRange(t.Stock);
        t.Stock.Clear();
        for (int s = 0; s < t.Players; s++) t.Plates[s] = CardWords.Plate(s == lord ? "landlord" : "farmer");
        Begin(t, lord);
    }

    public override void Play(CardTable t, int code)
    {
        base.Play(t, code);
        if (!UsesTwoPacks(t) || t.Stage != PlayStage) return;
        for (int s = 0; s < t.Players; s++)
            t.Plates[s] = CardWords.Plate(s == Landlord(t) ? "landlord" : "farmer", t.Hands[s].Count);
    }

    protected override void Played(CardTable t, int seat, Made made)
    {
        if (made.Kind == Combo.Rocket || made.Kind == Combo.Four && (!UsesTwoPacks(t) || made.Length >= 6)) t.Numbers[DoublesAt]++;
        t.Numbers[seat == Landlord(t) ? LordPlaysAt : FarmerPlaysAt]++;
    }

    protected override bool HandDone(CardTable t) => true;

    protected override void EndHand(CardTable t)
    {
        int lord = Landlord(t);
        bool won = t.Hands[lord].Count == 0;
        if (won && t.Numbers[FarmerPlaysAt] == 0 || !won && t.Numbers[LordPlaysAt] == 1) t.Numbers[DoublesAt]++;
        int stake = t.Numbers[BidAt] << t.Numbers[DoublesAt];
        for (int s = 0; s < t.Players; s++) t.AddScore(s, (s == lord ? t.Players - 1 : -1) * (won ? stake : -stake));
        t.Numbers[GainAt] = won ? stake : -stake;
        t.SetScore(5, 0);
    }

    protected override int Winner(CardTable t)
    {
        if (t.HandNo < Deals(t)) return -1;
        int best = Enumerable.Range(0, t.Players).Max(t.Score);
        return Enumerable.Range(0, t.Players).Count(s => t.Score(s) == best) > 1 ? -2 : Enumerable.Range(0, t.Players).First(s => t.Score(s) == best);
    }

    protected override double Value(CardTable t, int seat) => Landlord(t) < 0 ? 0 : t.Numbers[GainAt] * (seat == Landlord(t) ? t.Players - 1 : -1);

    protected override int HideMore(CardTable t, int me, List<int> pool)
    {
        // Sampling with a fixed seed must not depend on the actual hidden deal.
        if (UsesTwoPacks(t)) pool.Sort();
        return 0;
    }

    protected override int Simulate(CardTable t, IReadOnlyList<int> moves)
    {
        if (!UsesTwoPacks(t)) return base.Simulate(t, moves);
        if (t.Stage == BidStage) return ChooseFour(t, moves, true);
        var ranked = new List<(int Code, double Score)>();
        int preferred = ChooseFour(t, moves, true, ranked);
        if (preferred != PassCode && CardCount(Made.From(preferred)) == t.Hands[t.Turn].Count) return preferred;
        var choices = ranked.OrderByDescending(x => x.Score).Take(4).Select(x => x.Code).ToList();
        if (ranked.Count > 4)
        {
            var strongest = ranked.MaxBy(x => Made.From(x.Code).Kind is Combo.Four or Combo.Rocket ? 100 : Made.From(x.Code).Top);
            if (!choices.Contains(strongest.Code)) choices.Add(strongest.Code);
        }
        if (moves.Contains(PassCode)) choices.Add(PassCode);
        if (choices.Count <= 1) return preferred;
        choices.Remove(preferred);
        choices.Insert(0, preferred);
        var wins = new int[choices.Count];
        var rng = new Random(Random.Next());
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int n = 0; n < 16 && clock.ElapsedMilliseconds < ThinkMs; n++)
        {
            var world = SampleDeal(t, rng);
            var hands = world.Hands.Select(Tally).ToArray();
            for (int i = 0; i < choices.Count; i++)
                if (Rollout(t, hands, choices[i])) wins[i]++;
        }
        return choices[Array.IndexOf(wins, wins.Max())];
    }

    internal CardTable SampleDeal(CardTable t, Random rng)
    {
        var world = t.Clone();
        Guess(world, t.Turn, rng);
        return world;
    }

    // Suits and copy IDs never break ties. Play out only rank counts, using
    // the same legal patterns as the live game and stopping at the first empty hand.
    private bool Rollout(CardTable t, int[][] deal, int code)
    {
        var hands = deal.Select(h => (int[])h.Clone()).ToArray();
        int seat = t.Turn, owner = LastOwner(t), lord = Landlord(t);
        var last = Last(t);
        while (true)
        {
            var hand = hands[seat];
            if (code != PassCode)
            {
                owner = seat;
                var m = Made.From(code);
                last = m;
                if (m.Kind == Combo.Rocket) hand[SmallJoker] = hand[BigJoker] = 0;
                else if (m.Kind == Combo.Four) hand[m.Top] -= m.Length;
                else
                {
                    for (int i = 0; i < m.Length; i++) hand[m.Top - i] -= Thickness(m.Kind);
                    int used = 0;
                    if (m.Kind == Combo.TripleAndPair)
                        for (int i = 0; i < m.Length; i++)
                        {
                            int best = -1;
                            for (int r = 0; r < Ranks; r++)
                                if ((used & (1 << r)) == 0 && hand[r] >= 2 && (r > m.Top || r <= m.Top - m.Length)
                                    && (best < 0 || r + hand[r] * 8 < best + hand[best] * 8)) best = r;
                            used |= 1 << best;
                            hand[best] -= 2;
                        }
                }
                if (hand.Sum() == 0) return Together(t, seat, t.Turn);
            }
            seat = (seat + 1) % 4;
            if (seat == owner) last = null;
            hand = hands[seat];
            int size = hand.Sum();
            bool friend = last != null && seat != lord && owner != lord;
            int danger = seat == lord ? 40 : hands[lord].Sum();
            if (seat == lord)
                for (int s = 0; s < 4; s++)
                    if (s != lord) danger = Math.Min(danger, hands[s].Sum());
            double high = last == null ? -100 : friend ? 100 : danger <= 3 ? -50 : 0;
            code = PassCode;
            foreach (var play in Patterns([], hand, last, true))
            {
                int count = CardCount(play);
                if (count == size) return Together(t, seat, t.Turn);
                double score = 1 + count * (last == null ? 0.6 : 0.25) - play.Top * 0.08;
                if (play.Kind is Combo.Four or Combo.Rocket) score += 0.5 - (last == null ? 4 : danger <= 5 ? 2 : 6);
                else for (int i = 0; i < play.Length; i++)
                {
                    int n = hand[play.Top - i];
                    score += n == Thickness(play.Kind) ? 0.5 : n >= 4 ? -4 : -0.9;
                }
                if (play.Kind == Combo.TripleAndPair) score += 0.5 * play.Length;
                if (score > high) { high = score; code = play.Code; }
            }
        }
    }

    protected override int Policy(CardTable t, IReadOnlyList<int> moves, Random rng) =>
        UsesTwoPacks(t) ? ChooseFour(t, moves, false) : base.Policy(t, moves, rng);

    // Evaluate each rank pattern once. Only the sizes of other hands are public.
    private int ChooseFour(CardTable t, IReadOnlyList<int> moves, bool hard, List<(int Code, double Score)>? ranked = null)
    {
        int me = t.Turn, lord = Landlord(t);
        var hand = t.Hands[me];
        var counts = Tally(hand);
        if (t.Stage == BidStage)
        {
            double strength = counts.Sum(n => n >= 4 ? n - 2 : 0)
                + counts[BigJoker] * 2 + counts[SmallJoker] * 1.5 + counts[Two] + counts[Ace] * 0.4;
            int bid = strength >= 12 ? 3 : strength >= 9 ? 2 : strength >= 7 ? 1 : 0;
            return moves.Contains(Bid + bid) ? Bid + bid : Bid;
        }

        bool lead = Last(t) is null, partnerWinning = !lead && Together(t, me, LastOwner(t));
        int danger = 40, partner = -1;
        for (int s = 0; s < 4; s++)
        {
            if (!Together(t, me, s)) danger = Math.Min(danger, t.Hands[s].Count);
            else if (s != me && (partner < 0 || t.Hands[s].Count < t.Hands[partner].Count)) partner = s;
        }
        int help = partner < 0 ? 40 : t.Hands[partner].Count;
        double best = lead ? double.NegativeInfinity : partnerWinning ? double.PositiveInfinity : danger <= 3 ? -100 : 0;
        int choice = PassCode;
        foreach (int code in moves)
        {
            if (code == PassCode) continue;
            var made = Made.From(code);
            var cards = CardsFor(hand, made);
            if (cards.Count == hand.Count) return code;
            if (partnerWinning) continue;

            bool bomb = made.Kind is Combo.Four or Combo.Rocket;
            double score = cards.Count * (lead ? 0.6 : 0.25) + 1 - made.Top * 0.08;
            if (bomb) score -= lead ? 4 : danger <= 5 ? 2 : 6;
            var left = (int[])counts.Clone();
            foreach (int card in cards) left[RankOf(card)]--;
            for (int r = 0; r < Ranks; r++)
            {
                if (counts[r] == left[r]) continue;
                if (left[r] == 0) score += 0.5;
                else score -= counts[r] >= 4 ? 4 : 0.9;
            }
            if (hard)
            {
                // Keep control for a finish, and avoid leaving isolated low singles.
                if (left.Count(n => n > 0) == 1 || CanFinishNext(hand, cards)) score += 5 + made.Top * 0.35 + (bomb ? 7 : 0);
                for (int r = 0; r < Ace; r++) if (left[r] == 1 && counts[r] > 1) score -= 0.35;
                if (bomb && !lead && danger <= 4) score += 5;
                if (!lead && !bomb && danger <= 8) score += 1;
                if (lead && help <= 3 && cards.Count == help && help != danger) score += 10 - made.Top * 0.5;
                if (danger <= 3 && cards.Count == danger) score += made.Top * 0.7 - (lead ? 12 : 0);
                if (!lead && danger <= 2 && bomb) score += 6;
            }
            ranked?.Add((code, score));
            if (score > best) { best = score; choice = code; }
        }
        return choice;
    }

    private bool CanFinishNext(List<int> hand, List<int> cards)
    {
        if (hand.Count - cards.Count > 12) return false;
        var left = hand.Except(cards).ToList();
        return Plays(left, null, true).Any(m => IsMade(left, m));
    }

    protected override int CallPolicy(CardTable t, IReadOnlyList<int> moves, Random rng)
    {
        double strength = 0;
        foreach (var g in t.Hands[t.Turn].GroupBy(RankOf)) strength += g.Count() == 4 ? 3 : g.Key switch { BigJoker => 2.4, SmallJoker => 1.7, Two => g.Count() * 1.1, Ace => g.Count() * 0.4, _ => 0 };
        strength -= Math.Max(0, Burden(Tally(t.Hands[t.Turn])) - 4) * 0.35;
        int bid = strength >= 4.6 ? 3 : strength >= 3.6 ? 2 : strength >= 2.8 ? 1 : 0;
        return moves.Contains(Bid + bid) ? Bid + bid : Bid;
    }

    private static int[] Tally(IEnumerable<int> cards)
    {
        var counts = new int[Ranks];
        foreach (int c in cards) counts[RankOf(c)]++;
        return counts;
    }

    protected override string Label(CardTable t, int code) => t.Stage != BidStage ? base.Label(t, code) : code == Bid ? "Pass" : $"Bid {code - Bid}";
    protected override string TellCall(CardTable before, CardTable after, int code)
    {
        if (after.Stage != PlayStage) return code == Bid ? "passes" : $"bids {code - Bid}";
        return $"{(code == Bid ? "passes" : $"bids {code - Bid}")}; {Seat(Landlord(after))} is the landlord and takes {Names(before.Stock)}";
    }

    protected override string HandText(CardTable t, Func<int, string> name)
    {
        if (Landlord(t) < 0) return "Everyone passed.";
        int gain = t.Numbers[GainAt], doubles = t.Numbers[DoublesAt];
        return $"{name(Landlord(t))}, the landlord, {(gain > 0 ? "won" : "lost")}: {(gain > 0 ? "+" : "−")}{(t.Players - 1) * Math.Abs(gain)}{(doubles > 0 ? $" (doubled {(doubles == 1 ? "once" : $"{doubles} times")})" : "")}.";
    }

    protected override string ScoreText(CardTable t, Func<int, string> name) => $"{string.Join(", ", Enumerable.Range(0, t.Players).Select(s => $"{name(s)} {t.Score(s)}"))}. Deal {Math.Min(Math.Max(1, t.HandNo), Deals(t))} of {Deals(t)}.";

    protected override string Prompt(CardTable t, Func<int, string> name) => t.Stage == BidStage
        ? $"{(t.Numbers[SaidAt] == 0 && t.Numbers[FirstAt] > 0 ? $"The {Name(t.Numbers[FirstAt] - 1)} was dealt face up to you, so you bid first. " : "")}Bid to be the landlord, who plays alone and gets the {(UsesTwoPacks(t) ? "eight" : "three")} cards, or pass."
        : UsesTwoPacks(t)
        ? $"{string.Join(", ", Enumerable.Range(0, 4).Select(s => $"{name(s)} ({(s == Landlord(t) ? "landlord" : "farmer")}) {t.Hands[s].Count}"))}. {PlayPrompt(t, name)}"
        : $"{(Landlord(t) == t.Turn ? "You are the landlord" : $"{name(Landlord(t))} is the landlord")}. {PlayPrompt(t, name)}";
}
