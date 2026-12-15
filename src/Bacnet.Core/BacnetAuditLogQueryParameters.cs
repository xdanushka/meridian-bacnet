using System;

namespace Bacnet.Core;

/// <summary>
/// Represents the parameters for an Audit Log Query, providing filtering by target or by source.
/// Defined in ASHRAE 135-2020 as BACnetAuditLogQueryParameters (CHOICE).
/// </summary>
public abstract class BacnetAuditLogQueryParameters
{
    private BacnetAuditLogQueryParameters() { }

    /// <summary>
    /// CHOICE [0] Filtering by target device and optionally target object/property.
    /// </summary>
    public sealed class ByTarget : BacnetAuditLogQueryParameters
    {
        public BacnetObjectId TargetDeviceIdentifier { get; }
        public BacnetAddress? TargetDeviceAddress { get; }
        public BacnetObjectId? TargetObjectIdentifier { get; }
        public BacnetPropertyIdentifier? TargetPropertyIdentifier { get; }
        public uint? TargetArrayIndex { get; }
        public BacnetPriority? TargetPriority { get; }
        public BacnetAuditOperationFlags? Operations { get; }
        public bool SuccessfulActionsOnly { get; }

        public ByTarget(
            BacnetObjectId targetDeviceIdentifier,
            bool successfulActionsOnly,
            BacnetAddress? targetDeviceAddress = null,
            BacnetObjectId? targetObjectIdentifier = null,
            BacnetPropertyIdentifier? targetPropertyIdentifier = null,
            uint? targetArrayIndex = null,
            BacnetPriority? targetPriority = null,
            BacnetAuditOperationFlags? operations = null)
        {
            TargetDeviceIdentifier = targetDeviceIdentifier;
            TargetDeviceAddress = targetDeviceAddress;
            TargetObjectIdentifier = targetObjectIdentifier;
            TargetPropertyIdentifier = targetPropertyIdentifier;
            TargetArrayIndex = targetArrayIndex;
            TargetPriority = targetPriority;
            Operations = operations;
            SuccessfulActionsOnly = successfulActionsOnly;
        }
    }

    /// <summary>
    /// CHOICE [1] Filtering by source device and optionally source object.
    /// </summary>
    public sealed class BySource : BacnetAuditLogQueryParameters
    {
        public BacnetObjectId SourceDeviceIdentifier { get; }
        public BacnetAddress? SourceDeviceAddress { get; }
        public BacnetObjectId? SourceObjectIdentifier { get; }
        public BacnetAuditOperationFlags? Operations { get; }
        public bool SuccessfulActionsOnly { get; }

        public BySource(
            BacnetObjectId sourceDeviceIdentifier,
            bool successfulActionsOnly,
            BacnetAddress? sourceDeviceAddress = null,
            BacnetObjectId? sourceObjectIdentifier = null,
            BacnetAuditOperationFlags? operations = null)
        {
            SourceDeviceIdentifier = sourceDeviceIdentifier;
            SourceDeviceAddress = sourceDeviceAddress;
            SourceObjectIdentifier = sourceObjectIdentifier;
            Operations = operations;
            SuccessfulActionsOnly = successfulActionsOnly;
        }
    }
}
