using System;
using System.Collections.Generic;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

public sealed partial class TrucoRules
{
    public const int Signal = 113;
    private const int SignalMessages = 14, SignalSeed = 15, SignalCaught = 16;

    public enum TrucoSignal
    {
        None, AceOfSwords, AceOfClubs, GoodSeven, Three, Two, AceOfCupsOrCoins, StrongEnvido, BadCards
    }

    public static bool Signals(CardTable t) => t.Variant == 4;

    private static int Message(CardTable t, int seat) => (t.Numbers[SignalMessages] >> (5 * seat)) & 31;

    public static TrucoSignal SignalFact(CardTable t, int seat)
    {
        int value = Message(t, seat);
        return value == 0 ? TrucoSignal.None : (TrucoSignal)(value & 15);
    }

    public static TrucoSignal ChooseSignal(CardTable t, int seat)
    {
        var h = t.Hands[seat];
        if (h.Count > 0 && (t.Stage == PlayCard || t.Stage == Compare) && t.Numbers[Paid] == 0)
        {
            int value = h.Count == 3 ? Points(h[0], h[1], h[2]) : 0;
            if (value >= 30) return TrucoSignal.StrongEnvido;
        }
        foreach (int c in h)
            if (Card.Rank(c) == 1 && Card.Suit(c) == 0) return TrucoSignal.AceOfSwords;
        foreach (int c in h)
            if (Card.Rank(c) == 1 && Card.Suit(c) == 3) return TrucoSignal.AceOfClubs;
        foreach (int c in h)
            if (Card.Rank(c) == 7 && Card.Suit(c) is 0 or 2) return TrucoSignal.GoodSeven;
        foreach (int c in h)
            if (Card.Rank(c) == 3) return TrucoSignal.Three;
        foreach (int c in h)
            if (Card.Rank(c) == 2) return TrucoSignal.Two;
        foreach (int c in h)
            if (Card.Rank(c) == 1 && Card.Suit(c) is 1 or 2) return TrucoSignal.AceOfCupsOrCoins;
        foreach (int c in h)
            if (Rank(c) >= 8) return TrucoSignal.BadCards;
        return TrucoSignal.BadCards;
    }

    public static string SignalWord(TrucoSignal sign) => sign switch
    {
        TrucoSignal.AceOfSwords => "Ace of swords",
        TrucoSignal.AceOfClubs => "Ace of clubs",
        TrucoSignal.GoodSeven => "Good seven",
        TrucoSignal.Three => "Three",
        TrucoSignal.Two => "Two",
        TrucoSignal.AceOfCupsOrCoins => "Ace of cups or coins",
        TrucoSignal.StrongEnvido => "Strong Envido",
        TrucoSignal.BadCards => "Bad cards",
        _ => ""
    };

    private static bool CanSignal(CardTable t)
    {
        if (!Signals(t) || t.Players is not (4 or 6) || t.Stage == FlorStage || t.Stage == DealStage) return false;
        if (t.Players == 6 && Duel(t) > 0) return false;
        return t.Stage is PlayCard or Answer or Compare && Message(t, t.Turn) == 0;
    }

    private static bool ShouldComputerSignal(CardTable t, int seat)
    {
        var sign = ChooseSignal(t, seat);
        return sign is TrucoSignal.AceOfSwords or TrucoSignal.AceOfClubs or TrucoSignal.GoodSeven or TrucoSignal.StrongEnvido;
    }

    private static void Send(CardTable t, int seat)
    {
        var rng = new Random(t.Numbers[SignalSeed]);
        int flag = rng.Next(4) == 0 ? SignalCaught : 0;
        t.Numbers[SignalSeed] = rng.Next(1_000_000_000);
        t.Numbers[SignalMessages] |= (flag | (int)ChooseSignal(t, seat)) << (5 * seat);
    }

