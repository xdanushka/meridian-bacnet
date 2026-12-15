using System;

namespace Bacnet.Core;

/// <summary>
/// Represents a BACnet Device Object Reference.
/// The standard defines this as a SEQUENCE containing an optional device identifier and a required object identifier.
/// </summary>
public readonly struct BacnetDeviceObjectReference : IEquatable<BacnetDeviceObjectReference>
{
    /// <summary>
    /// The optional device identifier. If present, it must be of type 'Device'.
    /// </summary>
    public BacnetObjectId? DeviceIdentifier { get; }

    /// <summary>
    /// The required object identifier.
    /// </summary>
    public BacnetObjectId ObjectIdentifier { get; }

    /// <summary>
    /// Initializes a new BACnet Device Object Reference.
    /// </summary>
    /// <param name="objectIdentifier">The required object identifier.</param>
    /// <param name="deviceIdentifier">The optional device identifier.</param>
    /// <exception cref="ArgumentException">Thrown if a device identifier is provided but is not of type 'Device'.</exception>
    public BacnetDeviceObjectReference(BacnetObjectId objectIdentifier, BacnetObjectId? deviceIdentifier = null)
    {
        if (deviceIdentifier.HasValue && deviceIdentifier.Value.Type != BacnetObjectType.Device)
        {
            throw new ArgumentException("The optional device identifier must be of type 'Device'.", nameof(deviceIdentifier));
        }

        ObjectIdentifier = objectIdentifier;
        DeviceIdentifier = deviceIdentifier;
    }

    /// <summary>
    /// Determines whether the specified <see cref="BacnetDeviceObjectReference"/> is equal to the current instance.
    /// </summary>
    public bool Equals(BacnetDeviceObjectReference other)
    {
        return Nullable.Equals(DeviceIdentifier, other.DeviceIdentifier) && 
               ObjectIdentifier.Equals(other.ObjectIdentifier);
    }

    /// <summary>
    /// Determines whether the specified object is equal to the current <see cref="BacnetDeviceObjectReference"/>.
    /// </summary>
    public override bool Equals(object? obj) => obj is BacnetDeviceObjectReference other && Equals(other);

    /// <summary>
    /// Serves as the default hash function.
    /// </summary>
    public override int GetHashCode() => HashCode.Combine(DeviceIdentifier, ObjectIdentifier);

    /// <summary>
    /// Returns a string representation of the reference.
    /// </summary>
    public override string ToString()
    {
        return DeviceIdentifier.HasValue 
            ? $"[{DeviceIdentifier.Value}] -> [{ObjectIdentifier}]" 
            : $"[Local] -> [{ObjectIdentifier}]";
    }

    /// <summary>
    /// Determines if two references are equal.
    /// </summary>
    public static bool operator ==(BacnetDeviceObjectReference left, BacnetDeviceObjectReference right) => left.Equals(right);

    /// <summary>
    /// Determines if two references are not equal.
    /// </summary>
    public static bool operator !=(BacnetDeviceObjectReference left, BacnetDeviceObjectReference right) => !left.Equals(right);
}
