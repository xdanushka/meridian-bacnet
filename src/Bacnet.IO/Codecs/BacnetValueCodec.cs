using System;
using System.Collections.Generic;
using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Handles encoding and decoding of application-tagged BACnet values (ASN.1 BER).
/// This is used for the 'ANY' or 'ABSTRACT-SYNTAX.&Type' fields on the wire.
/// </summary>
public static class BacnetValueCodec
{
    public static bool TryWriteApplicationValue(ref BacnetWriter writer, BacnetValue value)
    {
        switch (value.Tag)
        {
            case BacnetApplicationTags.Null:
                return writer.TryWriteApplicationTag(BacnetApplicationTags.Null, 0);
            case BacnetApplicationTags.Boolean:
                return writer.TryWriteBoolean((bool)value.RawValue!);
            case BacnetApplicationTags.UnsignedInt:
                return writer.TryWriteUnsigned(Convert.ToUInt64(value.RawValue));
            case BacnetApplicationTags.SignedInt:
                return writer.TryWriteSigned(Convert.ToInt64(value.RawValue));
            case BacnetApplicationTags.Real:
                return writer.TryWriteReal((float)value.RawValue!);
            case BacnetApplicationTags.Double:
                return writer.TryWriteDouble((double)value.RawValue!);
            case BacnetApplicationTags.OctetString:
                return writer.TryWriteOctetString((byte[])value.RawValue!);
            case BacnetApplicationTags.CharacterString:
                return writer.TryWriteCharacterString((string)value.RawValue!);
            case BacnetApplicationTags.BitString:
                return writer.TryWriteBitString((BacnetBitString)value.RawValue!);
            case BacnetApplicationTags.Enumerated:
                return writer.TryWriteEnumerated(Convert.ToUInt32(value.RawValue));
            case BacnetApplicationTags.Date:
                return writer.TryWriteDate((BacnetDate)value.RawValue!);
            case BacnetApplicationTags.Time:
                return writer.TryWriteTime((BacnetTime)value.RawValue!);
            case BacnetApplicationTags.ObjectId:
                return writer.TryWriteObjectId((BacnetObjectId)value.RawValue!);
            case BacnetApplicationTags.DateTime:
                if (value.RawValue is BacnetTimeStamp ts)
                {
                    return BacnetTimeStampCodec.TryEncode(ref writer, ts);
                }
                else if (value.RawValue is BacnetDateTime dt)
                {
                    return BacnetDateTimeCodec.TryEncode(ref writer, dt);
                }
                return false;
            case BacnetApplicationTags.ContextSpecificEncoded:
                if (value.RawValue is BacnetObjectId[] objectIds)
                {
                    foreach (var oid in objectIds)
                    {
                        if (!writer.TryWriteObjectId(oid)) return false;
                    }
                    return true;
                }
                else if (value.RawValue is BacnetPropertyIdentifier[] propIds)
                {
                    foreach (var pid in propIds)
                    {
                        if (!writer.TryWriteEnumerated((uint)pid)) return false;
                    }
                    return true;
                }
                else if (value.RawValue is uint[] uints)
                {
                    foreach (var u in uints)
                    {
                        if (!writer.TryWriteUnsigned(u)) return false;
                    }
                    return true;
                }
                else if (value.RawValue is BacnetValue[] values)
                {
                    foreach (var val in values)
                    {
                        if (!TryWriteApplicationValue(ref writer, val)) return false;
                    }
                    return true;
                }
                else if (value.RawValue is string[] strs)
                {
                    foreach (var s in strs)
                    {
                        if (!writer.TryWriteCharacterString(s)) return false;
                    }
                    return true;
                }
                else if (value.RawValue is BacnetAddressBinding[] bindings)
                {
                    foreach (var binding in bindings)
                    {
                        if (!BacnetAddressBindingCodec.TryEncode(ref writer, binding)) return false;
                    }
                    return true;
                }
                else if (value.RawValue is BacnetCOVSubscription[] subscriptions)
                {
                    foreach (var sub in subscriptions)
                    {
                        if (!BacnetCOVSubscriptionCodec.TryEncode(ref writer, sub)) return false;
                    }
                    return true;
                }
                else if (value.RawValue is BacnetActionList[] actionLists)
                {
                    for (int i = 0; i < actionLists.Length; i++)
                    {
                        if (!writer.TryWriteOpeningTag((byte)i)) return false;
                        if (!BacnetActionListCodec.TryEncode(ref writer, actionLists[i])) return false;
                        if (!writer.TryWriteClosingTag((byte)i)) return false;
                    }
                    return true;
                }
                else if (value.RawValue is BacnetNameValue[] nameValues)
                {
                    for (int i = 0; i < nameValues.Length; i++)
                    {
                        if (!BacnetNameValueCodec.TryEncodeWrapped(ref writer, (byte)i, nameValues[i])) return false;
                    }
                    return true;
                }
                else if (value.RawValue is BacnetDailySchedule[] weeklySchedule)
                {
                    if (weeklySchedule.Length != 7) return false; // BACnetARRAY[7] — enforce the fixed size

                    for (int i = 0; i < weeklySchedule.Length; i++)
                    {
                        
                        if (!BacnetDailyScheduleCodec.TryEncode(ref writer, weeklySchedule[i])) return false;
                    }

                    return true;
                }
                else if (value.RawValue is BacnetSpecialEvent[] exceptionSchedule)
                {
                    foreach (var ev in exceptionSchedule)
                    {
                        if (!BacnetSpecialEventCodec.TryEncode(ref writer, ev)) return false;
                    }
                    return true;
                }
                else if (value.RawValue is BacnetDailySchedule dailySchedule)
                {
                    return BacnetDailyScheduleCodec.TryEncode(ref writer, dailySchedule);
                }
                else if (value.RawValue is BacnetSpecialEvent specialEvent)
                {
                    return BacnetSpecialEventCodec.TryEncode(ref writer, specialEvent);
                }
                else if (value.RawValue is BacnetDeviceObjectPropertyReference[] targetReferences)
                {
                    // Encode as a flat LIST OF BACnetDeviceObjectPropertyReference (same pattern as
                    // Recipient_List / Date_List). Per-element [0],[1],… list index wrappers collide
                    // with sequence field [3] deviceIdentifier when index >= 3 and break decoders.
                    foreach (var reference in targetReferences)
                    {
                        if (!BacnetDeviceObjectPropertyReferenceCodec.TryEncode(ref writer, reference))
                            return false;
                    }
                    return true;
                }
                else if (value.RawValue is BacnetDeviceObjectPropertyReference singleReference)
                {
                    return BacnetDeviceObjectPropertyReferenceCodec.TryEncode(ref writer, singleReference);
                }
                else if (value.RawValue is BacnetObjectPropertyReference objPropRef)
                {
                    return BacnetObjectPropertyReferenceCodec.TryEncode(ref writer, objPropRef);
                }
                else if (value.RawValue is BacnetEventParameter eventParameter)
                {
                    return BacnetEventParameterCodec.TryEncode(ref writer, eventParameter);
                }
                else if (value.RawValue is BacnetFaultParameter faultParameter)
                {
                    return BacnetFaultParameterCodec.TryEncode(ref writer, faultParameter);
                }
                else if (value.RawValue is BacnetScale scale)
                {
                    return BacnetScaleCodec.TryEncode(ref writer, scale);
                }
                else if (value.RawValue is BacnetPrescale prescale)
                {
                    return BacnetPrescaleCodec.TryEncode(ref writer, prescale);
                }
                else if (value.RawValue is BacnetAccumulatorRecord accumulatorRecord)
                {
                    return BacnetAccumulatorRecordCodec.TryEncode(ref writer, accumulatorRecord);
                }
                else if (value.RawValue is BacnetDateRange dateRange)
                {
                    return BacnetDateRangeCodec.TryEncode(ref writer, dateRange);
                }
                else if (value.RawValue is BacnetLogRecord logRecord)
                {
                    return BacnetLogRecordCodec.TryEncode(ref writer, logRecord);
                }
                else if (value.RawValue is BacnetLogRecord[] logRecords)
                {
                    for (int i = 0; i < logRecords.Length; i++)
                    {
                        if (!BacnetLogRecordCodec.TryEncode(ref writer, logRecords[i])) return false;
                    }
                    return true;
                }
                else if (value.RawValue is BacnetDateTime[] timestamps)
                {
                    for (int i = 0; i < timestamps.Length; i++)
                    {
                        if (!writer.TryWriteOpeningTag((byte)i)) return false;
                        if (!BacnetDateTimeCodec.TryEncode(ref writer, timestamps[i])) return false;
                        if (!writer.TryWriteClosingTag((byte)i)) return false;
                    }
                    return true;
                }
                else if (value.RawValue is BacnetCalendarEntry[] dateList)
                {
                    foreach (var entry in dateList)
                    {
                        if (!BacnetCalendarEntryCodec.TryEncode(ref writer, entry)) return false;
                    }
                    return true;
                }
                else if (value.RawValue is BacnetDestination[] recipientList)
                {
                    foreach (var dest in recipientList)
                    {
                        if (!BacnetDestinationCodec.TryEncode(ref writer, dest)) return false;
                    }
                    return true;
                }
                return false;
            default:
                return false;
        }
    }

