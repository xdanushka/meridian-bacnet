using System;
using System.Linq;
using Bacnet.Client.Database.NotificationClass;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Properties.EventEnrollment;
using Bacnet.Client.Database.Properties.IntrinsicReporting;
using Bacnet.Client.Exceptions;
using Bacnet.Core;
using Bacnet.Core.Enums;

namespace Bacnet.Client.Database;

/// <summary>
/// Implements the standard BACnet Notification Class Object (Clause 12.21).
/// </summary>
public class NotificationClassObject : BacnetObjectBase
{
    private readonly BacnetObjectDatabase _database;
    private RecipientListProperty? _recipientListProperty;

    public NotificationClassObject(BacnetObjectId objectId, BacnetObjectDatabase database)
        : base(objectId)
    {
        _database = database;

        AddProperty(new NotificationClassProperty(this));
        AddProperty(new NCPriorityProperty(this));
        AddProperty(new AckRequiredProperty(this));
        _recipientListProperty = new RecipientListProperty(this);
        AddProperty(_recipientListProperty);

        ApplyRecipientListModeDefaults();
        RegisterIntrinsicReportingIfSupported();
    }

    internal NotificationClassRecipientListMode RecipientListMode =>
        _database.NotificationClassRecipientListMode;

    internal bool IsRecipientListWritable =>
        RecipientListMode is NotificationClassRecipientListMode.WritableUnrestricted
            or NotificationClassRecipientListMode.WritableAlwaysSendOnly;

    public override void WriteProperty(BacnetPropertyIdentifier propertyId, BacnetValue value, uint? priority = null)
    {
        if (propertyId == BacnetPropertyIdentifier.Priority)
        {
            if (value.RawValue is uint[] priorities)
                NotificationClassPriorityValidator.ValidateArray(priorities);
        }
        else if (propertyId == BacnetPropertyIdentifier.RecipientList)
        {
            ValidateRecipientListWrite(value);
        }
        else if (propertyId == BacnetPropertyIdentifier.ReliabilityEvaluationInhibit &&
                 !_database.NotificationClassSupportsIntrinsicReporting)
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.WriteAccessDenied,
                "Reliability_Evaluation_Inhibit requires intrinsic reporting support.");
        }

        base.WriteProperty(propertyId, value, priority);
        UpdateReliabilityIfSupported();
    }

    public override void WritePropertyAtIndex(
        BacnetPropertyIdentifier propertyId,
        uint arrayIndex,
        BacnetValue value,
        uint? priority = null)
    {
        if (propertyId != BacnetPropertyIdentifier.Priority)
        {
            base.WritePropertyAtIndex(propertyId, arrayIndex, value, priority);
            return;
        }

        if (arrayIndex < 1 || arrayIndex > 3)
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.InvalidArrayIndex,
                "Priority array index must be 1..3.");
        }

        var priorityValue = Convert.ToUInt32(value.RawValue);
        NotificationClassPriorityValidator.ValidateElement(priorityValue);

        var current = (GetProperty<NCPriorityProperty>().Value ?? new uint[] { 64, 64, 64 }).ToArray();
        current[arrayIndex - 1] = priorityValue;
        WriteProperty(propertyId, new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, current), priority);
    }

    protected override void OnPropertyChanged(
        BacnetPropertyIdentifier propertyId,
        BacnetValue? oldValue,
        BacnetValue newValue)
    {
        if (propertyId == BacnetPropertyIdentifier.RecipientList ||
            propertyId == BacnetPropertyIdentifier.Priority ||
            propertyId == BacnetPropertyIdentifier.ReliabilityEvaluationInhibit)
        {
            UpdateReliabilityIfSupported();
        }
    }

    private void ApplyRecipientListModeDefaults()
    {
        if (RecipientListMode != NotificationClassRecipientListMode.ReadOnlyDefaultBroadcast)
            return;

        var defaultEntry = NotificationClassConstants.CreateMandatedDefaultBroadcastEntry();
        SetProperty(
            BacnetPropertyIdentifier.RecipientList,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { defaultEntry }));
    }

    private void ValidateRecipientListWrite(BacnetValue value)
    {
        if (!IsRecipientListWritable)
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.WriteAccessDenied,
                "Recipient_List is read-only.");
        }

        if (value.RawValue is not BacnetDestination[] destinations)
            return;

        if (!_database.TryGetDeviceId(out var deviceId))
            deviceId = new BacnetObjectId(BacnetObjectType.Device, 0);

        NotificationClassRecipientListValidator.ValidateWrite(
            destinations,
            RecipientListMode,
            deviceId,
            _database.HasLocalNotificationForwarder);
    }

    private void RegisterIntrinsicReportingIfSupported()
    {
        if (!_database.NotificationClassSupportsIntrinsicReporting)
            return;

        AddProperty(new EventStateProperty(this));
        AddProperty(new StatusFlagsProperty(this));
        AddProperty(new ReliabilityProperty(this));
        AddProperty(new EventDetectionEnableProperty(this, false));
        AddProperty(new EventEnableProperty(this));
        AddProperty(new AckedTransitionsProperty(this));
        AddProperty(new NotifyTypeProperty(this, BacnetNotifyType.Alarm));
        AddProperty(new EventTimeStampsProperty(this));
        AddProperty(new EventMessageTextsProperty(this));
        AddProperty(new EventMessageTextsConfigProperty(this));
        AddProperty(new ReliabilityEvaluationInhibitProperty(this, false));
        UpdateReliabilityIfSupported();
    }

    private void UpdateReliabilityIfSupported()
    {
        if (!_database.NotificationClassSupportsIntrinsicReporting)
            return;

        if (!_database.TryGetDeviceId(out var deviceId))
            return;

        var reliability = NotificationClassReliabilityEvaluator.Evaluate(this, _database, deviceId);
        SetProperty(BacnetPropertyIdentifier.Reliability, BacnetValue.FromEnumerated((uint)reliability));

        var statusFlags = GetProperty<StatusFlagsProperty>();
        statusFlags?.SetFaultBit(reliability != BacnetReliability.NoFaultDetected);
    }
}
