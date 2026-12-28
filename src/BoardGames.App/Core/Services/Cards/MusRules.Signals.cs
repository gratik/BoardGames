using System;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

public sealed partial class MusRules
{
    public const int Signal = 113;
    // Five bits per sender, including a public catch flag. Neither the packed
    // facts nor the independent catch stream goes to the renderer.
    private const int Enabled = 28, Messages = 58, SignalSeed = 59, Caught = 16;
    private enum Sign { None, FourKings, FourAces, Duples, Medias, ThirtyOne, Kings, Aces, Bad }
    private static bool Signals(CardTable t) => t.Variant is 10 or 11;
    private static int Message(CardTable t, int seat) => (t.Numbers[Messages] >> (5 * seat)) & 31;
    private static bool CanSignal(CardTable t) => Signals(t) && t.Numbers[Enabled] != 0
        && t.Stage is Ask or Declare or Betting && Message(t, t.Turn) == 0;

    private static Sign Fact(Hand h) => h.Pair switch
    {
        768 + 17 * 13 => Sign.FourKings,
        768 + 17 => Sign.FourAces,
        >= 768 => Sign.Duples,
        >= 512 => Sign.Medias,
        _ when h.Total == 31 => Sign.ThirtyOne,
        269 => Sign.Kings,
        257 => Sign.Aces,
        _ => Sign.Bad
    };

    private static string Word(Sign sign) => sign switch
    {
        Sign.FourKings => "4 kings", Sign.FourAces => "4 aces", Sign.Duples => "Duples",
        Sign.Medias => "Medias", Sign.ThirtyOne => "31", Sign.Kings => "2 kings",
        Sign.Aces => "2 aces", Sign.Bad => "Bad", _ => ""
    };

    private static void Send(CardTable t, int seat)
    {
        var rng = new Random(t.Numbers[SignalSeed]);
        int flag = rng.Next(4) == 0 ? Caught : 0;
        t.Numbers[SignalSeed] = rng.Next(1_000_000_000);
        t.Numbers[Messages] |= (flag | (int)Fact(Holding(t, seat))) << (5 * seat);
    }

    private static Sign Heard(CardTable t, int sender, int viewer)
    {
        int value = Message(t, sender);
        bool partner = viewer >= 0 && viewer < t.Players && viewer != sender && viewer % 2 == sender % 2;
        return partner || (value & Caught) != 0 ? (Sign)(value & 15) : Sign.None;
    }

    private static string SignalNotation(CardTable t, int sender) =>
        Heard(t, sender, -1) is var fact && fact != Sign.None
            ? $"Signal caught · {Word(fact)}" : "Signals to partner";

    internal static string SignalLabel() => "Signal partner";

    internal static string[] SharedSignalPlates(CardTable t, int viewer, int messages, int caught, Func<int, int> fact, Func<int, string> word)
    {
        var labels = new string[t.Players];
        for (int s = 0; s < t.Players; s++)
        {
            int value = (messages >> (5 * s)) & 31;
            if (value == 0) continue;
            int sign = fact(value & 15);
            string text = word(sign);
            bool partner = viewer >= 0 && viewer != s && viewer % 2 == s % 2;
            labels[s] = (value & caught) != 0 ? $"Caught · {text}" :
                s == viewer ? "Unseen" : partner ? text : "";
        }
        return labels;
    }

    /// <summary>A signal in a sentence, from the label this viewer may see.</summary>
    internal static string SignalNote(string label, string name, bool own)
    {
        bool caught = label.StartsWith("Caught", StringComparison.Ordinal);
        string word = label[(label.LastIndexOf('·') + 1)..].Trim();
        word = word switch
        {
            "Bad" => "bad cards",
            "Ace of swords" or "Ace of clubs" or "Good seven" or "Three" or "Two" or "Ace of cups or coins" or "Strong Envido" or "Bad cards"
                => word.ToLowerInvariant(),
            "Duples" or "Medias" => word.ToLowerInvariant(),
            _ => word
        };
        return caught ? own ? $"Your signal was caught: {word}" : $"{name} was caught signalling {word}"
            : own ? "Only your side saw your signal" : $"{name} signals {word}";
    }

    internal static string[]? SignalPlates(Board board, GameMode mode, Player current, Player human)
    {
        if (board.Variant is not (10 or 11) || CardTable.BetweenHands(board)) return null;
        var t = CardTable.Load(board);
        if (t.Numbers[Messages] == 0) return null;
        int viewer = mode switch
        {
            GameMode.PvP => SeatOf(current),
            GameMode.Online or GameMode.PvC => SeatOf(human),
            _ => -1
        };
        var labels = new string[t.Players];
        for (int s = 0; s < t.Players; s++)
        {
            string word = Word(Heard(t, s, viewer));
            labels[s] = (Message(t, s) & Caught) != 0 ? $"Caught · {word}" :
                s == viewer && Message(t, s) != 0 ? "Unseen" : word;
        }
        return labels;
    }
}
