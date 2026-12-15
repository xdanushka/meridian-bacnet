namespace Bacnet.Net.SC;

internal static class ScMessageIdGenerator
{
    private static int _nextId;

    public static ushort Next() => (ushort)Interlocked.Increment(ref _nextId);
}
