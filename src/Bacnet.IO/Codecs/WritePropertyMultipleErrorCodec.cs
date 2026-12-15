using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes WritePropertyMultiple-Error:
/// error-type [0] Error, first-failed-write-attempt [1] BACnetObjectPropertyReference.
/// </summary>
public static class WritePropertyMultipleErrorCodec
{
    public static bool TryEncode(ref BacnetWriter writer, WritePropertyMultipleError error)
    {
        if (!BacnetErrorCodec.TryEncodeContext(ref writer, 0, error.Error)) return false;
        if (!writer.TryWriteOpeningTag(1)) return false;
        if (!BacnetObjectPropertyReferenceCodec.TryEncode(ref writer, error.FirstFailedWriteAttempt)) return false;
        if (!writer.TryWriteClosingTag(1)) return false;
        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out WritePropertyMultipleError error)
    {
        error = default;
        if (!BacnetErrorCodec.TryDecodeContext(ref reader, 0, out var bacnetError)) return false;
        if (!reader.TryReadOpeningTag(1)) return false;
        if (!BacnetObjectPropertyReferenceCodec.TryDecode(ref reader, out var reference)) return false;
        if (!reader.TryReadClosingTag(1)) return false;
        error = new WritePropertyMultipleError(bacnetError, reference);
        return true;
    }
}
