using System;
using System.Collections.Generic;
using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Handles serialization and deserialization of UnconfirmedCOVNotification requests.
/// Defined in ASHRAE 135 Clause 13.5.
/// </summary>
public static class CovNotificationCodec
{
    public static bool TryEncodeUnconfirmed(
        ref BacnetWriter writer,
        uint subscriberProcessId,
        BacnetObjectId initiatingDeviceId,
        BacnetObjectId monitoredObjectId,
        uint timeRemaining,
        ReadOnlySpan<BacnetPropertyValue> values) =>
        TryEncodeNotificationBody(ref writer, subscriberProcessId, initiatingDeviceId, monitoredObjectId, timeRemaining, values);

    public static bool TryEncodeConfirmed(
        ref BacnetWriter writer,
        uint subscriberProcessId,
        BacnetObjectId initiatingDeviceId,
        BacnetObjectId monitoredObjectId,
        uint timeRemaining,
        ReadOnlySpan<BacnetPropertyValue> values) =>
        TryEncodeNotificationBody(ref writer, subscriberProcessId, initiatingDeviceId, monitoredObjectId, timeRemaining, values);

    private static bool TryEncodeNotificationBody(
        ref BacnetWriter writer,
        uint subscriberProcessId,
        BacnetObjectId initiatingDeviceId,
        BacnetObjectId monitoredObjectId,
        uint timeRemaining,
        ReadOnlySpan<BacnetPropertyValue> values)
    {
        // [0] subscriberProcessIdentifier
        if (!writer.TryWriteContextUnsigned(0, subscriberProcessId)) return false;

        // [1] initiatingDeviceIdentifier
        if (!writer.TryWriteContextObjectId(1, initiatingDeviceId)) return false;

        // [2] monitoredObjectIdentifier
        if (!writer.TryWriteContextObjectId(2, monitoredObjectId)) return false;

        // [3] timeRemaining
        if (!writer.TryWriteContextUnsigned(3, timeRemaining)) return false;

        // [4] listOfValues (SEQUENCE OF BACnetPropertyValue)
        if (!writer.TryWriteOpeningTag(4)) return false;
        for (int i = 0; i < values.Length; i++)
        {
            if (!TryEncodePropertyValue(ref writer, values[i])) return false;
        }
        if (!writer.TryWriteClosingTag(4)) return false;

        return true;
    }

    private static bool TryEncodePropertyValue(ref BacnetWriter writer, BacnetPropertyValue propValue)
    {
        // [0] propertyIdentifier
        if (!writer.TryWriteContextEnumerated(0, (uint)propValue.PropertyIdentifier)) return false;

        // [1] propertyArrayIndex (OPTIONAL)
        if (propValue.PropertyArrayIndex.HasValue)
        {
            if (!writer.TryWriteContextUnsigned(1, propValue.PropertyArrayIndex.Value)) return false;
        }

        // [2] value (ABSTRACT-SYNTAX.&Type)
        if (!writer.TryWriteOpeningTag(2)) return false;
        var vals = propValue.Values.Span;
        for (int i = 0; i < vals.Length; i++)
        {
            if (!BacnetValueCodec.TryWriteApplicationValue(ref writer, vals[i])) return false;
        }
        if (!writer.TryWriteClosingTag(2)) return false;

        // [3] statusFlags (OPTIONAL)
        // Note: For now we omit statusFlags in standard COV notifications, or support it if needed.
        return true;
    }

    public static bool TryDecodeUnconfirmed(
        ref BacnetReader reader,
        out uint subscriberProcessId,
        out BacnetObjectId initiatingDeviceId,
        out BacnetObjectId monitoredObjectId,
        out uint timeRemaining,
        out BacnetPropertyValue[] values) =>
        TryDecodeNotificationBody(ref reader, out subscriberProcessId, out initiatingDeviceId, out monitoredObjectId, out timeRemaining, out values);

