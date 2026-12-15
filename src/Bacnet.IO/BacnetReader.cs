using System;
using System.Buffers.Binary;
using System.Text;
using Bacnet.Core;

namespace Bacnet.IO;

/// <summary>
/// A high-performance, stack-allocated reader for decoding BACnet ASN.1 APDU payloads.
/// </summary>
public ref struct BacnetReader
{
    private ReadOnlySpan<byte> _buffer;

    public int ConsumedBytes { get; private set; }
    public int RemainingBytes => _buffer.Length;

    public BacnetReader(ReadOnlySpan<byte> buffer)
    {
        _buffer = buffer;
        ConsumedBytes = 0;
    }

    /// <summary>
    /// Reads the next BACnet tag from the buffer.
    /// Returns true if successful, false if the buffer is too small.
    /// </summary>
    public bool TryReadTag(out BacnetTagHeader tag)
    {
        if (TryPeekTag(out tag, out int headerLen))
        {
            Advance(headerLen);
            return true;
        }
        return false;
    }

    /// <summary>
    /// Peeks at the next BACnet tag without advancing the reader.
    /// </summary>
    public bool TryPeekTag(out BacnetTagHeader tag) => TryPeekTag(out tag, out _);

    /// <summary>Reads an Opening Tag (Context Class, Length 6).</summary>
    public bool TryReadOpeningTag(byte tagNumber)
    {
        if (TryPeekTag(out var tag, out int headerLen) && tag.IsContextSpecific &&
            tag.TagNumber == tagNumber && tag.LengthValueType == 6)
        {
            Advance(headerLen); // handles both 1-byte and extended (tag >= 15) 2-byte headers
            return true;
        }
        return false;
    }

    /// <summary>Reads a Closing Tag (Context Class, Length 7).</summary>
    public bool TryReadClosingTag(byte tagNumber)
    {
        if (TryPeekTag(out var tag, out int headerLen) && tag.IsContextSpecific &&
            tag.TagNumber == tagNumber && tag.LengthValueType == 7)
        {
            Advance(headerLen);
            return true;
        }
        return false;
    }

    private bool TryPeekTag(out BacnetTagHeader tag, out int headerLen)
    {
        tag = default;
        headerLen = 0;
        if (_buffer.Length < 1) return false;

        byte b0 = _buffer[0];
        byte tagNumber = (byte)(b0 >> 4);
        var tagClass = (b0 & 0x08) == 0x08 ? BacnetTagClass.ContextSpecific : BacnetTagClass.Application;
        uint lengthValueType = (uint)(b0 & 0x07);

        int pos = 1;

        if (tagNumber == 15)
        {
            if (_buffer.Length < pos + 1) return false;
            tagNumber = _buffer[pos++];
        }

        if (lengthValueType == 5 && !(tagClass == BacnetTagClass.ContextSpecific && (b0 & 0x07) > 5))
        {
            if (_buffer.Length < pos + 1) return false;
            byte l0 = _buffer[pos++];
            if (l0 == 254)
            {
                if (_buffer.Length < pos + 2) return false;
                lengthValueType = BinaryPrimitives.ReadUInt16BigEndian(_buffer.Slice(pos, 2));
                pos += 2;
            }
            else if (l0 == 255)
            {
                if (_buffer.Length < pos + 4) return false;
                lengthValueType = BinaryPrimitives.ReadUInt32BigEndian(_buffer.Slice(pos, 4));
                pos += 4;
            }
            else
            {
                lengthValueType = l0;
            }
        }

        tag = new BacnetTagHeader(tagNumber, tagClass, lengthValueType);
        headerLen = pos;
        return true;
    }

    /// <summary>
    /// Reads raw bytes without interpreting them.
    /// </summary>
    public bool TryReadBytes(int count, out ReadOnlySpan<byte> bytes)
    {
        if (_buffer.Length < count)
        {
            bytes = ReadOnlySpan<byte>.Empty;
            return false;
        }

        bytes = _buffer.Slice(0, count);
        Advance(count);
        return true;
    }

    /// <summary>Reads an unsigned integer of the specified length (1 to 8 bytes).</summary>
    public bool TryReadUnsigned(uint length, out ulong value)
    {
        value = 0;
        if (_buffer.Length < length || length == 0 || length > 8) return false;

        for (int i = 0; i < length; i++)
        {
            value = (value << 8) | _buffer[i];
        }

        Advance((int)length);
        return true;
    }

    /// <summary>Reads an enumerated value of the specified length (essentially an unsigned integer).</summary>
    public bool TryReadEnumerated(uint length, out uint value)
    {
        if (TryReadUnsigned(length, out ulong temp))
        {
            value = (uint)temp;
            return true;
        }
        value = 0;
        return false;
    }

    /// <summary>Reads a signed integer of the specified length (1 to 8 bytes using two's complement).</summary>
    public bool TryReadSigned(uint length, out long value)
    {
        value = 0;
        if (_buffer.Length < length || length == 0 || length > 8) return false;

        // Propagate sign bit
        if ((_buffer[0] & 0x80) != 0)
        {
            value = -1L; // All 1s
        }

        for (int i = 0; i < length; i++)
        {
            value = (value << 8) | _buffer[i];
        }

        Advance((int)length);
        return true;
    }

    /// <summary>Reads a 32-bit IEEE 754 Real.</summary>
    public bool TryReadReal(out float value)
    {
        value = 0;
        if (_buffer.Length < 4) return false;
        value = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32BigEndian(_buffer.Slice(0, 4)));
        Advance(4);
        return true;
    }

    /// <summary>Reads a 64-bit IEEE 754 Double.</summary>
    public bool TryReadDouble(out double value)
    {
        value = 0;
        if (_buffer.Length < 8) return false;
        value = BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64BigEndian(_buffer.Slice(0, 8)));
        Advance(8);
        return true;
    }

    /// <summary>Reads a packed 32-bit BACnet Object Identifier.</summary>
    public bool TryReadObjectId(out BacnetObjectId objectId)
    {
        objectId = default;
        if (_buffer.Length < 4) return false;
        uint rawId = BinaryPrimitives.ReadUInt32BigEndian(_buffer.Slice(0, 4));
        objectId = new BacnetObjectId((BacnetObjectType)(rawId >> 22), rawId & 0x003FFFFF);
        Advance(4);
        return true;
    }

    /// <summary>Reads a BACnet Character String with the corresponding character encoding.</summary>
    public bool TryReadCharacterString(uint length, out string value)
    {
        value = string.Empty;
        if (length == 0) return true;
        if (_buffer.Length < length) return false;

        byte encodingByte = _buffer[0];
        switch (encodingByte)
        {
            case 0: // ANSI X3.4 (treated as UTF-8/ASCII compatible)
            case 3: // UTF-8 (ASHRAE 135-2020)
                value = Encoding.UTF8.GetString(_buffer.Slice(1, (int)length - 1));
                break;
            case 4: // ISO 8859-1
                value = Encoding.Latin1.GetString(_buffer.Slice(1, (int)length - 1));
                break;
            default:
                // Unsupported encoding (e.g. DBCS=1, JIS X 0208=2, UCS-4=5, UCS-2=6).
                // Don't silently discard the payload as an empty string — report failure
                // without consuming bytes, so the caller can detect and handle it.
                return false;
        }

        Advance((int)length);
        return true;
    }

    /// <summary>Reads an Octet String (raw bytes).</summary>
    public bool TryReadOctetString(uint length, out byte[] value)
    {
        if (_buffer.Length < length)
        {
            value = Array.Empty<byte>();
            return false;
        }

        value = _buffer.Slice(0, (int)length).ToArray();
        Advance((int)length);
        return true;
    }

    public byte[] GetRemainingBuffer() => _buffer.ToArray();

    private void Advance(int count)

    {
        _buffer = _buffer.Slice(count);
        ConsumedBytes += count;
    }
}
