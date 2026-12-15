using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Codec for encoding and decoding BACnet UtcTimeSynchronization requests.
/// </summary>
public static class UtcTimeSynchronization
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetUnconfirmedServiceRequest.UtcTimeSynchronization request)
    {
        return BacnetDateTimeCodec.TryEncode(ref writer, request.Time);
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetUnconfirmedServiceRequest.UtcTimeSynchronization? request)
    {
        request = null;
        if (!BacnetDateTimeCodec.TryDecode(ref reader, out var dateTime)) return false;
        request = new BacnetUnconfirmedServiceRequest.UtcTimeSynchronization(dateTime);
        return true;
    }
}
