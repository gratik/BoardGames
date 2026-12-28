using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Flor, three cards of one suit, after pagat.com and, for Paraguay, a tournament's rules. It must be announced before
/// anything else and does away with Envido, so the seats that hold one speak in a stage of its own before play starts.
/// </summary>
public sealed partial class TrucoRules
{
    public const int FlorStage = 4;
    public const int Flor = 106, Contraflor = 107, Resto = 108, GiveIn = 109, LetStand = 110;
    /// <summary>What <see cref="FlorBet"/> says is being answered: an announcement, one of the two bets, or the last word.</summary>
    private const int Bidding = 1, RestBet = 2, LastWord = 3;
    // Bits of the seats that hold a Flor and that have spoken; the seat that bet; the points, side and best seat (+ 1);
    // and what each seat told, as with Envido.
    internal const int FlorHolders = 46, FlorSaid = 47, FlorBet = 48, FlorCaller = 49, FlorPaid = 50, FlorSide = 51, FlorSeat = 52, FlorBest = 53, FlorTold = 54;

    public static bool IsFlor(IReadOnlyList<int> hand) =>
        hand.Count == 3 && Card.Suit(hand[0]) == Card.Suit(hand[1]) && Card.Suit(hand[0]) == Card.Suit(hand[2]);
    public static int FlorValue(IReadOnlyList<int> hand) => 20 + hand.Sum(Pip);

    private static bool Has(CardTable t, int bits, int seat) => (t.Numbers[bits] >> seat & 1) != 0;
    private static int Flores(CardTable t, int side) => Enumerable.Range(0, t.Players).Count(s => s % 2 == side && Has(t, FlorHolders, s));

    /// <summary>The first seat from the mano that fits, or −1.</summary>
    private static int First(CardTable t, Func<int, bool> fits)
    {
        for (int i = 1; i <= t.Players; i++)
            if ((t.Dealer + i) % t.Players is var s && fits(s)) return s;
        return -1;
    }

    private static int NextToSpeak(CardTable t) => First(t, MayHide(t) ? s => !Has(t, Asked, s) : s => Has(t, FlorHolders, s) && !Has(t, FlorSaid, s));
    private static int Announced(CardTable t, int side) => First(t, s => s % 2 == side && Has(t, FlorSaid, s));

    internal static void OpenFlor(CardTable t)
    {
        if (MayHide(t)) { (t.Stage, t.Turn) = (FlorStage, NextToSpeak(t)); return; }
        for (int s = 0; s < t.Players; s++) if (IsFlor(t.Hands[s])) t.Numbers[FlorHolders] |= 1 << s;
        if (NextToSpeak(t) is not (>= 0 and var first)) return;
        t.Stage = FlorStage;
        t.Turn = first;
        t.Numbers[Paid] = -1; // no Envido in this hand
    }

    private static int[] FlorMoves(CardTable t) => t.Numbers[FlorBet] switch
    {
        Bidding => [Accept, GiveIn, Resto],
        RestBet => [Accept, GiveIn],
        LastWord => [LetStand, Contraflor, Resto],
        _ when MayHide(t) && !IsFlor(t.Hands[t.Turn]) => [Quiet],
        _ => [.. Announced(t, 1 - t.Turn % 2) >= 0 ? (int[])[Flor, GiveIn, Contraflor, Resto] : [Flor], .. MayHide(t) ? (int[])[Quiet] : []],
    };

    private void PlayFlor(CardTable t, int code)
    {
        int[] n = t.Numbers;
        if (MayHide(t) && n[FlorBet] == 0 && !Declare(t, ref code)) return;
        int s = t.Turn, side = s % 2, all = Flores(t, 0) + Flores(t, 1);
        bool answering = n[FlorBet] is Bidding or RestBet;
        n[FlorSaid] |= 1 << s;
        switch (code)
        {
            case Flor when NextToSpeak(t) is >= 0 and var next:
                t.Turn = next;
                break;
            case Flor when Flores(t, 1 - side) == 0:
                Score(t, side, 3 * all);
                break;
            case Flor: // both sides have one: whoever spoke first has the last word
                n[FlorBet] = LastWord;
                t.Turn = First(t, seat => Has(t, FlorSaid, seat));
                break;
            case GiveIn:
                Score(t, 1 - side, 3 * Flores(t, 1 - side) + 1);
                break;
            case Contraflor or Resto:
                t.Turn = answering ? n[FlorCaller] : Announced(t, 1 - side);
                n[FlorCaller] = s;
                n[FlorBet] = code == Resto ? RestBet : Bidding;
                break;
            default: // the best one takes it
                int more = n[FlorBet] switch { RestBet => Target(t) - Math.Max(t.Score(0), t.Score(1)), Bidding when t.Variant == 2 => 3, _ => 0 };
                Score(t, Tell(t) % 2, 3 * all + more);
                break;
        }
    }

