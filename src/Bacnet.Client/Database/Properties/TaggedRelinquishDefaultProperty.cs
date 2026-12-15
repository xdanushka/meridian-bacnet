using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Writable Relinquish_Default whose application tag matches Present_Value.
/// </summary>
public class TaggedRelinquishDefaultProperty : BacnetPropertyBase
{
    private BacnetValue _value;

    public TaggedRelinquishDefaultProperty(BacnetObjectBase parent, BacnetApplicationTags tag, BacnetValue defaultValue)
        : base(BacnetPropertyIdentifier.RelinquishDefault, parent)
    {
        ApplicationTag = tag;
        _value = defaultValue;
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag { get; }

    public override BacnetValue GetValue() => _value;

    public override void SetValue(BacnetValue value)
    {
        _value = value;
    }
}
