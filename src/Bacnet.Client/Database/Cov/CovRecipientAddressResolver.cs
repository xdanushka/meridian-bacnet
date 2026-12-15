using Bacnet.Core;
using Bacnet.Client.Database.Properties;

namespace Bacnet.Client.Database.Cov;

/// <summary>
/// Resolves BACnet recipient addresses for COV notification delivery.
/// </summary>
public sealed class CovRecipientAddressResolver
{
    public BacnetAddress? Resolve(DeviceObject device, BacnetRecipient recipient)
    {
        if (recipient.Choice == BacnetRecipientChoice.Address)
            return recipient.Address;

        if (recipient.Choice != BacnetRecipientChoice.Device)
            return null;

        var bindingsVal = device.GetPropertyValue(BacnetPropertyIdentifier.DeviceAddressBinding);
        if (bindingsVal is not { RawValue: BacnetAddressBinding[] bindings })
            return null;

        var match = bindings.FirstOrDefault(b => b.DeviceIdentifier == recipient.Device);
        return match == default ? null : match.DeviceAddress;
    }
}
