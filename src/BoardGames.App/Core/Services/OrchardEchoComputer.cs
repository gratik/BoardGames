using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Words;

namespace BoardGames.App.Core.Services;

public sealed partial class OrchardEchoRules
{
    // Each line gives a close category, two looser themes and a distinctive link per noun.
    public static readonly Dictionary<string, Dictionary<string,int>> Links = Load();
    private static readonly string[] Words = Links.Keys.ToArray();

    private static Dictionary<string, Dictionary<string,int>> Load()
    {
        using var reader = new StreamReader(typeof(OrchardEchoRules).Assembly.GetManifestResourceStream("BoardGames.Orchard.txt")!);
        var result = new Dictionary<string, Dictionary<string,int>>();
        while (reader.ReadLine() is { } row)
        {
            var halves = row.Split(" | ");
            var tags = halves[0].Split(' ');
            foreach (var entry in halves[1].Split(' '))
            {
                var pair = entry.Split(':');
                result.Add(pair[0], new() { { tags[0], 8 }, { tags[1], 6 }, { tags[2], 5 }, { pair[1], 10 } });
            }
        }
        return result;
    }

    /// <summary>What else a person might say for each theme: the clue, then the themes it brings to mind.</summary>
    public static readonly Dictionary<string, List<string>> Near = LoadNear();

    private static Dictionary<string, List<string>> LoadNear()
    {
        using var reader = new StreamReader(typeof(OrchardEchoRules).Assembly.GetManifestResourceStream("BoardGames.OrchardNear.txt")!);
        var result = new Dictionary<string, List<string>>();
        while (reader.ReadLine() is { } row)
        {
            var words = row.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            foreach (string clue in words.Skip(1))
            {
                if (!result.TryGetValue(clue, out var themes)) result[clue] = themes = [];
                themes.Add(words[0]);
            }
        }
        return result;
    }

    /// <summary>The themes that well-known names bring to mind, for a computer that hears one. It gives none itself.</summary>
    public static readonly Dictionary<string, List<string>> NameNear = LoadNameNear();

    private static Dictionary<string, List<string>> LoadNameNear()
    {
        using var reader = new StreamReader(typeof(OrchardEchoRules).Assembly.GetManifestResourceStream("BoardGames.OrchardNamesNear.txt")!);
        var result = new Dictionary<string, List<string>>();
        while (reader.ReadLine() is { } row)
        {
            var words = row.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            foreach (string name in words.Skip(1))
            {
                if (!result.TryGetValue(name, out var themes)) result[name] = themes = [];
                themes.Add(words[0]);
            }
        }
        return result;
    }

    private static readonly string[] AllClues = [.. Links.Values.SelectMany(l => l.Keys).Concat(Near.Keys).Distinct().Where(WordList.Contains)];
    /// <summary>How well a word must suit the clue for a computer to go on picking.</summary>
    private const int Enough = 5;
    /// <summary>How well every word suits each clue the computer has thought about, worked out once.</summary>
    private static readonly ConcurrentDictionary<string,int[]> Suits = new();

    protected override int Choose(Board b, Player p, Difficulty difficulty)
    {
        if (Together(b)) return PartnerChoice(SeenBy(b,p),p,difficulty);
        if (!Guide(p)) return Pick(SeenBy(b,Player.None),difficulty);
        var open = Open(b).ToArray();
        int team = (int)p;
        // Hard tries every clue it knows. The others only think of the words that go with their own fruit.
        var candidates = difficulty == Difficulty.Hard ? AllClues
            : open.Where(i => Colour(b,i)==team).SelectMany(i => Links[Word(b,i)].Keys).Distinct();
        double best = double.NegativeInfinity;
        GameAction? choice = null;
        foreach (string clue in candidates.Where(c => Allowed(b,c)))
        {
            int[] suits = Suits.GetOrAdd(clue, static c => [.. Words.Select(w => Affinity(w,c))]);
            var linked = open.Select(i => (Colour: Colour(b,i), Weight: suits[b.GetCount(i)-1])).Where(x => x.Weight>0).ToArray();
            // Only words that suit the clue better than anything of another colour.
            int danger = linked.Where(x => x.Colour!=team).Select(x => x.Weight).DefaultIfEmpty().Max();
            int limit = difficulty switch { Difficulty.Easy => 1, Difficulty.Medium => 2, _ => 9 };
            var safe = linked.Where(x => x.Colour==team && x.Weight>=Enough && x.Weight>danger).OrderByDescending(x => x.Weight).Take(limit).ToArray();
            double score = safe.Sum(x => x.Weight + 7);
            foreach (var x in linked.Where(x => x.Colour!=team))
                score -= x.Weight * (x.Colour==4 ? 6 : x.Colour==3 ? 1 : 2);
            if (score <= best) continue;
            best = score;
            choice = Clue(clue,Math.Max(safe.Length,1));
        }
        var a = choice ?? Clue(WordList.Words.First(w => Allowed(b,w)),1);
        return Encode(a.From,a.To);
    }

    private static int Affinity(string w,string clue)
    {
        var tags = Links[w];
        if (tags.TryGetValue(clue,out int weight)) return weight;
        if (tags.Keys.Any(t => Root(t)==Root(clue))) return 6;
        if (Near.TryGetValue(clue,out var themes))
        {
            int near = themes.Max(t => tags.GetValueOrDefault(t));
            if (near > 0) return Math.Max(5,near-1);
        }
        if (NameNear.TryGetValue(clue,out var nameThemes))
        {
            int near = nameThemes.Max(t => tags.GetValueOrDefault(t));
            if (near > 0) return Math.Max(5,near-1);
        }
        if (Links.TryGetValue(clue,out var related))
            return related.ContainsKey(w) ? 4 : tags.Keys.Intersect(related.Keys).Count();
        return tags.Keys.Any(t => t.Length>=4 && (clue.Contains(t) || t.Contains(clue))) ? 2 : 0;
    }

    private static int Pick(Board view,Difficulty level)
    {
        int guesses = view.GetCount(Guesses), n = view.GetCount(Number);
        int best = -1, target = -1;
        foreach (int i in Open(view))
        {
            string word = Word(view,i);
            int now = Affinity(word,OrchardClues.At(view.GetCount(Current(view))));
            int score = n == 0 ? -now : guesses < n ? now : 0;
            if (level is Difficulty.Hard) // only Hard goes back to an earlier clue with words still to find
                for (int j = Current(view)-4; j >= Log; j -= 4)
                    if (view.GetCount(j+1)>0)
                        score = Math.Max(score, Affinity(word,OrchardClues.At(view.GetCount(j)))-2);
            if (target < 0 || score > best) (target,best) = (i,score);
        }
        return guesses > 0 && best < Enough ? Encode(Stop,0) : Encode(-1,target);
    }
}
