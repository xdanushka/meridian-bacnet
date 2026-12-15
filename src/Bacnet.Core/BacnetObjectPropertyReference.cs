using System;

namespace Bacnet.Core;

/// <summary>
/// Identifies a specific property on a specific object on the local device.
/// Defined in ASHRAE 135-2020 as BACnetObjectPropertyReference.
/// </summary>
public readonly struct BacnetObjectPropertyReference : IEquatable<BacnetObjectPropertyReference>
{
    /// <summary>[0] The target object.</summary>
    public BacnetObjectId ObjectIdentifier { get; }

    /// <summary>[1] The property to reference.</summary>
    public BacnetPropertyIdentifier PropertyIdentifier { get; }

    /// <summary>
    /// [2] The specific array element. When null, the entire array (or whole property) is referenced.
    /// </summary>
    public uint? PropertyArrayIndex { get; }

    public BacnetObjectPropertyReference(
        BacnetObjectId objectIdentifier,
        BacnetPropertyIdentifier propertyIdentifier,
        uint? propertyArrayIndex = null)
    {
        ObjectIdentifier = objectIdentifier;
        PropertyIdentifier = propertyIdentifier;
        PropertyArrayIndex = propertyArrayIndex;
    }

    /// <inheritdoc/>
    public bool Equals(BacnetObjectPropertyReference other)
    {
        return ObjectIdentifier.Equals(other.ObjectIdentifier) &&
               PropertyIdentifier == other.PropertyIdentifier &&
               PropertyArrayIndex == other.PropertyArrayIndex;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is BacnetObjectPropertyReference other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(ObjectIdentifier, PropertyIdentifier, PropertyArrayIndex);

    /// <inheritdoc/>
    public override string ToString()
    {
        string prop = PropertyIdentifier.ToString();
        if (PropertyArrayIndex.HasValue) prop += $"[{PropertyArrayIndex}]";
        return $"{ObjectIdentifier} . {prop}";
    }

    /// <summary>Determines if two references are equal.</summary>
    public static bool operator ==(BacnetObjectPropertyReference left, BacnetObjectPropertyReference right) => left.Equals(right);

    /// <summary>Determines if two references are not equal.</summary>
    public static bool operator !=(BacnetObjectPropertyReference left, BacnetObjectPropertyReference right) => !left.Equals(right);
}
