using System;

namespace Bacnet.Core;

/// <summary>
/// Represents a BACnet Address composed of a 16-bit Network Number and a MAC Address.
/// This struct guarantees zero heap allocations by storing up to 18 MAC bytes directly.
/// </summary>
public readonly struct BacnetAddress : IEquatable<BacnetAddress>
{
    private readonly ulong _mac0;
    private readonly ulong _mac1;
    private readonly ushort _mac2;

    /// <summary>
    /// The BACnet Network Number (0-65535). 
    /// A value of 0 indicates the local network.
    /// </summary>
    public ushort NetworkNumber { get; }

    /// <summary>
    /// The length of the MAC address in bytes (0 to 18).
    /// </summary>
    public byte MacLength { get; }

    /// <summary>
    /// A value indicating if the MAC address represents a broadcast (Length == 0).
    /// </summary>
    public bool IsMacBroadcast => MacLength == 0;

    /// <summary>
    /// Initializes a new BACnet Address with zero heap-allocations.
    /// </summary>
    /// <param name="networkNumber">The 16-bit network number (0 = Local Network).</param>
    /// <param name="mac">The MAC address bytes (max 18 bytes to cover IPv6 BACnet Virtual Links).</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown if the MAC address exceeds 18 bytes.</exception>
    public BacnetAddress(ushort networkNumber, ReadOnlySpan<byte> mac)
    {
        if (mac.Length > 18)
        {
            throw new ArgumentOutOfRangeException(nameof(mac), "MAC address cannot exceed 18 bytes.");
        }

        NetworkNumber = networkNumber;
        MacLength = (byte)mac.Length;
        _mac0 = 0;
        _mac1 = 0;
        _mac2 = 0;

        if (mac.Length > 0)
        {
            // Use a temporary stack-allocated buffer to guarantee safe 8-byte boundary reads
            Span<byte> buffer = stackalloc byte[18];
            mac.CopyTo(buffer);

            _mac0 = BitConverter.ToUInt64(buffer.Slice(0, 8));
            _mac1 = BitConverter.ToUInt64(buffer.Slice(8, 8));
            _mac2 = BitConverter.ToUInt16(buffer.Slice(16, 2));
        }
    }

    /// <summary>
    /// Creates a broadcast address for the specified network.
    /// </summary>
    /// <param name="networkNumber">The network number. Default is 0 (local network).</param>
    public static BacnetAddress CreateBroadcast(ushort networkNumber = 0)
    {
        return new BacnetAddress(networkNumber, ReadOnlySpan<byte>.Empty);
    }

    /// <summary>
    /// Copies the MAC bytes into the provided span.
    /// </summary>
    /// <param name="destination">The destination span.</param>
    public void CopyMacTo(Span<byte> destination)
    {
        if (destination.Length < MacLength)
        {
            throw new ArgumentException("Destination span is too small to hold the MAC address.");
        }

        if (MacLength == 0) return;

        Span<byte> buffer = stackalloc byte[18];
        BitConverter.TryWriteBytes(buffer.Slice(0, 8), _mac0);
        BitConverter.TryWriteBytes(buffer.Slice(8, 8), _mac1);
        BitConverter.TryWriteBytes(buffer.Slice(16, 2), _mac2);

        buffer.Slice(0, MacLength).CopyTo(destination);
    }

    /// <summary>
    /// Gets the MAC address as a new managed byte array. Uses heap allocation, use sparingly.
    /// </summary>
    public byte[] GetMacBytes()
    {
        if (MacLength == 0) return Array.Empty<byte>();
        var bytes = new byte[MacLength];
        CopyMacTo(bytes);
        return bytes;
    }

    /// <summary>
    /// Determines whether the specified <see cref="BacnetAddress"/> is equal to the current instance.
    /// </summary>
    public bool Equals(BacnetAddress other)
    {
        return NetworkNumber == other.NetworkNumber && 
               MacLength == other.MacLength && 
               _mac0 == other._mac0 &&
               _mac1 == other._mac1 &&
               _mac2 == other._mac2;
    }

    /// <summary>
    /// Determines whether the specified object is equal to the current <see cref="BacnetAddress"/>.
    /// </summary>
    public override bool Equals(object? obj) => obj is BacnetAddress other && Equals(other);

    /// <summary>
    /// Serves as the default hash function.
    /// </summary>
    public override int GetHashCode()
    {
        return HashCode.Combine(NetworkNumber, MacLength, _mac0, _mac1);
    }

    /// <summary>
    /// Returns a string representation of the Address.
    /// </summary>
    public override string ToString()
    {
        if (IsMacBroadcast)
        {
            return $"Net:{NetworkNumber} (Broadcast)";
        }
        
        return $"Net:{NetworkNumber} MAC:[{BitConverter.ToString(GetMacBytes())}]";
    }

    /// <summary>
    /// Determines if two addresses are equal.
    /// </summary>
    public static bool operator ==(BacnetAddress left, BacnetAddress right) => left.Equals(right);

    /// <summary>
    /// Determines if two addresses are not equal.
    /// </summary>
    public static bool operator !=(BacnetAddress left, BacnetAddress right) => !left.Equals(right);
}
