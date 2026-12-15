using System;

namespace Bacnet.Core;

/// <summary>
/// Represents the formal BACnet Property Value SEQUENCE as defined in ASHRAE 135-2020.
/// Identifies a property, its typed value(s), and an optional command priority.
/// Used in write operations such as WritePropertyMultiple.
/// </summary>
public readonly struct BacnetPropertyValue : IEquatable<BacnetPropertyValue>
{
    /// <summary>
    /// [0][1] The property (and optional array index) to write to.
    /// </summary>
    public BacnetPropertyReference PropertyReference { get; }

    /// <summary>
    /// [2] The typed values to write. Supports multiple values for array writes in one request.
    /// Each element carries its own <see cref="BacnetApplicationTags"/> tag for codec encoding.
    /// </summary>
    public ReadOnlyMemory<BacnetValue> Values { get; }

    /// <summary>
    /// [3] The write priority (1..16). Only applicable when the property is commandable.
    /// When null, the property is written without a priority (direct write).
    /// </summary>
    public BacnetPriority? Priority { get; }

    /// <summary>Convenience accessor for the property identifier.</summary>
    public BacnetPropertyIdentifier PropertyIdentifier => PropertyReference.PropertyIdentifier;

    /// <summary>Convenience accessor for the optional array index.</summary>
    public uint? PropertyArrayIndex => PropertyReference.PropertyArrayIndex;

    /// <summary>
    /// Initializes a BACnet property value with a single value.
    /// </summary>
    /// <param name="propertyReference">The property to write to.</param>
    /// <param name="value">The single value to write.</param>
    /// <param name="priority">Optional priority (1..16) for commandable properties.</param>
    public BacnetPropertyValue(BacnetPropertyReference propertyReference, BacnetValue value, BacnetPriority? priority = null)
        : this(propertyReference, new[] { value }, priority) { }

    /// <summary>
    /// Initializes a BACnet property value with multiple values (e.g., for array writes).
    /// </summary>
    /// <param name="propertyReference">The property to write to.</param>
    /// <param name="values">The values to write.</param>
    /// <param name="priority">Optional priority (1..16) for commandable properties.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown if <paramref name="priority"/> is outside the range 1..16.
    /// </exception>
    public BacnetPropertyValue(BacnetPropertyReference propertyReference, BacnetValue[] values, BacnetPriority? priority = null)
    {
        if (priority.HasValue && priority.Value != BacnetPriority.None && ((byte)priority.Value < 1 || (byte)priority.Value > 16))
            throw new ArgumentOutOfRangeException(nameof(priority), "BACnet priorities must be between 1 and 16 (inclusive).");

        PropertyReference = propertyReference;
        Values = values;
        Priority = priority;
    }

    /// <inheritdoc/>
    public bool Equals(BacnetPropertyValue other)
    {
        if (!PropertyReference.Equals(other.PropertyReference) || Priority != other.Priority)
            return false;

        var a = Values.Span;
        var b = other.Values.Span;
        if (a.Length != b.Length) return false;

        for (int i = 0; i < a.Length; i++)
            if (!a[i].Equals(b[i])) return false;

        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is BacnetPropertyValue other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(PropertyReference, Priority, Values.Length);

    /// <summary>Determines if two property values are equal.</summary>
    public static bool operator ==(BacnetPropertyValue left, BacnetPropertyValue right) => left.Equals(right);

    /// <summary>Determines if two property values are not equal.</summary>
    public static bool operator !=(BacnetPropertyValue left, BacnetPropertyValue right) => !left.Equals(right);
}
