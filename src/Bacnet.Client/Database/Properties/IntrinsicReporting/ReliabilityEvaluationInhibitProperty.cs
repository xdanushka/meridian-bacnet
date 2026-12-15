using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.IntrinsicReporting;

/// <summary>
/// When TRUE, the object's Reliability evaluation loop is inhibited and
/// Reliability is forced to NoFaultDetected without evaluating the actual state.
/// ASHRAE 135-2020: Reliability_Evaluation_Inhibit (property 357)
/// </summary>
public class ReliabilityEvaluationInhibitProperty : BacnetPropertyBase
{
    private bool _value;

    public ReliabilityEvaluationInhibitProperty(BacnetObjectBase parent, bool defaultValue = false)
        : base(BacnetPropertyIdentifier.ReliabilityEvaluationInhibit, parent)
    {
        _value = defaultValue;
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Boolean;

    public bool Value { get => _value; set => _value = value; }

    public override BacnetValue GetValue() => new(BacnetApplicationTags.Boolean, _value);
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is bool b) _value = b;
        else _value = Convert.ToBoolean(value.RawValue);
    }
}
