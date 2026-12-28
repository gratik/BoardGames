using System;
using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// The shared part of the trick-taking games: a card each in turn, the strongest takes the trick and leads to the
/// next, a finished trick stays on the table until the next card is led, and a computer that plays by the old
/// maxims (win cheaply, give points to a partner's trick, throw nothing on the other side's).
/// </summary>
public abstract class TrickRules(Random random) : CardRules(random)
{
    /// <summary>The stage tricks are played in. Stages between it and 0 are the game's calls.</summary>
    public const int PlayStage = 1;

    private const int TricksAt = CardTable.Free + 26, PointsAt = CardTable.Free + 32;

    /// <summary>The tricks a seat has won this hand.</summary>
    public static int TricksOf(CardTable t, int seat) => t.Numbers[TricksAt + seat];
    /// <summary>The points a seat has won in tricks this hand.</summary>
    public static int PointsOf(CardTable t, int seat) => t.Numbers[PointsAt + seat];

    /// <summary>The trump suit, or −1.</summary>
    public abstract int Trumps(CardTable t);
    /// <summary>How strong a card is among its own (the suits of <see cref="CardRules.SuitOf"/>).</summary>
    public abstract int Strength(CardTable t, int card);
    /// <summary>What a card is worth to whoever wins it.</summary>
    public virtual int Points(CardTable t, int card) => 0;
    /// <summary>What the rules give for winning a trick, beside its cards.</summary>
    protected virtual int PointsPerTrick => 0;
    /// <summary>What the trick itself is worth to the computer, beside its cards.</summary>
    protected virtual double TrickWorth(CardTable t) => PointsPerTrick;
    /// <summary>Whether two seats play together this hand.</summary>
    protected virtual bool Together(CardTable t, int a, int b) => a == b || Partners(t) && a % 2 == b % 2;
    /// <summary>What happens after a trick (drawing cards, a bonus); the hand goes on.</summary>
    protected virtual void AfterTrick(CardTable t, int winner, IReadOnlyList<(int Seat, int Card)> trick) { }
    /// <summary>Whether the hand has been decided.</summary>
    protected virtual bool HandDone(CardTable t) => t.Hands.All(h => h.Count == 0);
    /// <summary>Scores a finished hand and passes the deal on.</summary>
    protected abstract void EndHand(CardTable t);

    protected override int SortKey(CardTable t, int card)
    {
        int suit = SuitOf(t, card);
        return (suit == Trumps(t) ? 9 : suit > 3 ? 8 : SuitOrder(suit)) * 100 + Strength(t, card);
    }

    public int Winning(CardTable t, IReadOnlyList<(int Seat, int Card)> trick)
    {
        var best = trick[0];
        for (int k = 1; k < trick.Count; k++) if (Beats(t, trick[k].Card, best.Card)) best = trick[k];
        return best.Seat;
    }

    /// <summary>Who takes a finished trick, where a game has an exception to the strongest card.</summary>
    protected virtual int Taker(CardTable t, IReadOnlyList<(int Seat, int Card)> trick) => Winning(t, trick);

    /// <summary>Whether a card played later takes the trick from the one winning it.</summary>
    public virtual bool Beats(CardTable t, int card, int best)
    {
        int suit = SuitOf(t, card), bestSuit = SuitOf(t, best), trumps = Trumps(t);
        return suit == bestSuit ? Strength(t, card) > Strength(t, best) : suit == trumps;
    }

    /// <summary>The cards that may be played; follow suit if you can, as most games ask.</summary>
    public virtual List<int> Legal(CardTable t)
    {
        var hand = t.Hands[t.Turn];
        if (t.TrickCount == 0 || t.TrickFull) return [.. hand];
        int led = SuitOf(t, t.Table[t.Leader]);
        var follow = hand.Where(c => SuitOf(t, c) == led).ToList();
        return follow.Count > 0 ? follow : [.. hand];
    }

    /// <summary>Whether not following suit shows a void (it doesn't where following isn't compulsory).</summary>
    protected virtual bool MustFollow(CardTable t) => true;

    /// <summary>Whether playing a card shows that the seat has none of the suit led.</summary>
    protected virtual bool ShowsVoid(CardTable t, int card) => MustFollow(t) && SuitOf(t, card) != SuitOf(t, t.Table[t.Leader]);

    /// <summary>A trick's points in words.</summary>
    protected virtual string PointWord(int points) => Count(points, "point");

