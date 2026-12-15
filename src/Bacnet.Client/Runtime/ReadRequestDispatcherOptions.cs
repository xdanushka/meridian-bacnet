namespace Bacnet.Client.Runtime;

public sealed class ReadRequestDispatcherOptions
{
    public int MaxQueueDepth { get; init; } = 2048;
    public int WorkerCount { get; init; } = 8;
    public int TargetResponseMs { get; init; } = 1500;
}
