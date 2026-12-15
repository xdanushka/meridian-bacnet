using System;
using System.Text;

namespace Bacnet.Core;

/// <summary>
/// Represents a BACnet BIT STRING as defined in ASHRAE 135-2020 Clause 20.2.10.
/// </summary>
/// <remarks>
/// <para>
/// On the wire, a BACnet BitString is encoded as:
/// <list type="number">
///   <item>One byte indicating the number of unused (padding) bits in the last data byte (0–7).</item>
///   <item>Zero or more data bytes containing the actual bits, MSB-first within each byte.</item>
/// </list>
/// For example, a 4-bit string with value <c>1010</c> encodes as <c>04 A0</c>
/// (4 unused bits, byte = 1010 0000b).
/// </para>
/// <para>
/// Bit strings of up to <see cref="MaxInlineBits"/> bits are stored inline in a <c>ulong</c>
/// with no heap allocation. Longer bit strings (for example
/// <c>Protocol_Object_Types_Supported</c> once object types 64 and above exist) are stored
/// in a private byte array. Bit index 0 corresponds to the first (most significant) bit on the wire.
/// </para>
/// </remarks>
public readonly struct BacnetBitString : IEquatable<BacnetBitString>
{
    /// <summary>Largest bit count stored inline without a heap allocation.</summary>
    public const int MaxInlineBits = 64;

    // Inline storage (BitCount <= 64): bit index i is at position (BitCount - 1 - i).
    private readonly ulong _bits;

    // Extended storage (BitCount > 64): wire data bytes, MSB-first, padding bits always zero.
    private readonly byte[]? _ext;

    private readonly int _bitCount;

    /// <summary>Gets the number of valid bits in this bit string.</summary>
    public int BitCount => _bitCount;

    /// <summary>
    /// Gets the number of data bytes required on the wire (not including the unused-bits prefix byte).
    /// </summary>
    public int ByteCount => (_bitCount + 7) / 8;

    /// <summary>
    /// Gets the number of unused padding bits in the last data byte (0–7).
    /// This is the value of the first wire byte.
    /// </summary>
    public byte UnusedBits => (byte)((8 - (_bitCount % 8)) % 8);

    /// <summary>
    /// Gets the bit at the specified index.
    /// Index 0 is the first (MSB-first) bit on the wire.
    /// Returns false if <paramref name="index"/> is out of range.
    /// </summary>
    public bool this[int index]
    {
        get
        {
            if ((uint)index >= (uint)_bitCount) return false;
            if (_ext is null) return (_bits & (1UL << (_bitCount - 1 - index))) != 0;
            return (_ext[index >> 3] & (0x80 >> (index & 7))) != 0;
        }
    }

    private BacnetBitString(ulong bits, int bitCount)
    {
        _bits = bits;
        _ext = null;
        _bitCount = bitCount;
    }

    private BacnetBitString(byte[] ext, int bitCount)
    {
        _bits = 0;
        _ext = ext;
        _bitCount = bitCount;
    }

    /// <summary>
    /// Creates a bit string of <paramref name="bitCount"/> bits, all cleared.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown if <paramref name="bitCount"/> is negative.</exception>
    public static BacnetBitString CreateEmpty(int bitCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bitCount);
        return bitCount <= MaxInlineBits
            ? new BacnetBitString(0UL, bitCount)
            : new BacnetBitString(new byte[(bitCount + 7) / 8], bitCount);
    }

    /// <summary>
    /// Creates a BACnet BitString from an array of boolean values.
    /// Index 0 is the first (MSB-first) wire bit.
    /// </summary>
    /// <param name="bits">The bit values.</param>
    public static BacnetBitString FromBits(ReadOnlySpan<bool> bits)
    {
        if (bits.Length <= MaxInlineBits)
        {
            ulong packed = 0;
            for (int i = 0; i < bits.Length; i++)
            {
                if (bits[i])
                    packed |= 1UL << (bits.Length - 1 - i);
            }
            return new BacnetBitString(packed, bits.Length);
        }

        var ext = new byte[(bits.Length + 7) / 8];
        for (int i = 0; i < bits.Length; i++)
        {
            if (bits[i])
                ext[i >> 3] |= (byte)(0x80 >> (i & 7));
        }
        return new BacnetBitString(ext, bits.Length);
    }

    /// <summary>
    /// Parses a string representation of a BitString (e.g. "[10100]" or "10100") into a BacnetBitString.
    /// Accepts <c>0</c>/<c>1</c> and <c>f</c>/<c>t</c> (any case). Whitespace and commas are ignored.
    /// </summary>
    /// <exception cref="FormatException">Thrown when the string contains any other character.</exception>
    public static BacnetBitString Parse(string s)
    {
        if (string.IsNullOrEmpty(s)) return FromBits(ReadOnlySpan<bool>.Empty);
        var body = s.Trim().TrimStart('[').TrimEnd(']');

        var bits = new System.Collections.Generic.List<bool>(body.Length);
        foreach (char c in body)
        {
            switch (c)
            {
                case '1' or 't' or 'T': bits.Add(true); break;
                case '0' or 'f' or 'F': bits.Add(false); break;
                case ' ' or ',' or '\t': break;
                default: throw new FormatException($"Invalid character '{c}' in bit string \"{s}\".");
            }
        }
        return FromBits(bits.ToArray());
    }

    /// <summary>
    /// Creates a BACnet BitString from raw wire bytes as received from the network.
    /// </summary>
    /// <param name="unusedBits">The count of unused bits in the last byte (first wire byte), 0–7.</param>
    /// <param name="data">The data bytes following the unused-bits prefix.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown if <paramref name="unusedBits"/> is greater than 7.</exception>
    public static BacnetBitString FromWireBytes(byte unusedBits, ReadOnlySpan<byte> data)
    {
        if (unusedBits > 7)
            throw new ArgumentOutOfRangeException(nameof(unusedBits), unusedBits, "The unused-bits count must be 0 to 7.");

        // An empty bit string must declare 0 unused bits; tolerate a non-zero value as empty.
        if (data.IsEmpty)
            return new BacnetBitString(0UL, 0);

        int totalBits = data.Length * 8 - unusedBits;

        if (totalBits <= MaxInlineBits)
        {
            ulong packed = 0;
            for (int i = 0; i < data.Length; i++)
                packed = (packed << 8) | data[i];

            // Shift away the unused padding bits on the right
            packed >>= unusedBits;
            return new BacnetBitString(packed, totalBits);
        }

        var ext = data.ToArray();
        // Normalise padding bits to zero so equality is bit-exact.
        ext[^1] &= (byte)(0xFF << unusedBits);
        return new BacnetBitString(ext, totalBits);
    }

    /// <summary>
    /// Copies the wire-encoded bytes (data portion only, without the unused-bits prefix byte)
    /// into the provided span.
    /// </summary>
    /// <param name="destination">Must be at least <see cref="ByteCount"/> bytes long.</param>
    public void CopyWireBytesTo(Span<byte> destination)
    {
        if (destination.Length < ByteCount)
            throw new ArgumentException("Destination span is too small.", nameof(destination));

        if (_ext is not null)
        {
            _ext.CopyTo(destination);
            return;
        }

        // Shift bits up to align MSB to the left, padding the right with zeros (unused bits).
        ulong shifted = _bits << UnusedBits;

        for (int i = ByteCount - 1; i >= 0; i--)
        {
            destination[i] = (byte)(shifted & 0xFF);
            shifted >>= 8;
        }
    }

    /// <summary>Returns a new BitString with the bit at <paramref name="index"/> set to <c>true</c>.</summary>
    public BacnetBitString WithBitSet(int index) => WithBit(index, true);

    /// <summary>Returns a new BitString with the bit at <paramref name="index"/> set to <c>false</c>.</summary>
    public BacnetBitString WithBitCleared(int index) => WithBit(index, false);

    private BacnetBitString WithBit(int index, bool value)
    {
        if ((uint)index >= (uint)_bitCount) throw new ArgumentOutOfRangeException(nameof(index));

        if (_ext is null)
        {
            ulong mask = 1UL << (_bitCount - 1 - index);
            return new BacnetBitString(value ? _bits | mask : _bits & ~mask, _bitCount);
        }

        var copy = (byte[])_ext.Clone();
        byte bit = (byte)(0x80 >> (index & 7));
        if (value) copy[index >> 3] |= bit;
        else copy[index >> 3] &= (byte)~bit;
        return new BacnetBitString(copy, _bitCount);
    }

    /// <inheritdoc/>
    public bool Equals(BacnetBitString other)
    {
        if (_bitCount != other._bitCount) return false;
        // Storage kind is determined by BitCount, so both sides use the same representation.
        if (_ext is null || other._ext is null) return _bits == other._bits && _ext is null && other._ext is null;
        return _ext.AsSpan().SequenceEqual(other._ext);
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is BacnetBitString other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        if (_ext is null) return HashCode.Combine(_bits, _bitCount);
        var hash = new HashCode();
        hash.Add(_bitCount);
        hash.AddBytes(_ext);
        return hash.ToHashCode();
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        if (_bitCount == 0) return "[]";
        var sb = new StringBuilder(_bitCount + 2);
        sb.Append('[');
        for (int i = 0; i < _bitCount; i++)
            sb.Append(this[i] ? '1' : '0');
        sb.Append(']');
        return sb.ToString();
    }

    /// <summary>Determines if two bit strings are equal.</summary>
    public static bool operator ==(BacnetBitString left, BacnetBitString right) => left.Equals(right);

    /// <summary>Determines if two bit strings are not equal.</summary>
    public static bool operator !=(BacnetBitString left, BacnetBitString right) => !left.Equals(right);
}
