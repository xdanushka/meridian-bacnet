using System;
using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetAddress SEQUENCE values.
/// <para>
/// BACnetAddress ::= SEQUENCE {
///     network-number  Unsigned16,
///     mac-address     OCTET STRING
/// }
/// </para>
/// </summary>
public static class BacnetAddressCodec
{
    /// <summary>
    /// Attempts to decode a BACnetAddress from the current reader position.
    /// Does NOT expect an opening tag; it decodes the SEQUENCE body.
    /// </summary>
    public static bool TryDecode(ref BacnetReader reader, out BacnetAddress address)
    {
        address = default;

        // 1. network-number (Application Tag 2: Unsigned, or primitive)
        if (!reader.TryReadTag(out var netTag) || netTag.TagNumber != (byte)BacnetApplicationTags.UnsignedInt)
            return false;
        if (!reader.TryReadUnsigned(netTag.LengthValueType, out ulong netNum)) return false;

        // 2. mac-address (Application Tag 6: OctetString)
        if (!reader.TryReadTag(out var macTag) || macTag.TagNumber != (byte)BacnetApplicationTags.OctetString)
            return false;
        if (!reader.TryReadOctetString(macTag.LengthValueType, out byte[] mac)) return false;

        address = new BacnetAddress((ushort)netNum, mac);
        return true;
    }

    /// <summary>
    /// Attempts to decode a BACnetAddress from the current reader position assuming it's
    /// sent as flat application tags (Unsigned + Octet String) without a sequence wrapper.
    /// </summary>
    public static bool TryDecodeFlat(ref BacnetReader reader, out BacnetAddress address)
    {
        address = default;
        var backup = reader;

        // 1. network-number (Application Tag 2: Unsigned)
        if (!reader.TryReadTag(out var netTag) || netTag.TagNumber != (byte)BacnetApplicationTags.UnsignedInt || netTag.Class != BacnetTagClass.Application)
        {
            reader = backup;
            return false;
        }
        if (!reader.TryReadUnsigned(netTag.LengthValueType, out ulong netNum))
        {
            reader = backup;
            return false;
        }

        // 2. mac-address (Application Tag 6: OctetString)
        if (!reader.TryReadTag(out var macTag) || macTag.TagNumber != (byte)BacnetApplicationTags.OctetString || macTag.Class != BacnetTagClass.Application)
        {
            reader = backup;
            return false;
        }
        if (!reader.TryReadOctetString(macTag.LengthValueType, out byte[] mac))
        {
            reader = backup;
            return false;
        }

        address = new BacnetAddress((ushort)netNum, mac);
        return true;
    }

    /// <summary>
    /// Encodes a BACnetAddress into the writer buffer as a sequence of application tags.
    /// </summary>
    public static bool TryEncode(ref BacnetWriter writer, BacnetAddress address)
    {
        if (!writer.TryWriteUnsigned(address.NetworkNumber)) return false;
        if (!writer.TryWriteOctetString(address.GetMacBytes())) return false;
        return true;
    }
}
