using System;
using System.Linq;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

public sealed partial class TrucoRules
{
    public const int Signal = PartnerSignals.Code;
    // Two of the table's six void numbers, which are cleared for every hand and which Truco has no other use for.
    private const int Messages = 14, SignalSeed = 15;

    /// <summary>What a sign says. The cards run from the best to the worst.</summary>
    internal enum Sign { None, AceOfSwords, AceOfClubs, GoodSeven, Three, Two, AceOfCupsOrCoins, BadCards, StrongEnvido }

    private static bool Signals(CardTable t) => t.Variant == 4;

    private static bool CanSignal(CardTable t) => Signals(t) && Duel(t) == 0 && t.Hands[t.Turn].Count > 0 && t.Stage is PlayCard or Answer or Compare
        && PartnerSignals.Message(t.Numbers[Messages], t.Turn) == 0;

    /// <summary>Envido can be bet on now.</summary>
    private static bool EnvidoOpen(CardTable t) =>
        t.Numbers[Paid] == 0 && t.Numbers[Worth] == 1 && t.Hands[t.Turn].Count == 3 && t.Numbers[Tricks] == 0;

    private static Sign SignOf(int card) => (Card.Rank(card), Card.Suit(card)) switch
    {
        (1, 0) => Sign.AceOfSwords,
        (1, 3) => Sign.AceOfClubs,
        (7, 0 or 2) => Sign.GoodSeven,
        (3, _) => Sign.Three,
        (2, _) => Sign.Two,
        (1, _) => Sign.AceOfCupsOrCoins,
        _ => Sign.BadCards
    };

    /// <summary>The true sign for the cards the player to move still holds.</summary>
    internal static Sign ChooseSignal(CardTable t, int seat)
    {
        var h = t.Hands[seat];
        return (t.Stage == Compare && h.Count == 3 || EnvidoOpen(t)) && Points(t, h[0], h[1], h[2]) >= 30 ? Sign.StrongEnvido : h.Min(SignOf);
    }

    private static string Word(Sign sign) => sign switch
    {
        Sign.AceOfSwords => "Ace of swords",
        Sign.AceOfClubs => "Ace of clubs",
        Sign.GoodSeven => "Good seven",
        Sign.Three => "Three",
        Sign.Two => "Two",
        Sign.AceOfCupsOrCoins => "Ace of cups or coins",
        Sign.StrongEnvido => "Strong Envido",
        Sign.BadCards => "Bad cards",
        _ => ""
    };

    private static void Send(CardTable t) => PartnerSignals.Send(t.Numbers, Messages, SignalSeed, t.Turn, (int)ChooseSignal(t, t.Turn));
    private static Sign Heard(CardTable t, int sender, int viewer) => (Sign)PartnerSignals.Heard(t.Numbers[Messages], sender, viewer);
    private static string SignalNotation(CardTable t, int sender) => PartnerSignals.Notation(t.Numbers[Messages], sender, s => Word((Sign)s));

    internal static string[]? SignalPlates(Board board, GameMode mode, Player current, Player human)
    {
        if (board.Variant != 4 || CardTable.BetweenHands(board)) return null;
        var t = CardTable.Load(board);
        return PartnerSignals.Plates(t.Numbers[Messages], t.Players, mode, current, human, s => Word((Sign)s));
    }

    protected override bool IsSecretNumber(int number) => number is Messages or SignalSeed;

    // ── What a computer makes of a sign ─────────────────────────────

    /// <summary>The sign's card is still to be dealt, as none of the sender's cards on the table shows it.</summary>
    private static bool NeedsCard(Sign sign, ReadOnlySpan<int> shown)
    {
        if (sign is Sign.None or Sign.BadCards or Sign.StrongEnvido) return false;
        foreach (int c in shown) if (SignOf(c) == sign) return false;
        return true;
    }

    /// <summary>One of the pool's cards with this sign, or any card if it has none.</summary>
    private static int PickSign(ReadOnlySpan<int> pool, Sign sign, Random rng)
    {
        int pick = -1, seen = 0;
        for (int i = 0; i < pool.Length; i++)
            if (SignOf(pool[i]) == sign && rng.Next(++seen) == 0) pick = i;
        return pick < 0 ? rng.Next(pool.Length) : pick;
    }

    /// <summary>
    /// Whether a dealt hand agrees with a sign, from what everyone can see. The cards after the first <paramref name="shown"/> were
    /// in hand when the sign was made, so none of them can be better than it. An Envido counts all three.
    /// </summary>
    private static bool Fits(Sign sign, ReadOnlySpan<int> hand, int shown, int envido)
    {
        if (sign == Sign.None) return true;
        if (sign == Sign.StrongEnvido) return envido >= 30;
        foreach (int c in hand[shown..]) if (SignOf(c) < sign) return false;
        return !NeedsCard(sign, hand);
    }
}
