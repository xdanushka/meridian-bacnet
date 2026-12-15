using System;
using System.Collections.Generic;
using System.Linq;

namespace Bacnet.Core;

/// <summary>
/// Represents a BACnet Daily Schedule.
/// Defined as a sequence of BACnetTimeValue entries.
/// </summary>
public readonly struct BacnetDailySchedule : IEquatable<BacnetDailySchedule>
{
    /// <summary>
    /// [0] The list of time-value pairs for the day.
    /// </summary>
    public IReadOnlyList<BacnetTimeValue> DaySchedule { get; }

    public BacnetDailySchedule(IEnumerable<BacnetTimeValue> daySchedule)
    {
        DaySchedule = daySchedule?.ToList() ?? new List<BacnetTimeValue>();
    }

    /// <inheritdoc/>
    public bool Equals(BacnetDailySchedule other)
    {
        if (DaySchedule.Count != other.DaySchedule.Count) return false;
        return DaySchedule.SequenceEqual(other.DaySchedule);
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is BacnetDailySchedule other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var item in DaySchedule) hash.Add(item);
        return hash.ToHashCode();
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        if (DaySchedule.Count == 0) return "[Empty]";
        return string.Join(", ", DaySchedule.Select(v => v.ToString()));
    }

    /// <summary>Determines if two schedules are equal.</summary>
    public static bool operator ==(BacnetDailySchedule left, BacnetDailySchedule right) => left.Equals(right);

    /// <summary>Determines if two schedules are not equal.</summary>
    public static bool operator !=(BacnetDailySchedule left, BacnetDailySchedule right) => !left.Equals(right);
}
