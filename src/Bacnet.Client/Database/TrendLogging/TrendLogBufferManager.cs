using System;
using System.Collections.Generic;
using Bacnet.Core;

namespace Bacnet.Client.Database.TrendLogging;

/// <summary>
/// Result of attempting to add a record to the trend log buffer.
/// </summary>
public sealed class TrendLogBufferAddResult
{
    public bool RecordAdded { get; init; }
    public bool DisableLogging { get; init; }
    public BacnetLogStatus? StatusRecord { get; init; }
}

/// <summary>
/// Manages FIFO buffer semantics, Total_Record_Count, and Stop_When_Full behavior.
/// </summary>
public sealed class TrendLogBufferManager
{
    public uint TotalRecordCount { get; private set; }
    public uint RecordsSinceNotification { get; private set; }

    public void ResetCounters()
    {
        TotalRecordCount = 0;
        RecordsSinceNotification = 0;
    }

    public void ResetNotificationCounter() => RecordsSinceNotification = 0;

    public bool IsBufferFull(int currentCount, uint bufferSize) =>
        bufferSize != TrendLogConstants.UnboundedBufferSize && currentCount >= (int)bufferSize;

    public TrendLogBufferAddResult TryAddRecord(
        IList<BacnetLogRecord> buffer,
        uint bufferSize,
        bool stopWhenFull,
        BacnetLogRecord record)
    {
        if (stopWhenFull && IsBufferFull(buffer.Count, bufferSize))
        {
            return new TrendLogBufferAddResult
            {
                RecordAdded = false,
                DisableLogging = true,
                StatusRecord = BacnetLogStatus.LogDisabled
            };
        }

        if (IsBufferFull(buffer.Count, bufferSize))
            buffer.RemoveAt(0);

        buffer.Add(record);
        AdvanceCounters();
        return new TrendLogBufferAddResult { RecordAdded = true };
    }

    public TrendLogBufferAddResult ApplyStopWhenFullWrite(
        IList<BacnetLogRecord> buffer,
        uint bufferSize,
        bool stopWhenFull)
    {
        if (!stopWhenFull || buffer.Count == 0 || !IsBufferFull(buffer.Count, bufferSize))
            return new TrendLogBufferAddResult();

        buffer.RemoveAt(0);
        return new TrendLogBufferAddResult
        {
            RecordAdded = false,
            DisableLogging = true,
            StatusRecord = BacnetLogStatus.LogDisabled
        };
    }

    public void TruncateToBufferSize(IList<BacnetLogRecord> buffer, uint bufferSize)
    {
        if (bufferSize == TrendLogConstants.UnboundedBufferSize)
            return;

        while (buffer.Count > bufferSize)
            buffer.RemoveAt(0);
    }

    public uint AdvanceCounters()
    {
        TotalRecordCount = TotalRecordCount >= TrendLogConstants.TotalRecordCountMax
            ? 1u
            : TotalRecordCount + 1;
        RecordsSinceNotification++;
        return TotalRecordCount;
    }

    public void RestoreCounters(uint totalRecordCount, uint recordsSinceNotification)
    {
        TotalRecordCount = totalRecordCount;
        RecordsSinceNotification = recordsSinceNotification;
    }
}
