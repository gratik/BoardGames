using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Uruguay's game, after es.wikipedia.org/wiki/Truco_uruguayo, Conecta Games and pagat.com/put/truco_ur.html. A card
/// turned up at the deal, the muestra, makes five cards of its suit the best of all, the piezas. They are worth more in
/// Envido and Flor too. What the sources leave open is named in the help.
/// </summary>
public sealed partial class TrucoRules
{
    private static bool Uruguay(CardTable t) => t.Variant == 8;

    // The piezas from the best, two, four, five, horse and page, and what each counts.
    private const int King = 13;
    private static readonly int[] PiezaRanks = [2, 4, 5, 12, 11], PiezaValues = [30, 29, 28, 27, 27];

    private static void OpenUruguay(CardTable t)
    {
        t.Turned = Take(t.Stock, 1)[0];
        t.Where[t.Turned] = CardTable.Gone;
    }

    /// <summary>Which pieza a card is, from 0 for the best, or −1. The king stands in for one that is turned up itself.</summary>
    private static int Pieza(CardTable t, int card)
    {
        if (!Uruguay(t) || t.Turned < 0 || Card.Suit(card) != Card.Suit(t.Turned)) return -1;
        return Array.IndexOf(PiezaRanks, Card.Rank(card) == King ? Card.Rank(t.Turned) : Card.Rank(card));
    }

    private static int Pair(CardTable t, int a, int b) => (Pieza(t, a), Pieza(t, b)) switch
    {
        ( < 0, < 0) => Pair(a, b),
        ( >= 0 and var p, < 0) => PiezaValues[p] + Pip(b),
        ( < 0, >= 0 and var p) => PiezaValues[p] + Pip(a),
        _ => 0 // two piezas are a Flor, which does away with Envido
    };
    /// <summary>What three cards count for Envido.</summary>
    internal static int Points(CardTable t, int a, int b, int c) => Math.Max(Pair(t, a, b), Math.Max(Pair(t, b, c), Pair(t, a, c)));

    /// <summary>Three cards of a suit; in Uruguay a pieza goes with any suit.</summary>
    internal static bool IsFlor(CardTable t, ReadOnlySpan<int> hand)
    {
        if (hand.Length != 3) return false;
        int suit = -1, plain = 0, same = 0;
        foreach (int c in hand)
        {
            if (Pieza(t, c) >= 0) continue;
            if (plain++ == 0) suit = Card.Suit(c);
            if (Card.Suit(c) == suit) same++;
        }
        return same == plain;
    }

    /// <summary>The best pieza counts in full, the others with their last digit. Without one it is 20 and the three numbers.</summary>
    internal static int FlorValue(CardTable t, IReadOnlyList<int> hand)
    {
        int[] piezas = [.. hand.Select(c => Pieza(t, c)).Where(p => p >= 0).Order()];
        return (piezas.Length == 0 ? 20 : PiezaValues[piezas[0]]) + piezas.Skip(1).Sum(p => PiezaValues[p] % 10)
            + hand.Where(c => Pieza(t, c) < 0).Sum(Pip);
    }

    /// <summary>
    /// Whether a hand dealt by the estimate agrees with what was said of Flor: whoever announced one has one, and if
    /// nobody did there is none. A partner who never got to speak may have one.
    /// </summary>
    private static bool FitsFlor(CardTable t, int seat, ReadOnlySpan<int> hand) => !Uruguay(t) ||
        (Has(t, FlorSaid, seat) ? IsFlor(t, hand) : t.Numbers[FlorSaid] != 0 || !IsFlor(t, hand));
}
