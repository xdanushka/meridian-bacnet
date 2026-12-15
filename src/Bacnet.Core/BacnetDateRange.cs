using System;

namespace Bacnet.Core;

/// <summary>
/// Represents a BACnet Date Range.
/// Commonly used in BACnet Calendar and Schedule objects to define active periods.
/// </summary>
public readonly struct BacnetDateRange : IEquatable<BacnetDateRange>
{
    /// <summary>
    /// The start date of the range.
    /// </summary>
    public BacnetDate StartDate { get; }

    /// <summary>
    /// The end date of the range.
    /// </summary>
    public BacnetDate EndDate { get; }

    /// <summary>
    /// Initializes a new BACnet Date Range structure.
    /// </summary>
    /// <param name="startDate">The starting date.</param>
    /// <param name="endDate">The ending date.</param>
    public BacnetDateRange(BacnetDate startDate, BacnetDate endDate)
    {
        StartDate = startDate;
        EndDate = endDate;
    }

    /// <summary>
    /// Equality comparison.
    /// </summary>
    public bool Equals(BacnetDateRange other)
    {
        return StartDate.Equals(other.StartDate) && EndDate.Equals(other.EndDate);
    }

    public override bool Equals(object? obj) => obj is BacnetDateRange other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(StartDate, EndDate);

    public override string ToString()
    {
        string FormatDate(BacnetDate d)
        {
            if (d.IsUnspecified) return "Unspecified";
            string y = d.Year == 0xFFFF ? "*" : d.Year.ToString();
            string m = d.Month == 255 ? "*" : d.Month.ToString();
            string day = d.Day == 255 ? "*" : (d.Day == 32 ? "Last Day" : d.Day.ToString());
            return $"{y}-{m}-{day}";
        }
        return $"[Start: {FormatDate(StartDate)}, End: {FormatDate(EndDate)}]";
    }

    public static bool operator ==(BacnetDateRange left, BacnetDateRange right) => left.Equals(right);
    public static bool operator !=(BacnetDateRange left, BacnetDateRange right) => !left.Equals(right);
}
