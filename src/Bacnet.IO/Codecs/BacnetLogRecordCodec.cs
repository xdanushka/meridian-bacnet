using System;
using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetLogRecord SEQUENCE values.
/// </summary>
public static class BacnetLogRecordCodec
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetLogRecord record)
    {
        // 1. [0] timestamp BACnetDateTime
        if (!writer.TryWriteOpeningTag(0)) return false;
        if (!BacnetDateTimeCodec.TryEncode(ref writer, record.Timestamp)) return false;
        if (!writer.TryWriteClosingTag(0)) return false;

        // 2. [1] logDatum CHOICE
        if (!writer.TryWriteOpeningTag(1)) return false;
        
        if (record.LogStatus.HasValue)
        {
            var statusBits = record.LogStatus.Value.ToBitString(3);
            if (!writer.TryWriteContextBitString(0, statusBits)) return false;
        }
        else if (record.FailureError.HasValue)
        {
            var err = record.FailureError.Value;
            if (!writer.TryWriteOpeningTag(8)) return false;
            if (!writer.TryWriteContextEnumerated(0, (uint)err.ErrorClass)) return false;
            if (!writer.TryWriteContextEnumerated(1, (uint)err.ErrorCode)) return false;
            if (!writer.TryWriteClosingTag(8)) return false;
        }
        else if (record.TimeChangeSeconds.HasValue)
        {
            if (!writer.TryWriteContextReal(11, (float)record.TimeChangeSeconds.Value)) return false;
        }
        else if (record.Value != null)
        {
            bool datumSuccess = record.Value.Value.Tag switch
            {
                BacnetApplicationTags.Boolean => writer.TryWriteBooleanContext(1, (bool)record.Value.Value.RawValue!),
                BacnetApplicationTags.Real => writer.TryWriteContextReal(2, (float)record.Value.Value.RawValue!),
                BacnetApplicationTags.Enumerated => writer.TryWriteContextEnumerated(3, Convert.ToUInt32(record.Value.Value.RawValue)),
                BacnetApplicationTags.UnsignedInt => writer.TryWriteContextUnsigned(4, Convert.ToUInt64(record.Value.Value.RawValue)),
                BacnetApplicationTags.SignedInt => writer.TryWriteContextSigned(5, Convert.ToInt64(record.Value.Value.RawValue)),
                BacnetApplicationTags.BitString => writer.TryWriteContextBitString(6, (BacnetBitString)record.Value.Value.RawValue!),
                BacnetApplicationTags.Null => writer.TryWriteContextTag(7, 0),
                BacnetApplicationTags.Time => writer.TryWriteContextTime(9, (BacnetTime)record.Value.Value.RawValue!),
                BacnetApplicationTags.Double => writer.TryWriteContextDouble(10, (double)record.Value.Value.RawValue!),
                _ => false
            };
            
            if (!datumSuccess) return false;
        }
        else
        {
            return false;
        }

        if (!writer.TryWriteClosingTag(1)) return false;

        // 3. [2] statusFlags (OPTIONAL)
        // Log-status records omit this field per ASHRAE 135-2020 §12.25.
        // Other record types include it only when present (non-empty).
        if (!record.LogStatus.HasValue && record.StatusFlags.BitCount > 0)
        {
            if (!writer.TryWriteContextBitString(2, record.StatusFlags)) return false;
        }

        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetLogRecord? record)
    {
        record = null;
        var backup = reader;

        if (!reader.TryReadOpeningTag(0)) { reader = backup; return false; }
        if (!BacnetDateTimeCodec.TryDecode(ref reader, out var timestamp)) { reader = backup; return false; }
        if (!reader.TryReadClosingTag(0)) { reader = backup; return false; }
        if (!reader.TryReadOpeningTag(1)) { reader = backup; return false; }

        BacnetValue? value = null;
        BacnetLogStatus? logStatus = null;
        BacnetError? failureError = null;
        double? timeChangeSeconds = null;

        if (!reader.TryReadTag(out var datumTag) || !datumTag.IsContextSpecific)
        {
            reader = backup;
            return false;
        }

        if (datumTag.TagNumber == 0)
        {
            if (!TryReadTaggedBitString(ref reader, datumTag.LengthValueType, out var statusBits)) { reader = backup; return false; }
            logStatus = statusBits.ToFlags<BacnetLogStatus>();
        }
        else if (datumTag.TagNumber == 8 && datumTag.IsOpeningTag)
        {
            if (!reader.TryReadTag(out var classTag) || classTag.TagNumber != 0 ||
                !reader.TryReadEnumerated(classTag.LengthValueType, out uint errorClass)) { reader = backup; return false; }
            if (!reader.TryReadTag(out var codeTag) || codeTag.TagNumber != 1 ||
                !reader.TryReadEnumerated(codeTag.LengthValueType, out uint errorCode)) { reader = backup; return false; }
            if (!reader.TryReadClosingTag(8)) { reader = backup; return false; }
            failureError = new BacnetError((BacnetErrorClass)errorClass, (BacnetErrorCode)errorCode);
        }
        else if (datumTag.TagNumber == 11)
        {
            if (!reader.TryReadReal(out float seconds)) { reader = backup; return false; }
            timeChangeSeconds = seconds;
        }
        else if (!TryDecodeLogDatumValue(ref reader, datumTag, out var decodedValue))
        {
            reader = backup;
            return false;
        }
        else
        {
            value = decodedValue;
        }

        if (!reader.TryReadClosingTag(1)) { reader = backup; return false; }

        BacnetBitString statusFlags = default;
        var beforeFlags = reader;
        if (reader.TryReadTag(out var flagsTag) && flagsTag.IsContextSpecific && flagsTag.TagNumber == 2)
        {
            if (!TryReadTaggedBitString(ref reader, flagsTag.LengthValueType, out statusFlags)) { reader = backup; return false; }
        }
        else
        {
            reader = beforeFlags;
        }

        record = logStatus.HasValue
            ? new BacnetLogRecord(timestamp, logStatus.Value, statusFlags)
            : failureError.HasValue
                ? new BacnetLogRecord(timestamp, failureError.Value, statusFlags)
                : timeChangeSeconds.HasValue
                    ? new BacnetLogRecord(timestamp, timeChangeSeconds.Value, statusFlags)
                    : value.HasValue
                        ? new BacnetLogRecord(timestamp, value.Value, statusFlags)
                        : null;

        return record != null;
    }

    private static bool TryDecodeLogDatumValue(ref BacnetReader reader, BacnetTagHeader tag, out BacnetValue value)
    {
        value = default;
        switch (tag.TagNumber)
        {
            case 1:
                if (tag.LengthValueType == 1)
                {
                    if (!reader.TryReadBytes(1, out var b)) return false;
                    value = BacnetValue.FromBoolean(b[0] != 0);
                    return true;
                }
                value = BacnetValue.FromBoolean(tag.LengthValueType != 0);
                return true;
            case 2:
                if (!reader.TryReadReal(out float real)) return false;
                value = BacnetValue.FromReal(real);
                return true;
            case 3:
                if (!reader.TryReadEnumerated(tag.LengthValueType, out uint enumerated)) return false;
                value = BacnetValue.FromEnumerated(enumerated);
                return true;
            case 4:
                if (!reader.TryReadUnsigned(tag.LengthValueType, out ulong unsigned)) return false;
                value = BacnetValue.FromUnsigned((uint)unsigned);
                return true;
            case 5:
                if (!reader.TryReadSigned(tag.LengthValueType, out long signed)) return false;
                value = BacnetValue.FromSigned((int)signed);
                return true;
            case 6:
                if (!TryReadTaggedBitString(ref reader, tag.LengthValueType, out var bitString)) return false;
                value = new BacnetValue(BacnetApplicationTags.BitString, bitString);
                return true;
            case 7:
                value = BacnetValue.Null;
                return true;
            case 9:
                if (!reader.TryReadBytes(4, out var timeBytes)) return false;
                value = new BacnetValue(BacnetApplicationTags.Time,
                    new BacnetTime(timeBytes[0], timeBytes[1], timeBytes[2], timeBytes[3]));
                return true;
            case 10:
                if (!reader.TryReadDouble(out double dbl)) return false;
                value = BacnetValue.FromDouble(dbl);
                return true;
            default:
                return false;
        }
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
