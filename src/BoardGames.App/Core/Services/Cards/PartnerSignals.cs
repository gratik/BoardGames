using System;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services.Cards;

/// <summary>
/// Face signs between partners, for the card games that have them. All the messages of a hand stand in one number: five bits
/// for each sender, the sign and whether the other side caught it. That number and the seed of the catches are secret.
/// </summary>
internal static class PartnerSignals
{
    public const int Code = 113;
    public const string Label = "Signal partner";
    private const int Caught = 16;

    public static int Message(int messages, int seat) => (messages >> (5 * seat)) & 31;

    /// <summary>Adds a sign to the messages. The other side catches one in four, from the hand's own seed.</summary>
    public static void Send(int[] numbers, int messages, int seed, int seat, int sign)
    {
        var rng = new Random(numbers[seed]);
        int flag = rng.Next(4) == 0 ? Caught : 0;
        numbers[seed] = rng.Next(1_000_000_000);
        numbers[messages] |= (flag | sign) << (5 * seat);
    }

    /// <summary>The sign the viewer knows of (-1 for the public), or 0.</summary>
    public static int Heard(int messages, int sender, int viewer)
    {
        int value = Message(messages, sender);
        return viewer >= 0 && viewer != sender && viewer % 2 == sender % 2 || (value & Caught) != 0 ? value & 15 : 0;
    }

    public static string Notation(int messages, int sender, Func<int, string> word) =>
        Heard(messages, sender, -1) is var sign and not 0 ? $"Signal caught · {word(sign)}" : "Signals to partner";

    /// <summary>What the viewer may read beside each sender, "" for nothing; null when nobody has signalled.</summary>
    public static string[]? Plates(int messages, int players, GameMode mode, Player current, Player human, Func<int, string> word)
    {
        if (messages == 0) return null;
        int viewer = (int)(mode switch
        {
            GameMode.PvP => current,
            GameMode.Online or GameMode.PvC => human,
            _ => Player.None
        }) - 1;
        var labels = new string[players];
        for (int s = 0; s < players; s++)
        {
            int value = Message(messages, s);
            string text = word(Heard(messages, s, viewer));
            labels[s] = (value & Caught) != 0 ? $"Caught · {text}" : s == viewer && value != 0 ? "Unseen" : text;
        }
        return labels;
    }

    /// <summary>The plates of the game being played, if it has signals.</summary>
    public static string[]? Plates(GameType game, Board board, GameMode mode, Player current, Player human) => game switch
    {
        GameType.Mus => MusRules.SignalPlates(board, mode, current, human),
        GameType.Truco => TrucoRules.SignalPlates(board, mode, current, human),
        _ => null
    };

    /// <summary>A signal in a sentence, from the label this viewer may see.</summary>
    public static string Note(string label, string name, bool own)
    {
        bool caught = label.StartsWith("Caught", StringComparison.Ordinal);
        string word = label[(label.LastIndexOf('·') + 1)..].Trim();
        word = word switch
        {
            "Bad" => "bad cards",
            "Three" or "Two" or "Good seven" or "Strong Envido" => "a " + char.ToLowerInvariant(word[0]) + word[1..],
            _ when word.StartsWith("Ace", StringComparison.Ordinal) => "the a" + word[1..],
            _ => char.ToLowerInvariant(word[0]) + word[1..]
        };
        return caught ? own ? $"Your signal was caught: {word}" : $"{name} was caught signalling {word}"
            : own ? "Only your side saw your signal" : $"{name} signals {word}";
    }
}
