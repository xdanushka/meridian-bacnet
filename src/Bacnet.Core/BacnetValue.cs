using System;

namespace Bacnet.Core;

/// <summary>
/// Represents a single dynamically-typed BACnet value with its ASN.1 application tag.
/// This is the typed equivalent of ABSTRACT-SYNTAX.&amp;Type on the wire.
/// </summary>
/// <remarks>
/// <para>
/// Each value on the BACnet wire is prefixed with an application tag that identifies its
/// data type. This struct preserves that tag alongside the value so that the Phase 3 codec
/// can correctly encode/decode to ASN.1 BER without ambiguity.
/// </para>
/// <para>
/// The <see cref="RawValue"/> field uses <c>object?</c> as a temporary placeholder.
/// In Phase 3 this will be replaced with an Explicit-Layout union to eliminate boxing.
/// </para>
/// </remarks>
public readonly struct BacnetValue : IEquatable<BacnetValue>
{
    /// <summary>The ASN.1 application tag identifying the wire encoding of this value.</summary>
    public BacnetApplicationTags Tag { get; }

    /// <summary>
    /// The boxed value. Actual CLR type depends on <see cref="Tag"/>:
    /// <list type="bullet">
    ///   <item><see cref="BacnetApplicationTags.Null"/> → <c>null</c></item>
    ///   <item><see cref="BacnetApplicationTags.Boolean"/> → <c>bool</c></item>
    ///   <item><see cref="BacnetApplicationTags.UnsignedInt"/> → <c>uint</c>, or <c>ulong</c> when the value exceeds 32 bits (use <see cref="TryGetUnsigned"/>)</item>
    ///   <item><see cref="BacnetApplicationTags.SignedInt"/> → <c>int</c>, or <c>long</c> when the value exceeds 32 bits (use <see cref="TryGetSigned"/>)</item>
    ///   <item><see cref="BacnetApplicationTags.Real"/> → <c>float</c></item>
    ///   <item><see cref="BacnetApplicationTags.Double"/> → <c>double</c></item>
    ///   <item><see cref="BacnetApplicationTags.OctetString"/> → <c>byte[]</c></item>
    ///   <item><see cref="BacnetApplicationTags.CharacterString"/> → <c>string</c></item>
    ///   <item><see cref="BacnetApplicationTags.Enumerated"/> → <c>uint</c></item>
    ///   <item><see cref="BacnetApplicationTags.Date"/> → <see cref="BacnetDate"/></item>
    ///   <item><see cref="BacnetApplicationTags.Time"/> → <see cref="BacnetTime"/></item>
    ///   <item><see cref="BacnetApplicationTags.DateTime"/> → <see cref="BacnetDateTime"/></item>
    ///   <item><see cref="BacnetApplicationTags.ObjectId"/> → <see cref="BacnetObjectId"/></item>
    ///   <item><see cref="BacnetApplicationTags.BitString"/> → <see cref="BacnetBitString"/></item>
    ///   <item><see cref="BacnetApplicationTags.ContextSpecificEncoded"/> → a constructed or list value
    ///   (e.g. <c>BacnetValue[]</c>, <c>BacnetObjectId[]</c>, <c>BacnetDailySchedule[]</c>)</item>
    ///   <item><see cref="BacnetApplicationTags.Error"/> → <see cref="BacnetError"/></item>
    /// </list>
    /// </summary>
    public object? RawValue { get; }

    /// <summary>Initializes a BACnet value with an explicit tag and raw value.</summary>
    public BacnetValue(BacnetApplicationTags tag, object? rawValue)
    {
        Tag = tag;
        RawValue = rawValue;
    }

    /// <summary>Creates a Null BACnet value.</summary>
    public static BacnetValue Null => new(BacnetApplicationTags.Null, null);

    /// <summary>Creates a Boolean BACnet value.</summary>
    public static BacnetValue FromBoolean(bool value) => new(BacnetApplicationTags.Boolean, value);

    /// <summary>Creates an Unsigned Integer BACnet value.</summary>
    public static BacnetValue FromUnsigned(uint value) => new(BacnetApplicationTags.UnsignedInt, value);

    /// <summary>
    /// Creates an Unsigned Integer BACnet value from a value of up to 64 bits.
    /// Values that fit in 32 bits are stored as <c>uint</c>; larger values as <c>ulong</c>.
    /// </summary>
    public static BacnetValue FromUnsigned(ulong value) =>
        value <= uint.MaxValue
            ? new(BacnetApplicationTags.UnsignedInt, (uint)value)
            : new(BacnetApplicationTags.UnsignedInt, value);

    /// <summary>Creates a Signed Integer BACnet value.</summary>
    public static BacnetValue FromSigned(int value) => new(BacnetApplicationTags.SignedInt, value);

    /// <summary>
    /// Creates a Signed Integer BACnet value from a value of up to 64 bits.
    /// Values that fit in 32 bits are stored as <c>int</c>; larger values as <c>long</c>.
    /// </summary>
    public static BacnetValue FromSigned(long value) =>
        value is >= int.MinValue and <= int.MaxValue
            ? new(BacnetApplicationTags.SignedInt, (int)value)
            : new(BacnetApplicationTags.SignedInt, value);

    /// <summary>Creates an Octet String BACnet value.</summary>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="value"/> is null.</exception>
    public static BacnetValue FromOctetString(byte[] value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new(BacnetApplicationTags.OctetString, value);
    }

    /// <summary>
    /// Reads an Unsigned or Enumerated value as a 64-bit number, whichever integral type it is stored as.
    /// </summary>
    public bool TryGetUnsigned(out ulong value)
    {
        switch (RawValue)
        {
            case uint u: value = u; return true;
            case ulong ul: value = ul; return true;
            case ushort us: value = us; return true;
            case byte b: value = b; return true;
            default: value = 0; return false;
        }
    }

    /// <summary>
    /// Reads a Signed value as a 64-bit number, whichever integral type it is stored as.
    /// </summary>
    public bool TryGetSigned(out long value)
    {
        switch (RawValue)
        {
            case int i: value = i; return true;
            case long l: value = l; return true;
            case short s: value = s; return true;
            case sbyte sb: value = sb; return true;
            default: value = 0; return false;
        }
    }

    /// <summary>Creates a Real (float) BACnet value.</summary>
    public static BacnetValue FromReal(float value) => new(BacnetApplicationTags.Real, value);

    /// <summary>Creates a Double BACnet value.</summary>
    public static BacnetValue FromDouble(double value) => new(BacnetApplicationTags.Double, value);

    /// <summary>Creates a Character String BACnet value.</summary>
    public static BacnetValue FromString(string value) => new(BacnetApplicationTags.CharacterString, value);

    /// <summary>Creates an Enumerated BACnet value.</summary>
    public static BacnetValue FromEnumerated(uint value) => new(BacnetApplicationTags.Enumerated, value);

    /// <summary>Creates a BitString BACnet value.</summary>
    public static BacnetValue FromBitString(BacnetBitString value) => new(BacnetApplicationTags.BitString, value);

    /// <summary>Creates a Date BACnet value.</summary>
    public static BacnetValue FromDate(BacnetDate value) => new(BacnetApplicationTags.Date, value);

    /// <summary>Creates a Time BACnet value.</summary>
    public static BacnetValue FromTime(BacnetTime value) => new(BacnetApplicationTags.Time, value);

    /// <summary>Creates a DateTime BACnet value.</summary>
    public static BacnetValue FromDateTime(BacnetDateTime value) => new(BacnetApplicationTags.DateTime, value);

    /// <summary>Creates an ObjectId BACnet value.</summary>
    public static BacnetValue FromObjectId(BacnetObjectId value) => new(BacnetApplicationTags.ObjectId, value);

    /// <inheritdoc/>
    public bool Equals(BacnetValue other) =>
        Tag == other.Tag && Equals(RawValue, other.RawValue);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is BacnetValue other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Tag, RawValue);

    /// <inheritdoc/>
    public override string ToString() => $"[{Tag}] {RawValue}";

    /// <summary>Determines if two values are equal.</summary>
    public static bool operator ==(BacnetValue left, BacnetValue right) => left.Equals(right);

    /// <summary>Determines if two values are not equal.</summary>
    public static bool operator !=(BacnetValue left, BacnetValue right) => !left.Equals(right);
}
