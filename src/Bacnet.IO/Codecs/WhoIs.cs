using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Handles encoding and decoding of BACnet Who-Is requests.
/// </summary>
public static class WhoIs
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetUnconfirmedServiceRequest.WhoIs request)
    {
        if (request.LowLimit.HasValue && request.HighLimit.HasValue)
        {
            if (!writer.TryWriteContextUnsigned(0, request.LowLimit.Value)) return false;
            if (!writer.TryWriteContextUnsigned(1, request.HighLimit.Value)) return false;
        }
        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetUnconfirmedServiceRequest.WhoIs? request)
    {
        request = null;
        uint? lowLimit = null;
        uint? highLimit = null;

        while (reader.RemainingBytes > 0)
        {
            if (!reader.TryReadTag(out var tag)) break;

            if (tag.IsContextSpecific && tag.TagNumber == 0)
            {
                if (!reader.TryReadUnsigned(tag.LengthValueType, out ulong value)) return false;
                lowLimit = (uint)value;
            }
            else if (tag.IsContextSpecific && tag.TagNumber == 1)
            {
                if (!reader.TryReadUnsigned(tag.LengthValueType, out ulong value)) return false;
                highLimit = (uint)value;
            }
            else
            {
                // Unrecognized basic tag, skip the payload
                if (!reader.TryReadBytes((int)tag.LengthValueType, out _)) return false;
            }
        }

        try
        {
            // Constructor handles the logic of ensuring both or neither limits are provided
            request = new BacnetUnconfirmedServiceRequest.WhoIs(lowLimit, highLimit);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
