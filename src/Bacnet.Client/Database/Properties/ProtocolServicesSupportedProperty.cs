using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class ProtocolServicesSupportedProperty : BacnetPropertyBase, IBitStringProperty
{
    private BacnetBitString _value;

    public ProtocolServicesSupportedProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.ProtocolServicesSupported, parent)
    {
        var flags = BacnetServicesSupported.WhoIs |
                    BacnetServicesSupported.IAm |
                    BacnetServicesSupported.WhoHas |
                    BacnetServicesSupported.IHave |
                    BacnetServicesSupported.ReadProperty |
                    BacnetServicesSupported.ReadPropertyMultiple |
                    BacnetServicesSupported.WriteProperty |
                    BacnetServicesSupported.ReadRange;

        _value = flags.ToBitString(bitCount: 49);
    }

    public void EnableServices(BacnetServicesSupported flags)
    {
        var currentFlags = _value.ToFlags<BacnetServicesSupported>() | flags;
        _value = currentFlags.ToBitString(bitCount: 49);
    }

    public void DisableServices(BacnetServicesSupported flags)
    {
        var currentFlags = _value.ToFlags<BacnetServicesSupported>() & ~flags;
        _value = currentFlags.ToBitString(bitCount: 49);
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.BitString;

    public override BacnetValue GetValue() => BacnetValue.FromBitString(_value);

    public override void SetValue(BacnetValue value)
    {
        throw new InvalidOperationException("Protocol_Services_Supported is read-only.");
    }

    public string[] GetBitNames() =>
        BacnetBitStringExtensions.ToBitIndexedNames<BacnetServicesSupported>(bitCount: 49);

    public override string ToString() => GetFormattedValue()?.ToString() ?? "";
}
