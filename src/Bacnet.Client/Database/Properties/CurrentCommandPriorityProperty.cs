using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Current_Command_Priority (property 58) — BACnetOptionalUnsigned, read-only.
/// <para>
/// Equals the index (1–16) of the highest-priority active slot in Priority_Array,
/// or Null when Present_Value comes from Relinquish_Default.
/// </para>
/// </summary>
public class CurrentCommandPriorityProperty : GenericBacnetProperty<BacnetOptionalUnsigned>
{
    public CurrentCommandPriorityProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.CurrentCommandPriority, parent, BacnetOptionalUnsigned.Null)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    // BACnetOptionalUnsigned encodes as NULL or UnsignedInt on the wire.
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.UnsignedInt;
    public override string PropertyType => "OptionalUnsigned";

    public override BacnetValue GetValue() =>
        _value.IsNull
            ? new BacnetValue(BacnetApplicationTags.Null, null)
            : BacnetValue.FromUnsigned(_value.Value);

    public override void SetValue(BacnetValue value)
    {
        if (value.Tag == BacnetApplicationTags.Null || value.RawValue == null)
            _value = BacnetOptionalUnsigned.Null;
        else
            _value = BacnetOptionalUnsigned.FromValue(Convert.ToUInt32(value.RawValue));
    }


}
