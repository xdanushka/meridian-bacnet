using System;

namespace Bacnet.Core.Services;

public abstract partial class BacnetConfirmedServiceRequest
{
    // ==========================================================================
    // CHOICE [8] add-list-element
    // ==========================================================================

    public sealed class AddListElement : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.AddListElement;

        public BacnetObjectId ObjectIdentifier { get; }
        public BacnetPropertyIdentifier PropertyIdentifier { get; }
        public uint? PropertyArrayIndex { get; }
        public ReadOnlyMemory<BacnetValue> ListOfElements { get; }

        public AddListElement(BacnetObjectId objectIdentifier, BacnetPropertyIdentifier propertyIdentifier, BacnetValue[] listOfElements, uint? propertyArrayIndex = null)
        {
            ObjectIdentifier = objectIdentifier;
            PropertyIdentifier = propertyIdentifier;
            PropertyArrayIndex = propertyArrayIndex;
            ListOfElements = listOfElements;
        }
    }

    // ==========================================================================
    // CHOICE [9] remove-list-element
    // ==========================================================================

    public sealed class RemoveListElement : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.RemoveListElement;

        public BacnetObjectId ObjectIdentifier { get; }
        public BacnetPropertyIdentifier PropertyIdentifier { get; }
        public uint? PropertyArrayIndex { get; }
        public ReadOnlyMemory<BacnetValue> ListOfElements { get; }

        public RemoveListElement(BacnetObjectId objectIdentifier, BacnetPropertyIdentifier propertyIdentifier, BacnetValue[] listOfElements, uint? propertyArrayIndex = null)
        {
            ObjectIdentifier = objectIdentifier;
            PropertyIdentifier = propertyIdentifier;
            PropertyArrayIndex = propertyArrayIndex;
            ListOfElements = listOfElements;
        }
    }

    // ==========================================================================
    // CHOICE [10] create-object
    // ==========================================================================

    public sealed class CreateObject : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.CreateObject;

        public readonly struct ObjectSpecifier
        {
            public bool IsType { get; }
            public BacnetObjectType ObjectType { get; }
            public BacnetObjectId ObjectIdentifier { get; }
            private ObjectSpecifier(bool isType, BacnetObjectType type, BacnetObjectId id) { IsType = isType; ObjectType = type; ObjectIdentifier = id; }
            public static ObjectSpecifier FromType(BacnetObjectType type) => new(true, type, default);
            public static ObjectSpecifier FromIdentifier(BacnetObjectId id) => new(false, default, id);
        }

        public ObjectSpecifier Specifier { get; }
        public ReadOnlyMemory<BacnetPropertyValue> ListOfInitialValues { get; }

        public CreateObject(ObjectSpecifier specifier, BacnetPropertyValue[]? listOfInitialValues = null)
        {
            Specifier = specifier;
            ListOfInitialValues = listOfInitialValues;
        }
    }

    // ==========================================================================
    // CHOICE [11] delete-object
    // ==========================================================================

    public sealed class DeleteObject : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.DeleteObject;

        public BacnetObjectId ObjectIdentifier { get; }

        public DeleteObject(BacnetObjectId objectIdentifier)
        {
            ObjectIdentifier = objectIdentifier;
        }
    }

    // ==========================================================================
    // CHOICE [14] read-property-multiple
    // ==========================================================================

    public sealed class ReadPropertyMultiple : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.ReadPropertyMultiple;

        public ReadOnlyMemory<ReadAccessSpecification> ListOfReadAccessSpecifications { get; }

        public ReadPropertyMultiple(ReadAccessSpecification[] listOfReadAccessSpecifications)
        {
            ListOfReadAccessSpecifications = listOfReadAccessSpecifications;
        }
    }

    // ==========================================================================
    // CHOICE [16] write-property-multiple
    // ==========================================================================

    public sealed class WritePropertyMultiple : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.WritePropertyMultiple;

        public ReadOnlyMemory<WriteAccessSpecification> ListOfWriteAccessSpecifications { get; }

        public WritePropertyMultiple(WriteAccessSpecification[] listOfWriteAccessSpecifications)
        {
            ListOfWriteAccessSpecifications = listOfWriteAccessSpecifications;
        }
    }

    // ==========================================================================
    // CHOICE [26] read-range
    // ==========================================================================

    public sealed class ReadRange : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.ReadRange;

        public enum RangeChoice : byte { ByPosition = 3, BySequenceNumber = 6, ByTime = 7 }

        public BacnetObjectId ObjectIdentifier { get; }
        public BacnetPropertyIdentifier PropertyIdentifier { get; }
        public uint? PropertyArrayIndex { get; }
        
        // Range
        public RangeChoice? RangeType { get; }
        // ByPosition - reference index
        // BySequenceNumber - reference sequence number
        public uint? ReferenceUnsigned { get; }
        public BacnetDateTime? ReferenceTime { get; }
        public short? Count { get; }

        private ReadRange(
            BacnetObjectId objectIdentifier, 
            BacnetPropertyIdentifier propertyIdentifier, 
            uint? propertyArrayIndex,
            RangeChoice? rangeType,
            uint? referenceUnsigned,
            BacnetDateTime? referenceTime,
            short? count)
        {
            ObjectIdentifier = objectIdentifier;
            PropertyIdentifier = propertyIdentifier;
            PropertyArrayIndex = propertyArrayIndex;
            RangeType = rangeType;
            ReferenceUnsigned = referenceUnsigned;
            ReferenceTime = referenceTime;
            Count = count;
        }

        public static ReadRange CreateAllRecords(BacnetObjectId objectId, BacnetPropertyIdentifier propId, uint? arrayIndex = null) =>
            new(objectId, propId, arrayIndex, null, null, null, null);

        public static ReadRange CreateByPosition(BacnetObjectId objectId, BacnetPropertyIdentifier propId, uint referenceIndex, short count, uint? arrayIndex = null) =>
            new(objectId, propId, arrayIndex, RangeChoice.ByPosition, referenceIndex, null, count);

        public static ReadRange CreateBySequenceNumber(BacnetObjectId objectId, BacnetPropertyIdentifier propId, uint referenceSequenceNumber, short count, uint? arrayIndex = null) =>
            new(objectId, propId, arrayIndex, RangeChoice.BySequenceNumber, referenceSequenceNumber, null, count);

        public static ReadRange CreateByTime(BacnetObjectId objectId, BacnetPropertyIdentifier propId, BacnetDateTime referenceTime, short count, uint? arrayIndex = null) =>
            new(objectId, propId, arrayIndex, RangeChoice.ByTime, null, referenceTime, count);
    }

    // ==========================================================================
    // CHOICE [33] audit-log-query
    // ==========================================================================

    public sealed class AuditLogQuery : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.AuditLogQuery;

        public BacnetObjectId AuditLog { get; }
        public BacnetAuditLogQueryParameters QueryParameters { get; }
        public ulong? StartAtSequenceNumber { get; }
        public ushort RequestedCount { get; }

        public AuditLogQuery(BacnetObjectId auditLog, BacnetAuditLogQueryParameters queryParameters, ushort requestedCount, ulong? startAtSequenceNumber = null)
        {
            AuditLog = auditLog;
            QueryParameters = queryParameters;
            RequestedCount = requestedCount;
            StartAtSequenceNumber = startAtSequenceNumber;
        }
    }
}
