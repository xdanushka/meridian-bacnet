using System;
using Bacnet.Core;
using Bacnet.Client.Database.Properties;

namespace Bacnet.Client.Database;

/// <summary>
/// Tag-agnostic commandable Present_Value: priority array + Relinquish_Default as <see cref="BacnetValue"/>.
/// </summary>
public class CommandableValueObject : BacnetObjectBase
{
    public CommandableValueObject(BacnetObjectId objectId, BacnetValue defaultValue, BacnetApplicationTags tag)
        : base(objectId)
    {
        AddProperty(new TaggedPresentValueProperty(this, tag, defaultValue));
        AddProperty(new PriorityArrayProperty(this));
        AddProperty(new TaggedRelinquishDefaultProperty(this, tag, defaultValue));
        AddProperty(new CurrentCommandPriorityProperty(this));

        AddProperty(new StatusFlagsProperty(this));
        AddProperty(new EventStateProperty(this));
        AddProperty(new OutOfServiceProperty(this));
        AddProperty(new ReliabilityProperty(this));
    }

    public override void WriteProperty(BacnetPropertyIdentifier propertyId, BacnetValue value, uint? priority = null)
    {
        var prop = GetProperty(propertyId);
        if (prop == null)
            throw new InvalidOperationException($"Property '{propertyId}' not found.");

        if (value.Tag == BacnetApplicationTags.Null && !prop.IsNullable)
        {
            throw new InvalidOperationException($"Property '{propertyId}' is not nullable.");
        }

        var access = GetPropertyAccess(propertyId);
        if (access == BacnetPropertyAccess.Commandable)
        {
            SetProperty(propertyId, value, priority ?? 16);
            return;
        }

        base.WriteProperty(propertyId, value, priority);
    }

    public override void SetProperty(BacnetPropertyIdentifier propertyId, BacnetValue value)
    {
        SetProperty(propertyId, value, null);
    }

    public void SetProperty(BacnetPropertyIdentifier propertyId, BacnetValue value, uint? priority)
    {
        if (propertyId != BacnetPropertyIdentifier.PresentValue)
        {
            base.SetProperty(propertyId, value);
            return;
        }

        var pa = GetProperty<PriorityArrayProperty>();

        if (priority.HasValue)
        {
            if (priority.Value < 1 || priority.Value > 16)
            {
                throw new ArgumentOutOfRangeException(nameof(priority), "Priority must be between 1 and 16.");
            }

            pa.WriteSlot(priority.Value, value);
        }
        else
        {
            base.SetProperty(BacnetPropertyIdentifier.RelinquishDefault, value);
        }

        RecalculatePresentValue();
    }

    private void RecalculatePresentValue()
    {
        var pa = GetProperty<PriorityArrayProperty>();
        var rd = GetProperty<TaggedRelinquishDefaultProperty>();
        var ccp = GetProperty<CurrentCommandPriorityProperty>();

        var activeValue = pa.GetActiveValue(rd.GetValue(), out var activePriority);

        base.SetProperty(BacnetPropertyIdentifier.PresentValue, activeValue);

        ccp.Value = activePriority;
        base.SetProperty(BacnetPropertyIdentifier.CurrentCommandPriority, ccp.GetValue());
        base.SetProperty(BacnetPropertyIdentifier.PriorityArray, pa.GetValue());
    }

    protected override void OnPropertyChanged(
        BacnetPropertyIdentifier propertyId,
        BacnetValue? oldValue,
        BacnetValue newValue)
    {
        if (propertyId == BacnetPropertyIdentifier.Reliability)
        {
            var reliability = GetProperty<ReliabilityProperty>();
            GetProperty<StatusFlagsProperty>().SetFaultBit(reliability.HasFault);
        }
        else if (propertyId == BacnetPropertyIdentifier.OutOfService)
        {
            GetProperty<StatusFlagsProperty>().SetOutOfServiceBit(IsOutOfService());
        }
        else if (propertyId == BacnetPropertyIdentifier.RelinquishDefault)
        {
            RecalculatePresentValue();
        }
    }
}
