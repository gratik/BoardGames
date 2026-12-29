using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Truco Mineiro as pagat.com/put/truco_br.html describes it. The mano may send back the first cards dealt, a card may be
/// played face down, and Truco is a bet on the trick being played. What pagat leaves open is named in the help.
/// </summary>
public sealed partial class TrucoRules
{
    /// <summary>The mano, who alone has cards, keeps them or sends them back.</summary>
    public const int RejectStage = 7;
    public const int Keep = 114, Burn = 115, PassOver = 116;
    /// <summary>Added to a card that is played face down.</summary>
    public const int FaceDownFrom = 1000;

    /// <summary>How many sets were sent back, whether one lies ready for the partner, and how many cards of the trick lay on the table when Truco was called.</summary>
    internal const int Sent = 60, PassedOn = 61, Before = 62;
    private const int MostSent = 3;

    private static bool OldMineiro(CardTable t) => t.Variant == 9;

    // ── Sending cards back ──────────────────────────────────────────

    private static void OfferCards(CardTable t)
    {
        t.Stage = RejectStage;
        t.Hands[t.Turn].AddRange(Take(t.Stock, 3));
    }

    private static List<int> RejectMoves(CardTable t) => t.Players == 4 && t.Numbers[PassedOn] == 0 ? [Keep, Burn, PassOver] : [Keep, Burn];

    private static void Reject(CardTable t, int code)
    {
        int[] n = t.Numbers;
        int mano = t.Turn;
        var hand = t.Hands[mano];
        if (code != Keep)
        {
            // Passed cards wait under the stock, as the partner may not look yet. Burnt ones are shown to all.
            if (code == PassOver)
            {
                n[PassedOn] = 1;
                t.Stock.InsertRange(0, hand);
            }
            else
                for (int k = 0; k < hand.Count; k++)
                {
                    t.Where[hand[k]] = CardTable.Gone;
                    t.Table[Proof(t) + k] = hand[k];
                }
            hand.Clear();
            hand.AddRange(Take(t.Stock, 3));
            if (++n[Sent] < MostSent) return;
        }
        int[] others = t.Players == 4 ? [(mano + 2) % 4, (mano + 1) % 4, t.Dealer] : [t.Dealer];
        foreach (int s in others)
        {
            if (n[PassedOn] == 1 && s == others[0])
            {
                t.Hands[s].AddRange(t.Stock.GetRange(0, 3));
                t.Stock.RemoveRange(0, 3);
            }
            else t.Hands[s].AddRange(Take(t.Stock, 3));
        }
        t.Stage = PlayCard;
    }

    // ── Truco on one trick ──────────────────────────────────────────

    /// <summary>A Truco was accepted, so the trick being played decides the hand.</summary>
    private static bool BetOn(CardTable t) => OldMineiro(t) && t.Numbers[Worth] > 1 && MayRaise(t);

    /// <summary>The bet to answer already wins the game for the side that would raise it.</summary>
    private static bool Enough(CardTable t) => OldMineiro(t) && t.Score(t.Turn % 2) + Stake(t, t.Numbers[Worth] + 1) >= Target(t);

    /// <summary>
    /// The winners of the trick win the hand, whatever happened before. If it ties with a card that was there before the call,
    /// the side that called or raised last loses; otherwise the next trick decides, and after the third nobody scores.
    /// </summary>
    private static void SettleBet(CardTable t, int result, bool tiedWithEarlier)
    {
        int[] n = t.Numbers;
        if (result != 0) Finish(t, result - 1);
        else if (tiedWithEarlier) Finish(t, n[Right]);
        else if (n[Tricks] == 3) Finish(t);
        else n[Before] = 0;
    }

    // ── The computer ────────────────────────────────────────────────

    /// <summary>Whether a card this high was on the table before Truco was called, or would be if it were called now.</summary>
    private static bool TiesWithEarlier(CardTable t, int high) => high > 0 && !t.TrickFull &&
        t.Trick().Take(t.Stage == PlayCard && !BetOn(t) ? t.TrickCount : t.Numbers[Before]).Any(p => Rank(t, p.Card) == high);

    // The chance to win the hand that is good enough to keep the cards, after none, one or two sets sent back.
    private static readonly double[] KeepTwo = [.69, .62, .5], KeepFour = [.62, .57, .5];

    /// <summary>Keeps cards that are better than the next ones are likely to be. A fair set goes to the partner, a bad one is burnt.</summary>
    private static int DecideReject(CardTable t, IReadOnlyList<int> moves, Difficulty level, Random rng)
    {
        double p = Estimate(t, rng, level == Difficulty.Hard ? 64 : level == Difficulty.Easy ? 6 : 16, false);
        double enough = level == Difficulty.Easy ? .45 : (t.Players == 2 ? KeepTwo : KeepFour)[t.Numbers[Sent]];
        return p >= enough ? Keep : moves.Contains(PassOver) && p >= .5 ? PassOver : Burn;
    }
}
