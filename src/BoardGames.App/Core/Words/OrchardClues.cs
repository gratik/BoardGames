namespace BoardGames.App.Core.Words;

/// <summary>
/// The words Orchard Echo takes as clues, each with the number saved games hold: the main list, then the British
/// spellings, and from 180,000 on well-known names.
/// </summary>
public static class OrchardClues
{
    private static readonly Lazy<string[]> Names = new(LoadNames);
    private static readonly Lazy<Dictionary<string,int>> NameIds = new(() =>
        Names.Value.Select((word, place) => (word, place)).ToDictionary(x => x.word, x => x.place));
    private static readonly Lazy<int> BritishEnd = new(() => WordList.Count + WordList.British()
        .Where(w => w.Length is >= 3 and <= 16 && !w.Replace("qu", "").Contains('q') && !WordList.Contains(w))
        .Distinct(StringComparer.Ordinal).Count());

    public static int IndexOf(string word)
    {
        if (string.IsNullOrEmpty(word)) return -1;
        int id = WordList.IndexOf(word, true);
        if (id >= 0) return id;
        return NameIds.Value.TryGetValue(word, out int place) ? 180_000 + place : -1;
    }

    public static string At(int id)
    {
        if (!IsId(id)) throw new ArgumentOutOfRangeException(nameof(id));
        if (id < WordList.Count) return WordList.Words[id];
        if (id < BritishEnd.Value) return WordList.At(id);
        return Names.Value[id - 180_000];
    }

    public static bool Contains(string word) => IndexOf(word) >= 0;

    public static bool IsId(int id)
    {
        if (id >= 0 && id < WordList.Count) return true;
        int britishEnd = BritishEnd.Value;
        if (id >= WordList.Count && id < britishEnd) return true;
        return id >= 180_000 && id - 180_000 < Names.Value.Length;
    }

    // Saved games hold a name as its line number, so new names go at the end of the file and none may leave.
    private static string[] LoadNames()
    {
        using var reader = new StreamReader(typeof(OrchardClues).Assembly.GetManifestResourceStream("BoardGames.OrchardNames.txt")
            ?? throw new InvalidOperationException("The Orchard Echo names list is missing from the build."));
        var names = new List<string>();
        while (reader.ReadLine() is { } line)
            if (line.Length > 0) names.Add(line);
        return [.. names];
    }
}
