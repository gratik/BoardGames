using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Uruguay's game for three, after pagat.com/put/truco_ur.html. The mano plays alone against the other two and gets a
/// fourth card, of which one goes back unseen. Everyone keeps a score, and what the pair wins counts for both.
/// Side 0 is the lone player and side 1 the pair, and as the deal moves on, so do the sides.
/// </summary>
public sealed partial class TrucoRules
{
    public const int DiscardStage = 8;

    internal static bool Trio(CardTable t) => t.Players == 3;
    internal static int Mano(CardTable t) => t.Next(t.Dealer);
    /// <summary>The side a seat plays for, in this hand.</summary>
    internal static int SideOf(CardTable t, int seat) => !Trio(t) ? seat % 2 : seat == Mano(t) ? 0 : 1;

    protected override bool Valid(Board board) => base.Valid(board) && (board.Players != 3 || board.Variant == 8);

    private static void Pay(CardTable t, int side, int points)
    {
        if (!Trio(t)) t.AddScore(side, points);
        else for (int s = 0; s < 3; s++) if (SideOf(t, s) == side) t.AddScore(s, points);
    }

    /// <summary>The best score at the table, and the best on one side.</summary>
    private static int Lead(CardTable t) => Trio(t) ? Math.Max(t.Score(0), Math.Max(t.Score(1), t.Score(2))) : Math.Max(t.Score(0), t.Score(1));
    private static int SideScore(CardTable t, int side) => Trio(t) ? Enumerable.Range(0, 3).Where(s => SideOf(t, s) == side).Max(t.Score) : t.Score(side);
    /// <summary>What a Falta envido or a Contraflor al resto is worth. With three, two may be level at the target.</summary>
    private static int Rest(CardTable t) => Math.Max(1, Target(t) - Lead(t));

    /// <summary>With three the highest score from 40 up wins. Two level there play on.</summary>
    private static int TrioWinner(CardTable t)
    {
        int top = Lead(t);
        if (top < Target(t)) return -1;
        var first = Enumerable.Range(0, 3).Where(s => t.Score(s) == top).ToArray();
        return first.Length == 1 ? first[0] : -1;
    }

    /// <summary>The next seat of the other side, which a call is put to.</summary>
    private static int Foe(CardTable t, int seat) => t.Next(seat) is var next && SideOf(t, next) != SideOf(t, seat) ? next : t.Next(next);
    /// <summary>How many partners may still answer when a seat refuses, and the next of them.</summary>
    private static int Mates(CardTable t, int side) => Trio(t) ? side : t.TrickSize / 2 - 1;
    private static int Mate(CardTable t, int seat) => Trio(t) ? 3 - Mano(t) - seat : (seat + 2) % t.Players;

    // The fourth card goes back under the pack. Nobody sees it, so it still counts as unseen.
    private static void Discard(CardTable t, int card)
    {
        t.Hands[t.Turn].Remove(card);
        t.Stock.Insert(0, card);
        t.Stage = PlayCard;
        OpenFlor(t);
    }

    private static string SideText(CardTable t, int side, Func<int, string> name) => side == 0 ? name(Mano(t)) :
        string.Join(" and ", Seats(t).Skip(1).Select(name));

    /// <summary>What three cards promise: the tricks first, then a Flor or an Envido.</summary>
    private static double Promise(CardTable t, int[] cards)
    {
        var ranks = cards.Select(c => Rank(t, c)).OrderDescending().ToArray();
        double tricks = ranks[0] + ranks[1] + ranks[2] * .4;
        return tricks + (IsFlor(t, cards) ? 14 : Math.Max(0, Points(t, cards[0], cards[1], cards[2]) - 20) * .6);
    }

    private static int DecideDiscard(CardTable t, bool easy)
    {
        var hand = t.Hands[t.Turn];
        return easy ? hand.MinBy(c => Rank(t, c)) : hand.MaxBy(c => Promise(t, [.. hand.Where(x => x != c)]));
    }
}
