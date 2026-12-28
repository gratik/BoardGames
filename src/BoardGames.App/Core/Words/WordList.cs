using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace BoardGames.App.Core.Words;

/// <summary>
/// The word list for Letter Maze: the ENABLE list (public domain), words of 3 to 16 letters in lower case,
/// sorted, with offensive words taken out and words with a q not followed by u left out (the maze's Q
/// face reads "Qu"). Loaded once from the embedded resource.
/// </summary>
public static class WordList
{
    private static readonly Lazy<string[]> _words = new(Load);
    private static readonly Lazy<string[]> _british = new(LoadBritish);
    private static readonly Lazy<HashSet<string>> _britishStarts = new(() =>
        [.. _british.Value.SelectMany(w => Enumerable.Range(1, w.Length).Select(n => w[..n]))]);

    /// <summary>The main list, without the British spellings.</summary>
    public static IReadOnlyList<string> Words => _words.Value;
    public static int Count => _words.Value.Length;

    /// <summary>The word at a place that <see cref="IndexOf"/> gave: the British spellings come after the main list.</summary>
    public static string At(int place) => place < Count ? _words.Value[place] : _british.Value[place - Count];

    private static string[] Load()
    {
        using var stream = typeof(WordList).Assembly.GetManifestResourceStream("BoardGames.Words.gz")
            ?? throw new InvalidOperationException("The word list is missing from the build.");
        using var gzip = new GZipStream(stream, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip);
        var words = new List<string>(170_000);
        while (reader.ReadLine() is { } line) if (line.Length > 0) words.Add(line);
        var array = words.ToArray();
        Array.Sort(array, StringComparer.Ordinal);
        return array;
    }

    /// <summary>
    /// British spellings the list lacks (colourful, favourite, kilometre), from SCOWL. They are kept apart because
    /// Letter Maze's saved games store a word as its place in the list, which mustn't move: neither list may grow in the middle.
    /// </summary>
    public static string[] British()
    {
        using var stream = typeof(WordList).Assembly.GetManifestResourceStream("BoardGames.British.txt")
            ?? throw new InvalidOperationException("The British word list is missing from the build.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    /// <summary>Those that keep to the main list's rules and aren't in it.</summary>
    private static string[] LoadBritish() =>
        [.. British().Where(w => w.Length is >= 3 and <= 16 && !w.Replace("qu", "").Contains('q') && !Contains(w)).Distinct().Order(StringComparer.Ordinal)];

    /// <summary>The word's place in the list, or −1 when it isn't a word. <paramref name="british"/>: British spellings count too.</summary>
    public static int IndexOf(string word, bool british = false)
    {
        int i = Array.BinarySearch(_words.Value, word, StringComparer.Ordinal);
        if (i >= 0) return i;
        i = british ? Array.BinarySearch(_british.Value, word, StringComparer.Ordinal) : -1;
        return i >= 0 ? Count + i : -1;
    }

    public static bool Contains(string word) => IndexOf(word) >= 0;
    public static bool Contains(string word, bool british) => IndexOf(word, british) >= 0;

    /// <summary>Whether any word starts with <paramref name="prefix"/> (the word itself counts).</summary>
    public static bool IsPrefix(string prefix, bool british = false)
    {
        var words = _words.Value;
        int i = Array.BinarySearch(words, prefix, StringComparer.Ordinal);
        if (i >= 0) return true;
        i = ~i;
        return i < words.Length && words[i].StartsWith(prefix, StringComparison.Ordinal) || british && _britishStarts.Value.Contains(prefix);
    }

    /// <summary>A stable number for a word (FNV-1a), the same on every machine and every run.</summary>
    public static uint Hash(string word)
    {
        uint h = 2166136261;
        foreach (char c in word) { h ^= c; h *= 16777619; }
        return h;
    }
}
