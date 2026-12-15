using System;
using System.Buffers.Binary;
using System.Text;
using Bacnet.Core;

namespace Bacnet.IO;

/// <summary>
/// A high-performance, stack-allocated writer for encoding BACnet ASN.1 APDU payloads.
/// </summary>
public ref struct BacnetWriter
{
    private Span<byte> _buffer;

    public int WrittenBytes { get; private set; }
    public int RemainingBytes => _buffer.Length;

    public BacnetWriter(Span<byte> buffer)
    {
        _buffer = buffer;
        WrittenBytes = 0;
    }

    /// <summary>
    /// Writes a BACnet Application Tag to the buffer.
    /// </summary>
    public bool TryWriteApplicationTag(BacnetApplicationTags tagNumber, uint length)
    {
        return TryWriteTag((byte)tagNumber, BacnetTagClass.Application, length);
    }

    /// <summary>
    /// Writes a BACnet Context Specific Tag to the buffer.
    /// </summary>
    public bool TryWriteContextTag(byte contextNumber, uint length)
    {
        return TryWriteTag(contextNumber, BacnetTagClass.ContextSpecific, length);
    }

    /// <summary>
    /// Writes an Opening Context Tag.
    /// </summary>
    public bool TryWriteOpeningTag(byte contextNumber)
    {
        return TryWriteTag(
            contextNumber,
            BacnetTagClass.ContextSpecific,
            (uint)BacnetTagLengthConstants.OpeningTag,
            structuralTag: true);
    }

    /// <summary>
    /// Writes a Closing Context Tag.
    /// </summary>
    public bool TryWriteClosingTag(byte contextNumber)
    {
        return TryWriteTag(
            contextNumber,
            BacnetTagClass.ContextSpecific,
            (uint)BacnetTagLengthConstants.ClosingTag,
            structuralTag: true);
    }

    private bool TryWriteTag(
        byte tagNumber,
        BacnetTagClass tagClass,
        uint lengthValueType,
        bool structuralTag = false)
    {
        byte b0 = 0;

        // Class
        if (tagClass == BacnetTagClass.ContextSpecific)
            b0 |= 0x08;

        // Tag Number
        bool extendedTag = false;
        if (tagNumber < 15)
        {
            b0 |= (byte)(tagNumber << 4);
        }
        else
        {
            b0 |= 0xF0; // Set bits 7-4 to 1111
            extendedTag = true;
        }

        // Length
        bool extendedLength = false;
        if (structuralTag && tagClass == BacnetTagClass.ContextSpecific)
        {
            b0 |= (byte)lengthValueType; // opening (6) or closing (7) tag
        }
        else if (lengthValueType < 5)
        {
            b0 |= (byte)lengthValueType;
        }
        else
        {
            b0 |= 0x05; // 101, extended length follows
            extendedLength = true;
        }

        // Calculate total bytes needed for the tag header
        int needed = 1 + (extendedTag ? 1 : 0) + (extendedLength ? (lengthValueType <= 253 ? 1 : lengthValueType <= 65535 ? 3 : 5) : 0);

        if (_buffer.Length < needed) return false;

        int pos = 0;
        _buffer[pos++] = b0;

        if (extendedTag)
        {
            _buffer[pos++] = tagNumber;
        }

        if (extendedLength)
        {
            if (lengthValueType <= 253)
            {
                _buffer[pos++] = (byte)lengthValueType;
            }
            else if (lengthValueType <= 65535)
            {
                _buffer[pos++] = 254;
                BinaryPrimitives.WriteUInt16BigEndian(_buffer.Slice(pos, 2), (ushort)lengthValueType);
                pos += 2;
            }
            else
            {
                _buffer[pos++] = 255;
                BinaryPrimitives.WriteUInt32BigEndian(_buffer.Slice(pos, 4), lengthValueType);
                pos += 4;
            }
        }

        Advance(pos);
        return true;
    }

    /// <summary>
    /// Writes raw bytes to the buffer without any tags.
    /// </summary>
    public bool TryWriteBytes(ReadOnlySpan<byte> bytes)
    {
        if (_buffer.Length < bytes.Length) return false;

        bytes.CopyTo(_buffer.Slice(0, bytes.Length));
        Advance(bytes.Length);
        return true;
    }

    /// <summary>
    /// Writes a single raw byte to the buffer without any tags.
    /// </summary>
    public bool TryWriteByte(byte value)
    {
        if (_buffer.Length < 1) return false;
        
        _buffer[0] = value;
        Advance(1);
        return true;
    }

    /// <summary>Writes an Application Tag Boolean (value is encoded in length field).</summary>
    public bool TryWriteBoolean(bool value)
    {
        return TryWriteApplicationTag(BacnetApplicationTags.Boolean, value ? 1u : 0u);
    }

    /// <summary>Writes an unsigned integer with optimized length calculation.</summary>
    public bool TryWriteUnsigned(ulong value)
    {
        uint len = 0;
        ulong temp = value;
        do { len++; temp >>= 8; } while (temp != 0);

        if (!TryWriteApplicationTag(BacnetApplicationTags.UnsignedInt, len)) return false;
        if (_buffer.Length < len) return false;

        for (int i = 0; i < len; i++)
        {
            _buffer[(int)len - 1 - i] = (byte)(value >> (i * 8));
        }
        Advance((int)len);
        return true;
    }

    /// <summary>Writes an unsigned integer tagged with a specific context number.</summary>
    public bool TryWriteContextUnsigned(byte contextNumber, ulong value)
    {
        uint len = 0;
        ulong temp = value;
        do { len++; temp >>= 8; } while (temp != 0);

        if (!TryWriteContextTag(contextNumber, len)) return false;
        if (_buffer.Length < len) return false;

        for (int i = 0; i < len; i++)
        {
            _buffer[(int)len - 1 - i] = (byte)(value >> (i * 8));
        }
        Advance((int)len);
        return true;
    }

    /// <summary>Writes an Enumerated Application tag with optimal length.</summary>
    public bool TryWriteEnumerated(uint value)
    {
        uint len = 0;
        uint temp = value;
        do { len++; temp >>= 8; } while (temp != 0);

        if (!TryWriteApplicationTag(BacnetApplicationTags.Enumerated, len)) return false;
        if (_buffer.Length < len) return false;

        for (int i = 0; i < len; i++)
        {
            _buffer[(int)len - 1 - i] = (byte)(value >> (i * 8));
        }
        Advance((int)len);
        return true;
    }

    /// <summary>Writes an enumerated value tagged with a specific context number.</summary>
    public bool TryWriteContextEnumerated(byte contextNumber, uint value)
    {
        uint len = 0;
        uint temp = value;
        do { len++; temp >>= 8; } while (temp != 0);

        if (!TryWriteContextTag(contextNumber, len)) return false;
        if (_buffer.Length < len) return false;

        for (int i = 0; i < len; i++)
        {
            _buffer[(int)len - 1 - i] = (byte)(value >> (i * 8));
        }
        Advance((int)len);
        return true;
    }

    /// <summary>Writes a BACnet BitString value.</summary>
    public bool TryWriteBitString(BacnetBitString bitString)
    {
        uint totalLen = (uint)(bitString.ByteCount + 1); // 1 byte for unused bits
        if (!TryWriteApplicationTag(BacnetApplicationTags.BitString, totalLen)) return false;
        if (_buffer.Length < totalLen) return false;

        _buffer[0] = bitString.UnusedBits;
        if (bitString.ByteCount > 0)
        {
            bitString.CopyWireBytesTo(_buffer.Slice(1, bitString.ByteCount));
        }

        Advance((int)totalLen);
        return true;
    }

    /// <summary>Writes a BACnet Date value (4 octets: Year-1900, Month, Day, DayOfWeek).</summary>
    public bool TryWriteDate(BacnetDate date)
    {
        if (!TryWriteApplicationTag(BacnetApplicationTags.Date, 4)) return false;
        return TryWriteDateContent(date);
    }

    public bool TryWriteContextDate(byte contextNumber, BacnetDate date)
    {
        if (!TryWriteContextTag(contextNumber, 4)) return false;
        return TryWriteDateContent(date);
    }

    private bool TryWriteDateContent(BacnetDate date)
    {
        if (_buffer.Length < 4) return false;
        _buffer[0] = date.YearOffset;
        _buffer[1] = date.Month;
        _buffer[2] = date.Day;
        _buffer[3] = date.DayOfWeek;
        Advance(4);
        return true;
    }

    /// <summary>Writes a BACnet Time value (4 octets: Hour, Minute, Second, Hundredths).</summary>
    public bool TryWriteTime(BacnetTime time)
    {
        if (!TryWriteApplicationTag(BacnetApplicationTags.Time, 4)) return false;
        if (_buffer.Length < 4) return false;

        _buffer[0] = time.Hour;
        _buffer[1] = time.Minute;
        _buffer[2] = time.Second;
        _buffer[3] = time.Hundredths;
        Advance(4);
        return true;
    }

    /// <summary>Writes a signed integer using two's complement optimal length.</summary>
    public bool TryWriteSigned(long value)
    {
        uint len = 1;
        long temp = value >= 0 ? value : ~value;
        while (temp > 0x7F) { len++; temp >>= 8; }

        if (!TryWriteApplicationTag(BacnetApplicationTags.SignedInt, len)) return false;
        if (_buffer.Length < len) return false;

        for (int i = 0; i < len; i++)
        {
            _buffer[(int)len - 1 - i] = (byte)(value >> (i * 8));
        }
        Advance((int)len);
        return true;
    }

    /// <summary>Writes a 32-bit floating point number.</summary>
    public bool TryWriteReal(float value)
    {
        if (!TryWriteApplicationTag(BacnetApplicationTags.Real, 4)) return false;
        if (_buffer.Length < 4) return false;
        BinaryPrimitives.WriteInt32BigEndian(_buffer.Slice(0, 4), BitConverter.SingleToInt32Bits(value));
        Advance(4);
        return true;
    }

    /// <summary>Writes a 64-bit floating point number.</summary>
    public bool TryWriteDouble(double value)
    {
        if (!TryWriteApplicationTag(BacnetApplicationTags.Double, 8)) return false;
        if (_buffer.Length < 8) return false;
        BinaryPrimitives.WriteInt64BigEndian(_buffer.Slice(0, 8), BitConverter.DoubleToInt64Bits(value));
        Advance(8);
        return true;
    }

    /// <summary>Writes a BACnet Object Identifier.</summary>
    public bool TryWriteObjectId(BacnetObjectId objectId)
    {
        if (!TryWriteApplicationTag(BacnetApplicationTags.ObjectId, 4)) return false;
        if (_buffer.Length < 4) return false;
        uint rawId = ((uint)objectId.Type << 22) | (objectId.Instance & 0x003FFFFF);
        BinaryPrimitives.WriteUInt32BigEndian(_buffer.Slice(0, 4), rawId);
        Advance(4);
        return true;
    }

    /// <summary>Writes a BACnet Object Identifier tagged with a specific context number.</summary>
    public bool TryWriteContextObjectId(byte contextNumber, BacnetObjectId objectId)
    {
        if (!TryWriteContextTag(contextNumber, 4)) return false;
        if (_buffer.Length < 4) return false;
        uint rawId = ((uint)objectId.Type << 22) | (objectId.Instance & 0x003FFFFF);
        BinaryPrimitives.WriteUInt32BigEndian(_buffer.Slice(0, 4), rawId);
        Advance(4);
        return true;
    }

    /// <summary>Writes a given Character String as UTF-8.</summary>
    public bool TryWriteCharacterString(string value)
    {
        int stringBytes = Encoding.UTF8.GetByteCount(value);
        uint totalLen = (uint)(stringBytes + 1); // 1 byte for encoding type
        
        if (!TryWriteApplicationTag(BacnetApplicationTags.CharacterString, totalLen)) return false;
        if (_buffer.Length < totalLen) return false;

        _buffer[0] = 0; // Encoding 0: ANSI X3.4 / UTF-8 Compatible
        Encoding.UTF8.GetBytes(value, _buffer.Slice(1, stringBytes));
        Advance((int)totalLen);
        return true;
    }

    /// <summary>Writes a given Character String as UTF-8 tagged with a specific context number.</summary>
    public bool TryWriteContextCharacterString(byte contextNumber, string value)
    {
        int stringBytes = Encoding.UTF8.GetByteCount(value);
        uint totalLen = (uint)(stringBytes + 1); // 1 byte for encoding type
        
        if (!TryWriteContextTag(contextNumber, totalLen)) return false;
        if (_buffer.Length < totalLen) return false;

        _buffer[0] = 0; // Encoding 0: ANSI X3.4 / UTF-8 Compatible
        Encoding.UTF8.GetBytes(value, _buffer.Slice(1, stringBytes));
        Advance((int)totalLen);
        return true;
    }

    /// <summary>Writes an Octet String (raw bytes).</summary>
    public bool TryWriteOctetString(ReadOnlySpan<byte> value)
    {
        uint len = (uint)value.Length;
        if (!TryWriteApplicationTag(BacnetApplicationTags.OctetString, len)) return false;
        if (_buffer.Length < len) return false;

        value.CopyTo(_buffer.Slice(0, (int)len));
        Advance((int)len);
        return true;
    }

    /// <summary>Writes a BitString value tagged with a specific context number.</summary>
    public bool TryWriteContextBitString(byte contextNumber, BacnetBitString bitString)
    {
        uint totalLen = (uint)(bitString.ByteCount + 1); // 1 byte for unused bits flag
        if (!TryWriteContextTag(contextNumber, totalLen)) return false;
        if (_buffer.Length < totalLen) return false;

        _buffer[0] = bitString.UnusedBits;
        if (bitString.ByteCount > 0)
        {
            bitString.CopyWireBytesTo(_buffer.Slice(1, bitString.ByteCount));
        }

        Advance((int)totalLen);
        return true;
    }

    /// <summary>Writes a Time value tagged with a specific context number.</summary>
    public bool TryWriteContextTime(byte contextNumber, BacnetTime time)
    {
        if (!TryWriteContextTag(contextNumber, 4)) return false;
        if (_buffer.Length < 4) return false;

        _buffer[0] = time.Hour;
        _buffer[1] = time.Minute;
        _buffer[2] = time.Second;
        _buffer[3] = time.Hundredths;

        Advance(4);
        return true;
    }

    /// <summary>Writes a Boolean value tagged with a specific context number.</summary>
    public bool TryWriteBooleanContext(byte contextNumber, bool value)
    {
        // For context-specific Booleans, the value CANNOT be encoded directly inside 
        // the tag length field. It must be written as a distinct 1-byte data payload (0x00 or 0xFF).
        if (!TryWriteContextTag(contextNumber, 1)) return false;
        if (_buffer.Length < 1) return false;

        _buffer[0] = (byte)(value ? 0xFF : 0x00);

        Advance(1);
        return true;
    }

    private void Advance(int count)

    {
        _buffer = _buffer.Slice(count);
        WrittenBytes += count;
    }

}
