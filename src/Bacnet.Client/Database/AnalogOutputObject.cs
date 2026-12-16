using System;
using Bacnet.Core;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Behaviours;

namespace Bacnet.Client.Database;

public class AnalogOutputObject : BacnetObjectBase, ITickable
{
    private readonly IntrinsicReportingBehaviour _reporting = new();
    private readonly AnalogHighLowLimitAlgorithm _limitAlgo = new();
    public AnalogOutputObject(BacnetObjectId objectId) : base(objectId)
    {
        // Compose properties using the specific class hierarchy
        // PresentValue is Commandable in AnalogOutputObject
        AddProperty(new PresentValueProperty(this, 0.0f));
        AddProperty(new PriorityArrayProperty(this));
        AddProperty(new RelinquishDefaultProperty(this, 0.0f));
        AddProperty(new CurrentCommandPriorityProperty(this));

        AddProperty(new StatusFlagsProperty(this));
        AddProperty(new EventStateProperty(this));
        AddProperty(new OutOfServiceProperty(this));
        AddProperty(new UnitsProperty(this, BacnetEngineeringUnits.Percent));
        AddProperty(new ReliabilityProperty(this));

        AddProperty(new DeviceTypeProperty(this, "Control Valve Actuator"));
        AddProperty(new MinPresValueProperty(this, 0.0f));
        AddProperty(new MaxPresValueProperty(this, 100.0f));
        AddProperty(new ResolutionProperty(this, 0.1f));
        AddProperty(new COVIncrementProperty(this, 0.5f));

        // ObjectName and Description are already added in BacnetObjectBase constructor
        SetProperty(BacnetPropertyIdentifier.Description, BacnetValue.FromString("Analog Output Actuator"));

        // Intrinsic reporting: shared properties + High-Low-Limit algorithm properties
        _reporting.Register(this);
        _limitAlgo.Register(this, _reporting);
    }

    /// <summary>
    /// Called by the ObjectRuntimeScheduler tick to process pending TimeDelay transitions.
    /// </summary>
    public void Tick() => _limitAlgo.Tick();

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
        var rd = GetProperty<RelinquishDefaultProperty>();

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
            rd.Value = value.RawValue is float f ? f : Convert.ToSingle(value.RawValue);
            base.SetProperty(BacnetPropertyIdentifier.RelinquishDefault, value);
        }

        RecalculatePresentValue();
    }

    private void RecalculatePresentValue()
    {
        var pa = GetProperty<PriorityArrayProperty>();
        var rd = GetProperty<RelinquishDefaultProperty>();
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
            float pv = newValue.RawValue is float f ? f : Convert.ToSingle(newValue.RawValue);
            _limitAlgo.EvaluatePresentValue(pv);
        }
        else if (AnalogHighLowLimitAlgorithm.ShouldReevaluateOnProperty(propertyId))
        {
            _limitAlgo.EvaluateCurrentPresentValue();
        }

        _reporting.OnPropertyChanged(propertyId, oldValue, newValue);
    }
}
