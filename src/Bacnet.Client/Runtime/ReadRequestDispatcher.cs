using System.Threading.Channels;

namespace Bacnet.Client.Runtime;

public sealed class ReadRequestDispatcher : IReadRequestDispatcher, IAsyncDisposable
{
    private readonly Channel<ReadWorkItem> _channel;
    private readonly List<Task> _workers = new();
    private readonly CancellationTokenSource _cts = new();

    public ReadRequestDispatcher(ReadRequestDispatcherOptions? options = null)
    {
        options ??= new ReadRequestDispatcherOptions();
        var workerCount = Math.Max(1, options.WorkerCount);

        _channel = Channel.CreateBounded<ReadWorkItem>(new BoundedChannelOptions(options.MaxQueueDepth)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = false,
            SingleWriter = false
        });

        for (var i = 0; i < workerCount; i++)
        {
            _workers.Add(Task.Run(() => WorkerLoopAsync(_cts.Token)));
        }
    }

    public async ValueTask EnqueueAsync(ReadWorkItem item, CancellationToken cancellationToken = default)
    {
        if (!_channel.Writer.TryWrite(item))
        {
            if (item.OnQueueFullAsync != null)
            {
                await item.OnQueueFullAsync().ConfigureAwait(false);
            }

            return;
        }

        await ValueTask.CompletedTask;
    }

    private async Task WorkerLoopAsync(CancellationToken cancellationToken)
    {
        await foreach (var item in _channel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
        {
            try
            {
                await item.ExecuteAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch
            {
                // Suppress worker exceptions; individual items handle their own errors
            }
        }
    }

    public async Task StopAsync()
    {
        _channel.Writer.TryComplete();
        _cts.Cancel();
        try
        {
            await Task.WhenAll(_workers).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Expected on shutdown
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
        _cts.Dispose();
    }
}