    public static bool TryDecodeConfirmed(
        ref BacnetReader reader,
        out uint subscriberProcessId,
        out BacnetObjectId initiatingDeviceId,
        out BacnetObjectId monitoredObjectId,
        out uint timeRemaining,
        out BacnetPropertyValue[] values) =>
        TryDecodeNotificationBody(ref reader, out subscriberProcessId, out initiatingDeviceId, out monitoredObjectId, out timeRemaining, out values);

    private static bool TryDecodeNotificationBody(
        ref BacnetReader reader,
        out uint subscriberProcessId,
        out BacnetObjectId initiatingDeviceId,
        out BacnetObjectId monitoredObjectId,
        out uint timeRemaining,
        out BacnetPropertyValue[] values)
    {
        subscriberProcessId = 0;
        initiatingDeviceId = default;
        monitoredObjectId = default;
        timeRemaining = 0;
        values = Array.Empty<BacnetPropertyValue>();

        // [0] subscriberProcessIdentifier
        if (!reader.TryReadContextUnsigned(0, out ulong procIdVal)) return false;
        subscriberProcessId = (uint)procIdVal;

        // [1] initiatingDeviceIdentifier
        if (!reader.TryReadTag(out var tag1) || tag1.TagNumber != 1 || !tag1.IsContextSpecific) return false;
        if (!reader.TryReadObjectId(out initiatingDeviceId)) return false;

        // [2] monitoredObjectIdentifier
        if (!reader.TryReadTag(out var tag2) || tag2.TagNumber != 2 || !tag2.IsContextSpecific) return false;
        if (!reader.TryReadObjectId(out monitoredObjectId)) return false;

        // [3] timeRemaining
        if (!reader.TryReadContextUnsigned(3, out ulong timeVal)) return false;
        timeRemaining = (uint)timeVal;

        // [4] listOfValues
        if (!reader.TryReadTag(out var tag4) || tag4.TagNumber != 4 || !tag4.IsOpeningTag) return false;
        var valuesList = new List<BacnetPropertyValue>();
        while (reader.RemainingBytes > 0)
        {
            if (reader.TryPeekTag(out var next) && next.IsClosingTagOf(4))
            {
                reader.TryReadTag(out _);
                break;
            }

            if (!TryDecodePropertyValue(ref reader, out var prop)) return false;
            valuesList.Add(prop);
        }

        values = valuesList.ToArray();
        return true;
    }

    private static bool TryDecodePropertyValue(ref BacnetReader reader, out BacnetPropertyValue propVal)
    {
        propVal = default;
        uint propRaw = 0;
        uint? arrayIndex = null;
        var valuesList = new List<BacnetValue>();

        // [0] propertyIdentifier
        if (!reader.TryReadTag(out var tag) || tag.TagNumber != 0 || !tag.IsContextSpecific) return false;
        if (!reader.TryReadEnumerated(tag.LengthValueType, out propRaw)) return false;

        // [1] propertyArrayIndex (OPTIONAL)
        if (reader.TryPeekTag(out tag) && tag.TagNumber == 1 && tag.IsContextSpecific)
        {
            reader.TryReadTag(out _);
            if (!reader.TryReadUnsigned(tag.LengthValueType, out ulong idx)) return false;
            arrayIndex = (uint)idx;
        }

        // [2] value
        if (!reader.TryReadTag(out tag) || tag.TagNumber != 2 || !tag.IsOpeningTag) return false;
        while (reader.RemainingBytes > 0)
        {
            if (reader.TryPeekTag(out var next) && next.IsClosingTagOf(2))
            {
                reader.TryReadTag(out _);
                break;
            }

            if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var val)) return false;
            valuesList.Add(val);
        }

        var propRef = arrayIndex.HasValue 
            ? new BacnetPropertyReference((BacnetPropertyIdentifier)propRaw, arrayIndex.Value)
            : new BacnetPropertyReference((BacnetPropertyIdentifier)propRaw);

        propVal = new BacnetPropertyValue(propRef, valuesList.ToArray());
        return true;
    }
}