    public override IReadOnlyList<int> Moves(CardTable t) => t.Stage == PlayStage ? Legal(t) : Calls(t);
    protected virtual IReadOnlyList<int> Calls(CardTable t) => [];
    protected virtual void Call(CardTable t, int code) { }

    /// <summary>Starts the tricks with a seat to lead.</summary>
    protected static void Lead(CardTable t, int seat)
    {
        t.ClearTable();
        t.Stage = PlayStage;
        t.Leader = t.Turn = seat;
    }

    public override void Play(CardTable t, int code)
    {
        if (t.Stage != PlayStage) { Call(t, code); return; }
        int seat = t.Turn;
        if (t.TrickFull) t.ClearTable();
        if (t.TrickCount == 0) t.Leader = seat;
        else if (ShowsVoid(t, code)) t.ShowVoid(seat, SuitOf(t, t.Table[t.Leader]));
        t.Hands[seat].Remove(code);
        t.Table[seat] = code;
        t.TrickCount++;
        t.Where[code] = CardTable.Gone;
        if (!t.TrickFull) { t.Turn = t.Next(seat); return; }

        var trick = t.Trick();
        int winner = Taker(t, trick);
        t.Numbers[TricksAt + winner]++;
        t.Numbers[PointsAt + winner] += PointsPerTrick;
        foreach (var (_, card) in trick) { t.Numbers[PointsAt + winner] += Points(t, card); t.Where[card] = winner + 1; }
        t.Piles[winner]++;
        t.Turn = winner;
        AfterTrick(t, winner, trick);
        if (HandDone(t)) { EndHand(t); t.Stage = DealStage; t.Turn = NextDealer(t); }
    }

    protected static void AddPoints(CardTable t, int seat, int points) => t.Numbers[PointsAt + seat] += points;

    /// <summary>The tricks, or card points, of a seat and everyone playing with it.</summary>
    protected int SideTricks(CardTable t, int seat) => Enumerable.Range(0, t.Players).Where(s => Together(t, seat, s)).Sum(s => TricksOf(t, s));
    protected int SidePoints(CardTable t, int seat) => Enumerable.Range(0, t.Players).Where(s => Together(t, seat, s)).Sum(s => PointsOf(t, s));

    protected override string Tell(CardTable before, CardTable after, int code)
    {
        if (before.Stage != PlayStage) return TellCall(before, after, code);
        string text = $"plays the {Name(code)}{(before.Doubled && before.Turn > 1 ? " from the table" : "")}";
        if (after.TrickFull)
        {
            var trick = after.Trick();
            int winner = Taker(before, trick), points = trick.Sum(x => Points(before, x.Card)) + PointsPerTrick;
            text += $"; {Seat(after.Person(winner))} takes the trick{(points > 0 ? $" ({PointWord(points)})" : "")}";
        }
        return text;
    }

    protected virtual string TellCall(CardTable before, CardTable after, int code) => Label(before, code);

    protected override string? TableWord(int slot) => slot < CardTable.MaxSeats ? $"{Seat(slot)}'s place in the trick" : null;

    /// <summary>"Your lead." or what may be played to the trick.</summary>
    protected string TrickPrompt(CardTable t)
    {
        if (t.TrickCount == 0 || t.TrickFull) return "Your lead.";
        int led = SuitOf(t, t.Table[t.Leader]);
        string word = SuitName(t, led);
        if (!MustFollow(t)) return "Play any card.";
        return t.Hands[t.Turn].Any(c => SuitOf(t, c) == led) ? $"Follow suit: play {word}." : $"You have no {word}: play {(Legal(t).Count < t.Hands[t.Turn].Count ? "a trump" : "any card")}.";
    }

    protected virtual string SuitName(CardTable t, int suit) => suit < 4 ? CardWords.Suit(Pack, suit) : "trumps";

    // ── Medium ──────────────────────────────────────────────────────

    protected override int Policy(CardTable t, IReadOnlyList<int> moves, Random rng) => t.Stage == PlayStage ? TrickPolicy(t, moves) : CallPolicy(t, moves, rng);

    protected virtual int CallPolicy(CardTable t, IReadOnlyList<int> moves, Random rng) => moves[0];

    /// <summary>What it costs to part with a card: its points, its strength, and more for a trump.</summary>
    protected virtual double Cost(CardTable t, int card) => Points(t, card) * 3 + Strength(t, card) * 0.5 + (SuitOf(t, card) == Trumps(t) ? 12 : 0);

