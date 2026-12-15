using System;
using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetAddressBinding SEQUENCE values.
/// <para>
/// BACnetAddressBinding ::= SEQUENCE {
///     deviceIdentifier    [0] BACnetObjectIdentifier,
///     deviceAddress       [1] BACnetAddress
/// }
/// </para>
/// </summary>
public static class BacnetAddressBindingCodec
{
    /// <summary>
    /// Attempts to decode a BACnetAddressBinding from the current reader position.
    /// Expects flat encoding with application tags (ObjectId, Net, MAC).
    /// </summary>
    public static bool TryDecode(ref BacnetReader reader, out BacnetAddressBinding binding)
    {
        return TryDecodeFlat(ref reader, out binding);
    }

    /// <summary>
    /// Attempts to decode a BACnetAddressBinding from the current reader position
    /// assuming it's sent as a flat list of application-tagged primitives (ObjectId, Net, MAC).
    /// </summary>
    public static bool TryDecodeFlat(ref BacnetReader reader, out BacnetAddressBinding binding)
    {
        binding = default;
        var backup = reader;

        // 1. deviceIdentifier (Application Tag 12: ObjectId)
        if (!reader.TryReadTag(out var devIdTag) || devIdTag.TagNumber != (byte)BacnetApplicationTags.ObjectId || devIdTag.Class != BacnetTagClass.Application)
        {
            reader = backup;
            return false;
        }
        if (!reader.TryReadObjectId(out var deviceId))
        {
            reader = backup;
            return false;
        }

        // 2. deviceAddress (Flat: Net, MAC)
        if (!BacnetAddressCodec.TryDecode(ref reader, out var address))
        {
            reader = backup;
            return false;
        }

        binding = new BacnetAddressBinding(deviceId, address);
        return true;
    }

    /// <summary>
    /// Encodes a BACnetAddressBinding into the writer buffer.
    /// </summary>
    public static bool TryEncode(ref BacnetWriter writer, BacnetAddressBinding binding)
    {
        // deviceIdentifier
        if (!writer.TryWriteObjectId(binding.DeviceIdentifier)) return false;

        // deviceAddress
        if (!BacnetAddressCodec.TryEncode(ref writer, binding.DeviceAddress)) return false;

        return true;
    }
}
