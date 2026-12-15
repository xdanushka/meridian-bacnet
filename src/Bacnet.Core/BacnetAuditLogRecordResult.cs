using System;

namespace Bacnet.Core;

// Stubs for audit logging
public readonly struct BacnetAuditLogRecordResult
{
    public ulong SequenceNumber { get; }
    public BacnetAuditLogRecord LogRecord { get; }

    public BacnetAuditLogRecordResult(ulong sequenceNumber, BacnetAuditLogRecord logRecord)
    {
        SequenceNumber = sequenceNumber;
        LogRecord = logRecord;
    }
}
