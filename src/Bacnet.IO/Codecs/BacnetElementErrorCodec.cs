using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes the CreateObject-Error and ChangeList-Error bodies:
/// error-type [0] Error, first-failed-element-number [1] Unsigned.
/// </summary>
public static class BacnetElementErrorCodec
{
    /// <summary>Encodes the error body.</summary>
    public static bool TryEncode(ref BacnetWriter writer, BacnetElementError error)
    {
        if (!BacnetErrorCodec.TryEncodeContext(ref writer, 0, error.Error)) return false;
        return writer.TryWriteContextUnsigned(1, error.FirstFailedElementNumber);
    }

    /// <summary>Decodes the error body. The reader is left unchanged on failure.</summary>
    public static bool TryDecode(ref BacnetReader reader, out BacnetElementError error)
    {
        error = default;
        var backup = reader;

        if (!BacnetErrorCodec.TryDecodeContext(ref reader, 0, out var bacnetError)) { reader = backup; return false; }
        if (!reader.TryReadTag(out var tag) || !tag.IsContextSpecific || tag.TagNumber != 1 || tag.IsOpeningTag || tag.IsClosingTag)
        {
            reader = backup;
            return false;
        }
        if (!reader.TryReadUnsigned(tag.LengthValueType, out ulong element) || element > uint.MaxValue)
        {
            reader = backup;
            return false;
        }

        error = new BacnetElementError(bacnetError, (uint)element);
        return true;
    }
}

/// <summary>
/// Decodes the body of an Error-PDU (everything after the service choice) for any confirmed service.
/// </summary>
public static class BacnetErrorPduBodyCodec
{
    /// <summary>
    /// Decodes the error body for <paramref name="service"/> and returns its class/code pair.
    /// Service-specific bodies (WritePropertyMultiple, CreateObject, AddListElement, RemoveListElement)
    /// are tried first, falling back to a plain Error so that peers using the simple form still decode.
    /// </summary>
    public static bool TryDecode(
        ref BacnetReader reader,
        BacnetConfirmedServiceChoice service,
        out BacnetError error,
        out WritePropertyMultipleError? writePropertyMultipleError,
        out BacnetElementError? elementError)
    {
        error = default;
        writePropertyMultipleError = null;
        elementError = null;

        if (service == BacnetConfirmedServiceChoice.WritePropertyMultiple)
        {
            var backup = reader;
            if (WritePropertyMultipleErrorCodec.TryDecode(ref reader, out var wpm))
            {
                writePropertyMultipleError = wpm;
                error = wpm.Error;
                return true;
            }
            reader = backup;
        }
        else if (BacnetElementError.AppliesTo(service))
        {
            if (BacnetElementErrorCodec.TryDecode(ref reader, out var element))
            {
                elementError = element;
                error = element.Error;
                return true;
            }
        }

        return BacnetErrorCodec.TryDecode(ref reader, out error);
    }

    /// <summary>Decodes the error body for <paramref name="service"/>, returning only the class/code pair.</summary>
    public static bool TryDecode(ref BacnetReader reader, BacnetConfirmedServiceChoice service, out BacnetError error) =>
        TryDecode(ref reader, service, out error, out _, out _);
}
