using System;
using System.Collections.Generic;
using System.Linq;

namespace BoardGames.App.Core.Quiz;

/// <summary>
/// The questions already shown, longest ago first, so the next one can be new. Once every question of a
/// kind has been shown they come round again, starting with those seen longest ago. An online room's
/// memory is used by several pages at once, so it is safe to share between threads.
/// </summary>
public sealed class QuestionMemory
{
    private readonly object _lock = new();
    private List<int> _seen;

    public QuestionMemory(IEnumerable<int>? seen = null) => _seen = Tidy(seen);

    /// <summary>The numbers of the questions shown, longest ago first.</summary>
    public IReadOnlyList<int> Seen { get { lock (_lock) return [.. _seen]; } }

    /// <summary>Notes that a question has just been shown.</summary>
    public void Add(int id)
    {
        lock (_lock)
        {
            _seen.Remove(id);
            _seen.Add(id);
        }
    }

    /// <summary>Forgets everything and remembers <paramref name="seen"/> instead.</summary>
    public void Replace(IEnumerable<int>? seen)
    {
        var tidy = Tidy(seen);
        lock (_lock) _seen = tidy;
    }

    /// <summary>
    /// Adds what somebody else has seen. A question counts as seen as recently as whichever of them saw it
    /// last, going by how many each has seen since.
    /// </summary>
    public void Merge(IEnumerable<int> others)
    {
        var theirs = Tidy(others);
        lock (_lock)
        {
            var since = new Dictionary<int, int>();
            foreach (var list in new[] { _seen, theirs })
                for (int i = 0; i < list.Count; i++)
                    since[list[i]] = Math.Min(since.GetValueOrDefault(list[i], int.MaxValue), list.Count - 1 - i);
            _seen = since.OrderByDescending(x => x.Value).Select(x => x.Key).ToList();
        }
    }

    /// <summary>
    /// One of <paramref name="ids"/> that hasn't been shown. If they all have, one of the quarter shown
    /// longest ago, so a second time round isn't in the same order as the first.
    /// </summary>
    public int Choose(IReadOnlyList<int> ids, Random random)
    {
        if (ids.Count == 0) throw new ArgumentException("There is nothing to choose from.", nameof(ids));
        List<int> seen;
        lock (_lock) seen = [.. _seen];
        var seenSet = seen.ToHashSet();
        var fresh = ids.Where(id => !seenSet.Contains(id)).ToList();
        if (fresh.Count > 0) return fresh[random.Next(fresh.Count)];
        var wanted = ids.ToHashSet();
        var oldest = seen.Where(wanted.Contains).Take((ids.Count + 3) / 4).ToList();
        return oldest[random.Next(oldest.Count)];
    }

    /// <summary>Each number once, where it last comes.</summary>
    private static List<int> Tidy(IEnumerable<int>? ids) => (ids ?? []).Reverse().Distinct().Reverse().ToList();
}
