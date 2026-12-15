using System;

namespace Bacnet.Core;

/// <summary>
/// Represents a BACnet Audit Notification sequence.
/// Defined in ASHRAE 135-2020 as BACnetAuditNotification.
/// </summary>
public sealed class BacnetAuditNotification
{
    public BacnetTimeStamp? SourceTimestamp { get; }
    public BacnetTimeStamp? TargetTimestamp { get; }
    public BacnetRecipient SourceDevice { get; }
    public BacnetObjectId? SourceObject { get; }
    public BacnetAuditOperation Operation { get; }
    public string? SourceComment { get; }
    public string? TargetComment { get; }
    public byte? InvokeId { get; }
    public ushort? SourceUserId { get; }
    public byte? SourceUserRole { get; }
    public BacnetRecipient TargetDevice { get; }
    public BacnetObjectId? TargetObject { get; }
    public BacnetPropertyReference? TargetProperty { get; }
    public BacnetPriority? TargetPriority { get; }
    public BacnetValue? TargetValue { get; }
    public BacnetValue? CurrentValue { get; }
    public BacnetError? Result { get; }

    public BacnetAuditNotification(
        BacnetRecipient sourceDevice,
        BacnetAuditOperation operation,
        BacnetRecipient targetDevice,
        BacnetTimeStamp? sourceTimestamp = null,
        BacnetTimeStamp? targetTimestamp = null,
        BacnetObjectId? sourceObject = null,
        string? sourceComment = null,
        string? targetComment = null,
        byte? invokeId = null,
        ushort? sourceUserId = null,
        byte? sourceUserRole = null,
        BacnetObjectId? targetObject = null,
        BacnetPropertyReference? targetProperty = null,
        BacnetPriority? targetPriority = null,
        BacnetValue? targetValue = null,
        BacnetValue? currentValue = null,
        BacnetError? result = null)
    {
        SourceDevice = sourceDevice;
        Operation = operation;
        TargetDevice = targetDevice;
        SourceTimestamp = sourceTimestamp;
        TargetTimestamp = targetTimestamp;
        SourceObject = sourceObject;
        SourceComment = sourceComment;
        TargetComment = targetComment;
        InvokeId = invokeId;
        SourceUserId = sourceUserId;
        SourceUserRole = sourceUserRole;
        TargetObject = targetObject;
        TargetProperty = targetProperty;
        TargetPriority = targetPriority;
        TargetValue = targetValue;
        CurrentValue = currentValue;
        Result = result;
    }
}
