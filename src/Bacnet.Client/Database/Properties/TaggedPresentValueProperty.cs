using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Commandable Present_Value whose application tag is supplied by a <see cref="PrimitiveValueSpec"/>.
/// </summary>
public class TaggedPresentValueProperty : BacnetPropertyBase
{
    private BacnetValue _value;

    public TaggedPresentValueProperty(BacnetObjectBase parent, BacnetApplicationTags tag, BacnetValue defaultValue)
        : base(BacnetPropertyIdentifier.PresentValue, parent)
    {
        ApplicationTag = tag;
        _value = defaultValue;
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Commandable;
    public override BacnetApplicationTags ApplicationTag { get; }

    public override BacnetValue GetValue() => _value;

    public override void SetValue(BacnetValue value)
    {
        _value = value;
    }
}
