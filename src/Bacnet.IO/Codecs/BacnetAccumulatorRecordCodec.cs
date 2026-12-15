using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetAccumulatorRecord SEQUENCE values.
/// <para>
/// BACnetAccumulatorRecord ::= SEQUENCE {
///     timestamp           [0] BACnetDateTime,
///     present-value       [1] Unsigned,
///     accumulated-value   [2] Unsigned,
///     accumulator-status  [3] BACnetAccumulatorStatus
/// }
/// </para>
/// </summary>
public static class BacnetAccumulatorRecordCodec
{
    public static bool TryDecode(ref BacnetReader reader, out BacnetAccumulatorRecord record)
    {
        record = default;
        var backup = reader;

        if (!reader.TryReadOpeningTag(0))
        {
            reader = backup;
            return false;
        }

        if (!BacnetDateTimeCodec.TryDecode(ref reader, out var timestamp))
        {
            reader = backup;
            return false;
        }

        if (!reader.TryReadClosingTag(0))
        {
            reader = backup;
            return false;
        }

        if (!reader.TryReadContextUnsigned(1, out ulong presentValue)
            || !reader.TryReadContextUnsigned(2, out ulong accumulatedValue)
            || !reader.TryReadContextEnumerated(3, out uint status))
        {
            reader = backup;
            return false;
        }

        if (presentValue > uint.MaxValue || accumulatedValue > uint.MaxValue)
        {
            reader = backup;
            return false;
        }

        record = new BacnetAccumulatorRecord(
            timestamp,
            (uint)presentValue,
            (uint)accumulatedValue,
            (BacnetAccumulatorStatus)status);
        return true;
    }

    public static bool TryEncode(ref BacnetWriter writer, BacnetAccumulatorRecord record)
    {
        if (!writer.TryWriteOpeningTag(0))
            return false;
        if (!BacnetDateTimeCodec.TryEncode(ref writer, record.Timestamp))
            return false;
        if (!writer.TryWriteClosingTag(0))
            return false;
        if (!writer.TryWriteContextUnsigned(1, record.PresentValue))
            return false;
        if (!writer.TryWriteContextUnsigned(2, record.AccumulatedValue))
            return false;
        return writer.TryWriteContextEnumerated(3, (uint)record.AccumulatorStatus);
    }
}
