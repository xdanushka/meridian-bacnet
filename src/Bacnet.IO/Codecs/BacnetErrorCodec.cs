using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Handles encoding and decoding of BACnet Error structures.
/// Defined in ASHRAE 135 Clause 18.
/// </summary>
public static class BacnetErrorCodec
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetError error)
    {
        if (!writer.TryWriteEnumerated((uint)error.ErrorClass)) return false;
        if (!writer.TryWriteEnumerated((uint)error.ErrorCode)) return false;
        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetError error)
    {
        error = default;
        if (!reader.TryReadTag(out var classTag)) return false;
        if (!reader.TryReadEnumerated(classTag.LengthValueType, out uint errorClass)) return false;
        
        if (!reader.TryReadTag(out var codeTag)) return false;
        if (!reader.TryReadEnumerated(codeTag.LengthValueType, out uint errorCode)) return false;
        
        error = new BacnetError((ushort)errorClass, (ushort)errorCode);
        return true;
    }

    /// <summary>
    /// Encodes an error wrapped in context-specific tags.
    /// </summary>
    public static bool TryEncodeContext(ref BacnetWriter writer, byte tagNumber, BacnetError error)
    {
        if (!writer.TryWriteOpeningTag(tagNumber)) return false;
        if (!TryEncode(ref writer, error)) return false;
        if (!writer.TryWriteClosingTag(tagNumber)) return false;
        return true;
    }

    /// <summary>
    /// Decodes an error wrapped in context-specific opening/closing tags.
    /// </summary>
    public static bool TryDecodeContext(ref BacnetReader reader, byte tagNumber, out BacnetError error)
    {
        error = default;
        if (!reader.TryReadOpeningTag(tagNumber)) return false;
        if (!TryDecode(ref reader, out error)) return false;
        if (!reader.TryReadClosingTag(tagNumber)) return false;
        return true;
    }
}
