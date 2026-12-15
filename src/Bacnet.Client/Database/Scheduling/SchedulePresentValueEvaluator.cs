using System;
using System.Collections.Generic;
using System.Linq;
using Bacnet.Core;

namespace Bacnet.Client.Database.Scheduling;

/// <summary>
/// Resolves calendar references for schedule exception evaluation.
/// </summary>
public delegate BacnetCalendarEntry[]? ScheduleCalendarResolver(BacnetObjectId calendarObjectId);

/// <summary>
/// Computes Present_Value for BACnet Schedule objects per ASHRAE 135-2020 Clause 12.24.
/// Priority: active exceptions (EventPriority, then array index, NULL cascade) → weekly → default.
/// </summary>
public static class SchedulePresentValueEvaluator
{
    public static BacnetValue Evaluate(
        DateTime deviceNow,
        BacnetDateRange effectivePeriod,
        BacnetDailySchedule[]? weeklySchedule,
        BacnetSpecialEvent[]? exceptionSchedule,
        BacnetValue scheduleDefault,
        ScheduleCalendarResolver? calendarResolver)
    {
        var currentDate = BacnetDate.FromDateTime(deviceNow);
        var currentTime = BacnetTime.FromTimeSpan(deviceNow.TimeOfDay);

        if (!ScheduleCalendarMatcher.IsDateInEffectivePeriod(currentDate, effectivePeriod))
            return scheduleDefault;

        var exceptionValue = TryEvaluateExceptions(
            currentDate,
            currentTime,
            exceptionSchedule,
            calendarResolver);

        if (exceptionValue.HasValue)
            return exceptionValue.Value;

        if (TryEvaluateWeekly(currentDate, currentTime, weeklySchedule, out var weeklyValue))
            return weeklyValue;

        return scheduleDefault;
    }

    public static DateTime? ComputeNextTransitionUtc(
        DateTime deviceNow,
        BacnetDateRange effectivePeriod,
        BacnetDailySchedule[]? weeklySchedule,
        BacnetSpecialEvent[]? exceptionSchedule,
        ScheduleCalendarResolver? calendarResolver)
    {
        var candidates = new List<DateTime>();

        for (int dayOffset = 0; dayOffset <= 1; dayOffset++)
        {
            var day = deviceNow.Date.AddDays(dayOffset);
            var date = BacnetDate.FromDateTime(day);

            if (!ScheduleCalendarMatcher.IsDateInEffectivePeriod(date, effectivePeriod))
                continue;

            if (weeklySchedule != null && weeklySchedule.Length == 7)
            {
                int dayIdx = DayOfWeekToIndex(date.DayOfWeek);
                foreach (var tv in weeklySchedule[dayIdx].DaySchedule)
                {
                    AddTransitionCandidate(candidates, day, tv.Time, deviceNow);
                }
            }

            if (exceptionSchedule != null)
            {
                for (int i = 0; i < exceptionSchedule.Length; i++)
                {
                    var ev = exceptionSchedule[i];
                    if (!IsSpecialEventActive(date, ev, calendarResolver))
                        continue;

                    foreach (var tv in ev.TimeValues)
                    {
                        AddTransitionCandidate(candidates, day, tv.Time, deviceNow);
                    }
                }
            }

            if (dayOffset == 0)
            {
                var midnight = day.AddDays(1);
                if (midnight > deviceNow)
                    candidates.Add(midnight);
            }
        }

        if (candidates.Count == 0)
            return null;

        var nextLocal = candidates.Min();
        return DateTime.SpecifyKind(nextLocal, DateTimeKind.Unspecified);
    }

    private static BacnetValue? TryEvaluateExceptions(
        BacnetDate currentDate,
        BacnetTime currentTime,
        BacnetSpecialEvent[]? exceptionSchedule,
        ScheduleCalendarResolver? calendarResolver)
    {
        if (exceptionSchedule == null || exceptionSchedule.Length == 0)
            return null;

        var activeEvents = new List<(int Index, BacnetSpecialEvent Event)>();
        for (int i = 0; i < exceptionSchedule.Length; i++)
        {
            if (IsSpecialEventActive(currentDate, exceptionSchedule[i], calendarResolver))
                activeEvents.Add((i, exceptionSchedule[i]));
        }

        if (activeEvents.Count == 0)
            return null;

        foreach (var (_, ev) in activeEvents.OrderBy(x => x.Event.Priority).ThenBy(x => x.Index))
        {
            var value = ResolveTimeValue(ev.TimeValues, currentTime);
            if (value.HasValue && value.Value.Tag != BacnetApplicationTags.Null)
                return value;
        }

        return null;
    }

    private static bool TryEvaluateWeekly(
        BacnetDate currentDate,
        BacnetTime currentTime,
        BacnetDailySchedule[]? weeklySchedule,
        out BacnetValue value)
    {
        value = default;
        if (weeklySchedule == null || weeklySchedule.Length != 7)
            return false;

        int dayIdx = DayOfWeekToIndex(currentDate.DayOfWeek);
        var resolved = ResolveTimeValue(weeklySchedule[dayIdx].DaySchedule, currentTime);
        if (!resolved.HasValue)
            return false;

        // Return the matched slot as-is, including explicit NULL (relinquish/reset).
        value = resolved.Value;
        return true;
    }

    private static BacnetValue? ResolveTimeValue(IReadOnlyList<BacnetTimeValue> timeValues, BacnetTime currentTime)
    {
        if (timeValues == null || timeValues.Count == 0)
            return null;

        BacnetTimeValue? best = null;
        int bestSeconds = -1;

        foreach (var tv in timeValues)
        {
            if (!IsTimeLessOrEqual(tv.Time, currentTime))
                continue;

            int seconds = TimeToSeconds(tv.Time);
            if (seconds >= bestSeconds)
            {
                bestSeconds = seconds;
                best = tv;
            }
        }

        return best?.Value;
    }

    private static bool IsSpecialEventActive(
        BacnetDate date,
        BacnetSpecialEvent ev,
        ScheduleCalendarResolver? calendarResolver)
    {
        if (ev.CalendarEntry.HasValue)
            return ScheduleCalendarMatcher.IsCalendarEntryMatch(date, ev.CalendarEntry.Value);

        if (ev.CalendarReference.HasValue && calendarResolver != null)
        {
            var entries = calendarResolver(ev.CalendarReference.Value);
            if (entries == null)
                return false;
            return entries.Any(ce => ScheduleCalendarMatcher.IsCalendarEntryMatch(date, ce));
        }

        return false;
    }

    private static int DayOfWeekToIndex(byte dayOfWeek) =>
        dayOfWeek == 0 ? 6 : (int)dayOfWeek - 1;

    private static void AddTransitionCandidate(List<DateTime> candidates, DateTime day, BacnetTime time, DateTime now)
    {
        int hour = time.Hour == 255 ? 0 : time.Hour;
        int minute = time.Minute == 255 ? 0 : time.Minute;
        int second = time.Second == 255 ? 0 : time.Second;
        var candidate = day.AddHours(hour).AddMinutes(minute).AddSeconds(second);
        if (candidate > now)
            candidates.Add(candidate);
    }

    private static bool IsTimeLessOrEqual(BacnetTime t1, BacnetTime t2)
    {
        return TimeToSeconds(t1) <= TimeToSeconds(t2);
    }

    private static int TimeToSeconds(BacnetTime time)
    {
        int h = time.Hour == 255 ? 0 : time.Hour;
        int m = time.Minute == 255 ? 0 : time.Minute;
        int s = time.Second == 255 ? 0 : time.Second;
        return h * 3600 + m * 60 + s;
    }
}
