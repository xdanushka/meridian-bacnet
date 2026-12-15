using System;
using System.Linq;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class TagsProperty : GenericBacnetProperty<BacnetNameValue[]>
{
    public TagsProperty(BacnetObjectBase parent, BacnetNameValue[]? defaultValue = null)
        : base(BacnetPropertyIdentifier.Tags, parent, defaultValue ?? Array.Empty<BacnetNameValue>())
    {
    }

    public override bool IsArray => true;
    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;
    public override string PropertyType => "Array of NameValue";

    public override BacnetValue GetValue()
    {
        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, _value);
    }

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetNameValue[] array)
        {
            _value = array;
        }
        else if (value.RawValue is string str)
        {
            _value = str.Split(',', StringSplitOptions.RemoveEmptyEntries)
                        .Select(s => ParseNameValue(s.Trim()))
                        .ToArray();
        }
        else if (value.RawValue is string[] strArray)
        {
            _value = strArray.Select(ParseNameValue).ToArray();
        }
        else if (value.RawValue is BacnetValue[] bArray)
        {
            _value = bArray.Select(v => ParseNameValue(v.RawValue?.ToString() ?? "")).ToArray();
        }
    }

    private static BacnetNameValue ParseNameValue(string str)
    {
        if (string.IsNullOrWhiteSpace(str)) return new BacnetNameValue("");
        var idx = str.IndexOf('=');
        if (idx == -1)
        {
            return new BacnetNameValue(str);
        }
        var name = str.Substring(0, idx).Trim();
        var valStr = str.Substring(idx + 1).Trim();
        return new BacnetNameValue(name, BacnetValue.FromString(valStr));
    }
}
