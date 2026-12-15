using System;
using Bacnet.Core;

namespace Bacnet.IO;

/// <summary>
/// Helper extensions for writing context-tagged primitives to a BacnetWriter.
/// </summary>
public static class BacnetWriterExtensions
{
    public static bool TryWriteBooleanContext(ref this BacnetWriter writer, byte tagNumber, bool value)
    {
        return writer.TryWriteContextTag(tagNumber, value ? 1u : 0u);
    }

    public static bool TryWriteContextSigned(ref this BacnetWriter writer, byte tagNumber, long value)
    {
        uint len = 1;
        long temp = value >= 0 ? value : ~value;
        while (temp > 0x7F) { len++; temp >>= 8; }

        if (!writer.TryWriteContextTag(tagNumber, len)) return false;
        
        for (int i = 0; i < len; i++)
        {
            if (!writer.TryWriteByte((byte)(value >> (int)((len - 1 - i) * 8)))) return false;
        }
        return true;
    }

    public static bool TryWriteContextReal(ref this BacnetWriter writer, byte tagNumber, float value)
    {
        if (!writer.TryWriteContextTag(tagNumber, 4)) return false;
        uint raw = (uint)BitConverter.SingleToInt32Bits(value);
        if (!writer.TryWriteByte((byte)(raw >> 24))) return false;
        if (!writer.TryWriteByte((byte)(raw >> 16))) return false;
        if (!writer.TryWriteByte((byte)(raw >> 8))) return false;
        return writer.TryWriteByte((byte)raw);
    }

    public static bool TryWriteContextDouble(ref this BacnetWriter writer, byte tagNumber, double value)
    {
        if (!writer.TryWriteContextTag(tagNumber, 8)) return false;
        ulong raw = (ulong)BitConverter.DoubleToInt64Bits(value);
        for (int i = 7; i >= 0; i--)
        {
            if (!writer.TryWriteByte((byte)(raw >> (i * 8)))) return false;
        }
        return true;
    }

    public static bool TryWriteContextTime(ref this BacnetWriter writer, byte tagNumber, BacnetTime time)
    {
        if (!writer.TryWriteContextTag(tagNumber, 4)) return false;
        if (!writer.TryWriteByte(time.Hour)) return false;
        if (!writer.TryWriteByte(time.Minute)) return false;
        if (!writer.TryWriteByte(time.Second)) return false;
        return writer.TryWriteByte(time.Hundredths);
    }

    public static bool TryWriteContextBitString(ref this BacnetWriter writer, byte tagNumber, BacnetBitString bitString)
    {
        uint totalLen = (uint)(bitString.ByteCount + 1);
        if (!writer.TryWriteContextTag(tagNumber, totalLen)) return false;
        if (!writer.TryWriteByte(bitString.UnusedBits)) return false;
        if (bitString.ByteCount > 0)
        {
            byte[] bytes = new byte[bitString.ByteCount];
            bitString.CopyWireBytesTo(bytes);
            return writer.TryWriteBytes(bytes);
        }
        return true;
    }
}
