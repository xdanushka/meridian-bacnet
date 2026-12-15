using System;

namespace Bacnet.Core;

/// <summary>
/// Represents a single BACnet Action Command within a BACnet Command Object or similar list.
/// Matches the ASN.1 SEQUENCE definition in the standard.
/// </summary>
public readonly struct BacnetActionCommand : IEquatable<BacnetActionCommand>
{
    /// <summary>
    /// [0] The optional device to command. If omitted, it defaults to the local device.
    /// </summary>
    public BacnetObjectId? DeviceIdentifier { get; }

    /// <summary>
    /// [1] The target object being commanded.
    /// </summary>
    public BacnetObjectId ObjectIdentifier { get; }

    /// <summary>
    /// [2] The target property of the object to write to.
    /// </summary>
    public BacnetPropertyIdentifier PropertyIdentifier { get; }

    /// <summary>
    /// [3] Used only if the target property is an array datatype.
    /// </summary>
    public uint? PropertyArrayIndex { get; }

    /// <summary>
    /// [4] The strongly or dynamically typed property value payload (ABSTRACT-SYNTAX.&amp;Type).
    /// </summary>
    public BacnetValue PropertyValue { get; }

    /// <summary>
    /// [5] Optional priority (1..16) used only when the property is commandable.
    /// </summary>
    public BacnetPriority? Priority { get; }

    /// <summary>
    /// [6] Optional delay after the command executes.
    /// </summary>
    public uint? PostDelay { get; }

    /// <summary>
    /// [7] If true, the action list containing this command halts execution upon failure.
    /// </summary>
    public bool QuitOnFailure { get; }

    /// <summary>
    /// [8] True if the write operation executed successfully.
    /// </summary>
    public bool WriteSuccessful { get; }

    /// <summary>
    /// Initializes a new high-performance BACnet Action Command struct.
    /// </summary>
    public BacnetActionCommand(
        BacnetObjectId objectIdentifier,
        BacnetPropertyIdentifier propertyIdentifier,
        BacnetValue propertyValue,
        bool quitOnFailure,
        bool writeSuccessful,
        BacnetObjectId? deviceIdentifier = null,
        uint? propertyArrayIndex = null,
        BacnetPriority? priority = null,
        uint? postDelay = null)
    {
        if (deviceIdentifier.HasValue && deviceIdentifier.Value.Type != BacnetObjectType.Device)
        {
            throw new ArgumentException("The optional device identifier must be of type 'Device'.", nameof(deviceIdentifier));
        }

        if (priority.HasValue && priority.Value != BacnetPriority.None && ((byte)priority.Value < 1 || (byte)priority.Value > 16))
        {
            throw new ArgumentOutOfRangeException(nameof(priority), "BACnet command priorities must be between 1 and 16 (inclusive).");
        }

        DeviceIdentifier = deviceIdentifier;
        ObjectIdentifier = objectIdentifier;
        PropertyIdentifier = propertyIdentifier;
        PropertyArrayIndex = propertyArrayIndex;
        PropertyValue = propertyValue;
        Priority = priority;
        PostDelay = postDelay;
        QuitOnFailure = quitOnFailure;
        WriteSuccessful = writeSuccessful;
    }

    /// <summary>
    /// Equality comparison for unit tests and dictionary keys.
    /// </summary>
    public bool Equals(BacnetActionCommand other)
    {
        return Nullable.Equals(DeviceIdentifier, other.DeviceIdentifier) &&
               ObjectIdentifier.Equals(other.ObjectIdentifier) &&
               PropertyIdentifier == other.PropertyIdentifier &&
               PropertyArrayIndex == other.PropertyArrayIndex &&
               PropertyValue.Equals(other.PropertyValue) &&
               Priority == other.Priority &&
               PostDelay == other.PostDelay &&
               QuitOnFailure == other.QuitOnFailure &&
               WriteSuccessful == other.WriteSuccessful;
    }

    public override bool Equals(object? obj) => obj is BacnetActionCommand other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(DeviceIdentifier);
        hash.Add(ObjectIdentifier);
        hash.Add(PropertyIdentifier);
        hash.Add(PropertyArrayIndex);
        hash.Add(PropertyValue);
        hash.Add(Priority);
        hash.Add(PostDelay);
        hash.Add(QuitOnFailure);
        hash.Add(WriteSuccessful);
        return hash.ToHashCode();
    }

    public static bool operator ==(BacnetActionCommand left, BacnetActionCommand right) => left.Equals(right);
    public static bool operator !=(BacnetActionCommand left, BacnetActionCommand right) => !left.Equals(right);
}
