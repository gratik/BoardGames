using System;
using System.Threading.Tasks;
using BoardGames.App.Core.Services;
using Xunit;

public class CvcSchedulerTests
{
    [Fact]
    public async Task Schedule_ExecutesActionAfterDelay()
    {
        Timing.LeaveTheTestQueue();
        var scheduler = new CvcScheduler();
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        scheduler.Schedule(50, () =>
        {
            completed.TrySetResult();
            return Task.CompletedTask;
        });
        await completed.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task Schedule_FromWithinRunningAction_ChainsNextAction()
    {
        Timing.LeaveTheTestQueue();
        var scheduler = new CvcScheduler();
        var firstCompleted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondCompleted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var moveCount = 0;

        Func<Task> playNext = null!;
        playNext = () =>
        {
            moveCount++;
            if (moveCount == 1)
            {
                firstCompleted.TrySetResult();
                scheduler.Schedule(30, playNext);
            }
            else
            {
                secondCompleted.TrySetResult();
            }

            return Task.CompletedTask;
        };

        scheduler.Schedule(30, playNext);
        await firstCompleted.Task.WaitAsync(TimeSpan.FromSeconds(30));
        await secondCompleted.Task.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(2, moveCount);
    }

    [Fact]
    public async Task Cancel_PreventsScheduledAction()
    {
        Timing.LeaveTheTestQueue();
        var scheduler = new CvcScheduler();
        bool ran = false;
        scheduler.Schedule(100, () => { ran = true; return Task.CompletedTask; });
        scheduler.Cancel();
        await Task.Delay(150);
        Assert.False(ran);
    }
}
