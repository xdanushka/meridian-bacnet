using System;
using System.Collections.Generic;
using System.Linq;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Device_Address_Binding (property 19) — array of BacnetAddressBinding, read‑only from the network.
/// The property can be modified locally via AddOrUpdate/SetBindings on the simulated device.
/// </summary>
public class DeviceAddressBindingProperty : GenericBacnetProperty<BacnetAddressBinding[]>
{
    private readonly object _lock = new();

    public DeviceAddressBindingProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.DeviceAddressBinding, parent, Array.Empty<BacnetAddressBinding>())
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    // The BACnet encoding for an array of context‑specific structs.
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;
    public override string PropertyType => "Array";

    public override BacnetValue GetValue()
    {
        // Return the current array payload.
        lock (_lock)
        {
            return new BacnetValue(ApplicationTag, _value);
        }
    }

    public override void SetValue(BacnetValue value)
    {
        // Network‑side writes are prohibited – keep existing value.
        throw new InvalidOperationException("Device_Address_Binding is read-only from the network.");
    }

    // ----- Local mutation helpers -------------------------------------------------

    /// <summary>
    /// Adds or updates an address binding locally on the simulated device.
    /// </summary>
    public void AddOrUpdate(BacnetObjectId deviceId, BacnetAddress address)
    {
        if (deviceId.Type != BacnetObjectType.Device)
            throw new ArgumentException("The object identifier for an Address Binding must be of type 'Device'.");

        lock (_lock)
        {
            var binding = new BacnetAddressBinding(deviceId, address);
            var list = _value?.ToList() ?? new List<BacnetAddressBinding>();
            int index = list.FindIndex(b => b.DeviceIdentifier == deviceId);
            if (index >= 0)
                list[index] = binding;
            else
                list.Add(binding);
            _value = list.ToArray();
        }
    }

    /// <summary>
    /// Overwrites the whole bindings collection.
    /// </summary>
    public void SetBindings(IEnumerable<BacnetAddressBinding> bindings)
    {
        lock (_lock)
        {
            _value = bindings?.ToArray() ?? Array.Empty<BacnetAddressBinding>();
        }
    }


}
