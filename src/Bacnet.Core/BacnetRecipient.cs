using System;
using System.Runtime.InteropServices;

namespace Bacnet.Core;

/// <summary>
/// Specifies the active choice for a BACnetRecipient.
/// </summary>
public enum BacnetRecipientChoice : byte
{
    Device = 0,
    Address = 1
}

/// <summary>
/// Represents a BACnet Recipient CHOICE.
/// Mapped efficiently as a memory-optimized struct.
/// Defined in ASHRAE 135-2020 as BACnetRecipient.
/// </summary>
[StructLayout(LayoutKind.Explicit)]
public readonly struct BacnetRecipient : IEquatable<BacnetRecipient>
{
    [FieldOffset(0)]
    public readonly BacnetRecipientChoice Choice;

    [FieldOffset(8)]
    private readonly BacnetObjectId _device;

    [FieldOffset(8)]
    private readonly BacnetAddress _address;

    /// <summary>
    /// Gets the Device Identifier. Throws if the active choice is not Device.
    /// </summary>
    public BacnetObjectId Device => Choice == BacnetRecipientChoice.Device ? _device : throw new InvalidOperationException("Recipient choice is not Device.");

    /// <summary>
    /// Gets the Address. Throws if the active choice is not Address.
    /// </summary>
    public BacnetAddress Address => Choice == BacnetRecipientChoice.Address ? _address : throw new InvalidOperationException("Recipient choice is not Address.");

    public BacnetRecipient(BacnetObjectId device) : this()
    {
        Choice = BacnetRecipientChoice.Device;
        _device = device;
    }

    public BacnetRecipient(BacnetAddress address) : this()
    {
        Choice = BacnetRecipientChoice.Address;
        _address = address;
    }

    public bool Equals(BacnetRecipient other)
    {
        if (Choice != other.Choice) return false;

        return Choice switch
        {
            BacnetRecipientChoice.Device => _device.Equals(other._device),
            BacnetRecipientChoice.Address => _address.Equals(other._address),
            _ => false
        };
    }

    public override bool Equals(object? obj) => obj is BacnetRecipient other && Equals(other);

    public override int GetHashCode()
    {
        return Choice switch
        {
            BacnetRecipientChoice.Device => HashCode.Combine(Choice, _device),
            BacnetRecipientChoice.Address => HashCode.Combine(Choice, _address),
            _ => Choice.GetHashCode()
        };
    }

    public override string ToString()
    {
        return Choice switch
        {
            BacnetRecipientChoice.Device => $"[Device] {_device}",
            BacnetRecipientChoice.Address => $"[Address] {_address}",
            _ => "[Unknown]"
        };
    }

    public static bool operator ==(BacnetRecipient left, BacnetRecipient right) => left.Equals(right);
    public static bool operator !=(BacnetRecipient left, BacnetRecipient right) => !left.Equals(right);
    
    public static implicit operator BacnetRecipient(BacnetObjectId device) => new(device);
    public static implicit operator BacnetRecipient(BacnetAddress address) => new(address);
}
