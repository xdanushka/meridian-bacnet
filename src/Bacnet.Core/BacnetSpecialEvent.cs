using System;
using System.Collections.Generic;
using System.Linq;

namespace Bacnet.Core;

/// <summary>
/// Represents a BACnet Special Event.
/// Defined as a sequence containing a period (CHOICE), a list of time-value pairs, and a priority.
/// Used in Property 38 (Exception_Schedule).
/// </summary>
public readonly struct BacnetSpecialEvent : IEquatable<BacnetSpecialEvent>
{
    /// <summary>
    /// [0] The calendar entry for the event.
    /// </summary>
    public BacnetCalendarEntry? CalendarEntry { get; }

    /// <summary>
    /// [1] The reference to a calendar object.
    /// </summary>
    public BacnetObjectId? CalendarReference { get; }

    /// <summary>
    /// [2] The list of time-value pairs scheduled for this event.
    /// </summary>
    public IReadOnlyList<BacnetTimeValue> TimeValues { get; }

    /// <summary>
    /// [3] The priority of the event (1..16).
    /// </summary>
    public uint Priority { get; }

    public BacnetSpecialEvent(
        BacnetCalendarEntry? calendarEntry,
        BacnetObjectId? calendarReference,
        IEnumerable<BacnetTimeValue> timeValues,
        uint priority)
    {
        CalendarEntry = calendarEntry;
        CalendarReference = calendarReference;
        TimeValues = timeValues?.ToList() ?? new List<BacnetTimeValue>();
        Priority = priority;
    }

    /// <inheritdoc/>
    public bool Equals(BacnetSpecialEvent other)
    {
        return Nullable.Equals(CalendarEntry, other.CalendarEntry) &&
               Nullable.Equals(CalendarReference, other.CalendarReference) &&
               Priority == other.Priority &&
               TimeValues.SequenceEqual(other.TimeValues);
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is BacnetSpecialEvent other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(CalendarEntry);
        hash.Add(CalendarReference);
        hash.Add(Priority);
        foreach (var item in TimeValues) hash.Add(item);
        return hash.ToHashCode();
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        string period = CalendarEntry?.ToString() ?? CalendarReference?.ToString() ?? "Unknown Period";
        string values = TimeValues.Count == 0 ? "[Empty]" : string.Join(", ", TimeValues.Select(v => v.ToString()));
        return $"{period}: {values} (Priority {Priority})";
    }

    /// <summary>Determines if two events are equal.</summary>
    public static bool operator ==(BacnetSpecialEvent left, BacnetSpecialEvent right) => left.Equals(right);

    /// <summary>Determines if two events are not equal.</summary>
    public static bool operator !=(BacnetSpecialEvent left, BacnetSpecialEvent right) => !left.Equals(right);
}
