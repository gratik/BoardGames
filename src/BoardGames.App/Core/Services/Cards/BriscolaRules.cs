using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Briscola, the Italian game of trumps, as Pagat gives it, for two, three, or four in partnerships:
/// <list type="bullet">
/// <item>The 40 Latin cards. In every suit the order is ace, 3, king, horseman, page, 7, 6, 5, 4, 2, worth
/// 11, 10, 4, 3 and 2 points for the first five: 120 in all.</item>
/// <item>Three cards each, and the next is turned up under the stock: its suit is trumps (the briscola).</item>
/// <item>Any card may be played to a trick: there is no following suit. The highest trump wins, or else the
/// highest card of the suit led. The winner draws first, then the others; the turned card goes last.</item>
/// <item>More than half the points wins the hand. Two players at 60 each draw it. With three, one of the 2s
/// is left out and the most points win.</item>
/// </list>
/// Variants: a match to two hands won, to three, or a single hand.
/// </summary>
public sealed class BriscolaRules(Random random) : TrickRules(random)
{
    public BriscolaRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [2, 3, 4];
    public static readonly string[] Variants = ["Best of three hands", "Best of five hands", "A single hand"];
    private const int TrumpAt = CardTable.Free;
    private static readonly int[] AllCards = [.. Suited(1, 2, 3, 4, 5, 6, 7, 11, 12, 13)];
    /// <summary>The 2 left out when three play.</summary>
    private static readonly int LeftOut = Card.Of(2, 2);

    public override GameType Type => GameType.Briscola;
    public override Pack Pack => Pack.Latin;
    protected override bool PlaysWith(int players) => players is >= 2 and <= 4;
    protected override bool Partners(int players) => players == 4;
    protected override IReadOnlyList<int> PackCards => AllCards;
    public override int Trumps(CardTable t) => t.Numbers[TrumpAt] - 1;
    protected override bool MustFollow(CardTable t) => false;
    public override List<int> Legal(CardTable t) => [.. t.Hands[t.Turn]];

    private static readonly int[] Order = [2, 4, 5, 6, 7, 11, 12, 13, 3, 1];
    private static readonly int[] Strengths = [.. Enumerable.Range(0, 14).Select(r => Array.IndexOf(Order, r))];
    public override int Strength(CardTable t, int card) => Strengths[Card.Rank(card)];
    public override int Points(CardTable t, int card) => Card.Rank(card) switch { 1 => 11, 3 => 10, 13 => 4, 12 => 3, 11 => 2, _ => 0 };

    private static int Sides(CardTable t) => t.Players == 4 ? 2 : t.Players;
    private static int Target(CardTable t) => t.Variant switch { 1 => 3, 2 => 1, _ => 2 };

    protected override void DealHand(CardTable t, Random rng)
    {
        var pack = Shuffle(t.Players == 3 ? AllCards.Where(c => c != LeftOut) : AllCards, rng);
        if (t.Players == 3) t.Where[LeftOut] = CardTable.Gone;
        for (int k = 1; k <= t.Players; k++) t.Hands[(t.Dealer + k) % t.Players].AddRange(Take(pack, 3));
        t.Turned = Take(pack, 1)[0];
        t.Where[t.Turned] = CardTable.Gone; // face up on the table: nobody holds it yet
        t.Numbers[TrumpAt] = Card.Suit(t.Turned) + 1;
        t.Stock.AddRange(pack);
        Lead(t, t.Next(t.Dealer));
    }

    protected override void AfterTrick(CardTable t, int winner, IReadOnlyList<(int Seat, int Card)> trick)
    {
        for (int k = 0; k < t.Players && (t.Stock.Count > 0 || t.Turned >= 0); k++)
        {
            int seat = (winner + k) % t.Players;
            if (t.Stock.Count > 0) t.Hands[seat].AddRange(Take(t.Stock, 1));
            else
            {
                t.Hands[seat].Add(t.Turned);
                t.Where[t.Turned] = CardTable.InHand + seat + 1;
                t.Turned = -1;
            }
        }
    }

    protected override void EndHand(CardTable t)
    {
        int best = Enumerable.Range(0, Sides(t)).Max(s => SidePoints(t, s));
        var top = Enumerable.Range(0, Sides(t)).Where(s => SidePoints(t, s) == best).ToList();
        if (top.Count == 1) t.AddScore(top[0], 1);
        else if (Target(t) == 1) t.SetScore(5, 1); // a single hand can be drawn
    }

    protected override int Winner(CardTable t)
    {
        for (int s = 0; s < Sides(t); s++) if (t.Score(s) >= Target(t)) return s;
        return t.Score(5) == 1 ? -2 : -1;
    }

    protected override double Value(CardTable t, int seat)
    {
        int mine = SidePoints(t, seat), best = Enumerable.Range(0, Sides(t)).Where(s => !Together(t, s, seat)).Max(s => SidePoints(t, s));
        return Math.Sign(mine - best) * 60 + mine - best;
    }

    /// <summary>A trump is worth keeping, and an ace or a 3 isn't led while it can be trumped.</summary>
    protected override double Cost(CardTable t, int card) =>
        Points(t, card) * 2.5 + Strength(t, card) * 0.3 + (Card.Suit(card) == Trumps(t) ? 9 : 0);

    protected override double WorthATrump => 8;

    protected override string HandText(CardTable t, Func<int, string> name)
    {
        var points = Enumerable.Range(0, Sides(t)).Select(s => $"{SideName(t, s, name)} {SidePoints(t, s)}");
        return $"Points: {string.Join(", ", points)}.";
    }

    private static string SideName(CardTable t, int side, Func<int, string> name) => t.Players == 4 ? $"{name(side)} and {name(side + 2)}" : name(side);

    protected override string ScoreText(CardTable t, Func<int, string> name) => Target(t) == 1 ? "" :
        $"Hands won: {string.Join(", ", Enumerable.Range(0, Sides(t)).Select(s => $"{SideName(t, s, name)} {t.Score(s)}"))}.";

    protected override string Prompt(CardTable t, Func<int, string> name)
    {
        string left = t.Stock.Count > 0 ? $"{Count(t.Stock.Count + 1, "card")} to draw." : "No cards left to draw.";
        return $"The briscola is {SuitName(t, Trumps(t))}. You have {SidePoints(t, t.Turn)} points. {left} {(t.TrickCount == 0 || t.TrickCount == t.Players ? "Your lead: play any card." : "Play any card.")}";
    }
}
