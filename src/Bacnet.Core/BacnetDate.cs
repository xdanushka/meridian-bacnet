using System;

namespace Bacnet.Core;

/// <summary>
/// Represents a BACnet Date (ASHRAE 135-2020 Clause 20.2.12).
/// Encoded as 4 octets: Year, Month, Day, Day of Week.
/// This allows for wildcard fields (255) to represent patterns like "Any Monday".
/// </summary>
public readonly struct BacnetDate : IEquatable<BacnetDate>
{
    /// <summary>
    /// Value used by BACnet to indicate an unspecified or wildcard field.
    /// </summary>
    public const byte Unspecified = 255;

    /// <summary>Month value meaning "odd months".</summary>
    public const byte OddMonths = 13;

    /// <summary>Month value meaning "even months".</summary>
    public const byte EvenMonths = 14;

    /// <summary>Day value meaning "last day of month".</summary>
    public const byte LastDayOfMonth = 32;

    /// <summary>Day value meaning "odd days of month".</summary>
    public const byte OddDays = 33;

    /// <summary>Day value meaning "even days of month".</summary>
    public const byte EvenDays = 34;

    /// <summary>
    /// The year minus 1900. (e.g., 125 = 2025). 255 = Unspecified.
    /// </summary>
    public byte YearOffset { get; }

    /// <summary>
    /// Month (1-12). 13 = Odd months, 14 = Even months, 255 = Unspecified.
    /// </summary>
    public byte Month { get; }

    /// <summary>
    /// Day of month (1-31). 32 = Last day of month, 33 = Odd days, 34 = Even days, 255 = Unspecified.
    /// </summary>
    public byte Day { get; }

    /// <summary>
    /// Day of week (1-7, 1 = Monday). 255 = Unspecified.
    /// </summary>
    public byte DayOfWeek { get; }

    /// <summary>
    /// Gets a value indicating whether every field (including day of week) is unspecified.
    /// This is the BACnet "null" date, <c>FF FF FF FF</c>.
    /// </summary>
    public bool IsUnspecified =>
        YearOffset == Unspecified && Month == Unspecified && Day == Unspecified && DayOfWeek == Unspecified;

    /// <summary>
    /// Gets a value indicating whether the date names a single calendar day:
    /// year, month 1–12 and day 1–31 are all concrete values.
    /// The day of week is not considered.
    /// </summary>
    public bool IsSpecificDate =>
        YearOffset != Unspecified && Month is >= 1 and <= 12 && Day is >= 1 and <= 31;

    /// <summary>
    /// Gets the actual calculated 4-digit year, or 0xFFFF if unspecified.
    /// </summary>
    public ushort Year => YearOffset == Unspecified ? (ushort)0xFFFF : (ushort)(YearOffset + 1900);

    /// <summary>
    /// Initializes a BACnet date from its four wire octets.
    /// </summary>
    /// <param name="yearOffset">Year minus 1900, or 255.</param>
    /// <param name="month">1–14, or 255.</param>
    /// <param name="day">1–34, or 255.</param>
    /// <param name="dayOfWeek">1–7 (Monday = 1), or 255.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a field is outside its valid range.</exception>
    public BacnetDate(byte yearOffset, byte month, byte day, byte dayOfWeek)
    {
        if ((month < 1 || month > EvenMonths) && month != Unspecified) throw new ArgumentOutOfRangeException(nameof(month));
        if ((day < 1 || day > EvenDays) && day != Unspecified) throw new ArgumentOutOfRangeException(nameof(day));
        if ((dayOfWeek < 1 || dayOfWeek > 7) && dayOfWeek != Unspecified) throw new ArgumentOutOfRangeException(nameof(dayOfWeek));

        YearOffset = yearOffset;
        Month = month;
        Day = day;
        DayOfWeek = dayOfWeek;
    }

    /// <summary>
    /// Converts a .NET date to a fully specified BACnet date.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the year is outside 1900–2154.</exception>
    public static BacnetDate FromDateTime(DateTime dateTime)
    {
        if (dateTime.Year < 1900 || dateTime.Year > 1900 + 254)
            throw new ArgumentOutOfRangeException(nameof(dateTime), "BACnet dates support years 1900 to 2154.");

        return new BacnetDate(
            (byte)(dateTime.Year - 1900),
            (byte)dateTime.Month,
            (byte)dateTime.Day,
            ToBacnetDayOfWeek(dateTime.DayOfWeek));
    }

    /// <summary>
    /// Maps a .NET <see cref="System.DayOfWeek"/> (Sunday = 0) to the BACnet encoding (Monday = 1 … Sunday = 7).
    /// </summary>
    public static byte ToBacnetDayOfWeek(System.DayOfWeek dayOfWeek) =>
        dayOfWeek == System.DayOfWeek.Sunday ? (byte)7 : (byte)dayOfWeek;

    /// <inheritdoc/>
    public bool Equals(BacnetDate other)
    {
        return YearOffset == other.YearOffset && 
               Month == other.Month && 
               Day == other.Day && 
               DayOfWeek == other.DayOfWeek;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is BacnetDate other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(YearOffset, Month, Day, DayOfWeek);

    /// <summary>Determines if two dates are equal.</summary>
    public static bool operator ==(BacnetDate left, BacnetDate right) => left.Equals(right);

    /// <summary>Determines if two dates are not equal.</summary>
    public static bool operator !=(BacnetDate left, BacnetDate right) => !left.Equals(right);

    /// <summary>
    /// Formats the date as <c>yyyy-MM-dd</c> with <c>*</c> for wildcards.
    /// The day of week is appended when it is specified and the date itself is a pattern.
    /// </summary>
    public override string ToString()
    {
        string y = YearOffset == Unspecified ? "****" : Year.ToString();
        string m = Month switch
        {
            Unspecified => "**",
            OddMonths => "Odd",
            EvenMonths => "Even",
            _ => Month.ToString("D2")
        };
        string d = Day switch
        {
            Unspecified => "**",
            LastDayOfMonth => "Last",
            OddDays => "Odd",
            EvenDays => "Even",
            _ => Day.ToString("D2")
        };

        string text = $"{y}-{m}-{d}";
        if (DayOfWeek != Unspecified && !IsSpecificDate)
            text += $" ({(System.DayOfWeek)(DayOfWeek % 7)})";
        return text;
    }
}
