using System;

namespace Bacnet.Core;

/// <summary>
/// Represents a BACnet Address Binding.
/// The standard defines this as a SEQUENCE containing a device object identifier and a BACnet address.
/// </summary>
public readonly struct BacnetAddressBinding : IEquatable<BacnetAddressBinding>
{
    /// <summary>
    /// The unique device identifier mapping to the address.
    /// </summary>
    public BacnetObjectId DeviceIdentifier { get; }

    /// <summary>
    /// The physical/virtual BACnet network address of the device.
    /// </summary>
    public BacnetAddress DeviceAddress { get; }

    /// <summary>
    /// Initializes a new BACnet Address Binding instance.
    /// </summary>
    /// <param name="deviceIdentifier">The object identifier of the device.</param>
    /// <param name="deviceAddress">The BACnet address for the corresponding device.</param>
    /// <exception cref="ArgumentException">Thrown if the provided identifier is not of type 'Device'.</exception>
    public BacnetAddressBinding(BacnetObjectId deviceIdentifier, BacnetAddress deviceAddress)
    {
        if (deviceIdentifier.Type != BacnetObjectType.Device)
        {
            throw new ArgumentException("The object identifier for an Address Binding must be of type 'Device'.", nameof(deviceIdentifier));
        }

        DeviceIdentifier = deviceIdentifier;
        DeviceAddress = deviceAddress;
    }

    /// <summary>
    /// Determines whether the specified <see cref="BacnetAddressBinding"/> is equal to the current instance.
    /// </summary>
    public bool Equals(BacnetAddressBinding other)
    {
        return DeviceIdentifier.Equals(other.DeviceIdentifier) && 
               DeviceAddress.Equals(other.DeviceAddress);
    }

    /// <summary>
    /// Determines whether the specified object is equal to the current <see cref="BacnetAddressBinding"/>.
    /// </summary>
    public override bool Equals(object? obj) => obj is BacnetAddressBinding other && Equals(other);

    /// <summary>
    /// Serves as the default hash function.
    /// </summary>
    public override int GetHashCode() => HashCode.Combine(DeviceIdentifier, DeviceAddress);

    /// <summary>
    /// Returns a string representation of the Address Binding.
    /// </summary>
    public override string ToString() => $"Binding [{DeviceIdentifier}] => {DeviceAddress}";

    /// <summary>
    /// Determines if two bindings are equal.
    /// </summary>
    public static bool operator ==(BacnetAddressBinding left, BacnetAddressBinding right) => left.Equals(right);

    /// <summary>
    /// Determines if two bindings are not equal.
    /// </summary>
    public static bool operator !=(BacnetAddressBinding left, BacnetAddressBinding right) => !left.Equals(right);
}
