namespace Bacnet.Client.Runtime;

public interface IReadRequestDispatcher
{
    ValueTask EnqueueAsync(ReadWorkItem item, CancellationToken cancellationToken = default);
    Task StopAsync();
}
