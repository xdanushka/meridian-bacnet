using System;

namespace Bacnet.Core;

/// <summary>
/// Represents a BACnet log record within a Trend Log object.
/// </summary>
public class BacnetLogRecord
{
    /// <summary>
    /// The timestamp of when the log was recorded.
    /// </summary>
    public BacnetDateTime Timestamp { get; }

    /// <summary>
    /// The logged value. null if LogStatus, Failure, or TimeChange is set.
    /// </summary>
    public BacnetValue? Value { get; }

    /// <summary>
    /// The log status if this record represents a log-status change.
    /// </summary>
    public BacnetLogStatus? LogStatus { get; }

    /// <summary>
    /// Error from a failed monitored-property read (failure log datum).
    /// </summary>
    public BacnetError? FailureError { get; }

    /// <summary>
    /// Clock adjustment in seconds (time-change log datum).
    /// </summary>
    public double? TimeChangeSeconds { get; }

    /// <summary>
    /// The status flags at the time of logging.
    /// </summary>
    public BacnetBitString StatusFlags { get; }

    public BacnetLogRecord(BacnetDateTime timestamp, BacnetValue value, BacnetBitString statusFlags)
    {
        Timestamp = timestamp;
        Value = value;
        StatusFlags = statusFlags;
    }

    public BacnetLogRecord(BacnetDateTime timestamp, BacnetLogStatus logStatus, BacnetBitString statusFlags)
    {
        Timestamp = timestamp;
        LogStatus = logStatus;
        StatusFlags = statusFlags;
    }

    public BacnetLogRecord(BacnetDateTime timestamp, BacnetError failureError, BacnetBitString statusFlags)
    {
        Timestamp = timestamp;
        FailureError = failureError;
        StatusFlags = statusFlags;
    }

    public BacnetLogRecord(BacnetDateTime timestamp, double timeChangeSeconds, BacnetBitString statusFlags)
    {
        Timestamp = timestamp;
        TimeChangeSeconds = timeChangeSeconds;
        StatusFlags = statusFlags;
    }

    public override string ToString()
    {
        return $"{Timestamp} - Value: {Value} (Flags: {StatusFlags})";
    }
}
