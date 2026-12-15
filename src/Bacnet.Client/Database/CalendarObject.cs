using System;
using System.Linq;
using Bacnet.Core;
using Bacnet.Core.Enums;
using Bacnet.Client.Database.Properties;

namespace Bacnet.Client.Database;

/// <summary>
/// Implements the standard BACnet Calendar Object (Clause 12.6).
/// </summary>
public class CalendarObject : BacnetObjectBase
{
    private readonly BacnetObjectDatabase _database;

    public CalendarObject(BacnetObjectId objectId, BacnetObjectDatabase database)
        : base(objectId)
    {
        _database = database;

        // Register standard Calendar properties
        AddProperty(new CalendarPresentValueProperty(this));
        AddProperty(new DateListProperty(this));
        AddProperty(new StatusFlagsProperty(this));
        AddProperty(new ReliabilityProperty(this));
        AddProperty(new OutOfServiceProperty(this));
    }

    public bool EvaluatePresentValue()
    {
        var outOfServiceProp = GetProperty<OutOfServiceProperty>();
        if (outOfServiceProp != null && outOfServiceProp.Value)
        {
            // When Out_Of_Service is TRUE, Present_Value can be written/overridden.
            // We'll return whatever is currently set, or default to false.
            var presVal = GetProperty(BacnetPropertyIdentifier.PresentValue);
            return presVal?.GetValue().RawValue is bool b && b;
        }

        // The device's local date and time
        var devObj = _database.GetAllObjects().OfType<DeviceObject>().FirstOrDefault();
        DateTime dt = devObj != null ? devObj.GetCurrentDeviceDateTime() : DateTime.Now;

        byte year = (byte)(dt.Year - 1900);
        byte month = (byte)dt.Month;
        byte day = (byte)dt.Day;
        byte dayOfWeek = (byte)dt.DayOfWeek;
        if (dayOfWeek == 0) dayOfWeek = 7; // Sunday is 7 in BACnet
        var currentDate = new BacnetDate(year, month, day, dayOfWeek);

        var dateList = GetProperty<DateListProperty>().Value;
        if (dateList == null || dateList.Length == 0) return false;

        return dateList.Any(ce => IsCalendarEntryMatch(currentDate, ce));
    }

    private bool IsCalendarEntryMatch(BacnetDate date, BacnetCalendarEntry ce)
    {
        return ce.Choice switch
        {
            BacnetCalendarEntryChoice.Date => IsDateMatch(date, ce.Date),
            BacnetCalendarEntryChoice.DateRange => IsDateInRange(date, ce.DateRange.StartDate, ce.DateRange.EndDate),
            BacnetCalendarEntryChoice.WeekNDay => IsWeekNDayMatch(date, ce.WeekNDay),
            _ => false
        };
    }

    private bool IsDateMatch(BacnetDate date, BacnetDate pattern)
    {
        if (pattern.YearOffset != 255 && date.YearOffset != pattern.YearOffset) return false;
        if (pattern.Month != 255 && date.Month != pattern.Month) return false;
        if (pattern.Day != 255 && date.Day != pattern.Day) return false;
        if (pattern.DayOfWeek != 255 && date.DayOfWeek != pattern.DayOfWeek) return false;
        return true;
    }

    private bool IsDateInRange(BacnetDate date, BacnetDate start, BacnetDate end)
    {
        bool afterStart = true;
        if (start.YearOffset != 255 && date.YearOffset < start.YearOffset) afterStart = false;
        else if (start.YearOffset != 255 && date.YearOffset == start.YearOffset)
        {
            if (start.Month != 255 && date.Month < start.Month) afterStart = false;
            else if (start.Month != 255 && date.Month == start.Month)
            {
                if (start.Day != 255 && date.Day < start.Day) afterStart = false;
            }
        }

        bool beforeEnd = true;
        if (end.YearOffset != 255 && date.YearOffset > end.YearOffset) beforeEnd = false;
        else if (end.YearOffset != 255 && date.YearOffset == end.YearOffset)
        {
            if (end.Month != 255 && date.Month > end.Month) beforeEnd = false;
            else if (end.Month != 255 && date.Month == end.Month)
            {
                if (end.Day != 255 && date.Day > end.Day) beforeEnd = false;
            }
        }

        return afterStart && beforeEnd;
    }

    private bool IsWeekNDayMatch(BacnetDate date, BacnetWeekNDay pattern)
    {
        if (pattern.Month != BacnetMonth.Any)
        {
            if (pattern.Month == BacnetMonth.OddMonths && (date.Month % 2 == 0)) return false;
            if (pattern.Month == BacnetMonth.EvenMonths && (date.Month % 2 != 0)) return false;
            if (pattern.Month <= BacnetMonth.December && (byte)pattern.Month != date.Month) return false;
        }

        if (pattern.DayOfWeek != BacnetDayOfWeek.Any && (byte)pattern.DayOfWeek != date.DayOfWeek) return false;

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
}
