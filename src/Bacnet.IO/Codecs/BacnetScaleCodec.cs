using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetScale CHOICE values.
/// <para>
/// BACnetScale ::= CHOICE {
///     float-scale   [0] REAL,
///     integer-scale [1] INTEGER
/// }
/// </para>
/// </summary>
public static class BacnetScaleCodec
{
    public static bool TryDecode(ref BacnetReader reader, out BacnetScale scale)
    {
        scale = default;
        if (!reader.TryPeekTag(out var tag) || !tag.IsContextSpecific)
            return false;

        switch (tag.TagNumber)
        {
            case 0:
                if (!reader.TryReadContextReal(0, out float floatScale))
                    return false;
                scale = BacnetScale.FromFloat(floatScale);
                return true;
            case 1:
                if (!reader.TryReadContextSigned(1, out long integerScale))
                    return false;
                if (integerScale < int.MinValue || integerScale > int.MaxValue)
                    return false;
                scale = BacnetScale.FromInteger((int)integerScale);
                return true;
            default:
                return false;
        }
    }

    public static bool TryEncode(ref BacnetWriter writer, BacnetScale scale)
    {
        return scale.Choice switch
        {
            BacnetScaleChoice.FloatScale => writer.TryWriteContextReal(0, scale.FloatScale),
            BacnetScaleChoice.IntegerScale => writer.TryWriteContextSigned(1, scale.IntegerScale),
            _ => false
        };
    }
}
