using System.Diagnostics;

namespace BoardGames.Tests;

/// <summary>Time limits that hold on a busy PC too.</summary>
public static class Timing
{
    private const int Attempts = 3;

    /// <summary>Fails only if the work is over the limit every time. It must start from the same position each time.</summary>
    public static void Within(TimeSpan limit, Action work) => Within(limit, () =>
    {
        var clock = Stopwatch.StartNew();
        work();
        return clock.Elapsed;
    });

    /// <summary>The same for work that measures itself, such as the slowest move of a game.</summary>
    public static void Within(TimeSpan limit, Func<TimeSpan> work)
    {
        var times = new List<TimeSpan>(Attempts);
        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            times.Add(work());
            if (times[^1] <= limit) return;
        }
        Assert.Fail($"Over the limit of {limit.TotalSeconds:0.0} s each time: {string.Join(", ", times.Select(t => $"{t.TotalSeconds:0.0} s"))}");
    }

    /// <summary>
    /// Call first in a test that waits for a timer. xUnit resumes awaits on its few test threads, so a timer started
    /// by the test, and the wait for it, could stand behind other classes' long computer games for half a minute.
    /// </summary>
    public static void LeaveTheTestQueue() => SynchronizationContext.SetSynchronizationContext(null);
}
