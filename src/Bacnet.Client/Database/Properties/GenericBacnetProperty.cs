using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public abstract class GenericBacnetProperty<T> : BacnetPropertyBase, IEnumProperty
{
    protected T _value;

    protected GenericBacnetProperty(
        BacnetPropertyIdentifier propertyId,
        BacnetObjectBase parent,
        T defaultValue)
        : base(propertyId, parent)
    {
        _value = defaultValue;
    }

    public T Value
    {
        get => _value;
        set => _value = value;
    }

    public override string PropertyType => ApplicationTag.ToString();

    public string[] GetChoices()
    {
        return typeof(T).IsEnum ? Enum.GetNames(typeof(T)) : Array.Empty<string>();
    }

    public bool TryParseChoice(string name, out uint value)
    {
        value = 0;
        if (!typeof(T).IsEnum || string.IsNullOrWhiteSpace(name))
            return false;

        if (Enum.TryParse(typeof(T), name, true, out var parsed) && parsed != null)
        {
            value = Convert.ToUInt32(parsed);
            return true;
        }

        return false;
    }

    public override string ToString()
    {
        if (_value != null && typeof(T).IsEnum)
        {
            return _value.ToString();
        }
        return base.ToString();
    }
}
