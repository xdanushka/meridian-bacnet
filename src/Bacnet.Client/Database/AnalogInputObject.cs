using System;
using Bacnet.Core;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Behaviours;

namespace Bacnet.Client.Database;

public class AnalogInputObject : BacnetObjectBase, ITickable
{
    private readonly IntrinsicReportingBehaviour _reporting = new();
    private readonly AnalogHighLowLimitAlgorithm _limitAlgo = new();

    public AnalogInputObject(BacnetObjectId objectId) : base(objectId)
    {
        // Domain properties
        AddProperty(new PresentValueProperty(this, 0.0f));
        AddProperty(new StatusFlagsProperty(this));
        AddProperty(new EventStateProperty(this));
        AddProperty(new OutOfServiceProperty(this));
        AddProperty(new UnitsProperty(this, BacnetEngineeringUnits.DegreesCelsius));
        AddProperty(new ReliabilityProperty(this));
        AddProperty(new DeviceTypeProperty(this, "Temperature Sensor"));
        AddProperty(new MinPresValueProperty(this, -50.0f));
        AddProperty(new MaxPresValueProperty(this, 100.0f));
        AddProperty(new ResolutionProperty(this, 0.1f));
        AddProperty(new COVIncrementProperty(this, 0.5f));

        // ObjectName and Description are added in BacnetObjectBase constructor
        SetProperty(BacnetPropertyIdentifier.Description, BacnetValue.FromString("Analog Input Sensor"));

        // Intrinsic reporting: shared properties + High-Low-Limit algorithm properties
        _reporting.Register(this);
        _limitAlgo.Register(this, _reporting);
    }

    /// <summary>
    /// Called by the ObjectRuntimeScheduler tick to process pending TimeDelay transitions.
    /// </summary>
    public void Tick() => _limitAlgo.Tick();

    protected override void OnPropertyChanged(
        BacnetPropertyIdentifier propertyId,
        BacnetValue? oldValue,
        BacnetValue newValue)
    {
        // Reliability cascade → StatusFlags.Fault
        if (propertyId == BacnetPropertyIdentifier.Reliability)
        {
            var reliability = GetProperty<ReliabilityProperty>();
            GetProperty<StatusFlagsProperty>().SetFaultBit(reliability.HasFault);
        }
        // OutOfService cascade → StatusFlags.OutOfService
        else if (propertyId == BacnetPropertyIdentifier.OutOfService)
        {
            GetProperty<StatusFlagsProperty>().SetOutOfServiceBit(IsOutOfService());
        }
        // PresentValue change → evaluate limits
        else if (propertyId == BacnetPropertyIdentifier.PresentValue)
        {
            float pv = newValue.RawValue is float f ? f : Convert.ToSingle(newValue.RawValue);
            _limitAlgo.EvaluatePresentValue(pv);
        }
        else if (AnalogHighLowLimitAlgorithm.ShouldReevaluateOnProperty(propertyId))
        {
            _limitAlgo.EvaluateCurrentPresentValue();
        }

        // Delegate to shared reporting behaviour (ReliabilityEvaluationInhibit cascade etc.)
        _reporting.OnPropertyChanged(propertyId, oldValue, newValue);
    }
}