    public static bool TryReadApplicationValue(ref BacnetReader reader, out BacnetValue value)
    {
        value = default;
        var backup = reader;
        if (!reader.TryReadTag(out var tag)) return false;

        if (tag.IsContextSpecific)
        {
            reader = backup; // rollback, not an application tag
            return false;
        }

        switch (tag.TagNumber)
        {
            case (byte)BacnetApplicationTags.Null:
                value = BacnetValue.Null;
                return true;
            case (byte)BacnetApplicationTags.Boolean:
                value = BacnetValue.FromBoolean(tag.LengthValueType != 0);
                return true;
            case (byte)BacnetApplicationTags.UnsignedInt:
                if (!reader.TryReadUnsigned(tag.LengthValueType, out ulong uVal)) return false;
                // Stored as uint when it fits, ulong otherwise (no silent truncation).
                value = BacnetValue.FromUnsigned(uVal);
                return true;
            case (byte)BacnetApplicationTags.SignedInt:
                if (!reader.TryReadSigned(tag.LengthValueType, out long sVal)) return false;
                value = BacnetValue.FromSigned(sVal);
                return true;
            case (byte)BacnetApplicationTags.Real:
                if (!reader.TryReadReal(out float fVal)) return false;
                value = BacnetValue.FromReal(fVal);
                return true;
            case (byte)BacnetApplicationTags.Double:
                if (!reader.TryReadDouble(out double dVal)) return false;
                value = BacnetValue.FromDouble(dVal);
                return true;
            case (byte)BacnetApplicationTags.OctetString:
                if (!reader.TryReadOctetString(tag.LengthValueType, out byte[] octVal)) return false;
                value = new BacnetValue(BacnetApplicationTags.OctetString, octVal);
                return true;
            case (byte)BacnetApplicationTags.CharacterString:
                if (!reader.TryReadCharacterString(tag.LengthValueType, out string strVal)) return false;
                value = BacnetValue.FromString(strVal);
                return true;
            case (byte)BacnetApplicationTags.Enumerated:
                if (!reader.TryReadEnumerated(tag.LengthValueType, out uint eVal)) return false;
                value = BacnetValue.FromEnumerated(eVal);
                return true;
            case (byte)BacnetApplicationTags.ObjectId:
                if (!reader.TryReadObjectId(out BacnetObjectId oidVal)) return false;
                value = BacnetValue.FromObjectId(oidVal);
                return true;
            case 8: // BitString
                if (tag.LengthValueType == 0) return false;
                if (!reader.TryReadBytes((int)tag.LengthValueType, out var bitBytes)) return false;
                value = new BacnetValue(BacnetApplicationTags.BitString, BacnetBitString.FromWireBytes(bitBytes[0], bitBytes.Slice(1)));
                return true;
            case 10: // Date — always 4 bytes
                if (tag.LengthValueType != 4) return false;
                if (!reader.TryReadBytes(4, out var dateBytes)) return false;
                value = new BacnetValue(BacnetApplicationTags.Date, new BacnetDate(dateBytes[0], dateBytes[1], dateBytes[2], dateBytes[3]));
                return true;
            case 11: // Time — always 4 bytes
                if (tag.LengthValueType != 4) return false;
                if (!reader.TryReadBytes(4, out var timeBytes)) return false;
                value = new BacnetValue(BacnetApplicationTags.Time, new BacnetTime(timeBytes[0], timeBytes[1], timeBytes[2], timeBytes[3]));
                return true;
            default:
                if (!reader.TryReadBytes((int)tag.LengthValueType, out _)) return false;
                value = BacnetValue.FromString($"[AppTag {tag.TagNumber}]");
                return true;
        }
    }

    /// <summary>
    /// Reads multiple application values until the reader is empty.
    /// Useful for properties like Object_List.
    /// </summary>
    public static bool TryReadValueList(ref BacnetReader reader, List<BacnetValue> values)
    {
        while (reader.RemainingBytes > 0)
        {
            if (!TryReadApplicationValue(ref reader, out var val)) return false;
            values.Add(val);
        }
        return true;
    }
}
