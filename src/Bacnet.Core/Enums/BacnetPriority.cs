using System;

namespace Bacnet.Core;

/// <summary>
/// Represents the BACnet command priority levels (1–16).
/// Defined in ASHRAE 135-2020.
/// </summary>
public enum BacnetPriority : byte
{
    /// <summary>No priority level specified.</summary>
    None = 0,

    /// <summary>Priority 1: manual-life-safety</summary>
    ManualLifeSafety = 1,

    /// <summary>Priority 2: automatic-life-safety</summary>
    AutomaticLifeSafety = 2,

    /// <summary>Priority 3</summary>
    Priority3 = 3,

    /// <summary>Priority 4</summary>
    Priority4 = 4,

    /// <summary>Priority 5: critical-equipment-control</summary>
    CriticalEquipmentControls = 5,

    /// <summary>Priority 6: minimum-on-off</summary>
    MinimumOnOff = 6,

    /// <summary>Priority 7</summary>
    Priority7 = 7,

    /// <summary>Priority 8: manual-operator</summary>
    ManualOperator = 8,

    /// <summary>Priority 9</summary>
    Priority9 = 9,

    /// <summary>Priority 10</summary>
    Priority10 = 10,

    /// <summary>Priority 11</summary>
    Priority11 = 11,

    /// <summary>Priority 12</summary>
    Priority12 = 12,

    /// <summary>Priority 13</summary>
    Priority13 = 13,

    /// <summary>Priority 14</summary>
    Priority14 = 14,

    /// <summary>Priority 15</summary>
    Priority15 = 15,

    /// <summary>Priority 16: lowest-and-default</summary>
    Priority16 = 16,
}
