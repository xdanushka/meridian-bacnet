using System;

namespace Bacnet.Core;

/// <summary>
/// Represents a single property result entry within a <see cref="ReadAccessResult"/>.
/// Maps to the inner SEQUENCE OF SEQUENCE in the ASN.1 definition.
/// Composes a <see cref="BacnetPropertyReference"/> (which property) with a
/// <see cref="BacnetReadResult"/> (what happened when it was read).
/// </summary>
public readonly struct BacnetPropertyResult : IEquatable<BacnetPropertyResult>
{
    /// <summary>
    /// [2][3] The property (and optional array index) that was read.
    /// </summary>
    public BacnetPropertyReference PropertyReference { get; }

    /// <summary>
    /// The result of reading this property — either a value or an error.
    /// </summary>
    public BacnetReadResult ReadResult { get; }

    /// <summary>
    /// Convenience accessor for the property identifier.
    /// </summary>
    public BacnetPropertyIdentifier PropertyIdentifier => PropertyReference.PropertyIdentifier;

    /// <summary>
    /// Convenience accessor for the optional array index.
    /// </summary>
    public uint? PropertyArrayIndex => PropertyReference.PropertyArrayIndex;

    /// <summary>
    /// Initializes a new BACnet property result entry targeting a whole property.
    /// </summary>
    public BacnetPropertyResult(BacnetPropertyReference propertyReference, BacnetReadResult readResult)
    {
        PropertyReference = propertyReference;
        ReadResult = readResult;
    }

    /// <inheritdoc/>
    public bool Equals(BacnetPropertyResult other)
    {
        return PropertyReference.Equals(other.PropertyReference) &&
               ReadResult.Equals(other.ReadResult);
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is BacnetPropertyResult other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(PropertyReference, ReadResult);

    /// <summary>Determines if two results are equal.</summary>
    public static bool operator ==(BacnetPropertyResult left, BacnetPropertyResult right) => left.Equals(right);

    /// <summary>Determines if two results are not equal.</summary>
    public static bool operator !=(BacnetPropertyResult left, BacnetPropertyResult right) => !left.Equals(right);
}
