using System;
using System.Collections.Generic;
using System.Linq;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class ActionProperty : GenericBacnetProperty<BacnetActionList[]>
{
    public ActionProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.Action, parent, Array.Empty<BacnetActionList>())
    {
    }

    public override bool IsArray => true;
    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;

    public override BacnetValue GetValue()
    {
        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, _value);
    }

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetActionList[] array)
        {
            _value = array;
        }
        else if (value.RawValue is BacnetValue[] valArray)
        {
            var list = new List<BacnetActionList>();
            foreach (var val in valArray)
            {
                if (val.RawValue is BacnetActionList al)
                {
                    list.Add(al);
                }
            }
            _value = list.ToArray();
        }
        else if (value.RawValue == null)
        {
            _value = Array.Empty<BacnetActionList>();
        }
    }
}
