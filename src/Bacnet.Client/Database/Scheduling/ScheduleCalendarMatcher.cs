using Bacnet.Core;
using Bacnet.Core.Enums;

namespace Bacnet.Client.Database.Scheduling;

/// <summary>
/// Calendar entry and effective-period date matching for Schedule objects (ASHRAE 135 Clause 12.24).
/// </summary>
public static class ScheduleCalendarMatcher
{
    public static bool IsDateInEffectivePeriod(BacnetDate date, BacnetDateRange period) =>
        IsOnOrAfterStart(date, period.StartDate) && IsOnOrBeforeEnd(date, period.EndDate);

    public static bool IsCalendarEntryMatch(BacnetDate date, BacnetCalendarEntry entry) =>
        entry.Choice switch
        {
            BacnetCalendarEntryChoice.Date => IsDatePatternMatch(date, entry.Date),
            BacnetCalendarEntryChoice.DateRange => IsDateInEffectivePeriod(date, entry.DateRange),
            BacnetCalendarEntryChoice.WeekNDay => IsWeekNDayMatch(date, entry.WeekNDay),
            _ => false
        };

    public static bool IsDatePatternMatch(BacnetDate date, BacnetDate pattern)
    {
        if (pattern.YearOffset != BacnetDate.Unspecified && date.YearOffset != pattern.YearOffset)
            return false;
        if (pattern.Month != BacnetDate.Unspecified && date.Month != pattern.Month)
            return false;
        if (pattern.Day != BacnetDate.Unspecified && date.Day != pattern.Day)
            return false;
        if (pattern.DayOfWeek != BacnetDate.Unspecified && date.DayOfWeek != pattern.DayOfWeek)
            return false;
        return true;
    }

    public static bool IsWeekNDayMatch(BacnetDate date, BacnetWeekNDay pattern)
    {
        if (pattern.Month != BacnetMonth.Any)
        {
            if (pattern.Month == BacnetMonth.OddMonths && date.Month % 2 == 0)
                return false;
            if (pattern.Month == BacnetMonth.EvenMonths && date.Month % 2 != 0)
                return false;
            if (pattern.Month <= BacnetMonth.December && (byte)pattern.Month != date.Month)
                return false;
        }

        if (pattern.DayOfWeek != BacnetDayOfWeek.Any && (byte)pattern.DayOfWeek != date.DayOfWeek)
            return false;

        if (pattern.WeekOfMonth != BacnetWeekOfMonth.Any)
        {
            int day = date.Day;
            switch (pattern.WeekOfMonth)
            {
                case BacnetWeekOfMonth.Days1to7:
                    if (day < 1 || day > 7) return false;
                    break;
                case BacnetWeekOfMonth.Days8to14:
                    if (day < 8 || day > 14) return false;
                    break;
                case BacnetWeekOfMonth.Days15to21:
                    if (day < 15 || day > 21) return false;
                    break;
                case BacnetWeekOfMonth.Days22to28:
                    if (day < 22 || day > 28) return false;
                    break;
                case BacnetWeekOfMonth.Days29to31:
                    if (day < 29 || day > 31) return false;
                    break;
                case BacnetWeekOfMonth.LastWeek:
                    int daysInMonth = DateTime.DaysInMonth(date.YearOffset + 1900, date.Month);
                    if (day <= daysInMonth - 7) return false;
                    break;
            }
        }

        return true;
    }

    private static bool IsOnOrAfterStart(BacnetDate date, BacnetDate start)
    {
        if (start.YearOffset == BacnetDate.Unspecified)
            return IsOnOrAfterRecurringStart(date, start);

        if (date.YearOffset < start.YearOffset)
            return false;
        if (date.YearOffset > start.YearOffset)
            return true;

        return IsOnOrAfterMonthDay(date, start);
    }

    private static bool IsOnOrBeforeEnd(BacnetDate date, BacnetDate end)
    {
        if (end.YearOffset == BacnetDate.Unspecified)
            return IsOnOrBeforeRecurringEnd(date, end);

        if (date.YearOffset > end.YearOffset)
            return false;
        if (date.YearOffset < end.YearOffset)
            return true;

        return IsOnOrBeforeMonthDay(date, end);
    }

    private static bool IsOnOrAfterRecurringStart(BacnetDate date, BacnetDate start)
    {
        if (start.Month == BacnetDate.Unspecified && start.Day == BacnetDate.Unspecified)
            return true;
        return IsOnOrAfterMonthDay(date, start);
    }

    private static bool IsOnOrBeforeRecurringEnd(BacnetDate date, BacnetDate end)
    {
        if (end.Month == BacnetDate.Unspecified && end.Day == BacnetDate.Unspecified)
            return true;
        return IsOnOrBeforeMonthDay(date, end);
    }

    private static bool IsOnOrAfterMonthDay(BacnetDate date, BacnetDate start)
    {
        if (start.Month != BacnetDate.Unspecified)
        {
            if (date.Month < start.Month)
                return false;
            if (date.Month == start.Month && start.Day != BacnetDate.Unspecified && date.Day < start.Day)
                return false;
        }
        return true;
    }

    private static bool IsOnOrBeforeMonthDay(BacnetDate date, BacnetDate end)
    {
        if (end.Month != BacnetDate.Unspecified)
        {
            if (date.Month > end.Month)
                return false;
            if (date.Month == end.Month && end.Day != BacnetDate.Unspecified && date.Day > end.Day)
                return false;
        }
        return true;
    }
}
