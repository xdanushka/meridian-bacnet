using System;
using Bacnet.Core;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Behaviours;

namespace Bacnet.Client.Database;

public class BinaryInputObject : BacnetObjectBase, ITickable
{
    private readonly IntrinsicReportingBehaviour _reporting = new();
    private readonly ChangeOfStateAlgorithm _cosAlgo = new(isBinary: true);

    public BinaryInputObject(BacnetObjectId objectId) : base(objectId)
    {
        // Compose properties using the specific class hierarchy
        AddProperty(new BinaryPresentValueProperty(this, BacnetBinaryPV.Inactive));
        AddProperty(new StatusFlagsProperty(this));
        AddProperty(new EventStateProperty(this));
        AddProperty(new OutOfServiceProperty(this));
        AddProperty(new ReliabilityProperty(this));
        AddProperty(new PolarityProperty(this, BacnetPolarity.Normal));
        
        AddProperty(new InactiveTextProperty(this, "Off"));
        AddProperty(new ActiveTextProperty(this, "On"));
        AddProperty(new DeviceTypeProperty(this, "Fan Status Switch"));

        // ObjectName and Description are already added in BacnetObjectBase constructor
        SetProperty(BacnetPropertyIdentifier.Description, BacnetValue.FromString("Binary Input Sensor"));

        // Intrinsic reporting: shared properties + ChangeOfState algorithm properties
        _reporting.Register(this);
        _cosAlgo.Register(this, _reporting);
    }

    /// <summary>
    /// Called by the ObjectRuntimeScheduler tick to process pending TimeDelay transitions.
    /// </summary>
    public void Tick() => _cosAlgo.Tick();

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
        else if (propertyId == BacnetPropertyIdentifier.Polarity)
        {
            if (!IsOutOfService())
            {
                var pvProp = GetProperty<BinaryPresentValueProperty>();
                var currentVal = pvProp.Value;
                var invertedVal = currentVal == BacnetBinaryPV.Active ? BacnetBinaryPV.Inactive : BacnetBinaryPV.Active;
                pvProp.Value = invertedVal;
                SetProperty(BacnetPropertyIdentifier.PresentValue, pvProp.GetValue());
            }
        }
        else if (propertyId == BacnetPropertyIdentifier.PresentValue)
        {
            var pv = newValue.RawValue is BacnetBinaryPV bpv ? bpv : (BacnetBinaryPV)Convert.ToUInt32(newValue.RawValue);
            _cosAlgo.EvaluateBinaryPresentValue(pv);
        }

        _reporting.OnPropertyChanged(propertyId, oldValue, newValue);
    }
}
