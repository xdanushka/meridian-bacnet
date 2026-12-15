namespace Bacnet.Core;

/// <summary>
/// Base for all BACnet CHOICE types that encode as either NULL or a single value.
/// <para>
/// ASN.1 pattern:<br/>
/// BACnetOptionalXxx ::= CHOICE { null NULL, value Xxx }
/// </para>
/// </summary>
/// <remarks><c>default(BacnetOptional&lt;T&gt;)</c> is the Null choice.</remarks>
public readonly struct BacnetOptional<T> : IEquatable<BacnetOptional<T>>
    where T : struct
{
    private readonly T _value;

    // Stored inverted so that default(BacnetOptional<T>) is the Null choice.
    private readonly bool _hasValue;

    /// <summary>When <c>true</c>, the choice is Null (wire: application tag NULL).</summary>
    public bool IsNull => !_hasValue;

    /// <summary>
    /// The value when <see cref="IsNull"/> is <c>false</c>.
    /// Throws <see cref="InvalidOperationException"/> if the choice is Null.
    /// </summary>
    public T Value => _hasValue ? _value : throw new InvalidOperationException("BACnetOptional value is Null.");

    private BacnetOptional(T value)
    {
        _value = value;
        _hasValue = true;
    }

    /// <summary>Returns the Null choice.</summary>
    public static BacnetOptional<T> Null => default;

    /// <summary>Returns a value choice.</summary>
    public static BacnetOptional<T> FromValue(T value) => new(value);

    /// <summary>Implicit conversion from T creates a value choice.</summary>
    public static implicit operator BacnetOptional<T>(T value) => FromValue(value);

    /// <inheritdoc/>
    public bool Equals(BacnetOptional<T> other)
    {
        if (_hasValue != other._hasValue) return false;
        return !_hasValue || _value.Equals(other._value);
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is BacnetOptional<T> other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => _hasValue ? _value.GetHashCode() : 0;

    /// <inheritdoc/>
    public override string ToString() => _hasValue ? _value.ToString() ?? "Null" : "Null";

    /// <summary>Determines if two optionals are equal.</summary>
    public static bool operator ==(BacnetOptional<T> left, BacnetOptional<T> right) => left.Equals(right);

    /// <summary>Determines if two optionals are not equal.</summary>
    public static bool operator !=(BacnetOptional<T> left, BacnetOptional<T> right) => !left.Equals(right);
}
