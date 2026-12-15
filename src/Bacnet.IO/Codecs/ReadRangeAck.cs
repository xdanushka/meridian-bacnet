using System;
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Handles encoding and decoding of BACnet Read-Range ACKs.
/// </summary>
public static class ReadRangeAck
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetConfirmedServiceAck.ReadRange ack)
    {
        // [0] objectIdentifier
        if (!writer.TryWriteContextObjectId(0, ack.ObjectIdentifier)) return false;

        // [1] propertyIdentifier
        if (!writer.TryWriteContextEnumerated(1, (uint)ack.PropertyIdentifier)) return false;
        
        // [2] propertyArrayIndex (optional)
        if (ack.PropertyArrayIndex.HasValue)
        {
            if (!writer.TryWriteContextUnsigned(2, ack.PropertyArrayIndex.Value)) return false;
        }

        // [3] resultFlags
        var flagsBitString = ack.ResultFlags.ToBitString(3);
        if (!writer.TryWriteContextBitString(3, flagsBitString)) return false;

        // [4] itemCount
        if (!writer.TryWriteContextUnsigned(4, ack.ItemCount)) return false;

        // [5] itemData (SEQUENCE OF Any)
        if (!writer.TryWriteOpeningTag(5)) return false;
        var data = ack.ItemData.Span;
        for (int i = 0; i < data.Length; i++)
        {
            if (!BacnetValueCodec.TryWriteApplicationValue(ref writer, data[i])) return false;
        }
        if (!writer.TryWriteClosingTag(5)) return false;

        // [6] firstSequenceNumber (optional)
        if (ack.FirstSequenceNumber.HasValue)
        {
            if (!writer.TryWriteContextUnsigned(6, ack.FirstSequenceNumber.Value)) return false;
        }

        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetConfirmedServiceAck.ReadRange? ack)
    {
        ack = null;
        var backup = reader;

        BacnetObjectId objectId = default;
        BacnetPropertyIdentifier propertyId = default;
        uint? arrayIndex = null;
        BacnetResultFlags resultFlags = BacnetResultFlags.None;
        uint itemCount = 0;
        uint? firstSequenceNumber = null;
        BacnetValue[] itemData = Array.Empty<BacnetValue>();

        bool hasObjectId = false;
        bool hasPropertyId = false;
        bool hasResultFlags = false;
        bool hasItemCount = false;
        bool hasItemData = false;

        while (reader.RemainingBytes > 0)
        {
            if (!reader.TryReadTag(out var tag))
                break;

            if (!tag.IsContextSpecific)
            {
                reader = backup;
                return false;
            }

            switch (tag.TagNumber)
            {
                case 0:
                    if (!reader.TryReadObjectId(out objectId)) { reader = backup; return false; }
                    hasObjectId = true;
                    break;
                case 1:
                    if (!reader.TryReadEnumerated(tag.LengthValueType, out uint propId)) { reader = backup; return false; }
                    propertyId = (BacnetPropertyIdentifier)propId;
                    hasPropertyId = true;
                    break;
                case 2:
                    if (!reader.TryReadUnsigned(tag.LengthValueType, out ulong idx)) { reader = backup; return false; }
                    arrayIndex = (uint)idx;
                    break;
                case 3:
                    if (!TryReadTaggedBitString(ref reader, tag.LengthValueType, out var flagsBits)) { reader = backup; return false; }
                    resultFlags = flagsBits.ToFlags<BacnetResultFlags>();
                    hasResultFlags = true;
                    break;
                case 4:
                    if (!reader.TryReadUnsigned(tag.LengthValueType, out ulong count)) { reader = backup; return false; }
                    itemCount = (uint)count;
                    hasItemCount = true;
                    break;
                case 5:
                    if (!tag.IsOpeningTag) { reader = backup; return false; }

                    var items = new System.Collections.Generic.List<BacnetValue>();
                    while (reader.TryPeekTag(out var itemTag) && !itemTag.IsClosingTagOf(5))
                    {
                        if (BacnetLogRecordCodec.TryDecode(ref reader, out var logRecord) && logRecord != null)
                        {
                            items.Add(new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, logRecord));
                            continue;
                        }

                        if (BacnetValueCodec.TryReadApplicationValue(ref reader, out var appValue))
                        {
                            items.Add(appValue);
                            continue;
                        }

                        reader = backup;
                        return false;
                    }

                    if (!reader.TryReadClosingTag(5)) { reader = backup; return false; }
                    itemData = items.ToArray();
                    hasItemData = true;
                    break;
                case 6:
                    if (!reader.TryReadUnsigned(tag.LengthValueType, out ulong seq)) { reader = backup; return false; }
                    firstSequenceNumber = (uint)seq;
                    break;
                default:
                    if (!reader.TryReadBytes((int)tag.LengthValueType, out _)) { reader = backup; return false; }
                    break;
            }
        }

        if (!hasObjectId || !hasPropertyId || !hasResultFlags || !hasItemCount || !hasItemData)
        {
            reader = backup;
            return false;
        }

        ack = new BacnetConfirmedServiceAck.ReadRange(
            objectId,
            propertyId,
            resultFlags,
            itemCount,
            itemData,
            arrayIndex,
            firstSequenceNumber);
        return true;
    }

    private static bool TryReadTaggedBitString(ref BacnetReader reader, uint length, out BacnetBitString bitString)
    {
        bitString = default;
        if (length == 0)
            return false;

        if (!reader.TryReadBytes((int)length, out var bytes))
            return false;

        bitString = BacnetBitString.FromWireBytes(bytes[0], bytes.Slice(1));
        return true;
    }
}
