using System;

namespace Bacnet.Core;

/// <summary>
/// Enables or disables the low and high limit COV notifications for an object.
/// Defined in ASHRAE 135-2020 as BACnetLimitEnable.
/// </summary>
/// <remarks>
/// Use <see cref="BacnetBitStringExtensions.ToBitString{T}"/> with <c>bitCount: 2</c>
/// and <see cref="BacnetBitStringExtensions.ToFlags{T}"/> to convert to/from wire encoding.
/// </remarks>
[Flags]
public enum BacnetLimitEnable : byte
{
    /// <summary>Both limits disabled.</summary>
    None = 0,

    /// <summary>Bit 0: Low limit event detection is enabled.</summary>
    LowLimitEnable = 1 << 0,

    /// <summary>Bit 1: High limit event detection is enabled.</summary>
    HighLimitEnable = 1 << 1,
}
