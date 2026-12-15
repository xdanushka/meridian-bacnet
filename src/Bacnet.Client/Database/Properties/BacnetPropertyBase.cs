using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public abstract class BacnetPropertyBase
{
    public BacnetPropertyIdentifier PropertyId { get; }
    protected readonly BacnetObjectBase Parent;

    // Subclasses override these virtual/abstract properties
    public virtual bool IsArray => false;
    public virtual BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public abstract BacnetApplicationTags ApplicationTag { get; }
    public virtual bool IsNullable => IsCommandable();

    public virtual string WriteRejectedReason { get; init; }
        = "Property is not writable in its current state.";

    protected BacnetPropertyBase(
        BacnetPropertyIdentifier propertyId,
        BacnetObjectBase parent)
    {
        PropertyId = propertyId;
        Parent = parent;
    }

    public virtual bool CanWrite()
    {
        if (AccessType == BacnetPropertyAccess.ReadOnly) return false;
        return true;
    }

    public virtual bool CanRead() => true;
    public bool IsCommandable() => AccessType == BacnetPropertyAccess.Commandable;

    public abstract BacnetValue GetValue();
    public abstract void SetValue(BacnetValue value);

    public virtual string PropertyType => ApplicationTag.ToString();

    public virtual object? GetFormattedValue()
    {
        var val = GetValue();
        return Formatting.PropertyValueFormatter.Instance.Format(this, val.RawValue);
    }

    public virtual void SetValueFromJson(string jsonStr)
    {
        SetValue(Formatting.PropertyValueParser.Instance.Parse(this, jsonStr));
    }

    public override string ToString()
    {
        var val = GetValue();
        if (val.RawValue is BacnetBitString bs)
        {
            return bs.ToString();
        }
        return val.RawValue?.ToString() ?? "";
    }
}
