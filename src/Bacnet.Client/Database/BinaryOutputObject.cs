using System;
using Bacnet.Core;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Behaviours;

namespace Bacnet.Client.Database;

public class BinaryOutputObject : BacnetObjectBase, ITickable
{
    private readonly IntrinsicReportingBehaviour _reporting = new();
    private readonly ChangeOfStateAlgorithm _cosAlgo = new(isBinary: true);

    public BinaryOutputObject(BacnetObjectId objectId) : base(objectId)
    {
        // Compose properties using the specific class hierarchy
        // PresentValue is Commandable in BinaryOutputObject
        AddProperty(new BinaryPresentValueProperty(this, BacnetBinaryPV.Inactive));
        AddProperty(new PriorityArrayProperty(this));
        AddProperty(new BinaryRelinquishDefaultProperty(this, BacnetBinaryPV.Inactive));
        AddProperty(new CurrentCommandPriorityProperty(this));

        AddProperty(new StatusFlagsProperty(this));
        AddProperty(new EventStateProperty(this));
        AddProperty(new OutOfServiceProperty(this));
        AddProperty(new PolarityProperty(this, BacnetPolarity.Normal));
        
        AddProperty(new InactiveTextProperty(this, "Off"));
        AddProperty(new ActiveTextProperty(this, "On"));
        AddProperty(new DeviceTypeProperty(this, "Relay Switch"));
        AddProperty(new ReliabilityProperty(this));

        // ObjectName and Description are already added in BacnetObjectBase constructor
        SetProperty(BacnetPropertyIdentifier.Description, BacnetValue.FromString("Binary Output Actuator"));

        // Intrinsic reporting: shared properties + ChangeOfState algorithm properties
        _reporting.Register(this);
        _cosAlgo.Register(this, _reporting);
    }

    /// <summary>
    /// Called by the ObjectRuntimeScheduler tick to process pending TimeDelay transitions.
    /// </summary>
    public void Tick() => _cosAlgo.Tick();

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
        var rd = GetProperty<BinaryRelinquishDefaultProperty>();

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
            // Direct write (without priority) updates Relinquish_Default
            if (value.RawValue is BacnetBinaryPV pv)
                rd.Value = pv;
            else
                rd.Value = (BacnetBinaryPV)Convert.ToUInt16(value.RawValue);
            base.SetProperty(BacnetPropertyIdentifier.RelinquishDefault, value);
        }

        RecalculatePresentValue();
    }

    private void RecalculatePresentValue()
    {
        var pa = GetProperty<PriorityArrayProperty>();
        var rd = GetProperty<BinaryRelinquishDefaultProperty>();
        var ccp = GetProperty<CurrentCommandPriorityProperty>();

        var activeValue = pa.GetActiveValue(rd.GetValue(), out var activePriority);

        // Update PresentValue internally without triggering circular Recalculate
        base.SetProperty(BacnetPropertyIdentifier.PresentValue, activeValue);

        // Update CurrentCommandPriority
        ccp.Value = activePriority;
        base.SetProperty(BacnetPropertyIdentifier.CurrentCommandPriority, ccp.GetValue());
        
        // Notify of PriorityArray change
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
        else if (propertyId == BacnetPropertyIdentifier.PresentValue)
        {
            var pv = newValue.RawValue is BacnetBinaryPV bpv ? bpv : (BacnetBinaryPV)Convert.ToUInt32(newValue.RawValue);
            _cosAlgo.EvaluateBinaryPresentValue(pv);
        }

        _reporting.OnPropertyChanged(propertyId, oldValue, newValue);
    }
}
