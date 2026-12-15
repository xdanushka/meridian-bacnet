using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.TrendLogging;

/// <summary>
/// Builds BACnetLogRecord instances for trend logging.
/// </summary>
public static class TrendLogRecordFactory
{
    public static BacnetLogRecord CreateValueRecord(
        DateTime timestamp,
        BacnetValue value,
        BacnetBitString statusFlags) =>
        new(BacnetDateTime.FromDateTime(timestamp), value, statusFlags);

    public static BacnetLogRecord CreateStatusRecord(
        DateTime timestamp,
        BacnetLogStatus status,
        BacnetBitString statusFlags) =>
        new(BacnetDateTime.FromDateTime(timestamp), status, statusFlags);

    public static BacnetLogRecord CreateFailureRecord(
        DateTime timestamp,
        BacnetError error,
        BacnetBitString statusFlags) =>
        new(BacnetDateTime.FromDateTime(timestamp), error, statusFlags);

    public static BacnetLogRecord CreateTimeChangeRecord(
        DateTime timestampAfterChange,
        double deltaSeconds,
        BacnetBitString statusFlags) =>
        new(BacnetDateTime.FromDateTime(timestampAfterChange), deltaSeconds, statusFlags);

    public static DateTime ResolveTimestamp(
        BacnetLoggingType loggingType,
        DateTime acquisitionTime,
        DateTime? notificationTimestamp)
    {
        if (loggingType == BacnetLoggingType.Cov && notificationTimestamp.HasValue)
            return notificationTimestamp.Value;

        return acquisitionTime;
    }
}
