using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

// Brazil's two games, after pagat.com/put/truco_br.html. In Truco Paulista a card turned up at the deal (the vira) makes
// the four cards of the next rank the trumps, and the hand is worth 1, 3, 6, 9 or 12. In Truco Mineiro the trumps are
// always the same four, a hand is worth 2, 4, 8, 10 or 12, and 10 points do what 11 do in Paulista. What pagat leaves
// open is named in the help.
public sealed partial class TrucoRules
{
    /// <summary>Before the first card, a side with 11 points (10 in Mineiro) decides whether to play.</summary>
    public const int ElevenStage = 6;
    /// <summary>Puts the cards of an iron hand in the order they are played.</summary>
    internal const int IronOrder = 46;
    /// <summary>A bit for each side whose partners have looked at each other's cards in this hand.</summary>
    internal const int Looked = 47;
    private const int IronPrime = 101;

    private static bool Brazil(CardTable t) => t.Variant is 6 or 7 or 9;
    private static bool Mineiro(CardTable t) => t.Variant is 7 or 9;

    private static readonly int[] Upward = [4, 5, 6, 7, 12, 11, 13, 1, 2, 3];
    private static readonly int[] PaulistaStakes = [1, 3, 6, 9, 12];
    private static readonly int[] MineiroStakes = [2, 4, 8, 10, 12];

    /// <summary>What a hand is worth after so many calls; <see cref="Worth"/> counts the calls, from 1.</summary>
    private static int Stake(CardTable t, int worth) => Brazil(t) ? (t.Variant == 7 ? MineiroStakes : PaulistaStakes)[worth - 1] : worth;
    private static int TopWorth(CardTable t) => Brazil(t) ? PaulistaStakes.Length : 4;

    /// <summary>The score at which a side chooses whether to play, one step from winning.</summary>
    private static int LastPoint(CardTable t) => t.Variant == 7 ? 10 : 11;

    /// <summary>The rank of the trumps: the one above the vira, and after the three comes the four.</summary>
    internal static int TrumpRank(CardTable t) => Upward[(Array.IndexOf(Upward, Card.Rank(t.Turned)) + 1) % Upward.Length];

    /// <summary>How high a card counts in this rule set; from 1 to 14, and Uruguay's piezas above that.</summary>
    internal static int Rank(CardTable t, int card)
    {
        if (card == CardTable.FaceDown) return 0;
        if (!Brazil(t)) return Pieza(t, card) is >= 0 and var p ? 19 - p : Rank(card);
        int rank = Card.Rank(card), plain = Array.IndexOf(Upward, rank) + 1;
        if (Mineiro(t)) return (rank, Card.Suit(card)) switch { (4, 3) => 14, (7, 1) => 13, (1, 0) => 12, (7, 2) => 11, _ => plain };
        if (rank != TrumpRank(t)) return plain;
        return Card.Suit(card) switch { 3 => 14, 1 => 13, 0 => 12, _ => 11 };
    }

    /// <summary>Both sides are at that score: the cards are played blind, and nobody may raise.</summary>
    private static bool Iron(CardTable t) => Brazil(t) && t.Score(0) == LastPoint(t) && t.Score(1) == LastPoint(t);
    private static bool MayRaise(CardTable t) => !Brazil(t) || Math.Max(t.Score(0), t.Score(1)) < LastPoint(t);

    private static void OpenBrazil(CardTable t, Random rng)
    {
        if (!Mineiro(t))
        {
            t.Turned = Take(t.Stock, 1)[0];
            t.Where[t.Turned] = CardTable.Gone;
        }
        t.Numbers[IronOrder] = 1 + rng.Next(IronPrime - 1);
        if (Iron(t) || MayRaise(t)) return;
        t.Stage = ElevenStage;
        t.Turn = Seats(t).First(s => t.Score(s % 2) == LastPoint(t));
        ShowPartners(t);
    }

    /// <summary>
    /// Partners look at each other's cards while their side decides: whether to play one step from winning, and in Truco
    /// Paulista also how to answer a call. Then each takes their own back.
    /// </summary>
    private static void ShowPartners(CardTable t)
    {
        bool looks = t.Players == 4 && (t.Stage == ElevenStage || t.Stage == Answer && t.Variant == 6);
        t.ShowSide(looks ? t.Turn % 2 : -1);
        if (looks) t.Numbers[Looked] |= 1 << t.Turn % 2;
    }

    /// <summary>Whether a seat knows its partner's cards, having looked at them in this hand.</summary>
    internal static bool KnowsPartner(CardTable t, int seat) => Brazil(t) && (t.Numbers[Looked] >> seat % 2 & 1) == 1;

    /// <summary>The next card of a hand nobody looks at.</summary>
    private static int BlindCard(CardTable t) => t.Hands[t.Turn].MinBy(c => (c + 1) * t.Numbers[IronOrder] % IronPrime);

    /// <summary>
    /// Whether to play for the second stake or give up the first. The chance to win the game is taken to fall evenly, from
    /// certain against a side with none to a half against one that also is at the last score.
    /// </summary>
    private static int DecideEleven(CardTable t, bool easy, bool hard, Random rng)
    {
        double p = Estimate(t, rng, hard ? 48 : easy ? 4 : 12, false);
        int theirs = t.Score(1 - t.Turn % 2);
        return p + (1 - p) * Chance(theirs + Stake(t, 2)) >= Chance(theirs + Stake(t, 1)) ? Accept : Refuse;
        double Chance(int points) => points > LastPoint(t) ? 0 : 1 - points / (2.0 * LastPoint(t));
    }

    private static string TrumpText(CardTable t) => TrumpRank(t) switch
    {
        1 => "aces", 2 => "twos", 3 => "threes", 4 => "fours", 5 => "fives", 6 => "sixes", 7 => "sevens", 11 => "pages", 12 => "horses", _ => "kings"
    };
}
