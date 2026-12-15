using System;
using System.Collections.Generic;
using System.Linq;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.IntrinsicReporting;

/// <summary>
/// A list of multi-state Present_Value numbers that are considered "in alarm".
/// When Present_Value equals any value in this list, the object transitions to
/// Offnormal EventState (ChangeOfState algorithm).
/// Values are 1-based unsigned integers matching NumberOfStates range.
/// ASHRAE 135-2020: Alarm_Values (property 7)
/// </summary>
public class AlarmValuesProperty : BacnetPropertyBase
{
    private readonly List<uint> _values;

    public AlarmValuesProperty(BacnetObjectBase parent, IEnumerable<uint>? defaultValues = null)
        : base(BacnetPropertyIdentifier.AlarmValues, parent)
    {
        _values = defaultValues != null ? new List<uint>(defaultValues) : new List<uint>();
    }

    public override bool IsArray => true;
    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.UnsignedInt;

    public IReadOnlyList<uint> Values => _values;

    /// <summary>Returns true if the given state number is in the alarm set.</summary>
    public bool IsInAlarm(uint stateNumber) => _values.Contains(stateNumber);

    public override BacnetValue GetValue() =>
        new(BacnetApplicationTags.ContextSpecificEncoded, _values.ToArray());

    public override void SetValue(BacnetValue value)
    {
        _values.Clear();
        switch (value.RawValue)
        {
            case uint[] arr:
                _values.AddRange(arr);
                break;
            case uint u:
                _values.Add(u);
                break;
            case IEnumerable<uint> enumerable:
                _values.AddRange(enumerable);
                break;
        }
    }

    public override string ToString() =>
        _values.Count == 0 ? "(none)" : string.Join(", ", _values);
}
