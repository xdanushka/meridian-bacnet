namespace Bacnet.Client.Database.TrendLogging;

/// <summary>
/// Local-matter defaults for Trend Log objects.
/// </summary>
public static class TrendLogConstants
{
    /// <summary>Default polled interval when POLLED is selected with Log_Interval = 0 (10 seconds).</summary>
    public const uint DefaultPolledIntervalHundredths = 1000;

    /// <summary>Sentinel Buffer_Size meaning unbounded (constrained by available resources).</summary>
    public const uint UnboundedBufferSize = uint.MaxValue;

    /// <summary>Total_Record_Count wraps from this value to 1 (never 0).</summary>
    public const uint TotalRecordCountMax = uint.MaxValue;
}
