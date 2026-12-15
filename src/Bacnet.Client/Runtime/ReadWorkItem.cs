namespace Bacnet.Client.Runtime;

public sealed class ReadWorkItem
{
    public required Func<CancellationToken, Task> ExecuteAsync { get; init; }
    public Func<Task>? OnQueueFullAsync { get; init; }
}
