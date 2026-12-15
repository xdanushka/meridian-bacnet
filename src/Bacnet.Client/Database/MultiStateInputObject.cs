using System;
using Bacnet.Core;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Behaviours;

namespace Bacnet.Client.Database;

public class MultiStateInputObject : BacnetObjectBase, ITickable
{
    private readonly IntrinsicReportingBehaviour _reporting = new();
    private readonly ChangeOfStateAlgorithm _cosAlgo = new(isBinary: false);

    public MultiStateInputObject(BacnetObjectId objectId) : base(objectId)
    {
        // Compose properties using the specific class hierarchy
        AddProperty(new NumberOfStatesProperty(this, 3));
        AddProperty(new StateTextProperty(this, 3));
        AddProperty(new MultiStatePresentValueProperty(this, 1));
        
        AddProperty(new StatusFlagsProperty(this));
        AddProperty(new EventStateProperty(this));
        AddProperty(new OutOfServiceProperty(this));
        AddProperty(new ReliabilityProperty(this));
        AddProperty(new DeviceTypeProperty(this, "Multi-state Sensor"));

        // ObjectName and Description are already added in BacnetObjectBase constructor
        SetProperty(BacnetPropertyIdentifier.Description, BacnetValue.FromString("Multi-state Input Sensor"));

        // Intrinsic reporting: shared properties + ChangeOfState algorithm properties
        _reporting.Register(this);
        _cosAlgo.Register(this, _reporting);
    }

    /// <summary>
    /// Called by the ObjectRuntimeScheduler tick to process pending TimeDelay transitions.
    /// </summary>
    public void Tick() => _cosAlgo.Tick();

    private void EvaluateReliability()
    {
        if (IsOutOfService())
        {
            return;
        }

        var numStatesProp = GetProperty(BacnetPropertyIdentifier.NumberOfStates);
        if (numStatesProp == null) return;
        uint numStates = Convert.ToUInt32(numStatesProp.GetValue().RawValue);

        var pvProp = GetProperty<MultiStatePresentValueProperty>();
        if (pvProp.Value > numStates)
        {
            SetProperty(BacnetPropertyIdentifier.Reliability, BacnetValue.FromEnumerated((uint)BacnetReliability.MultiStateOutOfRange));
            return;
        }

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
        else if (propertyId == BacnetPropertyIdentifier.NumberOfStates || propertyId == BacnetPropertyIdentifier.PresentValue)
        {
            EvaluateReliability();
            if (propertyId == BacnetPropertyIdentifier.PresentValue)
            {
                uint stateNum = Convert.ToUInt32(newValue.RawValue);
                _cosAlgo.EvaluateMultiStatePresentValue(stateNum);
            }
        }

        _reporting.OnPropertyChanged(propertyId, oldValue, newValue);
    }
}
