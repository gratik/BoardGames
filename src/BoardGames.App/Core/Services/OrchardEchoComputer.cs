using System;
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

    protected override int Choose(Board b, Player p, Difficulty difficulty)
    {
        if (!Guide(p)) return Pick(SeenBy(b,Player.None),difficulty);
        var open = Open(b).ToArray();
        int team = (int)p;
        var candidates = open.Where(i => Colour(b,i)==team).SelectMany(i => Links[Word(b,i)].Keys).Distinct();
        double best = double.NegativeInfinity;
        GameAction? choice = null;
        foreach (string clue in candidates.Where(c => Legal(b,c)))
        {
            var ranked = open.Select(i => (Colour: Colour(b,i), Weight: Links[Word(b,i)].GetValueOrDefault(clue)))
                .Where(x => x.Weight>0).OrderByDescending(x => x.Weight).ToArray();
            int limit = difficulty switch { Difficulty.Easy => 1, Difficulty.Medium => 2, _ => 9 };
            int n = Math.Min(limit,ranked.TakeWhile(x => x.Colour==team).Count());
            double score = ranked.Take(n).Sum(x => x.Weight + 7);
            foreach (var x in ranked.Where(x => x.Colour!=team))
                score -= x.Weight * (x.Colour==4 ? 6 : x.Colour==3 ? 1 : 2);
            if (score <= best) continue;
            best = score;
            choice = Clue(clue,Math.Max(n,1));
        }
        var a = choice ?? Clue(WordList.Words.First(w => Legal(b,w)),1);
        return Encode(a.From,a.To);
    }

    private static int Affinity(string w,string clue)
    {
        var tags = Links[w];
        if (tags.TryGetValue(clue,out int weight)) return weight;
        if (tags.Keys.Any(t => Root(t)==Root(clue))) return 4;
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
            int now = Affinity(word,WordList.Words[view.GetCount(Current(view))]);
            int score = n == 0 ? -now : guesses < n ? now : 0;
            if (level != Difficulty.Easy)
                for (int j = Current(view)-4; j >= Log; j -= 4)
                    if (view.GetCount(j+1)>0)
                        score = Math.Max(score, Affinity(word,WordList.Words[view.GetCount(j)])-2);
            if (target < 0 || score > best) (target,best) = (i,score);
        }
        return guesses > 0 && best < 5 ? Encode(Stop,0) : Encode(-1,target);
    }
}
