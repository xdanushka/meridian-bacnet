using System;

namespace Bacnet.Core;

/// <summary>
/// Represents a single record in a BACnet Audit Log.
/// Defined in ASHRAE 135-2020 as BACnetAuditLogRecord.
/// </summary>
public sealed class BacnetAuditLogRecord
{
    /// <summary>
    /// Choice of data contained within an Audit Log Record.
    /// </summary>
    public sealed class LogDatumChoice
    {
        public enum ChoiceType
        {
            LogStatus = 0,
            AuditNotification = 1,
            TimeChange = 2
        }

        public ChoiceType Type { get; }
        public BacnetLogStatus? LogStatus { get; }
        public BacnetAuditNotification? AuditNotification { get; }
        public float? TimeChange { get; }

        private LogDatumChoice(ChoiceType type, BacnetLogStatus? logStatus, BacnetAuditNotification? auditNotification, float? timeChange)
        {
            Type = type;
            LogStatus = logStatus;
            AuditNotification = auditNotification;
            TimeChange = timeChange;
        }

        public static LogDatumChoice FromLogStatus(BacnetLogStatus status) => new(ChoiceType.LogStatus, status, null, null);
        public static LogDatumChoice FromAuditNotification(BacnetAuditNotification notification) => new(ChoiceType.AuditNotification, null, notification, null);
        public static LogDatumChoice FromTimeChange(float timeChange) => new(ChoiceType.TimeChange, null, null, timeChange);
    }

    /// <summary>[0] The timestamp of the log entry.</summary>
    public BacnetDateTime Timestamp { get; }

    /// <summary>[1] The data entry choice.</summary>
    public LogDatumChoice LogDatum { get; }

    public BacnetAuditLogRecord(BacnetDateTime timestamp, LogDatumChoice logDatum)
    {
        Timestamp = timestamp;
        LogDatum = logDatum;
    }
}
