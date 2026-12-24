using System;
using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// The shared part of the games in which one player takes on the others: the declarer and the contract, two or more
/// cards buried in the talon, contracts that are won by taking no tricks, and a set number of deals.
/// </summary>
public abstract class SoloRules(Random random) : TrickRules(random)
{
    private const int DeclarerAt = CardTable.Free, ContractAt = CardTable.Free + 1, BuriedAt = CardTable.Free + 2;
    /// <summary>The first number a game on this class may use, up to <see cref="TrickRules"/>'s own.</summary>
    protected const int Own = CardTable.Free + 3;
    public const int BidStage = 2, BuryStage = 3;
    /// <summary>Codes: passing, and burying a card (added to the card).</summary>
    public const int Pass = 100, Bury = 1000;

    /// <summary>Who plays alone, or −1 while nobody does.</summary>
    public static int Declarer(CardTable t) => t.Numbers[DeclarerAt] - 1;
    protected static void SetDeclarer(CardTable t, int seat) => t.Numbers[DeclarerAt] = seat + 1;
    /// <summary>What is being played, in the game's own numbers.</summary>
    public static int Contract(CardTable t) => t.Numbers[ContractAt];
    protected static void SetContract(CardTable t, int contract) => t.Numbers[ContractAt] = contract;
    /// <summary>How many cards the declarer has buried; the talon is theirs, and known to them, once it is all of them.</summary>
    public static int Buried(CardTable t) => t.Numbers[BuriedAt];
    protected static void SetBuried(CardTable t, int n) => t.Numbers[BuriedAt] = n;

    protected override bool Together(CardTable t, int a, int b) => a == b || Declarer(t) >= 0 && a != Declarer(t) && b != Declarer(t);
    protected override bool KnowsStock(CardTable t, int seat) => seat == Declarer(t) && Buried(t) > 0;

    /// <summary>How many deals the game lasts.</summary>
    public abstract int Deals(CardTable t);
    /// <summary>How many cards are buried.</summary>
    protected virtual int TalonSize => 2;
    /// <summary>Whether a seat is trying to take no tricks.</summary>
    protected virtual bool Avoids(CardTable t, int seat) => false;
    /// <summary>What follows once the cards are buried.</summary>
    protected virtual void AfterBury(CardTable t) => Lead(t, t.Next(t.Dealer));
    protected virtual bool MayBury(CardTable t, int card) => true;

    protected override (int Card, int Cell)? PlayedTo(CardTable t, int code) =>
        code >= Bury && t.Stage == BuryStage ? (code - Bury, CardTable.StockCell) : code < Bury ? base.PlayedTo(t, code) : null;

    /// <summary>The declarer takes the talon in hand, to bury as many cards.</summary>
    protected static void TakeTalon(CardTable t, int seat)
    {
        t.Hands[seat].AddRange(t.Stock);
        t.Stock.Clear();
        SetBuried(t, 0);
        t.Stage = BuryStage;
        t.Turn = seat;
    }

    protected override IReadOnlyList<int> Calls(CardTable t) => t.Stage == BuryStage ? [.. t.Hands[t.Turn].Where(c => MayBury(t, c)).Select(c => Bury + c)] : [];

    protected override void Call(CardTable t, int code)
    {
        if (t.Stage != BuryStage) return;
        t.Hands[t.Turn].Remove(code - Bury);
        t.Stock.Add(code - Bury);
        SetBuried(t, Buried(t) + 1);
        if (Buried(t) == TalonSize) AfterBury(t);
    }

    protected override string TellCall(CardTable before, CardTable after, int code) => before.Stage == BuryStage ? "buries a card" : base.TellCall(before, after, code);

    protected override int Winner(CardTable t)
    {
        if (t.HandNo < Deals(t) || t.Stage != DealStage) return -1;
        int best = Enumerable.Range(0, t.Players).Max(t.Score);
        var top = Enumerable.Range(0, t.Players).Where(s => t.Score(s) == best).ToList();
        return top.Count == 1 ? top[0] : -2;
    }

    protected override double Value(CardTable t, int seat)
    {
        double others = Enumerable.Range(0, t.Players).Where(s => s != seat).Average(t.Score);
        int points = SidePoints(t, seat);
        return (t.Score(seat) - others) * 10 + (Avoids(t, seat) ? 0 : points * 0.05);
    }

    protected override string ScoreText(CardTable t, Func<int, string> name) =>
        $"Deal {Math.Max(1, t.HandNo)} of {Deals(t)}. Score: {string.Join(", ", Enumerable.Range(0, t.Players).Select(s => $"{name(s)} {t.Score(s)}"))}.";

    protected override int TrickPolicy(CardTable t, IReadOnlyList<int> legal)
    {
        int seat = t.Turn, alone = Declarer(t);
        if (legal.Count == 1) return legal[0];
        bool leading = t.TrickCount == 0 || t.TrickFull;
        if (Avoids(t, seat))
        {
            if (leading) return legal.MinBy(c => Strength(t, c) + (SuitOf(t, c) == Trumps(t) ? 20 : 0));
            var trick = t.Trick();
            int winning = trick.First(x => x.Seat == Winning(t, trick)).Card;
            // The highest card that still loses; if none does, the highest when last and the lowest otherwise.
            var under = legal.Where(c => !Beats(t, c, winning)).ToList();
            if (under.Count > 0) return under.MaxBy(c => Strength(t, c) + (SuitOf(t, c) == Trumps(t) ? 20 : 0));
            return trick.Count == t.TrickSize - 1 ? legal.MaxBy(c => Strength(t, c)) : legal.MinBy(c => Strength(t, c));
        }
        if (alone >= 0 && Avoids(t, alone))
        {
            // Make the lone player win a trick: stay low, and throw high cards of the suits that can't hurt.
            if (leading) return legal.MinBy(c => Strength(t, c));
            int led = SuitOf(t, t.Table[t.Leader]);
            return SuitOf(t, legal[0]) == led ? legal.MinBy(c => Strength(t, c)) : legal.MaxBy(c => Strength(t, c));
        }
        return base.TrickPolicy(t, legal);
    }

    /// <summary>The best card to bury: points that would be lost, or the last card of a suit.</summary>
    protected int BuryPolicy(CardTable t, IReadOnlyList<int> moves)
    {
        var hand = t.Hands[t.Turn];
        if (Avoids(t, t.Turn)) return moves.MaxBy(m => Strength(t, m - Bury) * 2 - hand.Count(c => SuitOf(t, c) == SuitOf(t, m - Bury) && Strength(t, c) < 9) * 2);
        return moves.MaxBy(m =>
        {
            int card = m - Bury, suit = SuitOf(t, card);
            if (suit == Trumps(t)) return -50 - Strength(t, card);
            var own = hand.Where(c => SuitOf(t, c) == suit).ToList();
            bool top = IsTop(t, card, hand);
            return (top ? -12.0 : Points(t, card)) + (own.Count == 1 ? 7 : own.Count == 2 ? 3 : 0) - (own.Count > 1 && own.Any(c => IsTop(t, c, hand)) ? 1 : 0);
        });
    }

    protected override double WorthATrump => 7;
}