    /// <summary>The holders tell their Flores in turn, and only those that beat the other side's; returns the best one's seat.</summary>
    private static int Tell(CardTable t)
    {
        int best = -1, bestSeat = -1;
        for (int i = 1; i <= t.Players; i++)
        {
            int s = (t.Dealer + i) % t.Players;
            if (!Has(t, FlorHolders, s)) continue;
            int value = FlorValue(t.Hands[s]);
            SetTold(t, FlorTold, s, value > best ? value + 1 : -1);
            if (value > best) (best, bestSeat) = (value, s);
        }
        return bestSeat;
    }

    private void Score(CardTable t, int side, int points)
    {
        int[] n = t.Numbers;
        int best = -1;
        for (int i = 1; i <= t.Players; i++)
        {
            int s = (t.Dealer + i) % t.Players;
            if (s % 2 != side || !Has(t, FlorHolders, s) || FlorValue(t.Hands[s]) <= best) continue;
            best = FlorValue(t.Hands[s]);
            n[FlorSeat] = s + 1;
        }
        (n[FlorPaid], n[FlorSide], n[FlorBest]) = (points, side + 1, best);
        t.AddScore(side, points);
        t.Stage = PlayCard;
        t.Turn = t.Leader;
        if (GameWinner(t) >= 0) Finish(t);
    }

    /// <summary>At the end of the hand the Flor that scored is laid out, including cards played earlier.</summary>
    private static void ShowFlor(CardTable t)
    {
        int s = t.Numbers[FlorSeat] - 1;
        var cards = t.Hands[s].Concat(Deck.Where(c => t.Where[c] == s + 1)).ToArray();
        if (cards.Contains(t.Table[s])) t.Table[s] = -1;
        for (int k = 0; k < cards.Length; k++) t.Table[Proof(t) + k] = cards[k];
        t.Hands[s].Clear();
    }

    private static string FlorLabel(int code) => code switch
    {
        Accept => "Con flor quiero (accept)",
        GiveIn => "Con flor me achico (give in)",
        Flor => "Flor",
        Quiet => "No Flor",
        Contraflor => "Contraflor",
        Resto => "Contraflor al resto",
        _ => "Let it stand",
    };

    private static string TellFlor(CardTable after, int code)
    {
        string said = FlorLabel(code).Split(" (")[0];
        if (after.Numbers[FlorPaid] == 0) return said;
        var told = Seats(after).Select(s => (Seat: s, Told: Told(after, FlorTold, s))).Where(x => x.Told != 0)
            .Select(x => $"{Seat(x.Seat)} {(x.Told < 0 ? "good" : $"{x.Told - 1}")}");
        return string.Join(" · ", [said, .. told, $"{Seat(after.Numbers[FlorSeat] - 1)} scores {after.Numbers[FlorPaid]}"]);
    }

    // Others may read this too, so it names no value.
    private static string FlorPrompt(CardTable t, Func<int, string> name) => t.Numbers[FlorBet] switch
    {
        Bidding => $"{name(t.Numbers[FlorCaller])} says Contraflor. Your answer?",
        RestBet => $"{name(t.Numbers[FlorCaller])} says Contraflor al resto: {Counted.Of(Target(t) - Math.Max(t.Score(0), t.Score(1)), "more point")} for the best Flor. Your answer?",
        LastWord => "The other side has a Flor too. Let it stand, or raise?",
        _ when MayHide(t) => $"{(First(t, s => Has(t, FlorSaid, s)) is >= 0 and var s ? $"{name(s)} has a Flor. " : "")}Do you have a Flor? You may keep it quiet.",
        _ when Announced(t, 1 - t.Turn % 2) is >= 0 and var s => $"{name(s)} has a Flor, and so do you. What do you say?",
        _ => "You have a Flor, three cards of one suit. Announce it.",
    };

    // ── Computer player ─────────────────────────────────────────────

    private static int DecideFlor(CardTable t, IReadOnlyList<int> moves, bool easy, Random rng)
    {
        if (moves.Count == 1) return moves[0];
        if (moves.Contains(Quiet))
        {
            if (!easy && KeepsQuiet(rng)) return Quiet;
            moves = [.. moves.Where(c => c != Quiet)];
            if (moves.Count == 1) return Flor;
        }
        int side = t.Turn % 2, flor = FlorValue(t.Hands[t.Turn]);
        if (easy) return moves.Where(c => c != GiveIn || flor < 33).ElementAt(rng.Next(flor < 33 ? moves.Count : moves.Count - 1));
        int danger = Target(t) - t.Score(1 - side), plain = 3 * Flores(t, 1 - side) + 1;
        // If giving in loses the game, nothing worse can come of staying in.
        bool cornered = danger <= plain;
        bool raise = flor >= 34 || flor >= 28 && danger <= 3;
        switch (t.Numbers[FlorBet])
        {
            case RestBet: return flor >= 32 || cornered ? Accept : GiveIn;
            case Bidding: return raise ? Resto : flor >= 28 || cornered || flor >= 25 && rng.Next(2) == 0 ? Accept : GiveIn;
            case LastWord: return raise ? Resto : flor >= 31 ? Contraflor : LetStand;
            default: return raise ? Resto : flor >= 31 ? Contraflor : flor >= 25 || cornered ? Flor : GiveIn;
        }
    }
}
