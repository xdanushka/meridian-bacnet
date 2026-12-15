using System;
using Bacnet.Core;
namespace Bacnet.Client.Database.Properties.Formatting;
/// <summary>
/// A property of a remote device, known only by its identifier and the value read from the wire,
/// so remote values go through the same formatters and parsers as the local database's properties.
/// </summary>
internal sealed class RemoteValueProperty : BacnetPropertyBase
{
    private readonly BacnetApplicationTags _tag;
    private readonly BacnetValue _value;
    public RemoteValueProperty(BacnetPropertyIdentifier propertyId, BacnetApplicationTags tag, BacnetValue value)
        : base(propertyId, null!)
    {
        _tag = tag;
        _value = value;
    }
    public override BacnetApplicationTags ApplicationTag => _tag;
    public override BacnetValue GetValue() => _value;
    public override void SetValue(BacnetValue value) => throw new NotSupportedException("A remote property value is read-only here.");
}