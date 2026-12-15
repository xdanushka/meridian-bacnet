using System;
using System.Collections.Generic;
using System.Linq;
using Bacnet.Client.Exceptions;
using Bacnet.Core;

namespace Bacnet.Client.Database.Scheduling;

/// <summary>
/// Validation helpers for Schedule object property writes.
/// </summary>
public static class ScheduleValidation
{
    public static void ValidateTimeValueList(IReadOnlyList<BacnetTimeValue> timeValues)
    {
        if (timeValues == null || timeValues.Count == 0)
            return;

        var seen = new HashSet<int>();
        foreach (var tv in timeValues)
        {
            int key = TimeKey(tv.Time);
            if (!seen.Add(key))
            {
                throw new BacnetPropertyWriteException(
                    BacnetErrorClass.Property,
                    BacnetErrorCode.DuplicateEntry,
                    "Duplicate time-of-day entry.");
            }
        }
    }

    public static void ValidateWeeklySchedule(BacnetDailySchedule[] weekly)
    {
        if (weekly == null)
            return;

        foreach (var day in weekly)
        {
            ValidateTimeValueList(day.DaySchedule);
        }
    }

    public static void ValidateExceptionSchedule(BacnetSpecialEvent[] events)
    {
        if (events == null)
            return;

        foreach (var ev in events)
        {
            ValidateTimeValueList(ev.TimeValues);
        }
    }

    public static bool HasAnyScheduleConfigured(BacnetDailySchedule[]? weekly, BacnetSpecialEvent[]? exceptions)
    {
        if (exceptions != null && exceptions.Length > 0)
            return true;

        if (weekly == null)
            return false;

        return weekly.Any(day => day.DaySchedule.Count > 0);
    }

    public static bool AreValueTagsCompatible(BacnetApplicationTags referenceTag, BacnetApplicationTags candidateTag)
    {
        if (candidateTag == BacnetApplicationTags.Null)
            return true;
        return referenceTag == candidateTag;
    }

    public static BacnetApplicationTags? InferScheduleValueTag(
        BacnetDailySchedule[]? weekly,
        BacnetSpecialEvent[]? exceptions,
        BacnetValue scheduleDefault)
    {
        foreach (var day in weekly ?? Array.Empty<BacnetDailySchedule>())
        {
            foreach (var tv in day.DaySchedule)
            {
                if (tv.Value.Tag != BacnetApplicationTags.Null)
                    return tv.Value.Tag;
            }
        }

        foreach (var ev in exceptions ?? Array.Empty<BacnetSpecialEvent>())
        {
            foreach (var tv in ev.TimeValues)
            {
                if (tv.Value.Tag != BacnetApplicationTags.Null)
                    return tv.Value.Tag;
            }
        }

        if (scheduleDefault.Tag != BacnetApplicationTags.Null)
            return scheduleDefault.Tag;

        return null;
    }

    public static void ValidateScheduleValueTag(BacnetApplicationTags expectedTag, BacnetValue value)
    {
        if (value.Tag == BacnetApplicationTags.Null)
            return;

        if (!AreValueTagsCompatible(expectedTag, value.Tag))
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.DatatypeNotSupported,
                $"Value datatype {value.Tag} is not supported for this schedule.");
        }
    }

    private static int TimeKey(BacnetTime time)
    {
        int h = time.Hour == 255 ? 0 : time.Hour;
        int m = time.Minute == 255 ? 0 : time.Minute;
        int s = time.Second == 255 ? 0 : time.Second;
        return h * 3600 + m * 60 + s;
    }
}
