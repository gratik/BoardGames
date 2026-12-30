using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Words;

namespace BoardGames.App.Core.Services;

public sealed partial class OrchardEchoRules
{
    // A saved move has two integer fields. Pack up to four letters per move in base 27,
    // keeping destinations on the board and sources clear of dictionary, stop and deal moves.
    private const int StartWord = 21000, ContinueWord = 27000, SubmitWord = 33000;
    private static bool IsWord(string word) => word.Length is >= 3 and <= 16 && word.All(c => c is >= 'a' and <= 'z');

    public static IEnumerable<GameAction> ClueMoves(string word, int n)
    {
        if (!IsWord(word) || n is < 0 or > Unlimited) throw new ArgumentException("Invalid clue.");
        if (WordList.Contains(word))
        {
            yield return Clue(word, n);
            yield break;
        }
        foreach (var (chunk, index) in word.Chunk(4).Select((letters, i) => (letters, i)))
        {
            int code = chunk.Aggregate(0, (value, c) => value * 27 + c - 'a' + 1);
            yield return new("Write", (index == 0 ? StartWord : ContinueWord) + code / 100, code % 100);
        }
        yield return new("Give", SubmitWord + word.Length, n);
    }

    private static string Draft(Board b, int from, int to)
    {
        bool first = from < ContinueWord;
        int value = (from - (first ? StartWord : ContinueWord)) * 100 + to;
        if (value is <= 0 or >= 27 * 27 * 27 * 27) return "";
        string part = "";
        while (value > 0)
        {
            if (value % 27 == 0) return "";
            part = (char)('a' + value % 27 - 1) + part;
            value /= 27;
        }
        return first ? part : b.TextAt(Number) + part;
    }

    private static IEnumerable<int> CustomDestinations(Board b, int from)
    {
        string draft = b.TextAt(Number);
        if (from == SubmitWord + draft.Length)
        {
            if (Allowed(b, draft))
                for (int n = 0; n <= (Together(b) ? 9 : Unlimited); n++) yield return n;
            yield break;
        }
        if (from > SubmitWord || from >= ContinueWord && draft.Length is not (4 or 8 or 12)) yield break;
        for (int d = 0; d < 100; d++)
            if (Draft(b, from, d).Length > 0) yield return d;
    }

    private static void RecordClue(Board b, int from, int to)
    {
        int cell = Current(b);
        if (from >= SubmitWord) b.SetText(cell, b.TextAt(Number));
        else b.SetCount(cell, Id(from, to));
        b.SetText(Number, "");
    }

    private static string ClueAt(Board b, int cell) =>
        b.TextAt(cell) is { Length: > 0 } word ? word : WordList.Words[b.GetCount(cell)];
}
