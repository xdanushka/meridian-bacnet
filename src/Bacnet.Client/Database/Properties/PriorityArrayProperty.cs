using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class PriorityArrayProperty : BacnetPropertyBase
{
    private readonly BacnetValue[] _slots = new BacnetValue[16];

    public PriorityArrayProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.PriorityArray, parent)
    {
        for (int i = 0; i < 16; i++)
        {
            _slots[i] = new BacnetValue(BacnetApplicationTags.Null, null);
        }
    }

    public override bool IsArray => true;
    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;

    public BacnetValue[] Slots => _slots;

    public override BacnetValue GetValue() => new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, _slots);

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetValue[] array && array.Length == 16)
        {
            Array.Copy(array, _slots, 16);
        }
    }

    public void WriteSlot(uint priority, BacnetValue value)
    {
        if (priority < 1 || priority > 16)
            throw new ArgumentOutOfRangeException(nameof(priority), "Priority must be between 1 and 16.");

        _slots[priority - 1] = value;
    }

    public BacnetValue GetActiveValue(BacnetValue relinquishDefault, out uint? activePriority)
    {
        activePriority = null;
        for (int i = 0; i < 16; i++)
        {
            var val = _slots[i];
            if (val.Tag != BacnetApplicationTags.Null && val.RawValue != null)
            {
                activePriority = (uint)(i + 1);
                return val;
            }
        }
        return relinquishDefault;
    }


}
