using System;

namespace Bacnet.Core.Services;

public abstract partial class BacnetConfirmedServiceAck
{
    // ==========================================================================
    // CHOICE [10] create-object
    // ==========================================================================

    public sealed class CreateObject : BacnetConfirmedServiceAck
    {
        public override BacnetConfirmedServiceChoice ServiceAckChoice => BacnetConfirmedServiceChoice.CreateObject;

        public BacnetObjectId ObjectIdentifier { get; }

        public CreateObject(BacnetObjectId objectIdentifier)
        {
            ObjectIdentifier = objectIdentifier;
        }
    }

    // ==========================================================================
    // CHOICE [14] read-property-multiple
    // ==========================================================================

    public sealed class ReadPropertyMultiple : BacnetConfirmedServiceAck
    {
        public override BacnetConfirmedServiceChoice ServiceAckChoice => BacnetConfirmedServiceChoice.ReadPropertyMultiple;

        public ReadOnlyMemory<ReadAccessResult> ListOfReadAccessResults { get; }

        public ReadPropertyMultiple(ReadAccessResult[] listOfReadAccessResults)
        {
            ListOfReadAccessResults = listOfReadAccessResults;
        }
    }

    // ==========================================================================
    // CHOICE [26] read-range
    // ==========================================================================

    public sealed class ReadRange : BacnetConfirmedServiceAck
    {
        public override BacnetConfirmedServiceChoice ServiceAckChoice => BacnetConfirmedServiceChoice.ReadRange;

        public BacnetObjectId ObjectIdentifier { get; }
        public BacnetPropertyIdentifier PropertyIdentifier { get; }
        public uint? PropertyArrayIndex { get; }
        public BacnetResultFlags ResultFlags { get; }
        public uint ItemCount { get; }
        public ReadOnlyMemory<BacnetValue> ItemData { get; }
        public uint? FirstSequenceNumber { get; }

        public ReadRange(
            BacnetObjectId objectIdentifier,
            BacnetPropertyIdentifier propertyIdentifier,
            BacnetResultFlags resultFlags,
            uint itemCount,
            BacnetValue[] itemData,
            uint? propertyArrayIndex = null,
            uint? firstSequenceNumber = null)
        {
            ObjectIdentifier = objectIdentifier;
            PropertyIdentifier = propertyIdentifier;
            PropertyArrayIndex = propertyArrayIndex;
            ResultFlags = resultFlags;
            ItemCount = itemCount;
            ItemData = itemData;
            FirstSequenceNumber = firstSequenceNumber;
        }
    }

    // ==========================================================================
    // CHOICE [33] audit-log-query
    // ==========================================================================

    public sealed class AuditLogQuery : BacnetConfirmedServiceAck
    {
        public override BacnetConfirmedServiceChoice ServiceAckChoice => BacnetConfirmedServiceChoice.AuditLogQuery;

        public BacnetObjectId AuditLog { get; }
        public ReadOnlyMemory<BacnetAuditLogRecordResult> Records { get; }
        public bool NoMoreItems { get; }

        public AuditLogQuery(BacnetObjectId auditLog, BacnetAuditLogRecordResult[] records, bool noMoreItems)
        {
            AuditLog = auditLog;
            Records = records;
            NoMoreItems = noMoreItems;
        }
    }
}
