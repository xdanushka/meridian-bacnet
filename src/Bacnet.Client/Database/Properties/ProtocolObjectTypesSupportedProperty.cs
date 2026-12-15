using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

public class ProtocolObjectTypesSupportedProperty : BacnetPropertyBase, IBitStringProperty
{
    private readonly BacnetBitString _value;

    public ProtocolObjectTypesSupportedProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.ProtocolObjectTypesSupported, parent)
    {
        var flags = BacnetObjectTypesSupported.AnalogInput |
                    BacnetObjectTypesSupported.AnalogOutput |
                    BacnetObjectTypesSupported.AnalogValue |
                    BacnetObjectTypesSupported.BinaryInput |
                    BacnetObjectTypesSupported.BinaryOutput |
                    BacnetObjectTypesSupported.BinaryValue |
                    BacnetObjectTypesSupported.MultiStateInput |
                    BacnetObjectTypesSupported.MultiStateOutput |
                    BacnetObjectTypesSupported.MultiStateValue |
                    BacnetObjectTypesSupported.Schedule |
                    BacnetObjectTypesSupported.Calendar |
                    BacnetObjectTypesSupported.NotificationClass |
                    BacnetObjectTypesSupported.File |
                    BacnetObjectTypesSupported.TrendLog |
                    BacnetObjectTypesSupported.EventEnrollment |
                    BacnetObjectTypesSupported.Accumulator |
                    BacnetObjectTypesSupported.Device;

        foreach (var spec in PrimitiveValueCatalog.All)
            flags |= spec.SupportedFlag;

        _value = flags.ToBitString(bitCount: 63);
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.BitString;

    public override BacnetValue GetValue() => BacnetValue.FromBitString(_value);

    public override void SetValue(BacnetValue value)
    {
        throw new InvalidOperationException("Protocol_Object_Types_Supported is read-only.");
    }

    public string[] GetBitNames() =>
        BacnetBitStringExtensions.ToBitIndexedNames<BacnetObjectTypesSupported>(bitCount: 63);

    public override string ToString() => GetFormattedValue()?.ToString() ?? "";
}
