using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BoardGames.App.Core.Quiz;

/// <summary>The rounds of Know Your Onions.</summary>
public enum Round { Straight = 1, Mangled = 2, Fib = 3, ThisThat = 4, Chop = 5 }

/// <summary>One of the four choices, with what Monty says when it is picked.</summary>
public sealed record OnionChoice(string Text, bool Right, string Line);

/// <summary>A name in This, That or Both: 0 = this, 1 = that, 2 = both.</summary>
public sealed record OnionName(string Text, int Answer, string Line);

/// <summary>A prompt in The Chop and its match. The matches of three other prompts go past with it.</summary>
public sealed record OnionPrompt(string Text, string Match);

/// <summary>
/// One question with its script. Which parts it has depends on <paramref name="Round"/>: four choices for
/// a Straight, Mangled or Fib question; seven names for This, That or Both, whose <paramref name="Text"/>
/// is "this | that"; seven prompts for The Chop.
/// </summary>
public sealed record Onion(int Id, Round Round, string LeadIn, string Text)
{
    public IReadOnlyList<string> Hints { get; init; } = [];
    public IReadOnlyList<OnionChoice> Choices { get; init; } = [];
    public IReadOnlyList<OnionName> Names { get; init; } = [];
    public IReadOnlyList<OnionPrompt> Prompts { get; init; } = [];
    public string Silence { get; init; } = "";
    public string Fact { get; init; } = "";
    public IReadOnlyList<string> Sources { get; init; } = [];

    /// <summary>The two labels of This, That or Both.</summary>
    public (string This, string That) Labels => Text.Split(" | ") is [var a, var b] ? (a, b) : ("This", "That");
}

/// <summary>
/// The questions of Know Your Onions, read once from the embedded <c>onions.txt</c>, all written for this
/// app. The file explains its own layout. Never reuse a number: saved games refer to it.
/// </summary>
public static class OnionBank
{
    private static readonly Lazy<Dictionary<int, Onion>> _byId = new(() => Load().ToDictionary(q => q.Id));
    private static readonly Lazy<Dictionary<Round, Onion[]>> _byRound =
        new(() => _byId.Value.Values.GroupBy(q => q.Round).ToDictionary(g => g.Key, g => g.OrderBy(q => q.Id).ToArray()));

    public static IReadOnlyCollection<Onion> All => _byId.Value.Values;
    public static IReadOnlyList<Onion> Of(Round round) => _byRound.Value[round];
    public static Onion? Find(int id) => _byId.Value.GetValueOrDefault(id);

    private static IEnumerable<Onion> Load()
    {
        using var stream = typeof(OnionBank).Assembly.GetManifestResourceStream("BoardGames.Onions.txt")
            ?? throw new InvalidOperationException("The quiz show's questions are missing from the build.");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd()).ToList();
    }

    /// <summary>Reads questions in the layout described at the top of <c>onions.txt</c>.</summary>
    public static IEnumerable<Onion> Parse(string text)
    {
        var block = new List<string>();
        foreach (var raw in text.Split('\n').Append("@"))
        {
            var line = raw.TrimEnd();
            if (line.Length == 0 || line[0] == '#') continue;
            if (line[0] == '@')
            {
                if (block.Count > 0) yield return Read(block);
                block.Clear();
                if (line.Length == 1) yield break;
            }
            block.Add(line);
        }
    }

    private static Onion Read(List<string> block)
    {
        string head = block[0];
        var kind = head[1] switch
        {
            'S' => Round.Straight, 'M' => Round.Mangled, 'F' => Round.Fib, 'T' => Round.ThisThat, 'C' => Round.Chop,
            _ => throw new InvalidOperationException($"Unknown round in \"{head}\"."),
        };
        int id = int.Parse(head[2..]);
        IEnumerable<string> Lines(char mark) => block.Skip(1).Where(l => l[0] == mark).Select(l => l[1..].Trim());
        string One(char mark) => Lines(mark).FirstOrDefault() ?? "";
        string[] Split(string l) => l.Split('|', StringSplitOptions.TrimEntries);
        if (block.Skip(1).FirstOrDefault(l => !"!?h-*~=>123p".Contains(l[0])) is { } odd)
            throw new InvalidOperationException($"Question {id} has a line that isn't understood: \"{odd}\".");
        return new Onion(id, kind, One('!'), One('?'))
        {
            Hints = Lines('h').ToList(),
            Choices = block.Skip(1).Where(l => l[0] is '-' or '*').Select(l => (Right: l[0] == '*', Parts: Split(l[1..])))
                .Select(c => new OnionChoice(c.Parts[0], c.Right, c.Parts.ElementAtOrDefault(1) ?? "")).ToList(),
            Names = block.Skip(1).Where(l => l[0] is >= '1' and <= '3').Select(l => (Answer: l[0] - '1', Parts: Split(l[1..])))
                .Select(n => new OnionName(n.Parts[0], n.Answer, n.Parts.ElementAtOrDefault(1) ?? "")).ToList(),
            Prompts = Lines('p').Select(Split).Select(p => new OnionPrompt(p[0], p[1])).ToList(),
            Silence = One('~'),
            Fact = One('='),
            Sources = Lines('>').ToList(),
        };
    }
}
