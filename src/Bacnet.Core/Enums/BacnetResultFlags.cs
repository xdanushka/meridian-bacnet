using System;

namespace Bacnet.Core;

/// <summary>
/// Represents the BACnet result flags returned in list-style service responses
/// (e.g., ReadRange, GetEventInformation).
/// Defined in ASHRAE 135-2020 as BACnetResultFlags.
/// </summary>
/// <remarks>
/// Bit indices match the BACnet standard definition:
/// bit 0 = first-item, bit 1 = last-item, bit 2 = more-items.
/// Use <see cref="BacnetBitStringExtensions.ToBitString{T}"/> and
/// <see cref="BacnetBitStringExtensions.ToFlags{T}"/> to convert to/from the wire encoding.
/// </remarks>
[Flags]
public enum BacnetResultFlags : byte
{
    /// <summary>No flags set.</summary>
    None = 0,

    /// <summary>Bit 0: The first item of the result set is included in this response.</summary>
    FirstItem = 1 << 0,

    /// <summary>Bit 1: The last item of the result set is included in this response.</summary>
    LastItem = 1 << 1,

    /// <summary>Bit 2: More items exist beyond those returned in this response.</summary>
    MoreItems = 1 << 2,
}
