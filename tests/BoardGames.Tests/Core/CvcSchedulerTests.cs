using System.Threading.Tasks;

namespace BoardGames.Tests.Core;

public class CvcSchedulerTests
{
    private static async Task Settle(int ms = 150) => await Task.Delay(ms);

    /// <summary>Waits for something that should happen (up to 30 s): a fixed wait failed on a busy CI machine.</summary>
    private static async Task WaitFor(Func<bool> done)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (!done() && DateTime.UtcNow < deadline) await Task.Delay(10);
    }

    [Fact]
    public async Task Pausing_HoldsTheWaitingAction_AndResumingRunsItOnce()
    {
        Timing.LeaveTheTestQueue();
        var scheduler = new CvcScheduler();
        int runs = 0;
        scheduler.Schedule(80, () => { runs++; return Task.CompletedTask; });
        scheduler.Pause();
        await Settle();
        Assert.Equal(0, runs);

        Assert.True(scheduler.Resume(10));
        await WaitFor(() => runs > 0);
        Assert.Equal(1, runs);
        Assert.False(scheduler.Resume(10)); // nothing left waiting
        await Settle();
        Assert.Equal(1, runs);
    }

    [Fact]
    public async Task WhilePaused_ANewlyScheduledActionWaits_AndReplacesTheOldOne()
    {
        Timing.LeaveTheTestQueue();
        var scheduler = new CvcScheduler();
        string? ran = null;
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        scheduler.Pause();
        scheduler.Schedule(10, () => { ran = "first"; return Task.CompletedTask; });
        scheduler.Schedule(10, () =>
        {
            ran = "second";
            completed.TrySetResult();
            return Task.CompletedTask;
        });
        await Settle();
        Assert.Null(ran);

        scheduler.Resume(10);
        await completed.Task.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal("second", ran);
    }

    [Fact]
    public async Task Cancel_DropsAHeldAction_AndClearPause_RunsNothing()
    {
        Timing.LeaveTheTestQueue();
        var scheduler = new CvcScheduler();
        int runs = 0;
        scheduler.Schedule(10, () => { runs++; return Task.CompletedTask; });
        scheduler.Pause();
        scheduler.Cancel();
        Assert.False(scheduler.Resume(10));

        scheduler.Pause();
        scheduler.Schedule(10, () => { runs++; return Task.CompletedTask; });
        scheduler.ClearPause();
        Assert.False(scheduler.IsPaused);
        await Settle();
        Assert.Equal(0, runs); // ClearPause only lifts the pause; the next Schedule call runs as normal
    }

    [Fact]
    public async Task AnActionThatHasStarted_IsNotHeld()
    {
        Timing.LeaveTheTestQueue();
        var scheduler = new CvcScheduler();
        var started = new TaskCompletionSource();
        var finish = new TaskCompletionSource();
        int runs = 0;
        scheduler.Schedule(1, async () => { runs++; started.SetResult(); await finish.Task; });
        await started.Task;
        scheduler.Pause();
        finish.SetResult();
        await Settle();
        Assert.False(scheduler.Resume(10)); // it ran once; resuming doesn't run it again
        await Settle();
        Assert.Equal(1, runs);
    }

    [Fact]
    public void ManyCallersAtOnce_NeverTripOverEachOther()
    {
        // A move that schedules the next one while the page stops the game: the second to cancel found a disposed source.
        var scheduler = new CvcScheduler();
        var failure = Record.Exception(() => Parallel.For(0, 40_000, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            if (i % 2 == 0) scheduler.Schedule(60_000, () => Task.CompletedTask);
            else scheduler.Cancel();
        }));
        scheduler.Cancel();
        Assert.Null(failure);
    }
}
