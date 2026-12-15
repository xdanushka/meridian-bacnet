using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.TrendLogging;

/// <summary>
/// Builds BACnetLogStatus bit flags for log-status records.
/// Flags are independent and may be combined in a single record per ASHRAE 135-2020.
/// </summary>
public static class TrendLogStatusComposer
{
    public static BacnetLogStatus Compose(
        DateTime deviceNow,
        bool enable,
        BacnetDateTime startTime,
        BacnetDateTime stopTime,
        bool includeBufferPurged = false,
        bool includeLogInterrupted = false,
        bool loggingCeasedBecauseBufferFull = false)
    {
        BacnetLogStatus flags = 0;

        if (includeBufferPurged)
            flags |= BacnetLogStatus.BufferPurged;

        if (includeLogInterrupted)
            flags |= BacnetLogStatus.LogInterrupted;

        if (ShouldSetLogDisabled(enable, startTime, stopTime, deviceNow, loggingCeasedBecauseBufferFull))
            flags |= BacnetLogStatus.LogDisabled;

        return flags;
    }

    public static bool ShouldSetLogDisabled(
        bool enable,
        BacnetDateTime startTime,
        BacnetDateTime stopTime,
        DateTime deviceNow,
        bool loggingCeasedBecauseBufferFull = false)
    {
        if (loggingCeasedBecauseBufferFull)
            return true;

        if (!enable)
            return true;

        if (TrendLogGatingEvaluator.IsStartStopMisconfigured(startTime, stopTime))
            return true;

        if (!startTime.IsUnspecified && deviceNow < ToLocalDateTime(startTime))
            return true;

        if (!stopTime.IsUnspecified && deviceNow >= ToLocalDateTime(stopTime))
            return true;

        return false;
    }

    private static DateTime ToLocalDateTime(BacnetDateTime dateTime)
    {
        if (dateTime.IsUnspecified)
            return DateTime.MinValue;

        var date = dateTime.Date;
        var time = dateTime.Time;
        int year = date.Year == 0xFFFF ? 1900 + date.YearOffset : date.YearOffset + 1900;
        int month = date.Month == BacnetDate.Unspecified ? 1 : date.Month;
        int day = date.Day == BacnetDate.Unspecified ? 1 : date.Day;
        if (month is < 1 or > 12 || day is < 1 or > 31)
            return DateTime.MinValue;

        int hour = time.Hour == 255 ? 0 : time.Hour;
        int minute = time.Minute == 255 ? 0 : time.Minute;
        int second = time.Second == 255 ? 0 : time.Second;
        return new DateTime(year, month, day, hour, minute, second, DateTimeKind.Unspecified);
    }
}
