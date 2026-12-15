using System;

namespace Bacnet.Core;

/// <summary>
/// Identifies a specific property on a specific object, optionally on a remote device.
/// Defined in ASHRAE 135-2020 as BACnetDeviceObjectPropertyReference.
/// </summary>
/// <remarks>
/// Similar to <see cref="BacnetDeviceObjectReference"/> but also includes the
/// property identifier and optional array index.
/// </remarks>
public readonly struct BacnetDeviceObjectPropertyReference : IEquatable<BacnetDeviceObjectPropertyReference>
{
    /// <summary>[0] The target object on the device.</summary>
    public BacnetObjectId ObjectIdentifier { get; }

    /// <summary>
    /// [1] The property to reference.
    /// </summary>
    public BacnetPropertyIdentifier PropertyIdentifier { get; }

    /// <summary>
    /// [2] The specific array element. When null, the entire array (or whole property) is referenced.
    /// </summary>
    public uint? PropertyArrayIndex { get; }

    /// <summary>
    /// [3] Optional remote device. If null, the local device is assumed.
    /// Must be of type <see cref="BacnetObjectType.Device"/> if provided.
    /// </summary>
    public BacnetObjectId? DeviceIdentifier { get; }

    // ... (rest of the file reordered in the next step or here)

    /// <inheritdoc/>
    public override string ToString()
    {
        string prop = PropertyIdentifier.ToString();
        if (PropertyArrayIndex.HasValue) prop += $"[{PropertyArrayIndex}]";
        
        if (DeviceIdentifier.HasValue)
            return $"[{DeviceIdentifier}] {ObjectIdentifier} . {prop}";
            
        return $"{ObjectIdentifier} . {prop}";
    }

    /// <summary>
    /// Initializes a local device object property reference (no device identifier).
    /// </summary>
    public BacnetDeviceObjectPropertyReference(
        BacnetObjectId objectIdentifier,
        BacnetPropertyIdentifier propertyIdentifier,
        uint? propertyArrayIndex = null)
        : this(null, objectIdentifier, propertyIdentifier, propertyArrayIndex) { }

    /// <summary>
    /// Initializes a remote device object property reference.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// Thrown if <paramref name="deviceIdentifier"/> is provided but is not of type Device.
    /// </exception>
    public BacnetDeviceObjectPropertyReference(
        BacnetObjectId? deviceIdentifier,
        BacnetObjectId objectIdentifier,
        BacnetPropertyIdentifier propertyIdentifier,
        uint? propertyArrayIndex = null)
    {
        if (deviceIdentifier.HasValue && deviceIdentifier.Value.Type != BacnetObjectType.Device)
            throw new ArgumentException("Device identifier must be of type 'Device'.", nameof(deviceIdentifier));

        DeviceIdentifier = deviceIdentifier;
        ObjectIdentifier = objectIdentifier;
        PropertyIdentifier = propertyIdentifier;
        PropertyArrayIndex = propertyArrayIndex;
    }

    /// <inheritdoc/>
    public bool Equals(BacnetDeviceObjectPropertyReference other)
    {
        return Nullable.Equals(DeviceIdentifier, other.DeviceIdentifier) &&
               ObjectIdentifier.Equals(other.ObjectIdentifier) &&
               PropertyIdentifier == other.PropertyIdentifier &&
               PropertyArrayIndex == other.PropertyArrayIndex;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is BacnetDeviceObjectPropertyReference other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(DeviceIdentifier, ObjectIdentifier, PropertyIdentifier, PropertyArrayIndex);

    /// <summary>Determines if two references are equal.</summary>
    public static bool operator ==(BacnetDeviceObjectPropertyReference left, BacnetDeviceObjectPropertyReference right) => left.Equals(right);

    /// <summary>Determines if two references are not equal.</summary>
    public static bool operator !=(BacnetDeviceObjectPropertyReference left, BacnetDeviceObjectPropertyReference right) => !left.Equals(right);
}
