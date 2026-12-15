using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetPrescale SEQUENCE values.
/// <para>
/// BACnetPrescale ::= SEQUENCE {
///     multiplier     [0] Unsigned,
///     modulo-divide  [1] Unsigned
/// }
/// </para>
/// </summary>
public static class BacnetPrescaleCodec
{
    public static bool TryDecode(ref BacnetReader reader, out BacnetPrescale prescale)
    {
        prescale = default;
        var backup = reader;

        if (!reader.TryReadContextUnsigned(0, out ulong multiplier))
        {
            reader = backup;
            return false;
        }

        if (!reader.TryReadContextUnsigned(1, out ulong moduloDivide))
        {
            reader = backup;
            return false;
        }

        if (multiplier > uint.MaxValue || moduloDivide > uint.MaxValue)
        {
            reader = backup;
            return false;
        }

        prescale = new BacnetPrescale((uint)multiplier, (uint)moduloDivide);
        return true;
    }

    public static bool TryEncode(ref BacnetWriter writer, BacnetPrescale prescale)
    {
        if (!writer.TryWriteContextUnsigned(0, prescale.Multiplier))
            return false;
        return writer.TryWriteContextUnsigned(1, prescale.ModuloDivide);
    }
}
