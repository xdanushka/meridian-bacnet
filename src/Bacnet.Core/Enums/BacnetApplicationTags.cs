namespace Bacnet.Core;

/// <summary>
/// Identifies the ASN.1 BER application tag type for a BACnet encoded value.
/// Defined in ASHRAE 135-2020 Clause 20.2.
/// </summary>
public enum BacnetApplicationTags : byte
{
    /// <summary>No value (ASN.1 NULL).</summary>
    Null = 0,

    /// <summary>Boolean value.</summary>
    Boolean = 1,

    /// <summary>Unsigned integer (1 to 8 octets on the wire).</summary>
    UnsignedInt = 2,

    /// <summary>Signed integer (1 to 8 octets on the wire).</summary>
    SignedInt = 3,

    /// <summary>32-bit IEEE 754 floating point (REAL).</summary>
    Real = 4,

    /// <summary>64-bit IEEE 754 floating point (DOUBLE).</summary>
    Double = 5,

    /// <summary>Raw byte sequence (OCTET STRING).</summary>
    OctetString = 6,

    /// <summary>UTF-8 or other encoded text (CHARACTER STRING).</summary>
    CharacterString = 7,

    /// <summary>Bit string (BIT STRING).</summary>
    BitString = 8,

    /// <summary>Enumerated integer value.</summary>
    Enumerated = 9,

    /// <summary>BACnet Date structure.</summary>
    Date = 10,

    /// <summary>BACnet Time structure.</summary>
    Time = 11,

    /// <summary>BACnet Object Identifier (type + instance packed into 32 bits).</summary>
    ObjectId = 12,

    // Values 13–15 are application tag numbers the standard reserves. This library uses them
    // only as in-memory discriminators for BacnetValue; they are never written as tag numbers.

    /// <summary>
    /// Library marker, not a wire tag: a BACnetDateTime (or BACnetTimeStamp), encoded on the
    /// wire as an application Date followed by an application Time.
    /// </summary>
    DateTime = 13,

    /// <summary>
    /// Library marker, not a wire tag: a constructed or list value whose CLR type in
    /// <see cref="BacnetValue.RawValue"/> selects the encoder (e.g. <c>BacnetValue[]</c>,
    /// <c>BacnetObjectId[]</c>, <c>BacnetDailySchedule[]</c>, <c>BacnetLogRecord</c>).
    /// </summary>
    ContextSpecificEncoded = 14,

    /// <summary>Library marker, not a wire tag: an error (class + code pair).</summary>
    Error = 15,
}
