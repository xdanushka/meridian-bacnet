using System;
using System.Linq;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Represents the List_Of_Object_Property_References property of the Schedule Object.
/// </summary>
public class ListOfObjectPropertyReferencesProperty : GenericBacnetProperty<BacnetDeviceObjectPropertyReference[]>
{
    public ListOfObjectPropertyReferencesProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.ListOfObjectPropertyReferences, parent, Array.Empty<BacnetDeviceObjectPropertyReference>())
    {
    }

    public ListOfObjectPropertyReferencesProperty(BacnetObjectBase parent, BacnetDeviceObjectPropertyReference[] defaultValue)
        : base(BacnetPropertyIdentifier.ListOfObjectPropertyReferences, parent, defaultValue?.Distinct().ToArray() ?? Array.Empty<BacnetDeviceObjectPropertyReference>())
    {
    }

    // BACnetLIST OF BACnetDeviceObjectPropertyReference — not a BACnetARRAY.
    public override bool IsArray => false;
    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;
    public override string PropertyType => "Array of BacnetDeviceObjectPropertyReference";

    new public BacnetDeviceObjectPropertyReference[] Value
    {
        get => _value;
        set => _value = value?.Distinct().ToArray() ?? Array.Empty<BacnetDeviceObjectPropertyReference>();
    }

    public override BacnetValue GetValue() => new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, _value);

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetDeviceObjectPropertyReference[] array)
            _value = array?.Distinct().ToArray() ?? Array.Empty<BacnetDeviceObjectPropertyReference>();
    }

    public override string ToString()
    {
        if (_value == null || _value.Length == 0) return "[]";
        return string.Join("; ", _value.Select(r => $"{r.ObjectIdentifier.Type}:{r.ObjectIdentifier.Instance}.{r.PropertyIdentifier}"));
    }
}
