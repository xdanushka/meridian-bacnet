using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class SimpleBacnetProperty<T> : GenericBacnetProperty<T>
{
    private readonly BacnetApplicationTags _tag;
    private readonly BacnetPropertyAccess _access;

    public SimpleBacnetProperty(
        BacnetPropertyIdentifier propertyId,
        BacnetObjectBase parent,
        T defaultValue,
        BacnetApplicationTags tag,
        BacnetPropertyAccess access = BacnetPropertyAccess.ReadOnly)
        : base(propertyId, parent, defaultValue)
    {
        _tag = tag;
        _access = access;
    }

    public override BacnetPropertyAccess AccessType => _access;
    public override BacnetApplicationTags ApplicationTag => _tag;

    public override string PropertyType
    {
        get
        {
            if (PropertyId == BacnetPropertyIdentifier.Tags)
            {
                return "Array of NameValue";
            }
            if (_tag == BacnetApplicationTags.Enumerated)
            {
                return "Enumerated";
            }

            var type = typeof(T);
            if (type.IsEnum)
            {
                return "Enumerated";
            }

            if (type == typeof(uint)) return "Unsigned";
            if (type == typeof(int)) return "Integer";
            if (type == typeof(float)) return "Real";
            if (type == typeof(double)) return "Double";
            if (type == typeof(bool)) return "Boolean";
            if (type == typeof(string)) return "CharacterString";

            return type.Name;
        }
    }

    public override BacnetValue GetValue()
    {
        if (_value is bool b) return BacnetValue.FromBoolean(b);
        if (_value is uint u) return BacnetValue.FromUnsigned(u);
        if (_value is int i) return BacnetValue.FromSigned(i);
        if (_value is float f) return BacnetValue.FromReal(f);
        if (_value is double d) return BacnetValue.FromDouble(d);
        if (_value is string s) return BacnetValue.FromString(s);
        return new BacnetValue(_tag, _value);
    }

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue == null) return;
        if (typeof(T).IsEnum)
        {
            _value = (T)Enum.ToObject(typeof(T), value.RawValue);
        }
        else if (value.RawValue is T directVal)
        {
            _value = directVal;
        }
        else
        {
            _value = (T)Convert.ChangeType(value.RawValue, typeof(T))!;
        }
    }
}
