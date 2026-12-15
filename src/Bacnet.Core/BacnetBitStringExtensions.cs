using System;

namespace Bacnet.Core;

/// <summary>
/// Provides extension methods to convert BACnet named bit string <c>[Flags]</c> enums
/// to and from <see cref="BacnetBitString"/> for wire encoding.
/// </summary>
/// <remarks>
/// BACnet bit index N corresponds to enum flag value (1 &lt;&lt; N).
/// Index 0 is the MSB of the first wire byte; our <see cref="BacnetBitString"/> indexer
/// uses the same convention, so conversion is a direct bit-position mapping.
/// </remarks>
public static class BacnetBitStringExtensions
{
    /// <summary>
    /// Converts a <c>[Flags]</c> enum value into a <see cref="BacnetBitString"/>.
    /// </summary>
    /// <typeparam name="T">A <c>[Flags]</c> enum backed by <c>byte</c>, <c>ushort</c>, <c>uint</c>, or <c>ulong</c>.</typeparam>
    /// <param name="flags">The flags enum value.</param>
    /// <param name="bitCount">
    /// The total number of bits defined in the BACnet specification for this type.
    /// Trailing zero-bits are included in the encoding to match the standard's declared length.
    /// </param>
    public static BacnetBitString ToBitString<T>(this T flags, int bitCount) where T : struct, Enum
    {
        ulong raw = Convert.ToUInt64(flags);
        var bits = new bool[bitCount];

        // A 64-bit enum can only describe bits 0..63; any further bits are encoded as 0.
        for (int i = 0; i < bitCount && i < 64; i++)
            bits[i] = (raw & (1UL << i)) != 0;

        return BacnetBitString.FromBits(bits);
    }

    /// <summary>
    /// Converts a <see cref="BacnetBitString"/> back into a <c>[Flags]</c> enum.
    /// </summary>
    /// <typeparam name="T">A <c>[Flags]</c> enum backed by <c>byte</c>, <c>ushort</c>, <c>uint</c>, or <c>ulong</c>.</typeparam>
    /// <remarks>Bits at index 64 and above cannot be represented in an enum and are ignored; read them with the indexer.</remarks>
    public static T ToFlags<T>(this BacnetBitString bitString) where T : struct, Enum
    {
        ulong raw = 0;
        for (int i = 0; i < bitString.BitCount && i < 64; i++)
        {
            if (bitString[i])
                raw |= 1UL << i;
        }

        return (T)Enum.ToObject(typeof(T), raw);
    }

    /// <summary>
    /// Builds a bit-indexed name array for BACnet named bit strings whose wire bits may have gaps.
    /// Index <c>i</c> corresponds to bit <c>i</c> on the wire; unused bits are empty strings.
    /// </summary>
    public static string[] ToBitIndexedNames<T>(int bitCount) where T : struct, Enum
    {
        var names = new string[bitCount];
        Array.Fill(names, string.Empty);
        foreach (T item in Enum.GetValues<T>())
        {
            ulong flagVal = Convert.ToUInt64(item);
            if (flagVal == 0)
                continue;

            if ((flagVal & (flagVal - 1)) != 0)
                continue;

            int bitIndex = System.Numerics.BitOperations.TrailingZeroCount(flagVal);
            if (bitIndex < bitCount)
                names[bitIndex] = item.ToString();
        }

        return names;
    }
}
