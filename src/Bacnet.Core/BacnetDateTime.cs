using System;

namespace Bacnet.Core;

/// <summary>
/// Represents a BACnet DateTime, encoded as a Date followed by a Time.
/// Matches the ASN.1 SEQUENCE definition in the standard.
/// </summary>
public readonly struct BacnetDateTime : IEquatable<BacnetDateTime>
{
    /// <summary>
    /// The BACnet Date portion.
    /// </summary>
    public BacnetDate Date { get; }

    /// <summary>
    /// The BACnet Time portion.
    /// </summary>
    public BacnetTime Time { get; }

    /// <summary>
    /// Initializes a new BACnet DateTime structure.
    /// </summary>
    public BacnetDateTime(BacnetDate date, BacnetTime time)
    {
        Date = date;
        Time = time;
    }

    /// <summary>
    /// Gets a value indicating whether this datetime represents a fully unspecified/null value.
    /// </summary>
    public bool IsUnspecified => Date.IsUnspecified && Time.IsUnspecified;

    /// <summary>
    /// Converts the BACnet DateTime into a human-readable string.
    /// </summary>
    public override string ToString()
    {
        if (IsUnspecified) return "null";
        return $"{Date} {Time}";
    }

    /// <summary>
    /// Converts a standard .NET DateTime into a BACnetDateTime.
    /// Note: This bypasses the wildcard capabilities since standard DateTimes represent fixed instants.
    /// </summary>
    public static BacnetDateTime FromDateTime(DateTime dateTime)
    {
        return new BacnetDateTime(BacnetDate.FromDateTime(dateTime), BacnetTime.FromTimeSpan(dateTime.TimeOfDay));
    }

    /// <summary>
    /// Converts a BACnet DateTime that names a single instant to a .NET DateTime.
    /// Returns false when the year, month, day, hour, minute or second is a wildcard
    /// or a pattern value (odd/even months, last/odd/even days), or when the date does not exist.
    /// An unspecified hundredths field is treated as 0. The day of week is not checked.
    /// </summary>
    public bool TryToDateTime(out DateTime dateTime)
    {
        dateTime = default;
        if (!Date.IsSpecificDate ||
            Time.Hour == BacnetTime.Unspecified ||
            Time.Minute == BacnetTime.Unspecified ||
            Time.Second == BacnetTime.Unspecified)
            return false;

        int hundredths = Time.Hundredths == BacnetTime.Unspecified ? 0 : Time.Hundredths;

        try
        {
            dateTime = new DateTime(
                Date.YearOffset + 1900,
                Date.Month,
                Date.Day,
                Time.Hour,
                Time.Minute,
                Time.Second,
                hundredths * 10);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    /// <summary>
    /// Equality comparison.
    /// </summary>
    public bool Equals(BacnetDateTime other)
    {
        return Date.Equals(other.Date) && Time.Equals(other.Time);
    }

    public override bool Equals(object? obj) => obj is BacnetDateTime other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Date, Time);

    public static bool operator ==(BacnetDateTime left, BacnetDateTime right) => left.Equals(right);
    public static bool operator !=(BacnetDateTime left, BacnetDateTime right) => !left.Equals(right);
}
