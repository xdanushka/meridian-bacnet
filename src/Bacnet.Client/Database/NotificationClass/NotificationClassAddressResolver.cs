using System.Linq;
using Bacnet.Core;

namespace Bacnet.Client.Database.NotificationClass;

internal static class NotificationClassAddressResolver
{
    public static bool TryResolve(
        BacnetRecipient recipient,
        DeviceObject device,
        out BacnetAddress address)
    {
        address = default;

        if (recipient.Choice == BacnetRecipientChoice.Address)
        {
            address = recipient.Address;
            return true;
        }

        var bindingsVal = device.GetPropertyValue(BacnetPropertyIdentifier.DeviceAddressBinding);
        if (!bindingsVal.HasValue || bindingsVal.Value.RawValue is not BacnetAddressBinding[] bindings)
            return false;

        var match = bindings.FirstOrDefault(b => b.DeviceIdentifier == recipient.Device);
        if (match == default)
            return false;

        address = match.DeviceAddress;
        return true;
    }
}
