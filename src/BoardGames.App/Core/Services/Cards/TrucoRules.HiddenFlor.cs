using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// A Flor kept quiet, after pagat.com. In this rule set everyone is asked before the first card, so nobody can tell from the
/// asking who has one, and <see cref="FlorHolders"/> counts only the Flores announced. When the hand is over the players
/// may ask an opponent for a Flor: 3 points if there was one, 1 to the other side if not.
/// </summary>
public sealed partial class TrucoRules
{
    public const int AskStage = 5, Quiet = 111, Pass = 112, AskFor = 120;
    // The signals' two places, as this rule set has none: who has been asked before the first card, and at the end who had to
    // show the cards, with who has passed six bits higher.
    internal const int Asked = Messages, Shown = SignalSeed;
    private const int PassedAt = 6;

    /// <summary>In the duels of six players a Flor has to be announced as ever.</summary>
    private static bool MayHide(CardTable t) => t.Variant == 5 && Duel(t) == 0;

    /// <summary>Takes down an answer to the first question. False when that is all; otherwise it goes on as an announcement by the player to move.</summary>
    private static bool Declare(CardTable t, ref int code)
    {
        int[] n = t.Numbers;
        n[Asked] |= 1 << t.Turn;
        if (code != Quiet)
        {
            n[FlorHolders] |= 1 << t.Turn;
            n[Paid] = -1; // no Envido in this hand
            return true;
        }
        if (NextToSpeak(t) is >= 0 and var next) { t.Turn = next; return false; }
        if (n[FlorHolders] == 0) { (t.Stage, t.Turn) = (PlayCard, t.Leader); return false; }
        // The last player had nothing to add: the Flores announced before are settled.
        (t.Turn, code) = (First(t, s => Has(t, FlorHolders, s)), Flor);
        return true;
    }

    // ── Asking for it ───────────────────────────────────────────────

    private static IEnumerable<int> Played(CardTable t, int seat) => Deck.Where(c => t.Where[c] == seat + 1);
    private static List<int> Dealt(CardTable t, int seat) => [.. Played(t, seat), .. t.Hands[seat]];

    /// <summary>The opponents a seat may ask: they said they had none, nobody asked them yet, and the cards they played don't prove it.</summary>
    private static IEnumerable<int> Suspects(CardTable t, int seat) => Enumerable.Range(0, t.Players).Where(x =>
        x % 2 != seat % 2 && Has(t, Asked, x) && !Has(t, FlorHolders, x) && !Has(t, Shown, x) && Played(t, x).Select(Card.Suit).Distinct().Count() < 2);

    private static bool OpenAsking(CardTable t) => MayHide(t) && GameWinner(t) < 0 && NextAsker(t);

    private static bool NextAsker(CardTable t)
    {
        int s = First(t, x => !Has(t, Shown, x + PassedAt) && Suspects(t, x).Any());
        if (s >= 0) (t.Stage, t.Turn) = (AskStage, s);
        return s >= 0;
    }

    private static void Ask(CardTable t, int code)
    {
        int s = t.Turn, asked = code - AskFor;
        if (code == Pass) t.Numbers[Shown] |= 1 << s + PassedAt;
        else
        {
            t.Numbers[Shown] |= 1 << asked;
            t.Open |= 1 << asked; // the cards are laid open
            bool had = IsFlor(t, [.. Dealt(t, asked)]);
            t.AddScore((had ? s : asked) % 2, had ? 3 : 1);
        }
        if (GameWinner(t) >= 0 || !NextAsker(t)) Close(t);
    }

    private static string AskLabel(CardTable t, int code) => code == Pass ? "Pass" : t.Players == 2 ? "Pido flor" : $"Pido flor: {Seat(code - AskFor)}";

    private string TellAsk(CardTable before, int code)
    {
        if (code == Pass) return "Pass";
        int s = before.Turn, asked = code - AskFor;
        var cards = Dealt(before, asked);
        return $"Pido flor · {Seat(asked)} shows {Names(cards)} · {(IsFlor(before, [.. cards]) ? $"{Seat(s)} scores 3" : $"{Seat(asked)} scores 1")}";
    }

    // ── Computer player ─────────────────────────────────────────────

    /// <summary>Now and then, so that asking can pay.</summary>
    private static bool KeepsQuiet(Random rng) => rng.Next(6) == 0;

    /// <summary>Asks when the cards played prove it, or once in a while after two of a suit, when it is right nearly one time in four and so costs next to nothing.</summary>
    private static int DecideAsk(CardTable t, IReadOnlyList<int> moves, bool easy, Random rng)
    {
        foreach (int code in moves.Where(c => c != Pass))
            if (Played(t, code - AskFor).Count() is var shown && (shown == 3 || !easy && shown == 2 && rng.Next(8) == 0)) return code;
        return Pass;
    }
}
