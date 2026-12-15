using System;
using System.Runtime.InteropServices;

namespace Bacnet.Core;

/// <summary>
/// Specifies the active choice for a BACnetCalendarEntry.
/// </summary>
public enum BacnetCalendarEntryChoice : byte
{
    Date = 0,
    DateRange = 1,
    WeekNDay = 2
}

/// <summary>
/// Represents a BACnet Calendar Entry CHOICE.
/// Mapped natively as a memory-optimized C-style union structure using Explicit Layout.
/// </summary>
[StructLayout(LayoutKind.Explicit)]
public readonly struct BacnetCalendarEntry : IEquatable<BacnetCalendarEntry>
{
    [FieldOffset(0)]
    public readonly BacnetCalendarEntryChoice Choice;

    // Overlapping payloads starting at offset 4 to avoid unaligned access faults
    [FieldOffset(4)]
    private readonly BacnetDate _date;

    [FieldOffset(4)]
    private readonly BacnetDateRange _dateRange;

    [FieldOffset(4)]
    private readonly BacnetWeekNDay _weekNDay;

    public BacnetDate Date => Choice == BacnetCalendarEntryChoice.Date ? _date : throw new InvalidOperationException("Choice is not Date.");
    public BacnetDateRange DateRange => Choice == BacnetCalendarEntryChoice.DateRange ? _dateRange : throw new InvalidOperationException("Choice is not DateRange.");
    public BacnetWeekNDay WeekNDay => Choice == BacnetCalendarEntryChoice.WeekNDay ? _weekNDay : throw new InvalidOperationException("Choice is not WeekNDay.");

    public BacnetCalendarEntry(BacnetDate date) : this()
    {
        Choice = BacnetCalendarEntryChoice.Date;
        _date = date;
    }

    public BacnetCalendarEntry(BacnetDateRange dateRange) : this()
    {
        Choice = BacnetCalendarEntryChoice.DateRange;
        _dateRange = dateRange;
    }

    public BacnetCalendarEntry(BacnetWeekNDay weekNDay) : this()
    {
        Choice = BacnetCalendarEntryChoice.WeekNDay;
        _weekNDay = weekNDay;
    }

    public bool Equals(BacnetCalendarEntry other)
    {
        if (Choice != other.Choice) return false;

        return Choice switch
        {
            BacnetCalendarEntryChoice.Date => _date.Equals(other._date),
            BacnetCalendarEntryChoice.DateRange => _dateRange.Equals(other._dateRange),
            BacnetCalendarEntryChoice.WeekNDay => _weekNDay.Equals(other._weekNDay),
            _ => false
        };
    }

    public override bool Equals(object? obj) => obj is BacnetCalendarEntry other && Equals(other);

    public override int GetHashCode()
    {
        return Choice switch
        {
            BacnetCalendarEntryChoice.Date => HashCode.Combine(Choice, _date),
            BacnetCalendarEntryChoice.DateRange => HashCode.Combine(Choice, _dateRange),
            BacnetCalendarEntryChoice.WeekNDay => HashCode.Combine(Choice, _weekNDay),
            _ => Choice.GetHashCode()
        };
    }

    public override string ToString()
    {
        return Choice switch
        {
            BacnetCalendarEntryChoice.Date => _date.ToString(),
            BacnetCalendarEntryChoice.DateRange => _dateRange.ToString(),
            BacnetCalendarEntryChoice.WeekNDay => _weekNDay.ToString(),
            _ => "[Unknown]"
        };
    }

    public static bool operator ==(BacnetCalendarEntry left, BacnetCalendarEntry right) => left.Equals(right);
    public static bool operator !=(BacnetCalendarEntry left, BacnetCalendarEntry right) => !left.Equals(right);
}
