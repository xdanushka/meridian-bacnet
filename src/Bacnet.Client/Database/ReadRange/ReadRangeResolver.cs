using System;
using Bacnet.Core;
using Bacnet.Core.Enums;
using Bacnet.Core.Services;

namespace Bacnet.Client.Database.ReadRange;

internal readonly struct ReadRangeSelection
{
    public int StartIndex { get; init; }
    public int Count { get; init; }
    public BacnetResultFlags ResultFlags { get; init; }
    public uint? FirstSequenceNumber { get; init; }
}

internal static class ReadRangeResolver
{
    public static ReadRangeSelection Select(
        BacnetConfirmedServiceRequest.ReadRange request,
        BacnetValue[] items,
        uint totalRecordCount,
        bool computeSequenceNumbers)
    {
        int totalItems = items.Length;
        int startIndex = 0;
        int count = totalItems;
        uint startSeqNum = computeSequenceNumbers
            ? totalRecordCount > (uint)totalItems ? totalRecordCount - (uint)totalItems + 1 : 1
            : 0;

        if (request.RangeType.HasValue)
        {
            switch (request.RangeType.Value)
            {
                case BacnetConfirmedServiceRequest.ReadRange.RangeChoice.ByPosition:
                    ApplyByPosition(request, totalItems, ref startIndex, ref count);
                    break;
                case BacnetConfirmedServiceRequest.ReadRange.RangeChoice.BySequenceNumber:
                    ApplyBySequenceNumber(request, totalItems, startSeqNum, ref startIndex, ref count);
                    break;
                case BacnetConfirmedServiceRequest.ReadRange.RangeChoice.ByTime:
                    ApplyByTime(request, items, ref startIndex, ref count);
                    break;
            }
        }

        if (count < 0)
            count = 0;

        var resultFlags = BacnetResultFlags.None;
        if (startIndex == 0 && count > 0)
            resultFlags |= BacnetResultFlags.FirstItem;
        if (startIndex + count >= totalItems && count > 0)
            resultFlags |= BacnetResultFlags.LastItem;
        if (startIndex + count < totalItems)
            resultFlags |= BacnetResultFlags.MoreItems;

        uint? firstSequenceNumber = null;
        if (computeSequenceNumbers && count > 0)
            firstSequenceNumber = startSeqNum + (uint)startIndex;

        return new ReadRangeSelection
        {
            StartIndex = startIndex,
            Count = count,
            ResultFlags = resultFlags,
            FirstSequenceNumber = firstSequenceNumber
        };
    }

    private static void ApplyByPosition(
        BacnetConfirmedServiceRequest.ReadRange request,
        int totalItems,
        ref int startIndex,
        ref int count)
    {
        int reqIndex = (int)request.ReferenceUnsigned!.Value;
        int reqCount = request.Count!.Value;

        if (reqCount > 0)
        {
            startIndex = reqIndex - 1;
            count = Math.Min(reqCount, totalItems - startIndex);
        }
        else if (reqCount < 0)
        {
            int endIndex = reqIndex - 1;
            startIndex = Math.Max(0, endIndex + reqCount + 1);
            count = endIndex - startIndex + 1;
        }
        else
        {
            count = 0;
        }

        if (startIndex < 0 || startIndex >= totalItems)
        {
            count = 0;
            startIndex = 0;
        }
    }

    private static void ApplyBySequenceNumber(
        BacnetConfirmedServiceRequest.ReadRange request,
        int totalItems,
        uint startSeqNum,
        ref int startIndex,
        ref int count)
    {
        uint reqSeq = request.ReferenceUnsigned!.Value;
        int reqCount = request.Count!.Value;

        int reqIndex = -1;
        if (reqSeq >= startSeqNum && reqSeq < startSeqNum + totalItems)
            reqIndex = (int)(reqSeq - startSeqNum);

        if (reqIndex == -1)
        {
            count = 0;
            return;
        }

        if (reqCount > 0)
        {
            startIndex = reqIndex + 1;
            count = Math.Min(reqCount, totalItems - startIndex);
        }
        else if (reqCount < 0)
        {
            int endIndex = reqIndex - 1;
            startIndex = Math.Max(0, endIndex + reqCount + 1);
            count = endIndex - startIndex + 1;
        }
        else
        {
            count = 0;
        }
    }

    private static void ApplyByTime(
        BacnetConfirmedServiceRequest.ReadRange request,
        BacnetValue[] items,
        ref int startIndex,
        ref int count)
    {
        if (!request.ReferenceTime.HasValue || !request.Count.HasValue)
        {
            count = 0;
            return;
        }

        if (!request.ReferenceTime.Value.TryToDateTime(out var referenceTime))
        {
            count = 0;
            return;
        }

        int reqCount = request.Count.Value;
        int totalItems = items.Length;

        if (reqCount > 0)
        {
            int firstAfter = -1;
            for (int i = 0; i < totalItems; i++)
            {
                if (TryGetItemTimestamp(items[i], out var itemTime) && itemTime > referenceTime)
                {
                    firstAfter = i;
                    break;
                }
            }

            if (firstAfter == -1)
            {
                count = 0;
                startIndex = 0;
                return;
            }

            startIndex = firstAfter;
            count = Math.Min(reqCount, totalItems - startIndex);
            return;
        }

        if (reqCount < 0)
        {
            int lastBefore = -1;
            for (int i = totalItems - 1; i >= 0; i--)
            {
                if (TryGetItemTimestamp(items[i], out var itemTime) && itemTime < referenceTime)
                {
                    lastBefore = i;
                    break;
                }
            }

            if (lastBefore == -1)
            {
                count = 0;
                startIndex = 0;
                return;
            }

            int absCount = Math.Abs(reqCount);
            startIndex = Math.Max(0, lastBefore - absCount + 1);
            count = lastBefore - startIndex + 1;
            return;
        }

        count = 0;
        startIndex = 0;
    }

    private static bool TryGetItemTimestamp(BacnetValue item, out DateTime timestamp)
    {
        timestamp = default;
        if (item.RawValue is BacnetLogRecord record)
            return record.Timestamp.TryToDateTime(out timestamp);

        return false;
    }
}
