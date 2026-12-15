using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.TrendLogging;

/// <summary>
/// Evaluates Enable / Start_Time / Stop_Time gating per ASHRAE 135-2020 Trend Log Enable property.
/// </summary>
public static class TrendLogGatingEvaluator
{
    public static bool IsStartStopMisconfigured(BacnetDateTime startTime, BacnetDateTime stopTime)
    {
        if (startTime.IsUnspecified || stopTime.IsUnspecified)
            return false;

        return ToUtcComparable(startTime) > ToUtcComparable(stopTime);
    }

    public static bool IsLoggingWindowOpen(
        bool enable,
        BacnetDateTime startTime,
        BacnetDateTime stopTime,
        DateTime deviceNow)
    {
        if (!enable)
            return false;

        if (IsStartStopMisconfigured(startTime, stopTime))
            return false;

        if (!startTime.IsUnspecified && deviceNow < ToLocalDateTime(startTime))
            return false;

        if (!stopTime.IsUnspecified && deviceNow >= ToLocalDateTime(stopTime))
            return false;

        return true;
    }

    public static BacnetLogStatus BuildLogDisabledStatus(
        bool enable,
        BacnetDateTime startTime,
        BacnetDateTime stopTime,
        DateTime deviceNow,
        bool bufferFullWithStopWhenFull)
    {
        var flags = BacnetLogStatus.LogDisabled;
        if (bufferFullWithStopWhenFull)
            return flags;

        if (!enable || IsStartStopMisconfigured(startTime, stopTime))
            return flags;

        if (!startTime.IsUnspecified && deviceNow < ToLocalDateTime(startTime))
            return flags;

        if (!stopTime.IsUnspecified && deviceNow >= ToLocalDateTime(stopTime))
            return flags;

        return 0;
    }

    public static bool IsLogDisabledActive(BacnetLogStatus status) =>
        (status & BacnetLogStatus.LogDisabled) != 0;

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

    private static DateTime ToUtcComparable(BacnetDateTime dateTime) =>
        DateTime.SpecifyKind(ToLocalDateTime(dateTime), DateTimeKind.Utc);
}
