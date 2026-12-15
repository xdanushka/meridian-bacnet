using System;
using System.Runtime.InteropServices;

namespace Bacnet.Core;

/// <summary>
/// Discriminates which variant is active inside a <see cref="BacnetReadResult"/>.
/// </summary>
public enum BacnetReadResultChoice : byte
{
    /// <summary>The result contains a successfully read property value.</summary>
    PropertyValue = 0,

    /// <summary>The result contains an access error.</summary>
    PropertyAccessError = 1
}

/// <summary>
/// Represents the read-result CHOICE within a <see cref="BacnetPropertyResult"/>.
/// Either a successfully read value (ABSTRACT-SYNTAX.&amp;Type) or a BACnet Error.
/// Implemented as an explicit-layout union to avoid heap allocation.
/// </summary>
public readonly struct BacnetReadResult : IEquatable<BacnetReadResult>
{
    private readonly BacnetReadResultChoice _choice;

    private readonly BacnetValue _propertyValue;

    private readonly BacnetError _error;

    /// <summary>Gets which variant is active.</summary>
    public BacnetReadResultChoice Choice => _choice;

    /// <summary>
    /// Gets the property value. Throws if the active choice is not <see cref="BacnetReadResultChoice.PropertyValue"/>.
    /// </summary>
    public BacnetValue PropertyValue =>
        _choice == BacnetReadResultChoice.PropertyValue
            ? _propertyValue
            : throw new InvalidOperationException("Read result is an error, not a value.");

    /// <summary>
    /// Gets the error. Throws if the active choice is not <see cref="BacnetReadResultChoice.PropertyAccessError"/>.
    /// </summary>
    public BacnetError PropertyAccessError =>
        _choice == BacnetReadResultChoice.PropertyAccessError
            ? _error
            : throw new InvalidOperationException("Read result is a value, not an error.");

    /// <summary>Returns true if the result represents a successful read.</summary>
    public bool IsSuccess => _choice == BacnetReadResultChoice.PropertyValue;

    /// <summary>
    /// Creates a successful read result containing a property value.
    /// </summary>
    public BacnetReadResult(BacnetValue value) : this()
    {
        _choice = BacnetReadResultChoice.PropertyValue;
        _propertyValue = value;
    }

    /// <summary>
    /// Creates a failed read result containing an error.
    /// </summary>
    public BacnetReadResult(BacnetError error) : this()
    {
        _choice = BacnetReadResultChoice.PropertyAccessError;
        _error = error;
    }

    /// <inheritdoc/>
    public bool Equals(BacnetReadResult other)
    {
        if (_choice != other._choice) return false;
        return _choice switch
        {
            BacnetReadResultChoice.PropertyValue => _propertyValue.Equals(other._propertyValue),
            BacnetReadResultChoice.PropertyAccessError => _error.Equals(other._error),
            _ => false
        };
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is BacnetReadResult other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => _choice switch
    {
        BacnetReadResultChoice.PropertyValue => HashCode.Combine(_choice, _propertyValue),
        BacnetReadResultChoice.PropertyAccessError => HashCode.Combine(_choice, _error),
        _ => _choice.GetHashCode()
    };

    /// <summary>Determines if two results are equal.</summary>
    public static bool operator ==(BacnetReadResult left, BacnetReadResult right) => left.Equals(right);

    /// <summary>Determines if two results are not equal.</summary>
    public static bool operator !=(BacnetReadResult left, BacnetReadResult right) => !left.Equals(right);
}
