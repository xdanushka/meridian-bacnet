using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Codec for encoding and decoding BACnet TimeSynchronization requests.
/// </summary>
public static class TimeSynchronization
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetUnconfirmedServiceRequest.TimeSynchronization request)
    {
        return BacnetDateTimeCodec.TryEncode(ref writer, request.Time);
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetUnconfirmedServiceRequest.TimeSynchronization? request)
    {
        request = null;
        if (!BacnetDateTimeCodec.TryDecode(ref reader, out var dateTime)) return false;
        request = new BacnetUnconfirmedServiceRequest.TimeSynchronization(dateTime);
        return true;
    }
}
