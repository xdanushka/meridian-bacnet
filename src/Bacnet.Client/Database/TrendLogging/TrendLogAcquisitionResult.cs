using Bacnet.Core;

namespace Bacnet.Client.Database.TrendLogging;

/// <summary>
/// Outcome of reading a monitored property for trend logging.
/// </summary>
public sealed class TrendLogAcquisitionResult
{
    public bool Success { get; init; }
    public BacnetValue? Value { get; init; }
    public BacnetBitString StatusFlags { get; init; } = new();
    public BacnetError? Error { get; init; }
    public DateTime? NotificationTimestamp { get; init; }

    public static TrendLogAcquisitionResult FromValue(BacnetValue value, BacnetBitString statusFlags) =>
        new() { Success = true, Value = value, StatusFlags = statusFlags };

    public static TrendLogAcquisitionResult FromFailure(BacnetError error) =>
        new() { Success = false, Error = error };

    public static TrendLogAcquisitionResult FromCovNotification(
        BacnetValue value,
        BacnetBitString statusFlags,
        DateTime? notificationTimestamp) =>
        new()
        {
            Success = true,
            Value = value,
            StatusFlags = statusFlags,
            NotificationTimestamp = notificationTimestamp
        };
}
