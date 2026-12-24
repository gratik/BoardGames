using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Sueca, the partnership game of Portugal and the countries it settled, as Pagat gives it:
/// <list type="bullet">
/// <item>Forty cards, ten each. In every suit the order is ace, 7, king, jack, queen, 6, 5, 4, 3, 2, worth
/// 11, 10, 4, 3 and 2 points for the first five: 120 in all.</item>
/// <item>One of the dealer's cards is shown and its suit is trumps. The next player leads. Follow suit if you
/// can; otherwise play anything. The highest trump, or else the highest card of the suit led, wins.</item>
/// <item>More than 60 points win a game, 91 or more win two, and every trick wins all four. At 60 each nobody
/// scores and the next hand is worth a game more.</item>
/// <item>The first side to four games wins the rubber.</item>
/// </list>
/// </summary>
public sealed class SuecaRules(Random random) : TrickRules(random)
{
    public SuecaRules() : this(new Random()) { }

    public static readonly int[] PlayerCounts = [4];
    public const int Target = 4;
    private const int TrumpAt = CardTable.Free, LastAt = CardTable.Free + 1, ExtraSide = 2; // the extra games kept beside the two scores
    private static readonly int[] AllCards = [.. Suited(1, 2, 3, 4, 5, 6, 7, 11, 12, 13)];

    public override GameType Type => GameType.Sueca;
    protected override bool PlaysWith(int players) => players == 4;
    protected override bool Partners(int players) => true;
    protected override IReadOnlyList<int> PackCards => AllCards;
    public override int Trumps(CardTable t) => t.Numbers[TrumpAt] - 1;

    private static readonly int[] Order = [2, 3, 4, 5, 6, 12, 11, 13, 7, 1];
    private static readonly int[] Strengths = [.. Enumerable.Range(0, 14).Select(r => Array.IndexOf(Order, r))];
    public override int Strength(CardTable t, int card) => Strengths[Card.Rank(card)];
    public override int Points(CardTable t, int card) => Card.Rank(card) switch { 1 => 11, 7 => 10, 13 => 4, 11 => 3, 12 => 2, _ => 0 };

    protected override void DealHand(CardTable t, Random rng)
    {
        var pack = Shuffle(AllCards, rng);
        for (int k = 1; k <= 4; k++) t.Hands[(t.Dealer + k) % 4].AddRange(Take(pack, 10));
        t.Turned = t.Hands[t.Dealer][0];
        t.Where[t.Turned] = CardTable.InHand + t.Dealer + 1;
        t.Numbers[TrumpAt] = Card.Suit(t.Turned) + 1;
        Lead(t, t.Next(t.Dealer));
    }

    protected override void EndHand(CardTable t)
    {
        int ours = SidePoints(t, 0), side = ours > 60 ? 0 : 1, extra = t.Score(ExtraSide);
        if (ours == 60) { t.SetScore(ExtraSide, extra + 1); return; }
        int games = SideTricks(t, side) == 10 ? Target : (Math.Max(ours, 120 - ours) >= 91 ? 2 : 1) + extra;
        t.AddScore(side, games);
        t.SetScore(ExtraSide, 0);
        t.Numbers[LastAt] = games;
    }

    protected override int Winner(CardTable t) => t.Score(0) >= Target ? 0 : t.Score(1) >= Target ? 1 : -1;

    protected override double Value(CardTable t, int seat)
    {
        int side = seat % 2;
        return (t.Score(side) - t.Score(1 - side)) * 25 + SidePoints(t, seat);
    }

    protected override string HandText(CardTable t, Func<int, string> name)
    {
        int ours = SidePoints(t, 0), side = ours >= 60 ? 0 : 1;
        if (ours == 60) return "Sixty points each: nobody scores, and the next hand is worth a game more.";
        return $"{name(side)} and {name(side + 2)} took {(SideTricks(t, side) == 10 ? "every trick" : $"{Math.Max(ours, 120 - ours)} points")}: {Count(t.Numbers[LastAt], "game")}.";
    }

    protected override string ScoreText(CardTable t, Func<int, string> name) => $"Games: {name(0)} and {name(2)} {t.Score(0)}, {name(1)} and {name(3)} {t.Score(1)}.";

    protected override string Prompt(CardTable t, Func<int, string> name) =>
        $"Trumps are {SuitName(t, Trumps(t))}. Points: yours {SidePoints(t, t.Turn)}, theirs {SidePoints(t, t.Next(t.Turn))}. {TrickPrompt(t)}";
}
