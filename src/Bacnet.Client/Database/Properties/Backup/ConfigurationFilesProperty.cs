using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Backup;

public class ConfigurationFilesProperty : GenericBacnetProperty<BacnetObjectId[]>
{
    public ConfigurationFilesProperty(BacnetObjectBase parent, BacnetObjectId[] defaultValue = null)
        : base(BacnetPropertyIdentifier.ConfigurationFiles, parent, defaultValue ?? Array.Empty<BacnetObjectId>())
    {
    }

    public override bool IsArray => true;
    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;

    public override BacnetValue GetValue() => new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, _value);
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetObjectId[] array)
            _value = array;
        else
            _value = Array.Empty<BacnetObjectId>();
    }
}
