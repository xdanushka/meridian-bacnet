using System;

namespace Bacnet.Core;

/// <summary>
/// Represents a BACnet Priority Filter bit string.
/// Defined in ASHRAE 135-2020 as BACnetPriorityFilter.
/// Each bit enables or disables a specific BACnet command priority level (1–16).
/// </summary>
/// <remarks>
/// Use <see cref="BacnetBitStringExtensions.ToBitString{T}"/> with <c>bitCount: 16</c>
/// and <see cref="BacnetBitStringExtensions.ToFlags{T}"/> to convert to/from wire encoding.
/// </remarks>
[Flags]
public enum BacnetPriorityFilter : ushort
{
    /// <summary>Bit 0: manual-life-safety (Priority 1)</summary>
    ManualLifeSafety = 1 << 0,

    /// <summary>Bit 1: automatic-life-safety (Priority 2)</summary>
    AutomaticLifeSafety = 1 << 1,

    /// <summary>Bit 2: priority-3</summary>
    Priority3 = 1 << 2,

    /// <summary>Bit 3: priority-4</summary>
    Priority4 = 1 << 3,

    /// <summary>Bit 4: critical-equipment-controls (Priority 5)</summary>
    CriticalEquipmentControls = 1 << 4,

    /// <summary>Bit 5: minimum-on-off (Priority 6)</summary>
    MinimumOnOff = 1 << 5,

    /// <summary>Bit 6: priority-7</summary>
    Priority7 = 1 << 6,

    /// <summary>Bit 7: manual-operator (Priority 8)</summary>
    ManualOperator = 1 << 7,

    /// <summary>Bit 8: priority-9</summary>
    Priority9 = 1 << 8,

    /// <summary>Bit 9: priority-10</summary>
    Priority10 = 1 << 9,

    /// <summary>Bit 10: priority-11</summary>
    Priority11 = 1 << 10,

    /// <summary>Bit 11: priority-12</summary>
    Priority12 = 1 << 11,

    /// <summary>Bit 12: priority-13</summary>
    Priority13 = 1 << 12,

    /// <summary>Bit 13: priority-14</summary>
    Priority14 = 1 << 13,

    /// <summary>Bit 14: priority-15</summary>
    Priority15 = 1 << 14,

    /// <summary>Bit 15: priority-16</summary>
    Priority16 = 1 << 15,
}
