using Bacnet.Client.Runtime;

namespace Bacnet.IO.Tests;

public class ReadRequestDispatcherTests
{
    [Fact]
    public async Task EnqueueAsync_ExecutesWorkItem()
    {
        var dispatcher = new ReadRequestDispatcher(new ReadRequestDispatcherOptions
        {
            WorkerCount = 1,
            MaxQueueDepth = 8
        });

        var executed = false;
        await dispatcher.EnqueueAsync(new ReadWorkItem
        {
            ExecuteAsync = _ =>
            {
                executed = true;
                return Task.CompletedTask;
            }
        });

        await Task.Delay(100);
        await dispatcher.StopAsync();

        Assert.True(executed);
    }

    [Fact]
    public async Task EnqueueAsync_InvokesQueueFullHandlerWhenFull()
    {
        var dispatcher = new ReadRequestDispatcher(new ReadRequestDispatcherOptions
        {
            WorkerCount = 1,
            MaxQueueDepth = 1
        });

        var workerStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseWorker = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await dispatcher.EnqueueAsync(new ReadWorkItem
        {
            ExecuteAsync = async _ =>
            {
                workerStarted.SetResult();
                await releaseWorker.Task.ConfigureAwait(false);
            }
        });

        await workerStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));

        await dispatcher.EnqueueAsync(new ReadWorkItem
        {
            ExecuteAsync = _ => Task.Delay(TimeSpan.FromSeconds(10))
        });

        var queueFull = false;
        await dispatcher.EnqueueAsync(new ReadWorkItem
        {
            ExecuteAsync = _ => Task.CompletedTask,
            OnQueueFullAsync = () =>
            {
                queueFull = true;
                return Task.CompletedTask;
            }
        });

        releaseWorker.SetResult();
        await Task.Delay(100);
        await dispatcher.StopAsync();

        Assert.True(queueFull);
    }
}
