using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

// Truco Paulista, after pagat.com/put/truco_br.html: a card turned up at the deal (the vira) makes the four cards of
// the next rank the trumps, and the hand is worth 1, 3, 6, 9 or 12. What pagat leaves open is named in the help.
public sealed partial class TrucoRules
{
    /// <summary>Before the first card, a side with 11 points decides whether to play.</summary>
    public const int ElevenStage = 6;
    /// <summary>Puts the cards of an iron hand in the order they are played.</summary>
    internal const int IronOrder = 46;
    private const int LastPoint = 11, IronPrime = 101;

    private static bool Brazil(CardTable t) => t.Variant == 6;

    private static readonly int[] Upward = [4, 5, 6, 7, 12, 11, 13, 1, 2, 3];
    private static readonly int[] Stakes = [1, 3, 6, 9, 12];

    /// <summary>What a hand is worth after so many calls; <see cref="Worth"/> counts the calls, from 1.</summary>
    private static int Stake(CardTable t, int worth) => Brazil(t) ? Stakes[worth - 1] : worth;
    private static int TopWorth(CardTable t) => Brazil(t) ? Stakes.Length : 4;

    /// <summary>The rank of the trumps: the one above the vira, and after the three comes the four.</summary>
    internal static int TrumpRank(CardTable t) => Upward[(Array.IndexOf(Upward, Card.Rank(t.Turned)) + 1) % Upward.Length];

    /// <summary>How high a card counts in this rule set; on the same scale for all, from 1 to 14.</summary>
    internal static int Rank(CardTable t, int card)
    {
        if (!Brazil(t)) return Rank(card);
        int rank = Card.Rank(card);
        if (rank != TrumpRank(t)) return Array.IndexOf(Upward, rank) + 1;
        return Card.Suit(card) switch { 3 => 14, 1 => 13, 0 => 12, _ => 11 };
    }

    /// <summary>Both sides have 11 points: the cards are played blind, and nobody may raise.</summary>
    private static bool Iron(CardTable t) => Brazil(t) && t.Score(0) == LastPoint && t.Score(1) == LastPoint;
    private static bool MayRaise(CardTable t) => !Brazil(t) || Math.Max(t.Score(0), t.Score(1)) < LastPoint;

    private static void OpenBrazil(CardTable t, Random rng)
    {
        t.Turned = Take(t.Stock, 1)[0];
        t.Where[t.Turned] = CardTable.Gone;
        t.Numbers[IronOrder] = 1 + rng.Next(IronPrime - 1);
        if (Iron(t) || MayRaise(t)) return;
        t.Stage = ElevenStage;
        t.Turn = Seats(t).First(s => t.Score(s % 2) == LastPoint);
    }

    /// <summary>The next card of a hand nobody looks at.</summary>
    private static int BlindCard(CardTable t) => t.Hands[t.Turn].MinBy(c => (c + 1) * t.Numbers[IronOrder] % IronPrime);

    /// <summary>
    /// Whether to play for 3 points or give up 1. With 11 points the chance to win the game is taken to fall evenly,
    /// from certain against a side with none to a half against one that also has 11.
    /// </summary>
    private static int DecideEleven(CardTable t, bool easy, bool hard, Random rng)
    {
        double p = Estimate(t, rng, hard ? 48 : easy ? 4 : 12, false);
        int theirs = t.Score(1 - t.Turn % 2);
        return p + (1 - p) * Chance(theirs + 3) >= Chance(theirs + 1) ? Accept : Refuse;
        static double Chance(int points) => points > LastPoint ? 0 : 1 - points / (2.0 * LastPoint);
    }

    private static string TrumpText(CardTable t) => TrumpRank(t) switch
    {
        1 => "aces", 2 => "twos", 3 => "threes", 4 => "fours", 5 => "fives", 6 => "sixes", 7 => "sevens", 11 => "pages", 12 => "horses", _ => "kings"
    };
}
