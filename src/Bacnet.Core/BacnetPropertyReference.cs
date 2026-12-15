using System;

namespace Bacnet.Core;

/// <summary>
/// Identifies a specific property (and optionally an array element) on a BACnet object.
/// Used in requests such as ReadPropertyMultiple to specify which properties to read.
/// </summary>
public readonly struct BacnetPropertyReference : IEquatable<BacnetPropertyReference>
{
    /// <summary>
    /// [0] The property to reference.
    /// </summary>
    public BacnetPropertyIdentifier PropertyIdentifier { get; }

    /// <summary>
    /// [1] The specific array element to reference.
    /// When null, the entire array (or non-array property) is referenced.
    /// </summary>
    public uint? PropertyArrayIndex { get; }

    /// <summary>
    /// Initializes a BACnet property reference targeting a whole property.
    /// </summary>
    /// <param name="propertyIdentifier">The property to reference.</param>
    public BacnetPropertyReference(BacnetPropertyIdentifier propertyIdentifier)
    {
        PropertyIdentifier = propertyIdentifier;
        PropertyArrayIndex = null;
    }

    /// <summary>
    /// Initializes a BACnet property reference targeting a specific array element.
    /// </summary>
    /// <param name="propertyIdentifier">The property to reference.</param>
    /// <param name="propertyArrayIndex">The zero-based array index.</param>
    public BacnetPropertyReference(BacnetPropertyIdentifier propertyIdentifier, uint propertyArrayIndex)
    {
        PropertyIdentifier = propertyIdentifier;
        PropertyArrayIndex = propertyArrayIndex;
    }

    /// <inheritdoc/>
    public bool Equals(BacnetPropertyReference other)
    {
        return PropertyIdentifier == other.PropertyIdentifier &&
               PropertyArrayIndex == other.PropertyArrayIndex;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is BacnetPropertyReference other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(PropertyIdentifier, PropertyArrayIndex);

    /// <inheritdoc/>
    public override string ToString() => PropertyArrayIndex.HasValue
        ? $"{PropertyIdentifier}[{PropertyArrayIndex.Value}]"
        : $"{PropertyIdentifier}";

    /// <summary>Determines if two references are equal.</summary>
    public static bool operator ==(BacnetPropertyReference left, BacnetPropertyReference right) => left.Equals(right);

    /// <summary>Determines if two references are not equal.</summary>
    public static bool operator !=(BacnetPropertyReference left, BacnetPropertyReference right) => !left.Equals(right);
}
