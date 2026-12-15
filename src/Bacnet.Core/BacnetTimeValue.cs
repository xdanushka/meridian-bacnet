using System;

namespace Bacnet.Core;

/// <summary>
/// Represents a BACnet Time Value Sequence.
/// Often used in Daily Schedules to define a value that takes effect at a specific time.
/// </summary>
public readonly struct BacnetTimeValue : IEquatable<BacnetTimeValue>
{
    /// <summary>
    /// The time at which the value takes effect.
    /// </summary>
    public BacnetTime Time { get; }

    /// <summary>
    /// The value at that time. The standard specifies this should be a primitive datatype.
    /// </summary>
    public BacnetValue Value { get; }

    /// <summary>
    /// Initializes a new BACnet Time Value pair.
    /// </summary>
    public BacnetTimeValue(BacnetTime time, BacnetValue value)
    {
        Time = time;
        Value = value;
    }

    /// <summary>
    /// Equality comparison.
    /// </summary>
    public bool Equals(BacnetTimeValue other)
    {
        return Time.Equals(other.Time) && Value.Equals(other.Value);
    }

    public override bool Equals(object? obj) => obj is BacnetTimeValue other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Time, Value);

    public override string ToString() => $"[{Time.Hour}:{Time.Minute}:{Time.Second}] = {Value.RawValue}";

    public static bool operator ==(BacnetTimeValue left, BacnetTimeValue right) => left.Equals(right);
    public static bool operator !=(BacnetTimeValue left, BacnetTimeValue right) => !left.Equals(right);
}