    private static TrucoSignal Heard(CardTable t, int sender, int viewer)
    {
        int value = Message(t, sender);
        bool partner = viewer >= 0 && viewer < t.Players && viewer != sender && viewer % 2 == sender % 2;
        return partner || (value & SignalCaught) != 0 ? (TrucoSignal)(value & 15) : TrucoSignal.None;
    }

    private static string SignalNotation(CardTable t, int sender)
    {
        var sign = Heard(t, sender, -1);
        return sign != TrucoSignal.None
            ? $"Signal caught · {SignalWord(sign)}" : "Signals to partner";
    }

    internal static string[]? SignalPlates(Board board, GameMode mode, Player current, Player human)
    {
        if (!Signals(CardTable.Load(board)) || CardTable.BetweenHands(board)) return null;
        var t = CardTable.Load(board);
        if (t.Numbers[SignalMessages] == 0) return null;
        int viewer = mode switch
        {
            GameMode.PvP => SeatOf(current),
            GameMode.Online or GameMode.PvC => SeatOf(human),
            _ => -1
        };
        return MusRules.SharedSignalPlates(t, viewer, t.Numbers[SignalMessages], SignalCaught,
            value => value, sign => SignalWord((TrucoSignal)sign));
    }

    private static bool IsCertain(CardTable t, int seat, TrucoSignal sign)
    {
        if (sign == TrucoSignal.StrongEnvido)
            return t.Numbers[Paid] == 0 && t.Hands[seat].Count == 3 && Points(t.Hands[seat][0], t.Hands[seat][1], t.Hands[seat][2]) >= 30;
        if (sign == TrucoSignal.BadCards)
        {
            int best = 0;
            foreach (int c in t.Hands[seat]) best = Math.Max(best, Rank(c));
            return t.Hands[seat].Count > 0 && best < 8;
        }
        return t.Hands[seat].Any(c => SignForCard(c) == sign);
    }

    private static TrucoSignal SignForCard(int c) => (Card.Rank(c), Card.Suit(c)) switch
    {
        (1, 0) => TrucoSignal.AceOfSwords,
        (1, 3) => TrucoSignal.AceOfClubs,
        (7, 0) => TrucoSignal.GoodSeven,
        (7, 2) => TrucoSignal.GoodSeven,
        (3, _) => TrucoSignal.Three,
        (2, _) => TrucoSignal.Two,
        (1, 1) => TrucoSignal.AceOfCupsOrCoins,
        (1, 2) => TrucoSignal.AceOfCupsOrCoins,
        _ => TrucoSignal.BadCards
    };

    private static bool FitsSignal(CardTable t, int seat, IReadOnlyList<int> hand, TrucoSignal sign)
    {
        if (!IsCertain(t, seat, sign)) return true;
        if (sign == TrucoSignal.StrongEnvido)
            return hand.Count == 3 && Points(hand[0], hand[1], hand[2]) >= 30;
        if (sign == TrucoSignal.BadCards)
            return hand.All(c => Rank(c) < 8);
        return hand.Any(c => SignForCard(c) == sign);
    }

    private static bool FitsSignal(CardTable t, int seat, ReadOnlySpan<int> hand, TrucoSignal sign)
    {
        if (!IsCertain(t, seat, sign)) return true;
        if (sign == TrucoSignal.StrongEnvido)
            return hand.Length == 3 && Points(hand[0], hand[1], hand[2]) >= 30;
        if (sign == TrucoSignal.BadCards)
            for (int i = 0; i < hand.Length; i++) if (Rank(hand[i]) >= 8) return false;
        for (int i = 0; i < hand.Length; i++) if (SignForCard(hand[i]) == sign) return true;
        return sign == TrucoSignal.BadCards;
    }

    protected override bool IsSecretNumber(int number) => number is SignalMessages or SignalSeed;

    private static TrucoSignal HeardForViewer(CardTable t, int sender, int viewer) => Heard(t, sender, viewer);
}
