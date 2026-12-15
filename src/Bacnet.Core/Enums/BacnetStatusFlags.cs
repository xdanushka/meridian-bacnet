using System;

namespace Bacnet.Core;

/// <summary>
/// Represents the BACnet Status Flags for an object.
/// Defined in ASHRAE 135-2020 as BACnetStatusFlags.
/// </summary>
/// <remarks>
/// Use <see cref="BacnetBitStringExtensions.ToBitString{T}"/> with <c>bitCount: 4</c>
/// and <see cref="BacnetBitStringExtensions.ToFlags{T}"/> to convert to/from wire encoding.
/// </remarks>
[Flags]
public enum BacnetStatusFlags : byte
{
    /// <summary>No flags set.</summary>
    None = 0,

    /// <summary>Bit 0: The object is in an alarm state.</summary>
    InAlarm = 1 << 0,

    /// <summary>Bit 1: The object has a fault condition.</summary>
    Fault = 1 << 1,

    /// <summary>Bit 2: The object's output has been overridden.</summary>
    Overridden = 1 << 2,

    /// <summary>Bit 3: The object is out of service.</summary>
    OutOfService = 1 << 3,
}