    /// <summary>Whether every stronger card of its suit has been seen or is in the hand, so only a trump can beat it.</summary>
    protected bool IsTop(CardTable t, int card, List<int> hand)
    {
        int suit = SuitOf(t, card), strength = Strength(t, card);
        foreach (int c in PackCards) if (t.Where[c] is 0 or > CardTable.InHand && c != card && SuitOf(t, c) == suit && Strength(t, c) > strength && !hand.Contains(c)) return false;
        return true;
    }

    /// <summary>Every card of the pack.</summary>
    protected abstract IReadOnlyList<int> PackCards { get; }

    protected virtual int TrickPolicy(CardTable t, IReadOnlyList<int> legal)
    {
        if (legal.Count == 1) return legal[0];
        int seat = t.Turn, trumps = Trumps(t);
        var hand = t.Hands[seat];
        bool leading = t.TrickCount == 0 || t.TrickFull;
        if (leading && !MustFollow(t)) return legal.MinBy(c => Cost(t, c));
        if (leading)
        {
            // Cash a side suit's top card while the others still have to follow, draw trumps when long in them,
            // otherwise lead the cheapest card.
            bool trumpsOut = trumps >= 0 && PackCards.Any(c => t.Where[c] is 0 or > CardTable.InHand && SuitOf(t, c) == trumps && !hand.Contains(c));
            int mine = hand.Count(c => SuitOf(t, c) == trumps);
            var top = legal.Where(c => SuitOf(t, c) != trumps && IsTop(t, c, hand) && (!trumpsOut || hand.Count(x => SuitOf(t, x) == SuitOf(t, c)) <= 4)).ToList();
            if (top.Count > 0) return top.MaxBy(c => Points(t, c) * 10 + Strength(t, c));
            if (trumpsOut && mine >= Math.Max(3, hand.Count / 2) && legal.Where(c => SuitOf(t, c) == trumps).ToList() is { Count: > 0 } strong)
                return IsTop(t, strong.MaxBy(c => Strength(t, c)), hand) ? strong.MaxBy(c => Strength(t, c)) : strong.MinBy(c => Cost(t, c));
            return legal.MinBy(c => Cost(t, c) - hand.Count(x => SuitOf(t, x) == SuitOf(t, c)) * 0.3);
        }
        var trick = t.Trick();
        int winner = Winning(t, trick), winning = trick.First(x => x.Seat == winner).Card;
        bool last = trick.Count == t.TrickSize - 1, ours = Together(t, seat, winner);
        double worth = trick.Sum(x => Points(t, x.Card)) + TrickWorth(t);
        var beats = legal.Where(c => Beats(t, c, winning)).ToList();
        bool safe = last || IsTop(t, winning, hand) && (SuitOf(t, winning) == trumps || trumps < 0);
        if (ours && safe) return legal.MaxBy(c => Points(t, c) * 4 - Strength(t, c) * 0.4 - (SuitOf(t, c) == trumps ? 8 : 0));
        if (ours && beats.Count > 0 && Strength(t, winning) > 8) return legal.MinBy(c => Cost(t, c));
        if (beats.Count > 0)
        {
            if (last)
            {
                // Just enough, or a card worth points; a trump only for a trick worth one.
                var take = beats.MaxBy(c => Points(t, c) * 4 - (SuitOf(t, c) == trumps ? 6 : 0) - Strength(t, c) * 0.4);
                if (SuitOf(t, take) != trumps || worth + Points(t, take) >= WorthATrump || SuitOf(t, trick[0].Card) == trumps) return take;
            }
            else
            {
                var sure = beats.Where(c => IsTop(t, c, hand) && (SuitOf(t, c) == trumps || trumps < 0 || SuitOf(t, c) == SuitOf(t, trick[0].Card))).ToList();
                if (sure.Count > 0 && (SuitOf(t, sure[0]) != trumps || worth >= WorthATrump)) return sure.MaxBy(c => Points(t, c) * 2 - Strength(t, c));
                if (worth >= WorthATrump) return beats.MinBy(c => Cost(t, c));
            }
        }
        return legal.MinBy(c => Cost(t, c));
    }

    /// <summary>How much a trick must hold before the computer spends a trump or a high card on it.</summary>
    protected virtual double WorthATrump => 4;
}
