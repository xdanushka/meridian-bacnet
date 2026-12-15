using System;
using Bacnet.Core.Enums;

namespace Bacnet.Core;

/// <summary>
/// Represents a BACnet WeekNDay value.
/// Encoded as 3 octets: month, weekOfMonth, dayOfWeek.
/// </summary>
public readonly struct BacnetWeekNDay : IEquatable<BacnetWeekNDay>
{
    public BacnetMonth Month { get; }
    public BacnetWeekOfMonth WeekOfMonth { get; }
    public BacnetDayOfWeek DayOfWeek { get; }

    public BacnetWeekNDay(BacnetMonth month, BacnetWeekOfMonth weekOfMonth, BacnetDayOfWeek dayOfWeek)
    {
        Month = month;
        WeekOfMonth = weekOfMonth;
        DayOfWeek = dayOfWeek;
    }

    public bool Equals(BacnetWeekNDay other)
    {
        return Month == other.Month && 
               WeekOfMonth == other.WeekOfMonth && 
               DayOfWeek == other.DayOfWeek;
    }

    public override bool Equals(object? obj) => obj is BacnetWeekNDay other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Month, WeekOfMonth, DayOfWeek);

    public override string ToString()
    {
        string m = Month == BacnetMonth.Any ? "Any month" : Month.ToString();
        string w = WeekOfMonth switch
        {
            BacnetWeekOfMonth.Days1to7 => "1st week",
            BacnetWeekOfMonth.Days8to14 => "2nd week",
            BacnetWeekOfMonth.Days15to21 => "3rd week",
            BacnetWeekOfMonth.Days22to28 => "4th week",
            BacnetWeekOfMonth.Days29to31 => "5th week",
            BacnetWeekOfMonth.LastWeek => "Last week",
            BacnetWeekOfMonth.Any => "Any week",
            _ => WeekOfMonth.ToString()
        };
        string d = DayOfWeek == BacnetDayOfWeek.Any ? "Any day" : DayOfWeek.ToString();

        return $"{w} {d} of {m}";
    }

    public static bool operator ==(BacnetWeekNDay left, BacnetWeekNDay right) => left.Equals(right);
    public static bool operator !=(BacnetWeekNDay left, BacnetWeekNDay right) => !left.Equals(right);
}
