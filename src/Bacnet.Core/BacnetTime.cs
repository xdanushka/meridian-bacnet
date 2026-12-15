using System;

namespace Bacnet.Core;

/// <summary>
/// Represents a BACnet Time (ASHRAE 135-2020 Clause 20.2.13).
/// Encoded as 4 octets: Hour, Minute, Second, Hundredths.
/// Allows unspecified (wildcard) fields (255) for scheduling patterns.
/// </summary>
public readonly struct BacnetTime : IEquatable<BacnetTime>
{
    /// <summary>Value used by BACnet to indicate an unspecified or wildcard field.</summary>
    public const byte Unspecified = 255;

    /// <summary>Hour (0–23), or 255.</summary>
    public byte Hour { get; }

    /// <summary>Minute (0–59), or 255.</summary>
    public byte Minute { get; }

    /// <summary>Second (0–59), or 255.</summary>
    public byte Second { get; }

    /// <summary>Hundredths of a second (0–99), or 255.</summary>
    public byte Hundredths { get; }

    /// <summary>
    /// Gets a value indicating whether this time represents a fully unspecified/null value.
    /// </summary>
    public bool IsUnspecified => Hour == Unspecified && Minute == Unspecified && Second == Unspecified && Hundredths == Unspecified;

    /// <summary>
    /// Gets a value indicating whether no field is a wildcard.
    /// </summary>
    public bool IsFullySpecified => Hour != Unspecified && Minute != Unspecified && Second != Unspecified && Hundredths != Unspecified;

    /// <summary>Initializes a BACnet time from its four wire octets.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a field is outside its valid range.</exception>
    public BacnetTime(byte hour, byte minute, byte second, byte hundredths)
    {
        if (hour > 23 && hour != Unspecified) throw new ArgumentOutOfRangeException(nameof(hour));
        if (minute > 59 && minute != Unspecified) throw new ArgumentOutOfRangeException(nameof(minute));
        if (second > 59 && second != Unspecified) throw new ArgumentOutOfRangeException(nameof(second));
        if (hundredths > 99 && hundredths != Unspecified) throw new ArgumentOutOfRangeException(nameof(hundredths));

        Hour = hour;
        Minute = minute;
        Second = second;
        Hundredths = hundredths;
    }

    /// <summary>
    /// Converts a time of day to a fully specified BACnet time.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="timeSpan"/> is negative or 24 hours or more.</exception>
    public static BacnetTime FromTimeSpan(TimeSpan timeSpan)
    {
        if (timeSpan < TimeSpan.Zero || timeSpan >= TimeSpan.FromDays(1))
            throw new ArgumentOutOfRangeException(nameof(timeSpan), "Time of day must be in the range 00:00 to 23:59:59.99.");

        return new BacnetTime(
            (byte)timeSpan.Hours, 
            (byte)timeSpan.Minutes, 
            (byte)timeSpan.Seconds, 
            (byte)(timeSpan.Milliseconds / 10)
        );
    }

    /// <inheritdoc/>
    public bool Equals(BacnetTime other)
    {
        return Hour == other.Hour && 
               Minute == other.Minute && 
               Second == other.Second && 
               Hundredths == other.Hundredths;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is BacnetTime other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Hour, Minute, Second, Hundredths);

    /// <summary>Determines if two times are equal.</summary>
    public static bool operator ==(BacnetTime left, BacnetTime right) => left.Equals(right);

    /// <summary>Determines if two times are not equal.</summary>
    public static bool operator !=(BacnetTime left, BacnetTime right) => !left.Equals(right);

    /// <inheritdoc/>
    public override string ToString()
    {
        string h = Hour == Unspecified ? "**" : Hour.ToString("D2");
        string m = Minute == Unspecified ? "**" : Minute.ToString("D2");
        string s = Second == Unspecified ? "**" : Second.ToString("D2");
        string hs = Hundredths == Unspecified ? "**" : Hundredths.ToString("D2");
        return $"{h}:{m}:{s}.{hs}";
    }
}
