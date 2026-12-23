using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace BoardGames.App.Core.Quiz;

/// <summary>
/// Reads an answer typed by a player: which of a question's choices they meant, if any. Capitals, accents,
/// punctuation and a leading "the" don't matter, a slip or two in a longer word is let through, and the part
/// that tells one choice from the others is enough ("Pacific" for "Pacific Ocean", "Travolta" for "John Travolta").
/// Numbers must be exact.
/// </summary>
public static class TypedAnswer
{
    /// <summary>The choice meant (its index), or null when it is none of them.</summary>
    public static int? Match(string given, IReadOnlyList<string> choices)
    {
        string typed = Tidy(given);
        if (typed.Length == 0) return null;
        var forms = choices.Select((c, i) => Forms(c, choices.Where((_, j) => j != i).ToList())).ToList();
        for (int i = 0; i < forms.Count; i++) if (forms[i].Contains(typed)) return i;
        if (typed.Any(char.IsDigit)) return null;
        // The nearest choice within its allowance of slips, unless two are as near.
        var near = forms.Select((f, i) => (Index: i, Slips: f.Where(x => !x.Any(char.IsDigit) && Slips(typed, x) <= Allowed(x)).Select(x => Slips(typed, x)).DefaultIfEmpty(99).Min()))
            .Where(x => x.Slips < 99).OrderBy(x => x.Slips).ToList();
        return near.Count == 0 || near.Count > 1 && near[0].Slips == near[1].Slips ? null : near[0].Index;
    }

    /// <summary>
    /// Whether a question can be answered without seeing its choices: it doesn't point at them, and its answer
    /// is short enough to type.
    /// </summary>
    public static bool Suits(Question q)
    {
        string text = q.Text.ToLowerInvariant();
        bool points = new[] { "which of these", "of the following", "which one of", "of these", "these is", "which statement" }.Any(text.Contains) || q.Text.Contains(" NOT ");
        return !points && q.Right.Length <= 28 && q.Right.Split(' ').Length <= 4;
    }

    private static int Allowed(string form) => form.Length <= 4 ? 0 : form.Length <= 8 ? 1 : 2;

    private static HashSet<string> Forms(string choice, IReadOnlyList<string> others)
    {
        var forms = new HashSet<string> { Tidy(choice) };
        int bracket = choice.IndexOf('(');
        if (bracket > 0) forms.Add(Tidy(choice[..bracket]));
        var words = Tidy(choice).Split(' ');
        var elsewhere = others.SelectMany(o => Tidy(o).Split(' ')).ToHashSet();
        if (words.Length is 2 or 3)
        {
            // A surname, or the telling word before a shared one ("ocean", "disease").
            if (words[^1].Length >= 4 && !elsewhere.Contains(words[^1])) forms.Add(words[^1]);
            string start = string.Join(' ', words[..^1]);
            if (elsewhere.Contains(words[^1]) && start.Length >= 3 && !words[..^1].All(elsewhere.Contains)) forms.Add(start);
        }
        forms.Remove("");
        return forms;
    }

    private static string Tidy(string text)
    {
        var plain = new StringBuilder();
        foreach (char c in text.Replace("&", " and ").Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark || c is '\'' or '’' or '.' or ',') continue;
            plain.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
        }
        var words = plain.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (words.Count > 1 && words[0] is "the" or "a" or "an") words.RemoveAt(0);
        return string.Join(' ', words);
    }

    /// <summary>The letters to add, drop, change or swap with a neighbour to turn one word into the other.</summary>
    private static int Slips(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (int j = 0; j <= b.Length; j++) d[0, j] = j;
        for (int i = 1; i <= a.Length; i++)
            for (int j = 1; j <= b.Length; j++)
            {
                d[i, j] = Math.Min(Math.Min(d[i - 1, j], d[i, j - 1]) + 1, d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
            }
        return d[a.Length, b.Length];
    }
}
