using System;
using Bacnet.Core;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Behaviours;

namespace Bacnet.Client.Database;

public class MultiStateOutputObject : BacnetObjectBase, ITickable
{
    private readonly IntrinsicReportingBehaviour _reporting = new();
    private readonly ChangeOfStateAlgorithm _cosAlgo = new(isBinary: false);

    public MultiStateOutputObject(BacnetObjectId objectId) : base(objectId)
    {
        // Compose properties using the specific class hierarchy
        AddProperty(new NumberOfStatesProperty(this, 3));
        AddProperty(new StateTextProperty(this, 3));
        AddProperty(new MultiStatePresentValueProperty(this, 1));
        AddProperty(new PriorityArrayProperty(this));
        AddProperty(new MultiStateRelinquishDefaultProperty(this, 1));
        AddProperty(new CurrentCommandPriorityProperty(this));

        AddProperty(new StatusFlagsProperty(this));
        AddProperty(new EventStateProperty(this));
        AddProperty(new OutOfServiceProperty(this));
        AddProperty(new ReliabilityProperty(this));
        AddProperty(new DeviceTypeProperty(this, "Multi-state Actuator"));

        // ObjectName and Description are already added in BacnetObjectBase constructor
        SetProperty(BacnetPropertyIdentifier.Description, BacnetValue.FromString("Multi-state Output Actuator"));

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

        if (IsOutOfService() && !priority.HasValue)
        {
            var pvProp = GetProperty<MultiStatePresentValueProperty>();
            pvProp.Value = Convert.ToUInt32(value.RawValue);
            base.SetProperty(BacnetPropertyIdentifier.PresentValue, value);
            EvaluateReliability();
            return;
        }

        var pa = GetProperty<PriorityArrayProperty>();
        var rd = GetProperty<MultiStateRelinquishDefaultProperty>();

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
            uint val = Convert.ToUInt32(value.RawValue);
            rd.SetValue(value);
            base.SetProperty(BacnetPropertyIdentifier.RelinquishDefault, value);
        }

        RecalculatePresentValue();
    }

    private void RecalculatePresentValue()
    {
        var pa = GetProperty<PriorityArrayProperty>();
        var rd = GetProperty<MultiStateRelinquishDefaultProperty>();
        var ccp = GetProperty<CurrentCommandPriorityProperty>();

        var activeValue = pa.GetActiveValue(rd.GetValue(), out var activePriority);

        // Update PresentValue internally without triggering circular Recalculate
        var pvProp = GetProperty<MultiStatePresentValueProperty>();
        pvProp.Value = Convert.ToUInt32(activeValue.RawValue);
        base.SetProperty(BacnetPropertyIdentifier.PresentValue, activeValue);

        // Update CurrentCommandPriority
        ccp.Value = activePriority;
        base.SetProperty(BacnetPropertyIdentifier.CurrentCommandPriority, ccp.GetValue());
        
        // Notify of PriorityArray change
        base.SetProperty(BacnetPropertyIdentifier.PriorityArray, pa.GetValue());

        EvaluateReliability();
    }

    private void EvaluateReliability()
    {
        if (IsOutOfService())
        {
            return;
        }

        var numStatesProp = GetProperty(BacnetPropertyIdentifier.NumberOfStates);
        if (numStatesProp == null) return;
        uint numStates = Convert.ToUInt32(numStatesProp.GetValue().RawValue);

        // 1. Check Configuration Error: if any active slot in PriorityArray or RelinquishDefault > NumberOfStates
        bool hasConfigError = false;
        
        var pa = GetProperty<PriorityArrayProperty>();
        foreach (var slot in pa.Slots)
        {
            if (slot.Tag != BacnetApplicationTags.Null && slot.RawValue != null)
            {
                uint val = Convert.ToUInt32(slot.RawValue);
                if (val > numStates)
                {
                    hasConfigError = true;
                    break;
                }
            }
        }

        if (!hasConfigError)
        {
            var rd = GetProperty(BacnetPropertyIdentifier.RelinquishDefault);
            if (rd != null && rd.GetValue().RawValue != null)
            {
                uint val = Convert.ToUInt32(rd.GetValue().RawValue);
                if (val > numStates)
                {
                    hasConfigError = true;
                }
            }
        }

        if (hasConfigError)
        {
            SetProperty(BacnetPropertyIdentifier.Reliability, BacnetValue.FromEnumerated((uint)BacnetReliability.ConfigurationError));
            return;
        }

        // 2. Check MultiStateOutOfRange: if PresentValue > NumberOfStates
        var pvProp = GetProperty<MultiStatePresentValueProperty>();
        if (pvProp.Value > numStates)
        {
            SetProperty(BacnetPropertyIdentifier.Reliability, BacnetValue.FromEnumerated((uint)BacnetReliability.MultiStateOutOfRange));
            return;
        }

        // 3. Otherwise normal
        SetProperty(BacnetPropertyIdentifier.Reliability, BacnetValue.FromEnumerated((uint)BacnetReliability.NoFaultDetected));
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
            EvaluateReliability();
        }
        else if (propertyId == BacnetPropertyIdentifier.NumberOfStates || propertyId == BacnetPropertyIdentifier.RelinquishDefault)
        {
            EvaluateReliability();
        }
        else if (propertyId == BacnetPropertyIdentifier.PresentValue)
        {
            uint stateNum = Convert.ToUInt32(newValue.RawValue);
            _cosAlgo.EvaluateMultiStatePresentValue(stateNum);
        }

        _reporting.OnPropertyChanged(propertyId, oldValue, newValue);
    }
}
