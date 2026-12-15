using System;

namespace Bacnet.Core;

/// <summary>
/// Represents the BACnet Log Status flags for a trend log or event log object.
/// Defined in ASHRAE 135-2020 as BACnetLogStatus.
/// </summary>
/// <remarks>
/// Use <see cref="BacnetBitStringExtensions.ToBitString{T}"/> with <c>bitCount: 3</c>
/// and <see cref="BacnetBitStringExtensions.ToFlags{T}"/> to convert to/from wire encoding.
/// </remarks>
[Flags]
public enum BacnetLogStatus : byte
{
    /// <summary>Bit 0: Logging has been administratively disabled.</summary>
    LogDisabled = 1 << 0,

    /// <summary>Bit 1: The log buffer was purged (cleared).</summary>
    BufferPurged = 1 << 1,

    /// <summary>Bit 2: Logging was interrupted (e.g., due to a power cycle).</summary>
    LogInterrupted = 1 << 2,
}
