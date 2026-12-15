using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.IntrinsicReporting;

/// <summary>
/// Represents the Event_Algorithm_Inhibit_Ref property (ASHRAE 135-2020, property 355).
/// </summary>
public class EventAlgorithmInhibitRefProperty : BacnetPropertyBase
{
    /// <summary>
    /// BACnet sentinel meaning "uninitialized / no reference configured".
    /// </summary>
    public static readonly BacnetObjectPropertyReference UninitializedRef =
        new(new BacnetObjectId(BacnetObjectType.AnalogInput, 4194303),
            BacnetPropertyIdentifier.PresentValue);

    private BacnetObjectPropertyReference _value = UninitializedRef;

    public EventAlgorithmInhibitRefProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.EventAlgorithmInhibitRef, parent)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;
    public override string PropertyType => "BacnetObjectPropertyReference";

    public bool IsInitialized => _value.ObjectIdentifier.Instance != 4194303;

    public BacnetObjectPropertyReference Value => _value;

    public override BacnetValue GetValue() =>
        new(BacnetApplicationTags.ContextSpecificEncoded, _value);

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetObjectPropertyReference r)
            _value = r;
        else if (value.Tag == BacnetApplicationTags.Null)
            _value = UninitializedRef;
    }
}
